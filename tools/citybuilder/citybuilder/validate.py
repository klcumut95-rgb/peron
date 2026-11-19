"""Üretilen şehir paketinin gerçek dünya ile tutarlılık kontrolleri. Boş liste = geçti."""
from __future__ import annotations

import json
from pathlib import Path

import numpy as np
from shapely.geometry import MultiPolygon, Point, Polygon
from shapely.prepared import prep

from . import config
from .package import read_grid
from .projection import LocalProjection

MAX_GEOMETRY_BYTES = 8 * 1024 * 1024


def _land(geometry: dict) -> MultiPolygon:
    polys = []
    for p in geometry["land"]:
        polys.append(Polygon(p[0], p[1:]))
    return MultiPolygon(polys)


def check(package_dir: Path, checks: dict | None = None) -> list[str]:
    """checks verilmezse city.json'daki şehir kimliğinin yapılandırmasından ([validate]) okunur."""
    package_dir = Path(package_dir)
    errors: list[str] = []
    for name in ("city.json", "grid.bin", "geometry.json"):
        if not (package_dir / name).is_file():
            errors.append(f"Eksik dosya: {name}")
    if errors:
        return errors

    city = json.loads((package_dir / "city.json").read_text(encoding="utf-8"))
    w, h = city["width"], city["height"]
    if checks is None:
        checks = config.load(city["id"]).checks
    pop_range, land_range = checks["population"], checks["land_ratio"]
    pop, attr, cell = read_grid(package_dir / "grid.bin")

    expected_size = 20 + 8 * w * h
    if (package_dir / "grid.bin").stat().st_size != expected_size:
        errors.append(f"grid.bin boyutu {expected_size} bayt olmalı")
    if pop.shape != (h, w):
        errors.append(f"Izgara boyutu city.json ile uyuşmuyor: {pop.shape} != {(h, w)}")
    if not (np.all(np.isfinite(pop)) and np.all(np.isfinite(attr))) or pop.min() < 0 or attr.min() < 0:
        errors.append("Izgarada NaN/sonsuz/negatif değer var")
    total = float(pop.sum())
    if not pop_range[0] <= total <= pop_range[1]:
        errors.append(f"Toplam nüfus {total:,.0f} beklenen aralıkta değil {tuple(pop_range)}")
    if total > 0 and abs(float(attr.sum()) - total) / total > 0.001:
        errors.append("Cazibe toplamı nüfus toplamına eşit değil")

    geo_path = package_dir / "geometry.json"
    if geo_path.stat().st_size > MAX_GEOMETRY_BYTES:
        errors.append(f"geometry.json çok büyük: {geo_path.stat().st_size:,} bayt")
    geometry = json.loads(geo_path.read_text(encoding="utf-8"))
    land = _land(geometry)
    land_p = prep(land)
    ratio = land.area / (w * cell * h * cell)
    if not land_range[0] <= ratio <= land_range[1]:
        errors.append(f"Kara oranı {ratio:.2f} beklenen aralıkta değil {tuple(land_range)}")

    proj = LocalProjection(tuple(city["bbox_wgs84"]))
    for name, lon, lat, is_land in checks["points"]:
        x, y = proj.to_local(lon, lat)
        if land_p.contains(Point(x, y)) != is_land:
            errors.append(f"{name} ({lon}, {lat}) {'kara' if is_land else 'su'} olmalı")

    names = {d["name"] for d in geometry["districts"]}
    if len(names) < checks["min_districts"]:
        errors.append(f"İlçe sayısı {len(names)} < {checks["min_districts"]}")
    for req in checks["required_districts"]:
        if req not in names:
            errors.append(f"İlçe eksik: {req}")

    if total > 0:
        iy, ix = np.unravel_index(int(np.argmax(pop)), pop.shape)
        if not land_p.contains(Point((ix + 0.5) * cell, (iy + 0.5) * cell)):
            errors.append("En yoğun nüfuslu hücre suda")
    return errors
