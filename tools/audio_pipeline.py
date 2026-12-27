"""Prepare audio outside the repository; inspect exactly what Git will commit.

This tool never imports assets, edits Unity metadata, installs hooks, or stages files.
Only FFmpeg is required for preparation; inventory/check-staged use the standard library.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import math
import re
import shutil
import struct
import subprocess
import sys
import wave
from pathlib import Path, PurePosixPath


REPO = Path(__file__).resolve().parents[1]
MANIFEST = Path(__file__).with_name("audio-manifest.json")
AUDIO_EXTENSIONS = {".wav", ".ogg", ".mp3", ".aif", ".aiff", ".flac", ".m4a", ".aac", ".wma"}
MAX_PCM_BGM_BYTES = 48_000_000


def git(*args: str, check: bool = True) -> subprocess.CompletedProcess:
    return subprocess.run(["git", "-C", str(REPO), *args], capture_output=True, check=check)


def emit(value: dict) -> None:
    print(json.dumps(value, ensure_ascii=False, indent=2))


def relative_path(value: str) -> Path:
    rel = PurePosixPath(value)
    if rel.is_absolute() or ".." in rel.parts or "\\" in value or ":" in value:
        raise ValueError(f"Invalid repository-relative path: {value}")
    path = (REPO / value).resolve()
    if not path.is_relative_to(REPO):
        raise ValueError(f"Path escapes repository: {value}")
    return path


def sha256(path: Path) -> str:
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def read_manifest() -> dict:
    data = json.loads(MANIFEST.read_text(encoding="utf-8"))
    if data["schema_version"] != 1:
        raise ValueError("Unsupported audio manifest version")
    return data


def guid_of(data: bytes) -> str | None:
    match = re.search(rb"^guid: ([0-9a-f]{32})\s*$", data, re.MULTILINE)
    return match[1].decode("ascii") if match else None


def wave_info(path: Path) -> dict:
    with wave.open(str(path), "rb") as audio:
        return {"frames": audio.getnframes(), "sample_rate": audio.getframerate(),
                "channels": audio.getnchannels(), "bits": audio.getsampwidth() * 8,
                "seconds": audio.getnframes() / audio.getframerate()}


def background_budgets(config: dict) -> tuple[dict, list[str]]:
    """Grant a larger budget only to an explicitly registered PCM delivery path."""
    budgets, errors = {}, []
    seen = set()
    for entry in config.get("background_music", []):
        path = entry["target"]
        try:
            relative_path(path)
            if not path.startswith("Game/Assets/") or PurePosixPath(path).as_posix() != path:
                raise ValueError(f"Invalid BGM asset path: {path}")
            if path in seen:
                budgets.pop(path, None)
                raise ValueError(f"Duplicate registered BGM target: {path}")
            seen.add(path)
            delivery = entry.get("delivery_format", "ogg")
            if delivery == "wav_pcm":
                if Path(path).suffix.lower() != ".wav":
                    raise ValueError(f"PCM BGM delivery must use WAV: {path}")
                limit, reason = entry.get("max_audio_bytes"), entry.get("budget_reason")
                if type(limit) is not int or not config["max_audio_bytes"] < limit <= MAX_PCM_BGM_BYTES:
                    raise ValueError(f"PCM BGM max_audio_bytes must be an integer above the default "
                                     f"and at most {MAX_PCM_BGM_BYTES}: {path}")
                if not isinstance(reason, str) or not reason.strip():
                    raise ValueError(f"PCM BGM budget_reason is required: {path}")
                if not isinstance(entry.get("guid"), str) or not re.fullmatch(r"[0-9a-f]{32}", entry["guid"]):
                    raise ValueError(f"PCM BGM must register a valid GUID: {path}")
                budgets[path] = {"max_audio_bytes": limit, "budget_reason": reason}
            elif delivery != "ogg" or Path(path).suffix.lower() != ".ogg":
                raise ValueError(f"BGM WAV requires explicit delivery_format 'wav_pcm'; "
                                 f"other BGM must use OGG: {path}")
            elif "max_audio_bytes" in entry or "budget_reason" in entry:
                raise ValueError(f"Only explicitly registered PCM WAV BGM may override the budget: {path}")
        except ValueError as error:
            errors.append(str(error))
    return budgets, errors


def audio_budget(config: dict, budgets: dict, path: str, size: int) -> dict:
    exception = budgets.get(path)
    limit = exception["max_audio_bytes"] if exception else config["max_audio_bytes"]
    return {"max_audio_bytes": limit, "over_default_budget": size > config["max_audio_bytes"],
            "over_budget": size > limit, "budget_exception": exception is not None,
            "budget_reason": exception["budget_reason"] if exception else None}


def validate_pcm_wave(data: bytes, path: str) -> None:
    try:
        if len(data) < 12 or data[:4] != b"RIFF" or data[8:12] != b"WAVE":
            raise ValueError("missing RIFF/WAVE header")
        if struct.unpack_from("<I", data, 4)[0] + 8 != len(data):
            raise ValueError("incorrect RIFF length")
        offset, fmt, pcm_bytes = 12, None, 0
        while offset < len(data):
            if offset + 8 > len(data):
                raise ValueError("truncated chunk header")
            length = struct.unpack_from("<I", data, offset + 4)[0]
            start, end = offset + 8, offset + 8 + length
            if end > len(data):
                raise ValueError("truncated chunk")
            if data[offset:offset + 4] == b"fmt ":
                if fmt is not None or length < 16:
                    raise ValueError("invalid format chunk")
                fmt = data[start:end]
            elif data[offset:offset + 4] == b"data":
                pcm_bytes += length
            offset = end + length % 2
        if fmt is None:
            raise ValueError("missing format chunk")
        tag, channels, rate, byte_rate, alignment, bits = struct.unpack_from("<HHIIHH", fmt)
        # Python 3.11's wave module rejects the extensible header FFmpeg uses for
        # PCM24. Accept its integer-PCM subtype, never float or compressed audio.
        pcm_subtype = bytes.fromhex("0100000000001000800000aa00389b71")
        if tag == 0xFFFE:
            if len(fmt) < 40 or struct.unpack_from("<H", fmt, 16)[0] < 22 or fmt[24:40] != pcm_subtype:
                raise ValueError("unsupported extensible WAV subtype")
            if not 0 < struct.unpack_from("<H", fmt, 18)[0] <= bits:
                raise ValueError("invalid PCM valid-bit count")
        elif tag != 1:
            raise ValueError("WAV is not integer PCM")
        if not channels or not rate or bits not in (8, 16, 24, 32):
            raise ValueError("invalid PCM format")
        if alignment != channels * (bits // 8) or byte_rate != rate * alignment:
            raise ValueError("invalid PCM frame alignment")
        if not pcm_bytes or pcm_bytes % alignment:
            raise ValueError("empty or incomplete PCM frames")
    except (struct.error, ValueError) as error:
        raise ValueError(f"Registered PCM BGM must contain valid uncompressed PCM WAV: {path} ({error})") from error


def validate_chart(data: dict, seconds: float, margin: float) -> None:
    def sequence(values: list, offset: float) -> None:
        if not values or not math.isfinite(offset) or offset < 0:
            raise ValueError("Empty chart or invalid excerpt offset")
        previous = 0.0
        for value in values:
            start = value["start"] if isinstance(value, dict) else value
            end = value.get("end", 0) if isinstance(value, dict) else 0
            if not math.isfinite(start) or not math.isfinite(end):
                raise ValueError("Non-finite chart time")
            if start <= previous or (end != 0 and end <= start):
                raise ValueError("Unordered chart or invalid hold")
            previous = max(start, end)
        if offset + previous + margin >= seconds:
            raise ValueError("Chart exceeds audio duration including judgement margin")

    sequence(data.get("beats", data.get("cues", [])), 0)
    if "cues" in data and not 2 <= data["sweepSeconds"] <= seconds:
        raise ValueError("Invalid sweep duration")
    if "sprint" in data:
        sequence(data["sprint"], data["excerptStart"])


def inventory() -> dict:
    config = read_manifest()
    budgets, errors = background_budgets(config)
    entries = []
    for path in sorted((REPO / "Game/Assets").rglob("*")):
        if path.is_file() and path.suffix.lower() in AUDIO_EXTENSIONS:
            relative = path.relative_to(REPO).as_posix()
            size = path.stat().st_size
            entries.append({"path": relative, "bytes": size,
                            **audio_budget(config, budgets, relative, size)})
            if relative in budgets:
                try:
                    validate_pcm_wave(path.read_bytes(), relative)
                except ValueError as error:
                    errors.append(str(error))
    return {"max_audio_bytes": config["max_audio_bytes"], "count": len(entries),
            "total_bytes": sum(e["bytes"] for e in entries), "assets": entries, "errors": errors}


def archive(source: Path, destination: Path) -> None:
    destination.parent.mkdir(parents=True, exist_ok=True)
    if destination.exists():
        if sha256(source) != sha256(destination):
            raise ValueError(f"Archive already contains different bytes: {destination}")
        return
    shutil.copyfile(source, destination)
    if sha256(source) != sha256(destination):
        raise ValueError(f"Archive verification failed: {destination}")


def decoded_frames(ffmpeg: str, path: Path, channels: int) -> int:
    # Decode at the native rate/channel layout. Do not use -ar/-ac to mask a mismatch.
    result = subprocess.run([ffmpeg, "-v", "error", "-nostdin", "-i", str(path),
                             "-map", "0:a:0", "-f", "f32le", "-c:a", "pcm_f32le", "pipe:1"],
                            capture_output=True, check=True)
    width = channels * 4
    if len(result.stdout) % width:
        raise ValueError("Decoded PCM contains an incomplete frame")
    return len(result.stdout) // width


def prepare(work_dir: Path, ffmpeg: str) -> dict:
    work_dir = work_dir.resolve()
    # Refuse parents too: otherwise ready/ or originals/ could land inside the repo.
    if work_dir.is_relative_to(REPO) or REPO.is_relative_to(work_dir):
        raise ValueError("Choose a work directory outside and separate from the repository")
    if work_dir.exists():
        raise ValueError("Choose a new work directory; existing batches are immutable")
    config = read_manifest()
    version = subprocess.run([ffmpeg, "-version"], capture_output=True, text=True, check=True).stdout.splitlines()[0]
    plans = []
    # Validate everything before creating outputs or archives.
    for entry in config["music"]:
        source = relative_path(entry["source"])
        target = relative_path(entry["target"])
        if source.suffix != ".wav" or target.suffix != ".ogg" or source.with_suffix("") != target.with_suffix(""):
            raise ValueError("Music conversion must preserve the Resources basename")
        if target.exists():
            raise ValueError(f"Unity target already exists; reconcile before preparing: {target}")
        metadata = Path(str(source) + ".meta")
        if guid_of(metadata.read_bytes()) != entry["guid"]:
            raise ValueError(f"GUID differs from approved baseline: {source}")
        info = wave_info(source)
        dependencies = [source, metadata]
        for chart_name in entry["charts"]:
            chart = relative_path(chart_name)
            validate_chart(json.loads(chart.read_text(encoding="utf-8-sig")), info["seconds"],
                           .31 if entry["id"].startswith("music.weaving") else .155)
            dependencies.extend([chart, Path(str(chart) + ".meta")])
        output = work_dir / "ready" / entry["target"]
        if output.exists():
            raise ValueError(f"Output exists; choose a new work directory: {output}")
        for dependency in dependencies:
            if not dependency.is_file():
                raise ValueError(f"Missing dependency: {dependency}")
        plans.append((entry, info, dependencies, output))
    legacy = [relative_path(value) for value in config["legacy_sources"]]
    for source in legacy:
        if not source.is_file():
            raise ValueError(f"Missing original: {source}")

    report = {"baseline_commit": config["baseline_commit"],
              "source_commit": git("rev-parse", "HEAD").stdout.decode().strip(),
              "ffmpeg": version, "vorbis_quality": config["vorbis_quality"],
              "max_audio_bytes": config["max_audio_bytes"], "assets": [],
              "unity_imported": False}
    for source in legacy:
        archive(source, work_dir / "originals" / source.relative_to(REPO))
    for entry, info, dependencies, output in plans:
        for source in dependencies:
            archive(source, work_dir / "originals" / source.relative_to(REPO))
        source = dependencies[0]
        output.parent.mkdir(parents=True, exist_ok=True)
        command = [ffmpeg, "-hide_banner", "-loglevel", "error", "-nostdin", "-n", "-i", str(source),
                   "-map", "0:a:0", "-vn", "-sn", "-dn", "-map_metadata", "-1",
                   "-c:a", "libvorbis", "-q:a", str(config["vorbis_quality"]), str(output)]
        subprocess.run(command, check=True)
        frames = decoded_frames(ffmpeg, output, info["channels"])
        if frames != info["frames"]:
            raise ValueError(f"Decoded frame count changed for {entry['id']}: {info['frames']} -> {frames}")
        if output.stat().st_size > config["max_audio_bytes"]:
            raise ValueError(f"Encoded audio exceeds size budget: {output}")
        # Include the unchanged importer and charts in the external handoff package.
        archive(dependencies[1], Path(str(output) + ".meta"))
        for dependency in dependencies[2:]:
            archive(dependency, work_dir / "ready" / dependency.relative_to(REPO))
        report["assets"].append({"id": entry["id"], "source": entry["source"], "target": entry["target"],
                                 "guid": entry["guid"], "source_sha256": sha256(source),
                                 "output_sha256": sha256(output), "source_bytes": source.stat().st_size,
                                 "output_bytes": output.stat().st_size, "decoded_frames": frames,
                                 **info, "dependencies": {p.relative_to(REPO).as_posix(): sha256(p)
                                                            for p in dependencies[1:]}})
    report["source_total_bytes"] = sum(e["source_bytes"] for e in report["assets"])
    report["output_total_bytes"] = sum(e["output_bytes"] for e in report["assets"])
    (work_dir / "report.json").write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    return report


def index_blob(path: str) -> bytes | None:
    result = git("show", ":" + path, check=False)
    return result.stdout if result.returncode == 0 else None


def index_size(path: str) -> int | None:
    result = git("cat-file", "-s", ":" + path, check=False)
    return int(result.stdout) if result.returncode == 0 else None


def check_staged() -> dict:
    staged_config = index_blob("tools/audio-manifest.json")
    config = json.loads(staged_config) if staged_config else read_manifest()
    changes = git("diff", "--cached", "--no-renames", "--name-status", "-z").stdout.split(b"\0")
    budgets, errors = background_budgets(config)
    entries = []
    for i in range(0, len(changes) - 1, 2):
        status, path = changes[i].decode(), changes[i + 1].decode("utf-8")
        if Path(path).suffix.lower() not in AUDIO_EXTENSIONS or status == "D":
            continue
        size = index_size(path)
        if size is None:
            errors.append(f"Cannot read staged audio: {path}")
            continue
        entry = {"status": status, "path": path, "bytes": size,
                 **audio_budget(config, budgets, path, size)}
        entries.append(entry)
        if entry["over_budget"]:
            errors.append(f"Audio exceeds {entry['max_audio_bytes']} byte budget: {path} ({size} bytes)")
        if not path.startswith("Game/Assets/"):
            errors.append(f"Audio outside Unity Assets belongs in the external source archive: {path}")
        elif not guid_of(index_blob(path + ".meta") or b""):
            errors.append(f"Missing valid staged .meta: {path}")

    # Validate the index snapshot, including unchanged dependency files. Git commits
    # already include those blobs; do not change a .meta/chart merely to make a diff.
    changed = {changes[i + 1].decode("utf-8") for i in range(0, len(changes) - 1, 2)}
    for entry in config["music"]:
        pair = {entry["source"], entry["target"]}
        related = pair | {path + ".meta" for path in pair} | set(entry["charts"]) | {
            path + ".meta" for path in entry["charts"]}
        if not related.intersection(changed):
            continue
        active = [path for path in pair if index_size(path) is not None]
        if len(active) != 1:
            errors.append(f"Exactly one WAV/OGG asset must remain: {entry['id']}")
        for path in active:
            if guid_of(index_blob(path + ".meta") or b"") != entry["guid"]:
                errors.append(f"Original music GUID not preserved: {path}")
        for chart in entry["charts"]:
            if index_blob(chart) is None or not guid_of(index_blob(chart + ".meta") or b""):
                errors.append(f"Missing staged chart or chart .meta: {chart}")
        if entry["target"] in active and index_blob(entry["source"] + ".meta") is not None:
            errors.append(f"Obsolete WAV .meta remains after conversion: {entry['source']}")
    # Exploration BGM has no rhythm chart and must not enter the six-track
    # WAV-to-OGG preparation flow above. It still needs its registered asset.
    for entry in config.get("background_music", []):
        path = entry["target"]
        related = {path, path + ".meta", "tools/audio-manifest.json"}
        dependencies = entry.get("dependencies", [])
        related.update(dependencies)
        related.update(dependency + ".meta" for dependency in dependencies)
        if not related.intersection(changed):
            continue
        size = index_size(path)
        if size is None:
            errors.append(f"Missing registered BGM: {path}")
        elif path in budgets:
            # A manifest-only change must still check the unchanged staged WAV.
            if size > budgets[path]["max_audio_bytes"] and path not in {e["path"] for e in entries}:
                errors.append(f"Audio exceeds {budgets[path]['max_audio_bytes']} byte budget: {path} ({size} bytes)")
            try:
                validate_pcm_wave(index_blob(path) or b"", path)
            except ValueError as error:
                errors.append(str(error))
        actual_guid = guid_of(index_blob(path + ".meta") or b"")
        if not actual_guid:
            errors.append(f"Missing BGM .meta; import with Unity before committing: {path}")
        elif entry.get("guid") and actual_guid != entry["guid"]:
            errors.append(f"Registered BGM GUID not preserved: {path}")
        for dependency in dependencies:
            if index_blob(dependency) is None or not guid_of(index_blob(dependency + ".meta") or b""):
                errors.append(f"Missing BGM configuration or configuration .meta: {dependency}")
    if entries and staged_config is None:
        errors.append("Missing audio configuration in commit snapshot")
    return {"max_audio_bytes": config["max_audio_bytes"], "changed_audio_count": len(entries),
            "added_audio_bytes": sum(e["bytes"] for e in entries if e["status"] == "A"),
            "changed_audio_bytes": sum(e["bytes"] for e in entries), "assets": entries, "errors": errors}


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    commands.add_parser("inventory", help="Read-only inventory of imported audio")
    commands.add_parser("check-staged", help="Inspect staged blobs, GUIDs, dependencies and size")
    prepare_args = commands.add_parser("prepare", help="Archive and convert existing music outside the repository")
    prepare_args.add_argument("--work-dir", type=Path, required=True)
    prepare_args.add_argument("--ffmpeg", default="ffmpeg")
    args = parser.parse_args()
    try:
        report = (prepare(args.work_dir, args.ffmpeg) if args.command == "prepare" else
                  inventory() if args.command == "inventory" else check_staged())
        emit(report)
        return 1 if report.get("errors") else 0
    except (ValueError, OSError, KeyError, subprocess.CalledProcessError) as error:
        print(f"Audio pipeline failed: {error}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
