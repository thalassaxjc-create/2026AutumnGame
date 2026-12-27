"""Measure and finish the supplied Village_Day_V2.1 recording without resynthesis.

Requires NumPy, SciPy, SoundFile, SoXR and FFmpeg. All generated audio and detailed
measurements live in an explicitly supplied directory outside the Git repository.
The source WAV and MuseScore file are never changed.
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
from scipy import signal


def digest(path):
    with Path(path).open("rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest()


def run(ffmpeg, *args):
    return subprocess.run([str(ffmpeg), "-hide_banner", "-nostdin", *map(str, args)],
                          capture_output=True, check=True).stderr.decode("utf-8", "replace")


def db(value):
    return float(20 * np.log10(max(float(value), 1e-12)))


def loudness(path, ffmpeg):
    text = run(ffmpeg, "-i", path, "-af", "loudnorm=I=-20:TP=-2:LRA=18:print_format=json", "-f", "null", "-")
    data = json.loads(re.findall(r'\{\s*"input_i".*?\}', text, re.S)[-1])
    return {"integrated_lufs": float(data["input_i"]), "true_peak_dbtp": float(data["input_tp"]),
            "loudness_range_lu": float(data["input_lra"]), "threshold_lufs": float(data["input_thresh"])}


def analyze(path, ffmpeg, out):
    out.mkdir(parents=True, exist_ok=True)
    info = sf.info(path)
    x, sr = sf.read(path, dtype="float32", always_2d=True)
    log = run(ffmpeg, "-loglevel", "verbose", "-i", path, "-af", "ebur128=peak=true:framelog=verbose", "-f", "null", "-")
    (out / "ebur128.txt").write_text(log, encoding="utf-8")
    st = []
    for t, momentary, short in re.findall(r"t:\s*([\d.]+).*?M:\s*([\d.-]+)\s+S:\s*([\d.-]+)", log):
        st.append({"seconds": float(t), "momentary_lufs": float(momentary), "short_term_lufs": float(short)})
    (out / "short-term-loudness.json").write_text(json.dumps(st, indent=2), encoding="utf-8")
    mono_power = np.mean(x * x, axis=1)
    active = np.flatnonzero(np.max(np.abs(x), axis=1) > 10 ** (-80 / 20))
    segments = []
    bounds = [0, 1.25, 2.5, 8.75, 20, 40, 60, 70, 76.25, 77.5, 85, 95, 96.25, 105, 110, 115, 116.25, 117.5, len(x) / sr]
    bounds = sorted(set(t for t in bounds if t <= len(x) / sr))
    for a, b in zip(bounds, bounds[1:]):
        v = x[round(a * sr):round(b * sr)]
        if len(v) == 0:
            continue
        freq, psd = signal.welch(v, fs=sr, nperseg=min(8192, len(v)), axis=0)
        p = psd.mean(axis=1)
        total = float(p.sum())
        bands = {f"{lo}-{hi}_hz": {"percent": 100 * float(p[(freq >= lo) & (freq < hi)].sum()) / max(total, 1e-30),
                                    "dbfs_rms": db(math.sqrt(float(np.trapezoid(p[(freq >= lo) & (freq < hi)], freq[(freq >= lo) & (freq < hi)]))))}
                 for lo, hi in [(20, 120), (120, 500), (500, 1500), (1500, 5000), (6000, 10000), (10000, 20000)]}
        segments.append({"from_seconds": a, "to_seconds": b, "rms_dbfs": db(np.sqrt(np.mean(v * v))),
                         "sample_peak_dbfs": db(np.max(np.abs(v))), "bands": bands})
    windows = []
    for a in np.arange(0, len(x) / sr - 1, .25):
        rms = np.sqrt(np.mean(mono_power[round(a * sr):round((a + 1) * sr)]))
        windows.append({"seconds": round(float(a), 4), "rms_dbfs": db(rms)})
    (out / "rms-1s-hop-250ms.json").write_text(json.dumps(windows, indent=2), encoding="utf-8")
    edges = []
    for a in np.arange(0, .2, .001).tolist() + np.arange(max(0, len(x) / sr - .2), len(x) / sr, .001).tolist():
        i = min(round(a * sr), len(x) - 1)
        edges.append({"seconds": a, "left": float(x[i, 0]), "right": float(x[i, -1])})
    (out / "edge-waveform.json").write_text(json.dumps(edges, indent=2), encoding="utf-8")
    result = {"path": str(path), "sha256": digest(path), "bytes": Path(path).stat().st_size,
              "sample_rate": sr, "channels": x.shape[1], "subtype": info.subtype,
              "frames": len(x), "duration_seconds": len(x) / sr,
              "sample_peak_dbfs": db(np.max(np.abs(x))), "rms_dbfs": db(np.sqrt(np.mean(mono_power))),
              "stereo_correlation": float(np.corrcoef(x.T)[0, 1]),
              "side_to_total_energy_percent": float(np.mean(((x[:, 0] - x[:, 1]) / 2) ** 2) / max(np.mean(mono_power), 1e-30) * 100),
              "first_above_minus80_seconds": int(active[0]) / sr if len(active) else None,
              "last_above_minus80_seconds": int(active[-1]) / sr if len(active) else None,
              "short_term_percentiles_lufs": {str(p): float(np.percentile([s['short_term_lufs'] for s in st if s['seconds'] >= 4 and s['short_term_lufs'] > -70], p)) for p in [10, 50, 90, 95, 100]},
              "segments": segments, **loudness(path, ffmpeg)}
    (out / "analysis.json").write_text(json.dumps(result, ensure_ascii=False, indent=2), encoding="utf-8")
    return result


def smooth_automation(frames, sr, points):
    envelope = np.empty(frames, dtype="float32")
    for (a, ga), (b, gb) in zip(points, points[1:]):
        start, end = round(a * sr), min(frames, round(b * sr))
        u = np.arange(end - start, dtype="float32") / max(1, end - start)
        envelope[start:end] = ga + (gb - ga) * (u * u * (3 - 2 * u))
    envelope[round(points[-1][0] * sr):] = points[-1][1]
    return envelope


def block_reduction(before, after, sr):
    n = sr // 10
    count = min(len(before), len(after)) // n
    a = np.sqrt(np.mean(before[:count * n].reshape(count, n, 2) ** 2, axis=(1, 2)))
    b = np.sqrt(np.mean(after[:count * n].reshape(count, n, 2) ** 2, axis=(1, 2)))
    reduction = 20 * np.log10(np.maximum(a, 1e-12) / np.maximum(b, 1e-12))
    active = reduction[a > 10 ** (-40 / 20)]
    return {"active_blocks": len(active), "median_db": float(np.median(active)),
            "p95_db": float(np.percentile(active, 95)), "maximum_db": float(np.max(active))}


def shorten_section(source, ffmpeg, work, section_start, section_end, keep_bars):
    """Shorten supplied audio on the existing bar grid; never synthesize notes."""
    bar_seconds = 1.25  # Existing 96 BPM, 2/4 performance.
    if section_start is None or section_end is None or keep_bars < 1:
        raise ValueError("Supply section start/end and a positive number of retained bars")
    for value in (section_start, section_end):
        if abs(value / bar_seconds - round(value / bar_seconds)) > 1e-8:
            raise ValueError("Section boundaries must follow the existing 1.25-second bar grid")
    remove_start = section_start + keep_bars * bar_seconds
    if not 0 <= section_start < remove_start < section_end:
        raise ValueError("The section must be longer than the retained bars")
    for sub in ["originals", "intermediate", "ready", "validation", "scripts"]:
        (work / sub).mkdir(exist_ok=True)
    saved_script = work / "scripts" / Path(__file__).name
    if Path(__file__).resolve() != saved_script.resolve():
        shutil.copy2(__file__, saved_script)
    before_hash = digest(source)
    backup = work / "originals" / "BGM_Village_Day_before_shortening.wav"
    if backup.exists() and digest(backup) != before_hash:
        raise ValueError("An earlier, different source is already archived here")
    if not backup.exists():
        shutil.copy2(source, backup)
    x, rate = sf.read(source, dtype="float32", always_2d=True)
    if rate != 48000 or x.shape[1] != 2 or section_end >= len(x) / rate:
        raise ValueError("Expected the supplied 48 kHz stereo master and an interior section")
    left, right = round(remove_start * rate), round(section_end * rate)
    edited = np.concatenate((x[:left], x[right:]))
    # Centre a short overlap on the cut instead of removing extra milliseconds.
    # This keeps the two retained bars and all following downbeats on the grid.
    half = round(.01 * rate)
    u = np.arange(2 * half, dtype="float32") / (2 * half - 1)
    phase = u * u * (3 - 2 * u) * np.pi / 2
    outgoing, incoming = x[left - half:left + half], x[right - half:right + half]
    correlation = float(np.sum(outgoing * incoming) / max(1e-12, np.sqrt(np.sum(outgoing ** 2) * np.sum(incoming ** 2))))
    a, b = np.cos(phase), np.sin(phase)
    # Correct correlated-power buildup without amplifying opposite-polarity audio.
    compensation = np.sqrt(1 + 2 * max(0, correlation) * a * b)
    edited[left - half:left + half] = (outgoing * a[:, None] + incoming * b[:, None]) / compensation[:, None]
    floating = work / "intermediate" / "shortened-float.wav"
    sf.write(floating, edited, rate, subtype="FLOAT")
    before_level, candidate = loudness(source, ffmpeg), loudness(floating, ffmpeg)
    gain_db = 0.0
    if abs(candidate["integrated_lufs"] + 20) > .25 or candidate["true_peak_dbtp"] > -2:
        gain_db = min(-20 - candidate["integrated_lufs"], -2.1 - candidate["true_peak_dbtp"])
        edited *= 10 ** (gain_db / 20)
    master = work / "ready" / "BGM_Village_Day.wav"
    sf.write(master, edited, rate, subtype="PCM_24")
    result, _ = sf.read(master, dtype="float32", always_2d=True)
    expected = len(x) - (right - left)
    if len(result) != expected:
        raise ValueError("The edit changed duration outside the requested bar deletion")
    if gain_db == 0:
        if not np.array_equal(result[:left - half], x[:left - half]) or not np.array_equal(result[left + half:], x[right + half:]):
            raise ValueError("Audio outside the splice changed unexpectedly")
    derivative_limit = float(np.percentile(np.max(np.abs(np.diff(result, axis=0)), axis=1), 99.9))
    splice_delta = float(np.max(np.abs(np.diff(result[left - half - 1:left + half + 1], axis=0))))
    if splice_delta > derivative_limit:
        raise ValueError("Splice derivative exceeds normal musical transients")
    audition = work / "validation" / "BGM_Village_Day_two_loops.wav"
    with sf.SoundFile(audition, "w", samplerate=rate, channels=2, subtype="PCM_24") as f:
        f.write(result)
        f.write(result)
    excerpt = work / "validation" / "BGM_Village_Day_shortened_section.wav"
    sf.write(excerpt, result[max(0, round((section_start - 5) * rate)):min(len(result), round((remove_start + 6) * rate))], rate, subtype="PCM_24")
    after = analyze(master, ffmpeg, work / "master-analysis")
    if after["true_peak_dbtp"] > -2 or digest(source) != before_hash:
        raise ValueError("Peak ceiling exceeded or original source changed")
    loop_jump = float(np.max(np.abs(result[0] - result[-1])))
    original_jump = float(np.max(np.abs(x[0] - x[-1]))) * 10 ** (gain_db / 20)
    if abs(loop_jump - original_jump) > 4 * 2 ** -24:
        raise ValueError("Existing loop boundary changed")
    report = {"revision": "Shorten sustained dissonant passage to two bars using supplied audio only",
              "source": str(source.resolve()), "source_sha256": before_hash, "source_archive": str(backup),
              "before": {"duration_seconds": len(x) / rate, **before_level}, "after": after,
              "section_original_playback_seconds": [section_start, section_end],
              "retained_original_playback_seconds": [section_start, remove_start],
              "deleted_original_playback_seconds": [remove_start, section_end],
              "retained_bars": keep_bars, "retained_seconds": keep_bars * bar_seconds,
              "removed_bars": (section_end - remove_start) / bar_seconds,
              "removed_seconds": section_end - remove_start, "bpm": 96, "time_signature": "2/4", "pitch_semitones": 0,
              "splice": {"new_playback_seconds": remove_start, "overlap_seconds": .02,
                         "curve": "smoothstep-phase equal power with bounded correlated-power correction",
                         "source_correlation": correlation, "maximum_sample_derivative": splice_delta,
                         "program_derivative_p999": derivative_limit},
              "gain_db": gain_db, "unchanged_outside_splice": gain_db == 0,
              "existing_loop_preserved": True, "loop_boundary_sample_jump": loop_jump,
              "master_path": str(master), "audition_path": str(audition), "audition_seconds": 2 * len(result) / rate,
              "excerpt_path": str(excerpt), "human_listening": "Not claimed; review the edited phrase and loop"}
    (work / "report.json").write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8")
    print(json.dumps({k: v for k, v in report.items() if k != "after"}, ensure_ascii=False, indent=2))
    print(json.dumps({k: after[k] for k in ["duration_seconds", "bytes", "integrated_lufs", "true_peak_dbtp", "sha256"]}, indent=2))
    return report


def process(source, ffmpeg, work):
    for sub in ["intermediate", "ready", "validation", "scripts"]:
        (work / sub).mkdir(exist_ok=True)
    saved_script = work / "scripts" / Path(__file__).name
    if Path(__file__).resolve() != saved_script.resolve():
        shutil.copy2(__file__, saved_script)
    source_hash = digest(source)
    score = source.with_suffix(".mscz")
    references = {"source": str(source.resolve()), "source_sha256": source_hash,
                  "score": str(score.resolve()), "score_sha256": digest(score) if score.exists() else None,
                  "originals_modified": False}
    (work / "source-reference.json").write_text(json.dumps(references, ensure_ascii=False, indent=2), encoding="utf-8")
    before_path = work / "source-analysis" / "analysis.json"
    analyze(source, ffmpeg, before_path.parent)
    original, sr = sf.read(source, dtype="float32", always_2d=True)
    if original.shape[1] != 2 or abs(len(original) / sr - 117.8) > .01:
        raise ValueError("Expected the supplied stereo 117.8-second Village_Day_V2.1 recording")
    rate = 48000
    audio = soxr.resample(original, sr, rate, quality="VHQ")
    del original
    prepared = work / "intermediate" / "source-48k-float.wav"
    sf.write(prepared, audio, rate, subtype="FLOAT")
    # Source measurements show almost no 6-10 kHz energy: do not use a global
    # high shelf. This gentle dynamic bell acts only on stronger woodwind notes.
    # FFmpeg's SVF bell uses squared linear gain; range=1 caps centre reduction
    # at approximately 2 dB, verified against its implementation and a test tone.
    eq_filter = ("highpass=f=35:p=2,adynamicequalizer=threshold=0.025118864:"
                 "dfrequency=2500:dqfactor=0.9:tfrequency=2500:tqfactor=0.9:"
                 "attack=25:release=180:ratio=0.2:range=1:mode=cutabove:auto=disabled:precision=double")
    equalized_path = work / "intermediate" / "equalized-float.wav"
    run(ffmpeg, "-y", "-threads", "2", "-i", prepared, "-af", eq_filter,
        "-map_metadata", "-1", "-c:a", "pcm_f32le", equalized_path)
    equalized, _ = sf.read(equalized_path, dtype="float32", always_2d=True)
    eq_change = block_reduction(audio, equalized, rate)
    del audio
    # Seconds refer to the original WAV, including its 1.25 s export lead-in.
    # Maintain the written local crescendo after rehearsal 1 while reducing the
    # orchestration-driven step. Small opening lift/cadence trim ease the handoff.
    points = [(0, 1.5), (3.75, 1.5), (8.75, 0), (73.75, 0),
              (77.5, -2.5), (82.5, -3.5), (87.5, -4), (96.25, -3.8),
              (108.75, -3.5), (112.5, -3.5), (116.25, -5), (117.8, -5)]
    envelope = smooth_automation(len(equalized), rate, points)
    equalized *= (10 ** (envelope / 20))[:, None]
    automated_path = work / "intermediate" / "automated-float.wav"
    sf.write(automated_path, equalized, rate, subtype="FLOAT")
    compressor = ("acompressor=threshold=0.089125094:ratio=1.4:attack=35:release=200:"
                  "knee=2.828427:makeup=1:link=maximum:detection=rms")
    compressed_path = work / "intermediate" / "compressed-float.wav"
    run(ffmpeg, "-y", "-threads", "2", "-i", automated_path, "-af", compressor,
        "-map_metadata", "-1", "-c:a", "pcm_f32le", compressed_path)
    compressed, _ = sf.read(compressed_path, dtype="float32", always_2d=True)
    reduction = block_reduction(equalized, compressed, rate)
    del equalized, envelope
    # The opening four bars are a very quiet E texture; the principal theme
    # begins at source 6.25 s. A one-bar handoff left a four-second level trough.
    # Overlap the four-bar texture instead: while the tail still contains Eb/Ab,
    # its E counterpart remains much quieter. Delay the phase slightly to keep
    # that potentially dissonant material masked until the tail reaches G.
    first, second, last, end = [round(t * rate) for t in (1.25, 6.25, 112.5, 117.5)]
    overlap = second - first
    u = np.arange(overlap, dtype="float32") / overlap
    v = u ** 1.3
    phase = v * v * (3 - 2 * v) * np.pi / 2
    handoff = compressed[last:end] * np.cos(phase[:, None]) + compressed[first:second] * np.sin(phase[:, None])
    # Broad, bounded support of the natural quiet handoff; no whole-file fade.
    handoff_t = np.arange(overlap, dtype="float32") / rate
    support = 1.5 * np.sin(np.pi * np.clip((handoff_t - 2.5) / 2.5, 0, 1)) ** 2
    handoff *= (10 ** (support / 20))[:, None]
    native_boundary_jump = float(np.max(np.abs(compressed[second] - compressed[second - 1])))
    # Start on the principal theme, place the quiet overlapping prelude at the
    # end, then wrap to the next adjacent sample at source 6.25 s.
    loop = np.concatenate((compressed[second:last], handoff))
    del compressed
    if len(loop) != round(111.25 * rate):
        raise ValueError("Loop must remain exactly 89 bars at 96 BPM / 2/4")
    loop_float = work / "intermediate" / "loop-float.wav"
    sf.write(loop_float, loop, rate, subtype="FLOAT")
    level = loudness(loop_float, ffmpeg)
    gain_db = min(-20 - level["integrated_lufs"], -2.1 - level["true_peak_dbtp"])
    loop *= 10 ** (gain_db / 20)
    master = work / "ready" / "BGM_Village_Day.wav"
    sf.write(master, loop, rate, subtype="PCM_24")
    rendered, _ = sf.read(master, dtype="float32", always_2d=True)
    audition = work / "validation" / "BGM_Village_Day_two_loops.wav"
    with sf.SoundFile(audition, "w", samplerate=rate, channels=2, subtype="PCM_24") as f:
        f.write(rendered)
        f.write(rendered)
    derivative = np.max(np.abs(np.diff(rendered, axis=0)), axis=1)
    jump = float(np.max(np.abs(rendered[0] - rendered[-1])))
    seam = {"boundary_seconds": 111.25, "sample_jump": jump, "sample_jump_dbfs": db(jump),
            "native_adjacent_sample_jump": native_boundary_jump * 10 ** (gain_db / 20),
            "difference_from_native_boundary": abs(jump - native_boundary_jump * 10 ** (gain_db / 20)),
            "program_derivative_p999": float(np.percentile(derivative, 99.9)),
            "rms_100ms_before_dbfs": db(np.sqrt(np.mean(rendered[-4800:] ** 2))),
            "rms_100ms_after_dbfs": db(np.sqrt(np.mean(rendered[:4800] ** 2))),
            "digital_silence_at_join": bool(np.all(rendered[:100] == 0) or np.all(rendered[-100:] == 0))}
    if (jump > seam["program_derivative_p999"] or seam["digital_silence_at_join"] or
            seam["difference_from_native_boundary"] > 4 * 2 ** -24):
        raise ValueError("Loop waveform seam check failed")
    after = analyze(master, ffmpeg, work / "master-analysis")
    if abs(after["integrated_lufs"] + 20) > .2 or after["true_peak_dbtp"] > -2:
        raise ValueError("Master exceeds loudness / true-peak target")
    if digest(source) != source_hash or (score.exists() and digest(score) != references["score_sha256"]):
        raise ValueError("Source changed while processing")
    report = {"references": references, "before": json.loads(before_path.read_text(encoding="utf-8")),
              "after": after, "resampler": "SoXR VHQ, 44100 to 48000 Hz", "bpm": 96, "time_signature": "2/4",
              "pitch_semitones": 0, "eq_filter": eq_filter, "eq_block_change_db": eq_change,
              "automation_original_seconds_db": points, "automation_interpolation": "smoothstep, sample accurate",
              "compressor_filter": compressor, "compressor_reduction_100ms": reduction,
              "normalization_gain_db": gain_db, "added_reverb": False,
              "space_note": "Original stereo decay retained; no additional reverberation or high-shelf cut",
              "loop": {"score_export_offset_seconds": 1.25, "source_opening_bars": [1.25, 6.25],
                       "source_closing_bars": [112.5, 117.5], "overlap_seconds": 5,
                       "crossfade": "cos/sin equal power, phase=smoothstep(u**1.3)*pi/2; overlap at file end",
                       "file_starts_at_source_seconds": 6.25, "file_overlap_starts_seconds": 106.25,
                       "bars_before_overlap": 93, "bars_per_cycle": 89, "duration_seconds": 111.25,
                       "harmonic_basis": "Quiet initial E texture is held below Eb/Ab tail by a delayed phase; G-to-E at the audible handoff",
                       "handoff_support": {"from_seconds": 2.5, "to_seconds": 5, "peak_db": 1.5, "curve": "sin(pi*u)**2 gain in dB"},
                       "candidate_review": "1-3 bar overlaps left a pronounced 3-4 second quiet trough; 4 bars bring the theme in during the handoff",
                       "discarded_lead_in_seconds": 1.25, "discarded_release_seconds": .3,
                       "release_note": "Final bar is faded out inside the overlap before the weak post-score release",
                       "seam": seam},
              "master_path": str(master), "audition_path": str(audition), "audition_seconds": 222.5,
              "listen_status": "Objective measurements and seam checks only; human listening still required",
              "dependencies": {"numpy": np.__version__, "soundfile": sf.__version__, "soxr": soxr.__version__}}
    (work / "report.json").write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8")
    print(json.dumps({"master": str(master), "audition": str(audition),
                      "before": {k: report["before"][k] for k in ['integrated_lufs','true_peak_dbtp','duration_seconds']},
                      "after": {k: after[k] for k in ['integrated_lufs','true_peak_dbtp','duration_seconds','bytes']},
                      "compression": reduction, "gain_db": gain_db, "seam": seam}, ensure_ascii=False, indent=2))
    return report


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("action", choices=["analyze", "process", "shorten"])
    p.add_argument("--source", type=Path, required=True)
    p.add_argument("--work-dir", type=Path, required=True)
    p.add_argument("--ffmpeg", type=Path, required=True)
    p.add_argument("--section-start", type=float)
    p.add_argument("--section-end", type=float)
    p.add_argument("--keep-bars", type=int, default=2)
    args = p.parse_args()
    repo = next((p for p in Path(__file__).resolve().parents if (p / ".git").exists()), None)
    work = args.work_dir.resolve()
    if repo is not None and (work.is_relative_to(repo) or repo.is_relative_to(work)):
        raise ValueError("Use a dedicated production directory outside the repository")
    work.mkdir(parents=True, exist_ok=True)
    if args.action == "analyze":
        result = analyze(args.source, args.ffmpeg, work / "source-analysis")
        print(json.dumps({k: v for k, v in result.items() if k != "segments"}, ensure_ascii=False, indent=2))
        print(json.dumps([{k: v for k, v in s.items() if k != "bands"} for s in result["segments"]], indent=2))
    elif args.action == "shorten":
        shorten_section(args.source, args.ffmpeg, work, args.section_start, args.section_end, args.keep_bars)
    else:
        process(args.source, args.ffmpeg, work)


if __name__ == "__main__":
    main()
