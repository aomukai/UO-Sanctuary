"""Download Classic Client data from the publisher using a pinned Linux helper."""
import argparse
import errno
import hashlib
import importlib.util
import os
from pathlib import Path
import shutil
import subprocess

ROOT = Path(__file__).resolve().parents[1]
REPOSITORY = ROOT / ".tools/uo-patcher"
COMMIT = "e7e890334705032f66b2ed99eee08e5cace6db93"
SOURCE_SHA256 = "33a37aa2c70bd16de3425acce6af6926087b9d7c020f2bc411053bd384db1a56"
SUBPROCESS_WINDOW = {"creationflags": subprocess.CREATE_NO_WINDOW} if os.name == "nt" else {}


def install(destination, scratch):
    if not (REPOSITORY / ".git").exists():
        REPOSITORY.parent.mkdir(parents=True, exist_ok=True)
        subprocess.run(["git", "init", str(REPOSITORY)], check=True, **SUBPROCESS_WINDOW)
    commit = subprocess.run(["git", "rev-parse", "--verify", "HEAD"], cwd=REPOSITORY, capture_output=True,
                            text=True, **SUBPROCESS_WINDOW).stdout.strip()
    if not commit:
        subprocess.run(["git", "fetch", "--depth", "1", "https://github.com/andrezaiats/uo-patcher.git", COMMIT],
                       cwd=REPOSITORY, check=True, **SUBPROCESS_WINDOW)
        subprocess.run(["git", "checkout", "--detach", COMMIT], cwd=REPOSITORY, check=True, **SUBPROCESS_WINDOW)
        commit = COMMIT
    source = REPOSITORY / "uo_patcher.py"
    if commit != COMMIT or hashlib.sha256(source.read_bytes()).hexdigest() != SOURCE_SHA256:
        raise RuntimeError("The asset downloader does not match the inspected source pin.")

    spec = importlib.util.spec_from_file_location("uo_patcher", source)
    patcher = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(patcher)
    parse_product = patcher.parse_prod
    collect_files = patcher.collect_files
    download_chunk = patcher._download_one_pack_entry
    download_packs = patcher.download_packs_parallel
    build_archive = patcher.build_myp_archive
    loose_files = {}
    pack_entries = {}

    def game_product(url):
        product = parse_product(url)
        product["stages"] = [stage for stage in product["stages"] if stage["name"] != "notes"]
        return product

    def remember_files(*args):
        loose, packed = collect_files(*args)
        names = [entry["name"] for entry in loose] + [entry["pack_name"] for entry in packed]
        if any(not name or Path(name).is_absolute() or ".." in Path(name).parts for name in names):
            raise RuntimeError("The publisher returned an invalid game file name.")
        loose_files.update((entry["name"], entry) for entry in loose)
        pack_entries.update(((entry["pack_name"], entry["ph"], entry["sh"]), entry) for entry in packed)
        return loose, packed

    def cached_chunk(entry, output_dir):
        chunk = Path(output_dir) / ".pack_staging" / entry["pack_name"] / (
            f"{int(entry['ph'], 16):08x}{int(entry['sh'], 16):08x}")
        size = entry["cl"] if entry["ct"] == 1 else entry["ul"]
        return chunk.is_file() and chunk.stat().st_size == size

    def resume_chunk(file_repo, entry, output_dir):
        if cached_chunk(entry, output_dir):
            return entry, None
        return download_chunk(file_repo, entry, output_dir)

    def resume_packs(file_repo, entries, output_dir, workers, pack_index=None):
        if pack_index:
            # The archive builder needs every chunk of any pack it rebuilds.
            dirty = {entry["pack_name"] for entry in entries
                     if pack_index.get((entry["pack_name"], entry["ph"], entry["sh"])) != entry["ul"]}
            entries = [entry for entry in entries if entry["pack_name"] in dirty]
        return download_packs(file_repo, entries, output_dir, workers)

    def build_staged_archive(output_dir, name, entries):
        archive = Path(output_dir) / name
        if archive.is_file():
            index = patcher.read_uop_index(str(archive))
            if index and all(index.get((int(entry["ph"], 16), int(entry["sh"], 16))) == entry["ul"]
                             for entry in entries):
                return
        if not all(cached_chunk(entry, output_dir) for entry in entries):
            raise RuntimeError("An archive download was interrupted. Its completed files are ready to resume.")
        if archive.is_symlink():
            archive.unlink()
        build_archive(output_dir, name, entries)

    patcher.parse_prod = game_product
    patcher.collect_files = remember_files
    patcher._download_one_pack_entry = resume_chunk
    patcher.download_packs_parallel = resume_packs
    patcher.build_myp_archive = build_staged_archive
    destination.mkdir(parents=True, exist_ok=True)
    scratch.mkdir(parents=True, exist_ok=True)
    if not any(scratch.iterdir()) and shutil.disk_usage(scratch).free < 5 * 1024**3:
        raise RuntimeError("Free at least 5 GB in the installation folder or choose another folder.")

    for parent, _, filenames in os.walk(destination):
        relative = Path(parent).relative_to(destination)
        (scratch / relative).mkdir(parents=True, exist_ok=True)
        for name in filenames:
            cached = scratch / relative / name
            if not name.endswith((".tmp", ".installing")) and not cached.exists():
                try:
                    cached.symlink_to(Path(parent) / name)
                except OSError as error:
                    if error.errno not in (errno.EPERM, errno.EOPNOTSUPP, errno.ENOSYS) and getattr(
                        error, "winerror", None
                    ) != 1314:
                        raise
                    shutil.copy2(Path(parent) / name, cached)
    patcher.run_patcher_download(scratch, workers=32, retries=3)
    patcher.run_patch(scratch, workers=32, retries=3)
    if patcher.verify_unpacked(scratch, list(loose_files.values())):
        raise RuntimeError("Game installation has missing or incomplete files.")
    if patcher.verify_archives(scratch, list(pack_entries.values())):
        raise RuntimeError("Game installation has missing or incomplete archive entries.")
    for parent, directories, filenames in os.walk(scratch):
        directories[:] = [name for name in directories if name != ".pack_staging"]
        relative = Path(parent).relative_to(scratch)
        (destination / relative).mkdir(parents=True, exist_ok=True)
        for name in filenames:
            source_file = Path(parent) / name
            if source_file.is_symlink() or name.endswith(".tmp"):
                continue
            target = destination / relative / name
            try:
                source_file.replace(target)
            except OSError as error:
                if error.errno != errno.EXDEV:
                    raise
                temporary = target.with_name(target.name + ".installing")
                shutil.copy2(source_file, temporary)
                temporary.replace(target)
    shutil.rmtree(scratch)
    print(f"Verified game data installed: {destination}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--destination", type=Path, default=ROOT / ".local/uo-data")
    options = parser.parse_args()
    destination = options.destination.resolve()
    staging = os.environ.get("SANCTUARY_ASSET_SCRATCH")
    scratch_root = Path(staging).expanduser() if staging else destination.parent
    scratch = scratch_root / (".uo-download-" + hashlib.sha256(os.fsencode(destination)).hexdigest()[:12])
    install(destination, scratch)


if __name__ == "__main__":
    main()
