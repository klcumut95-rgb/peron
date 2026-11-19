"""Ham veriyi önbellekli indirir. Dosya varsa ve boyutu sunucudakiyle aynıysa yeniden indirmez."""
from __future__ import annotations

import shutil
import urllib.request
import zipfile
from pathlib import Path

USER_AGENT = "PeronCityBuilder/0.1"


def _remote_size(url: str) -> int | None:
    try:
        req = urllib.request.Request(url, method="HEAD", headers={"User-Agent": USER_AGENT})
        with urllib.request.urlopen(req, timeout=30) as r:
            n = r.headers.get("Content-Length")
            return int(n) if n else None
    except OSError:
        return None


def fetch(url: str, dest_dir: Path) -> Path:
    dest_dir = Path(dest_dir)
    dest_dir.mkdir(parents=True, exist_ok=True)
    dest = dest_dir / url.rsplit("/", 1)[-1]
    if dest.is_file():
        remote = _remote_size(url)
        if remote is None or remote == dest.stat().st_size:
            return dest
    part = dest.with_suffix(dest.suffix + ".part")
    req = urllib.request.Request(url, headers={"User-Agent": USER_AGENT})
    print(f"İndiriliyor: {url}")
    try:
        with urllib.request.urlopen(req, timeout=60) as r, open(part, "wb") as f:
            expected = r.headers.get("Content-Length")
            shutil.copyfileobj(r, f, length=1 << 20)
            written = f.tell()
        if expected is not None and written != int(expected):
            raise IOError(f"İndirme eksik: {written} / {expected} bayt ({url})")
    except BaseException:
        part.unlink(missing_ok=True)
        raise
    part.replace(dest)
    return dest


def fetch_ghsl_tif(url: str, dest_dir: Path) -> Path:
    zip_path = fetch(url, dest_dir)
    with zipfile.ZipFile(zip_path) as z:
        name = next(n for n in z.namelist() if n.lower().endswith(".tif"))
        tif = Path(dest_dir) / Path(name).name
        if not tif.is_file() or tif.stat().st_size != z.getinfo(name).file_size:
            with z.open(name) as src, open(tif, "wb") as dst:
                shutil.copyfileobj(src, dst, length=1 << 20)
    return tif
