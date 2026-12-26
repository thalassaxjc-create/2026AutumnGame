"""Exercise unsafe paths and real Git index snapshots without touching the game."""
import json
import subprocess
import sys
import tempfile
import unittest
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
