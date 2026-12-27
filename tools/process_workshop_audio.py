"""Process the supplied piano recording outside the Unity repository.

Requires NumPy, SoundFile, SoXR, FFmpeg and the official Rubber Band utility.
Never imports Unity assets or changes the source recording.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import math
import re
import shutil
import subprocess
from pathlib import Path

import numpy as np
import soundfile as sf
import soxr


def digest(path: Path) -> str:
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def command(args: list[str | Path]) -> subprocess.CompletedProcess:
    result = subprocess.run([str(arg) for arg in args], capture_output=True)
    if result.returncode:
        raise RuntimeError(result.stderr.decode("utf-8", errors="replace")[-4000:])
    return result


def loudness(ffmpeg: Path, path: Path, trim: str = "") -> dict:
    result = command([ffmpeg, "-nostdin", "-hide_banner", "-i", path, "-af",
                      trim + "loudnorm=I=-21:TP=-2:LRA=18:print_format=json",
                      "-f", "null", "-"])
    text = result.stderr.decode("utf-8", errors="replace")
    value = json.loads(re.findall(r'\{\s*"input_i".*?\}', text, re.S)[-1])
    return {"integrated_lufs": float(value["input_i"]),
            "true_peak_dbtp": float(value["input_tp"]),
            "loudness_range_lu": float(value["input_lra"])}


def describe(path: Path) -> dict:
    info = sf.info(path)
    return {"frames": info.frames, "sample_rate": info.samplerate,
            "channels": info.channels, "subtype": info.subtype,
            "duration_seconds": info.duration, "bytes": path.stat().st_size,
            "sha256": digest(path)}


def rms(data: np.ndarray) -> float:
    return float(np.sqrt(np.mean(data ** 2)))


def chroma(data: np.ndarray, rate: int) -> np.ndarray:
    mono = np.mean(data, axis=1)
    size, hop = 8192, 8192
    bins = np.fft.rfftfreq(size, 1 / rate)
    valid = (bins >= 80) & (bins <= 4000)
    notes = np.round(69 + 12 * np.log2(bins[valid] / 440)).astype(int) % 12
    profile = np.zeros(12)
    window = np.hanning(size)
    for start in range(0, len(mono) - size, hop):
        power = np.abs(np.fft.rfft(mono[start:start + size] * window))[valid] ** 2
        profile += np.bincount(notes, weights=power, minlength=12)
    return profile / np.linalg.norm(profile)


def process(source: Path, work: Path, ffmpeg: Path, rubberband: Path) -> dict:
    repo = Path(__file__).resolve().parents[1]
    work = work.resolve()
    if work.is_relative_to(repo) or repo.is_relative_to(work):
        raise ValueError("Processing directory must be outside the whole repository.")
    work.mkdir(parents=True, exist_ok=False)
    for name in ("originals", "intermediate", "ready", "validation"):
        (work / name).mkdir()
    archived = work / "originals" / source.name
    shutil.copy2(source, archived)
    if digest(archived) != digest(source):
        raise ValueError("Archived source does not match the original.")
    source_info = describe(archived)
    if source_info["channels"] != 2:
        raise ValueError("Expected the supplied stereo piano recording.")
    print("Measuring original recording", flush=True)
    before = loudness(ffmpeg, archived)
    segments = {"before_37_seconds": loudness(ffmpeg, archived, "atrim=end=37,"),
                "after_37_seconds": loudness(ffmpeg, archived, "atrim=start=37,")}
    intermediate = work / "intermediate"
    prepared, stretched = intermediate / "source_48k_float.wav", intermediate / "stretched_r3.wav"
    original, original_rate = sf.read(archived, dtype="float64", always_2d=True)
    resampled = soxr.resample(original, original_rate, 48000, quality="VHQ")
    sf.write(prepared, resampled, 48000, subtype="FLOAT")
    print("Stretching with Rubber Band R3, tempo 0.88, pitch 0", flush=True)
    stretch_args = [rubberband, "--fine", "--tempo", "0.88", "--pitch", "0",
                    "--centre-focus", "--quiet", prepared, stretched]
    stretch_result = command(stretch_args)
    (work / "validation" / "rubberband.log").write_bytes(stretch_result.stderr)
    stretched_data, rate = sf.read(stretched, dtype="float64", always_2d=True)
    expected = source_info["duration_seconds"] / .88
    if abs(len(stretched_data) / rate - expected) > .002:
        raise ValueError("Unexpected stretched duration.")

    # A gradual local trim of the louder second register, not an overall fade.
    onset = 37 / .88
    equalization = (
        "highpass=f=40:p=2,"
        "equalizer=f=220:t=q:w=0.8:g=-0.6,"
        "equalizer=f=2800:t=q:w=0.8:g=-0.7,"
        "highshelf=f=4500:t=q:w=0.707:g=-2,"
        f"volume='pow(10,-1.2/20*clip((t-{onset - 1:.9f})/2,0,1))':eval=frame"
    )
    compressor = "acompressor=threshold=0.063095734:ratio=1.6:attack=32:release=200:knee=2.828427:makeup=1:link=maximum:detection=rms"
    eq_path, compressed = intermediate / "equalized_float.wav", intermediate / "compressed_float.wav"
    print("Applying gentle EQ, local register trim and compression", flush=True)
    for src, dest, filters in ((stretched, eq_path, equalization), (eq_path, compressed, compressor)):
        command([ffmpeg, "-nostdin", "-v", "error", "-n", "-i", src, "-af", filters,
                 "-map_metadata", "-1", "-c:a", "pcm_f32le", dest])
    eq_data, _ = sf.read(eq_path, always_2d=True)
    data, _ = sf.read(compressed, always_2d=True)
    block = 4800
    count = min(len(eq_data), len(data)) // block
    a, b = eq_data[:count * block].reshape(count, block, 2), data[:count * block].reshape(count, block, 2)
    attenuation = 20 * np.log10(np.sqrt(np.mean(a ** 2, axis=(1, 2))) /
                              np.maximum(1e-12, np.sqrt(np.mean(b ** 2, axis=(1, 2)))))

    # Wrap a 1.2 second overlap across the loop boundary. Neither file end is
    # faded to silence: the opening is rotated into the last overlap, then its
    # next adjacent sample starts the next cycle.
    overlap_seconds = 1.2
    overlap = round(overlap_seconds * rate)
    t = np.linspace(0, 1, overlap)[:, None]
    phase = (t * t * (3 - 2 * t)) * math.pi / 2
    mix = data[-overlap:] * np.cos(phase) + data[:overlap] * np.sin(phase)
    loop = np.concatenate((data[overlap:-overlap], mix))
    loop_float = intermediate / "loop_float.wav"
    sf.write(loop_float, loop, rate, subtype="FLOAT")
    loop_level = loudness(ffmpeg, loop_float)
    gain_db = min(-21 - loop_level["integrated_lufs"], -2.1 - loop_level["true_peak_dbtp"])
    master = work / "ready" / "Workshop_V2.wav"
    sf.write(master, loop * 10 ** (gain_db / 20), rate, subtype="PCM_24")
    ogg = work / "ready" / "Workshop_V2.ogg"
    command([ffmpeg, "-nostdin", "-v", "error", "-n", "-i", master, "-map_metadata", "-1",
             "-c:a", "libvorbis", "-q:a", "6", ogg])
    print("Measuring deliverables and three consecutive loop cycles", flush=True)
    after = loudness(ffmpeg, master)
    ogg_level = loudness(ffmpeg, ogg)
    if max(after["true_peak_dbtp"], ogg_level["true_peak_dbtp"]) > -2:
        raise ValueError("Deliverable exceeds the -2 dBTP ceiling.")
    if abs(after["integrated_lufs"] + 21) > .25:
        raise ValueError("Deliverable is not near -21 LUFS.")
    if ogg.stat().st_size > 10_000_000:
        raise ValueError("Unity OGG exceeds the asset size budget.")
    encoded, _ = sf.read(ogg, always_2d=True)
    rendered, _ = sf.read(master, always_2d=True)
    seams = {}
    for name, audio in (("pcm24", rendered), ("vorbis", encoded)):
        repeated = np.tile(audio, (3, 1))
        seam_data = []
        reference = float(np.quantile(np.max(np.abs(np.diff(audio, axis=0)), axis=1), .999))
        for cycle in (1, 2):
            pos = len(audio) * cycle
            jump = float(np.max(np.abs(repeated[pos] - repeated[pos - 1])))
            seam_data.append({"cycle": cycle + 1, "boundary_seconds": pos / rate,
                              "sample_jump": jump, "below_program_derivative_p999": jump <= reference,
                              "rms_100ms_before_dbfs": 20 * math.log10(rms(repeated[pos - 4800:pos])),
                              "rms_100ms_after_dbfs": 20 * math.log10(rms(repeated[pos:pos + 4800]))})
        seams[name] = {"program_derivative_p999": reference, "joins": seam_data}
        if any(not item["below_program_derivative_p999"] for item in seam_data):
            raise ValueError("Loop seam exceeds normal program derivative.")
        if name == "vorbis":
            sf.write(work / "validation" / "Workshop_V2_three_loops.wav", repeated, rate, subtype="PCM_24")
    original_48, _ = sf.read(prepared, always_2d=True)
    chroma_similarity = float(np.dot(chroma(original_48, rate), chroma(stretched_data, rate)))
    report = {
        "source": str(source), "source_info": source_info, "source_loudness": before,
        "source_segments": segments, "tempo": .88, "pitch_semitones": 0,
        "stretch_engine": "Rubber Band 4.0 R3 offline, centre-focus",
        "resampler": "SoXR VHQ, 44100 to 48000 Hz",
        "stretched_duration_seconds": len(stretched_data) / rate,
        "pitch_class_profile_cosine_similarity": chroma_similarity,
        "equalization_filter": equalization, "compressor_filter": compressor,
        "compressor_reduction_db": {"median": float(np.median(attenuation)),
                                     "p95": float(np.quantile(attenuation, .95)),
                                     "maximum": float(np.max(attenuation))},
        "loop_overlap_seconds": overlap_seconds, "loop_rotation_seconds": overlap_seconds,
        "overall_fade_in_out": False, "normalization_gain_db": gain_db,
        "master": {"path": str(master), **describe(master), **after},
        "unity": {"path": str(ogg), **describe(ogg), **ogg_level, "vorbis_quality": 6},
        "three_loop_seams": seams,
        "listening_review": "Objective DSP checks performed; no human listening claim.",
    }
    (work / "report.json").write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(report, ensure_ascii=False, indent=2), flush=True)
    return report


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for flag in ("source", "work-dir", "ffmpeg", "rubberband"):
        parser.add_argument("--" + flag, required=True, type=Path)
    args = parser.parse_args()
    process(args.source, args.work_dir, args.ffmpeg, args.rubberband)
