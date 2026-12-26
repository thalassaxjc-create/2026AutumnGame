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
import subprocess
import sys
import wave
from pathlib import Path, PurePosixPath


REPO = Path(__file__).resolve().parents[1]
MANIFEST = Path(__file__).with_name("audio-manifest.json")
AUDIO_EXTENSIONS = {".wav", ".ogg", ".mp3", ".aif", ".aiff", ".flac", ".m4a", ".aac", ".wma"}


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
    entries = []
    for path in sorted((REPO / "Game/Assets").rglob("*")):
        if path.is_file() and path.suffix.lower() in AUDIO_EXTENSIONS:
            entries.append({"path": path.relative_to(REPO).as_posix(), "bytes": path.stat().st_size,
                            "over_budget": path.stat().st_size > config["max_audio_bytes"]})
    return {"max_audio_bytes": config["max_audio_bytes"], "count": len(entries),
            "total_bytes": sum(e["bytes"] for e in entries), "assets": entries}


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
    entries, errors = [], []
    for i in range(0, len(changes) - 1, 2):
        status, path = changes[i].decode(), changes[i + 1].decode("utf-8")
        if Path(path).suffix.lower() not in AUDIO_EXTENSIONS or status == "D":
            continue
        size = index_size(path)
        if size is None:
            errors.append(f"Cannot read staged audio: {path}")
            continue
        entry = {"status": status, "path": path, "bytes": size,
                 "over_budget": size > config["max_audio_bytes"]}
        entries.append(entry)
        if entry["over_budget"]:
            errors.append(f"Audio exceeds {config['max_audio_bytes']} byte budget: {path} ({size} bytes)")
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
