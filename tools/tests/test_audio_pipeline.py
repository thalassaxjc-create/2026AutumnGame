"""Exercise unsafe paths and real Git index snapshots without touching the game."""
import io
import json
import struct
import subprocess
import sys
import tempfile
import unittest
import wave
from pathlib import Path
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import audio_pipeline as pipeline


class AudioPipelineTests(unittest.TestCase):
    def setUp(self):
        self.directory = tempfile.TemporaryDirectory(prefix="audio-pipeline-test-")
        self.root = Path(self.directory.name).resolve()
        self.addCleanup(self.directory.cleanup)
        self.repo_patch = patch.object(pipeline, "REPO", self.root)
        self.repo_patch.start()
        self.addCleanup(self.repo_patch.stop)
        self.run_git("init", "-q")
        self.guid = "1" * 32
        self.source = "Game/Assets/Resources/Audio/test.wav"
        self.target = "Game/Assets/Resources/Audio/test.ogg"
        self.chart = "Game/Assets/Resources/Audio/test_Chart.json"
        self.config = {"schema_version": 1, "max_audio_bytes": 100,
                       "music": [{"id": "music.test", "source": self.source, "target": self.target,
                                  "guid": self.guid, "charts": [self.chart]}]}
        self.write("tools/audio-manifest.json", json.dumps(self.config).encode())
        self.write(self.source, b"baseline")
        self.write(self.source + ".meta", f"guid: {self.guid}\n".encode())
        self.write(self.chart, b'{"beats": [0.1]}')
        self.write(self.chart + ".meta", f"guid: {'2' * 32}\n".encode())
        self.run_git("add", ".")
        self.run_git("-c", "user.name=Audio tests", "-c", "user.email=audio-tests@example.invalid",
                     "-c", "commit.gpgsign=false", "-c", "core.hooksPath=", "commit", "-qm", "fixture")

    def run_git(self, *args):
        return subprocess.run(["git", "-C", str(self.root), *args], capture_output=True, check=True)

    def write(self, relative, value):
        path = self.root / relative
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(value)

    def convert_index(self):
        self.run_git("mv", self.source, self.target)
        self.run_git("mv", self.source + ".meta", self.target + ".meta")
        self.write(self.target, b"encoded")
        self.run_git("add", self.target)

    def test_conversion_preserves_guid_and_unchanged_dependencies(self):
        self.convert_index()
        report = pipeline.check_staged()
        self.assertEqual([], report["errors"])
        self.assertEqual(7, report["added_audio_bytes"])
        self.assertEqual(1, report["changed_audio_count"])

    def test_checks_index_instead_of_unstaged_audio_and_configuration(self):
        self.convert_index()
        self.write(self.target, b"x" * 200)
        self.config["max_audio_bytes"] = 1
        self.write("tools/audio-manifest.json", json.dumps(self.config).encode())
        report = pipeline.check_staged()
        self.assertEqual([], report["errors"])
        self.assertEqual(7, report["changed_audio_bytes"])
        self.assertEqual(100, report["max_audio_bytes"])

    def test_oversized_new_asset_is_rejected(self):
        self.convert_index()
        self.write(self.target, b"x" * 101)
        self.run_git("add", self.target)
        report = pipeline.check_staged()
        self.assertTrue(report["assets"][0]["over_budget"])
        self.assertTrue(any("exceeds" in e for e in report["errors"]))

    def test_changed_guid_is_rejected_even_without_audio_changes(self):
        self.write(self.source + ".meta", f"guid: {'3' * 32}\n".encode())
        self.run_git("add", self.source + ".meta")
        self.assertTrue(any("GUID not preserved" in e for e in pipeline.check_staged()["errors"]))

    def test_missing_chart_is_rejected(self):
        self.convert_index()
        self.run_git("rm", self.chart)
        self.assertTrue(any("Missing staged chart" in e for e in pipeline.check_staged()["errors"]))

    def test_both_encodings_are_rejected(self):
        self.write(self.target, b"encoded")
        self.write(self.target + ".meta", f"guid: {self.guid}\n".encode())
        self.run_git("add", ".")
        self.assertTrue(any("Exactly one" in e for e in pipeline.check_staged()["errors"]))

    def test_deleting_music_without_replacement_is_rejected(self):
        self.run_git("rm", self.source, self.source + ".meta")
        self.assertTrue(any("Exactly one" in e for e in pipeline.check_staged()["errors"]))

    @staticmethod
    def pcm_wave(bits=16, frames=48, extensible=False):
        output = io.BytesIO()
        with wave.open(output, "wb") as audio:
            audio.setnchannels(2)
            audio.setsampwidth(bits // 8)
            audio.setframerate(48000)
            audio.writeframes(b"\0" * frames * 2 * (bits // 8))
        data = output.getvalue()
        if extensible:
            # Standard stereo PCM subtype in a WAVE_FORMAT_EXTENSIBLE header.
            fmt = (struct.pack("<H", 0xFFFE) + data[22:36]
                   + struct.pack("<HHI", 22, bits, 3)
                   + bytes.fromhex("0100000000001000800000aa00389b71"))
            chunks = b"fmt " + struct.pack("<I", len(fmt)) + fmt + data[36:]
            data = b"RIFF" + struct.pack("<I", len(chunks) + 4) + b"WAVE" + chunks
        return data

    def stage_config(self):
        self.write("tools/audio-manifest.json", json.dumps(self.config).encode())
        self.run_git("add", "tools/audio-manifest.json")

    def register_background_music(self, wav_pcm=False):
        audio = "Game/Assets/Resources/Audio/Audio/BGM/workshop." + ("wav" if wav_pcm else "ogg")
        mixer = "Game/Assets/Resources/Audio/Audio/Mixers/scene.mixer"
        self.config["background_music"] = [{"id": "music.workshop", "target": audio,
                                             "guid": "4" * 32, "dependencies": [mixer]}]
        if wav_pcm:
            self.config["background_music"][0].update(
                delivery_format="wav_pcm", max_audio_bytes=1000,
                budget_reason="User requested a lossless Unity import source; encode only at build time")
        self.write("tools/audio-manifest.json", json.dumps(self.config).encode())
        self.write(audio, self.pcm_wave() if wav_pcm else b"encoded")
        self.write(audio + ".meta", f"guid: {'4' * 32}\n".encode())
        self.write(mixer, b"mixer")
        self.write(mixer + ".meta", f"guid: {'5' * 32}\n".encode())
        self.run_git("add", ".")
        return audio, mixer

    def test_background_music_without_rhythm_chart_has_a_complete_commit(self):
        self.register_background_music()
        report = pipeline.check_staged()
        self.assertEqual([], report["errors"])
        self.assertEqual(7, report["added_audio_bytes"])

    def test_background_music_rejects_missing_staged_mixer_meta(self):
        _, mixer = self.register_background_music()
        self.run_git("rm", "--cached", mixer + ".meta")
        self.assertTrue((self.root / (mixer + ".meta")).exists())
        self.assertTrue(any("Missing BGM configuration" in e for e in pipeline.check_staged()["errors"]))

    def test_background_music_replacement_preserves_registered_guid(self):
        audio, _ = self.register_background_music()
        self.write(audio + ".meta", f"guid: {'6' * 32}\n".encode())
        self.run_git("add", audio + ".meta")
        self.assertTrue(any("Registered BGM GUID not preserved" in e for e in pipeline.check_staged()["errors"]))

    def test_pcm_background_music_reports_its_explicit_budget_and_default_overage(self):
        audio, _ = self.register_background_music(wav_pcm=True)
        staged = pipeline.check_staged()
        with patch.object(pipeline, "MANIFEST", self.root / "tools/audio-manifest.json"):
            inventory = pipeline.inventory()
        for report in [staged, inventory]:
            with self.subTest(report=report):
                self.assertEqual([], report["errors"])
                self.assertEqual(100, report["max_audio_bytes"])
                asset = next(e for e in report["assets"] if e["path"] == audio)
                self.assertTrue(asset["over_default_budget"])
                self.assertFalse(asset["over_budget"])
                self.assertTrue(asset["budget_exception"])
                self.assertEqual(1000, asset["max_audio_bytes"])
                self.assertEqual(self.config["background_music"][0]["budget_reason"], asset["budget_reason"])

    def test_pcm_budget_exception_does_not_apply_to_other_assets(self):
        self.register_background_music(wav_pcm=True)
        other = "Game/Assets/Resources/Audio/Audio/BGM/other.ogg"
        self.write(other, b"x" * 101)
        self.write(other + ".meta", f"guid: {'6' * 32}\n".encode())
        self.run_git("add", other, other + ".meta")
        report = pipeline.check_staged()
        asset = next(e for e in report["assets"] if e["path"] == other)
        self.assertTrue(asset["over_default_budget"])
        self.assertTrue(asset["over_budget"])
        self.assertFalse(asset["budget_exception"])
        self.assertEqual(100, asset["max_audio_bytes"])
        self.assertIsNone(asset["budget_reason"])
        self.assertTrue(any(other in error and "100 byte budget" in error for error in report["errors"]))

    def test_pcm_background_music_still_rejects_its_exception_limit(self):
        audio, _ = self.register_background_music(wav_pcm=True)
        self.write(audio, self.pcm_wave(frames=300))
        self.run_git("add", audio)
        report = pipeline.check_staged()
        self.assertTrue(report["assets"][0]["over_budget"])
        self.assertTrue(any("exceeds 1000 byte budget" in e for e in report["errors"]))

    def test_background_wav_requires_explicit_pcm_delivery_registration(self):
        self.register_background_music(wav_pcm=True)
        del self.config["background_music"][0]["delivery_format"]
        self.stage_config()
        report = pipeline.check_staged()
        self.assertTrue(any("requires explicit delivery_format" in e for e in report["errors"]))
        self.assertFalse(report["assets"][0]["budget_exception"])
        self.assertEqual(100, report["assets"][0]["max_audio_bytes"])

    def test_pcm_background_music_requires_a_nonempty_budget_reason(self):
        self.register_background_music(wav_pcm=True)
        entry = self.config["background_music"][0]
        for reason in [None, "", "   ", 123]:
            with self.subTest(reason=reason):
                entry["budget_reason"] = reason
                self.stage_config()
                report = pipeline.check_staged()
                self.assertTrue(any("budget_reason is required" in e for e in report["errors"]))
                self.assertFalse(report["assets"][0]["budget_exception"])

    def test_pcm_background_music_rejects_invalid_exception_budgets(self):
        self.register_background_music(wav_pcm=True)
        entry = self.config["background_music"][0]
        for limit in [None, True, -1, 100, 1000.0, "1000", pipeline.MAX_PCM_BGM_BYTES + 1]:
            with self.subTest(limit=limit):
                entry["max_audio_bytes"] = limit
                self.stage_config()
                report = pipeline.check_staged()
                self.assertTrue(any("max_audio_bytes must be an integer" in e for e in report["errors"]))
                self.assertEqual(100, report["assets"][0]["max_audio_bytes"])

    def test_ogg_background_music_cannot_claim_a_pcm_budget(self):
        self.register_background_music()
        entry = self.config["background_music"][0]
        entry.update(max_audio_bytes=1000, budget_reason="A reason cannot exempt OGG")
        self.stage_config()
        self.assertTrue(any("Only explicitly registered PCM WAV" in e for e in pipeline.check_staged()["errors"]))
        entry["delivery_format"] = "wav_pcm"
        self.stage_config()
        self.assertTrue(any("PCM BGM delivery must use WAV" in e for e in pipeline.check_staged()["errors"]))

    def test_pcm_background_music_rejects_unknown_delivery_formats(self):
        self.register_background_music(wav_pcm=True)
        self.config["background_music"][0]["delivery_format"] = "wav_float"
        self.stage_config()
        self.assertTrue(any("requires explicit delivery_format" in e for e in pipeline.check_staged()["errors"]))

    def test_pcm_background_music_requires_registered_guid_and_staged_dependencies(self):
        audio, mixer = self.register_background_music(wav_pcm=True)
        self.write(audio + ".meta", f"guid: {'6' * 32}\n".encode())
        self.run_git("add", audio + ".meta")
        self.run_git("rm", "--cached", mixer + ".meta")
        errors = pipeline.check_staged()["errors"]
        self.assertTrue(any("Registered BGM GUID not preserved" in e for e in errors))
        self.assertTrue(any("Missing BGM configuration" in e for e in errors))
        del self.config["background_music"][0]["guid"]
        self.stage_config()
        self.assertTrue(any("must register a valid GUID" in e for e in pipeline.check_staged()["errors"]))

    def test_pcm_background_music_validates_staged_wav_bytes(self):
        audio, _ = self.register_background_music(wav_pcm=True)
        pcm = self.pcm_wave()
        floating_point = pcm[:20] + struct.pack("<H", 3) + pcm[22:]
        for invalid in [b"not a WAV", pcm[:-1], floating_point, self.pcm_wave(frames=0)]:
            with self.subTest(invalid=invalid[:24]):
                self.write(audio, invalid)
                self.run_git("add", audio)
                # A valid working-tree copy must not hide an invalid staged blob.
                self.write(audio, pcm)
                self.assertTrue(any("valid uncompressed PCM WAV" in e for e in pipeline.check_staged()["errors"]))

    def test_pcm24_extensible_wav_is_accepted(self):
        audio, _ = self.register_background_music(wav_pcm=True)
        self.write(audio, self.pcm_wave(bits=24, extensible=True))
        self.run_git("add", audio)
        self.assertEqual([], pipeline.check_staged()["errors"])

    def test_manifest_only_budget_change_checks_unchanged_staged_wav(self):
        self.register_background_music(wav_pcm=True)
        self.run_git("-c", "user.name=Audio tests", "-c", "user.email=audio-tests@example.invalid",
                     "-c", "commit.gpgsign=false", "-c", "core.hooksPath=", "commit", "-qm", "PCM fixture")
        self.config["background_music"][0]["max_audio_bytes"] = 200
        self.stage_config()
        report = pipeline.check_staged()
        self.assertEqual(0, report["changed_audio_count"])
        self.assertTrue(any("exceeds 200 byte budget" in e for e in report["errors"]))

    def test_raw_recording_and_missing_meta_are_rejected(self):
        self.write("recording.wav", b"raw")
        self.write("Game/Assets/new.wav", b"new")
        self.run_git("add", ".")
        errors = pipeline.check_staged()["errors"]
        self.assertTrue(any("external source archive" in e for e in errors))
        self.assertTrue(any("Missing valid staged .meta" in e for e in errors))

    def test_repository_and_parent_cannot_be_conversion_work_directory(self):
        for path in [self.root, self.root / "scratch", self.root.parent]:
            with self.subTest(path=path), self.assertRaisesRegex(ValueError, "outside and separate"):
                pipeline.prepare(path, "never-start-ffmpeg")

    def test_relative_path_rejects_escape_and_absolute_paths(self):
        for path in ["../outside.wav", "/tmp/outside.wav", "C:/outside.wav", "..\\outside.wav"]:
            with self.subTest(path=path), self.assertRaises(ValueError):
                pipeline.relative_path(path)

    def test_existing_external_batch_is_not_reused(self):
        with tempfile.TemporaryDirectory(prefix="audio-existing-batch-") as directory:
            with self.assertRaisesRegex(ValueError, "existing batches are immutable"):
                pipeline.prepare(Path(directory), "never-start-ffmpeg")

    def test_chart_rejects_unordered_holds_nan_and_missing_tail(self):
        bad = [{"beats": [1, .5]}, {"beats": [float("nan")]}, {"beats": [9.9]},
               {"cues": [{"start": 1, "end": .5}], "sweepSeconds": 3},
               {"beats": [1], "sprint": [1], "excerptStart": 9}]
        for chart in bad:
            with self.subTest(chart=chart), self.assertRaises(ValueError):
                pipeline.validate_chart(chart, 10, .31)
        pipeline.validate_chart({"beats": [.5, 1], "sprint": [.2, .4], "excerptStart": 3}, 10, .31)


if __name__ == "__main__":
    unittest.main()
