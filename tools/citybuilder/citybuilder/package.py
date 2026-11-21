"""Şehir paketi dosyaları: grid.bin (ikili ızgara), city.json (üst veri), geometry.json (çizim katmanları)."""
from __future__ import annotations

import json
import struct
from pathlib import Path

import numpy as np

MAGIC = b"PRNG"
VERSION = 1
HEADER = struct.Struct("<4siiif")

ATTRIBUTION = [
    "© OpenStreetMap katkıda bulunanlar (ODbL) — openstreetmap.org/copyright",
    "GHSL GHS-POP R2023A (E2025), © European Union, CC BY 4.0 — https://creativecommons.org/licenses/by/4.0/ — 250 m ızgaraya yeniden örneklendi",
]


def write_grid(path: Path, pop: np.ndarray, attr: np.ndarray, cell: float) -> None:
    h, w = pop.shape
    if attr.shape != (h, w):
        raise ValueError("pop ve attr aynı boyutta olmalı")
    with open(path, "wb") as f:
        f.write(HEADER.pack(MAGIC, VERSION, w, h, float(cell)))
        f.write(np.ascontiguousarray(pop, dtype="<f4").tobytes())
        f.write(np.ascontiguousarray(attr, dtype="<f4").tobytes())


def read_grid(path: Path):
    raw = Path(path).read_bytes()
    magic, version, w, h, cell = HEADER.unpack_from(raw, 0)
    if magic != MAGIC or version != VERSION:
        raise ValueError(f"Geçersiz grid dosyası: {magic!r} v{version}")
    n = w * h
    body = np.frombuffer(raw, dtype="<f4", count=2 * n, offset=HEADER.size).astype(np.float64)
    return body[:n].reshape(h, w), body[n:].reshape(h, w), cell


def _dump(path: Path, data, pretty: bool) -> None:
    text = json.dumps(data, ensure_ascii=False, sort_keys=True,
                      indent=2 if pretty else None, separators=None if pretty else (",", ":"))
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(text + "\n")


def write_city_json(path: Path, cfg, proj, w: int, h: int, total_pop: float, osm_date: str) -> None:
    lon0, lat0 = proj.origin_wgs84
    _dump(path, {
        "schema": 1,
        "id": cfg.id,
        "name": {"tr": cfg.name_tr, "en": cfg.name_en},
        "bbox_wgs84": list(cfg.bbox),
        "projection": proj.proj_string,
        "origin_wgs84": [round(lon0, 7), round(lat0, 7)],
        "cell_size_m": cfg.cell_size_m,
        "width": w,
        "height": h,
        "total_population": round(float(total_pop)),
        "attribution": ATTRIBUTION,
        "source_dates": {"osm": osm_date, "ghsl": "E2025 R2023A"},
    }, pretty=True)


def _ring(coords) -> list:
    return [[round(x, 1), round(y, 1)] for x, y, *_ in coords]


def _poly(p) -> list:
    return [_ring(p.exterior.coords)] + [_ring(i.coords) for i in p.interiors]


def _polys(geom) -> list:
    parts = getattr(geom, "geoms", [geom])
    return [_poly(p) for p in parts if not p.is_empty]


def _sorted_polys(polys) -> list:
    out = []
    for g in polys:
        out.extend(_polys(g))
    return sorted(out, key=lambda p: (p[0][0][0], p[0][0][1], len(p[0])))


def write_geometry(path: Path, layers: dict) -> None:
    districts = sorted(
        ({"name": name, "polygons": _polys(mp)} for name, mp in layers["districts"]),
        key=lambda d: d["name"])
    roads = sorted(
        ({"class": cls, "points": _ring(line.coords)} for cls, line in layers["roads"]),
        key=lambda r: (r["class"], r["points"][0], len(r["points"])))
    _dump(path, {
        "schema": 1,
        "land": _polys(layers["land"]),
        "water": _sorted_polys(layers["water"]),
        "parks": _sorted_polys(layers["parks"]),
        "districts": districts,
        "roads": roads,
    }, pretty=False)


def write_network(path: Path, net: dict) -> None:
    """network.json: istasyonlar (metre, 0.1 m yuvarlak) ve hatlar. Sıkı biçim, gerçek UTF-8."""
    stations = [{"id": int(s["id"]), "name": s["name"], "x": round(float(s["x"]), 1),
                 "y": round(float(s["y"]), 1)} for s in net["stations"]]
    lines = [{"name": l["name"], "mode": l["mode"], "elevation": l["elevation"], "colour": l["colour"],
              "headway_min": float(l["headway_min"]), "stops": [int(i) for i in l["stops"]]}
             for l in net["lines"]]

    def enc(x):
        return json.dumps(x, ensure_ascii=False, separators=(",", ":"))

    # satır başına bir istasyon/hat: sıkı ama okunur ve fark alınabilir
    text = ('{"version":' + str(int(net.get("version", 1))) + ',\n"stations":[\n'
            + ",\n".join(enc(s) for s in stations) + '],\n"lines":[\n'
            + ",\n".join(enc(l) for l in lines) + "]}\n")
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
