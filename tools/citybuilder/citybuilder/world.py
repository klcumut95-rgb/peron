"""world.bin: Unity'nin doğrudan çizdiği önceden üçgenlenmiş dünya katmanları.

Biçim (sürüm 1, little-endian): "PRNW", int32 sürüm, int32 katman sayısı; her katman uint8 tür,
uint8 id uzunluğu + UTF-8 id, sonra türe göre yük (bkz. docs/plans/2026-11-20-plan-3-...).
"""
from __future__ import annotations

import struct
from pathlib import Path

import numpy as np
import shapely
from shapely.geometry import MultiPolygon, Polygon
from shapely.geometry.polygon import orient
from shapely.ops import unary_union

MAGIC = b"PRNW"
VERSION = 1
MESH, RINGS, INSTANCES, BITMASK = 0, 1, 2, 3
LAYER_ORDER = ["land", "water", "parks", "roads_major", "roads_minor", "district_borders",
               "coast_rings", "buildings", "landmask"]
ROAD_WIDTHS_M = {"motorway": 44.0, "trunk": 36.0, "primary": 24.0, "secondary": 16.0}
MAJOR_ROADS = ("motorway", "trunk")
DISTRICT_BORDER_M = 14.0
LANDMASK_CELL_M = 50.0
RIBBON_SIMPLIFY_M = 2.0
VERTEX_ROUND_M = 0.1


def _polygons(geom) -> list[Polygon]:
    if geom is None or geom.is_empty:
        return []
    if isinstance(geom, Polygon):
        return [geom]
    out = []
    for g in getattr(geom, "geoms", []):
        out.extend(_polygons(g))
    return out


def triangulate(geom):
    """Poligon(lar)ı kısıtlı Delaunay ile üçgenler. Dönüş: (köşeler float32 [n,2], indeksler int32 düz)."""
    tris = []
    for poly in _polygons(geom):
        if poly.area <= 0:
            continue
        for t in shapely.constrained_delaunay_triangles(poly).geoms:
            tris.append(np.asarray(t.exterior.coords)[:3])
    if not tris:
        return np.zeros((0, 2), np.float32), np.zeros(0, np.int32)
    t = np.round(np.asarray(tris, np.float64) / VERTEX_ROUND_M) * VERTEX_ROUND_M   # (m, 3, 2)
    a, b, c = t[:, 0], t[:, 1], t[:, 2]
    cross = (b[:, 0] - a[:, 0]) * (c[:, 1] - a[:, 1]) - (b[:, 1] - a[:, 1]) * (c[:, 0] - a[:, 0])
    t = t[cross != 0]
    flip = ((t[:, 1, 0] - t[:, 0, 0]) * (t[:, 2, 1] - t[:, 0, 1])
            - (t[:, 1, 1] - t[:, 0, 1]) * (t[:, 2, 0] - t[:, 0, 0])) < 0
    t[flip] = t[flip][:, [0, 2, 1]]
    verts, inverse = np.unique(t.reshape(-1, 2), axis=0, return_inverse=True)
    return verts.astype(np.float32), inverse.reshape(-1).astype(np.int32)


def ribbons(lines, width: float):
    """Çizgileri verilen genişlikte şeride çevirip birleştirir."""
    if not lines:
        return Polygon()
    buffered = shapely.buffer(np.asarray(lines, dtype=object), width / 2, cap_style="flat", join_style="round")
    return unary_union(buffered).simplify(RIBBON_SIMPLIFY_M, preserve_topology=True)


def landmask(land, w_m: float, h_m: float, cell: float) -> np.ndarray:
    """Hücre merkezi karada mı; şekil (h, w), satır 0 = güney."""
    w, h = int(np.ceil(w_m / cell)), int(np.ceil(h_m / cell))
    xs = (np.arange(w) + 0.5) * cell
    ys = (np.arange(h) + 0.5) * cell
    gx, gy = np.meshgrid(xs, ys)
    shapely.prepare(land)
    return shapely.contains_xy(land, gx.ravel(), gy.ravel()).reshape(h, w)


def coast_rings(land) -> list[np.ndarray]:
    rings = []
    for poly in _polygons(land):
        poly = orient(poly, 1.0)          # dış halka CCW, delikler CW: kara hep solda
        for ring in [poly.exterior, *poly.interiors]:
            c = np.asarray(ring.coords, np.float32)[:-1]
            if len(c) >= 3:
                rings.append(c)
    return rings


def _id_bytes(layer_id: str) -> bytes:
    b = layer_id.encode("utf-8")
    return struct.pack("<B", len(b)) + b


def write_world(path: Path, layers) -> None:
    out = [MAGIC, struct.pack("<ii", VERSION, len(layers))]
    for layer_id, kind, payload in layers:
        out.append(struct.pack("<B", kind) + _id_bytes(layer_id))
        if kind == MESH:
            verts, idx = payload
            out += [struct.pack("<i", len(verts)), np.ascontiguousarray(verts, "<f4").tobytes(),
                    struct.pack("<i", len(idx)), np.ascontiguousarray(idx, "<i4").tobytes()]
        elif kind == RINGS:
            out.append(struct.pack("<i", len(payload)))
            for r in payload:
                out += [struct.pack("<i", len(r)), np.ascontiguousarray(r, "<f4").tobytes()]
        elif kind == INSTANCES:
            arr = np.asarray(payload, "<f4").reshape(-1, 6)
            out += [struct.pack("<i", len(arr)), np.ascontiguousarray(arr).tobytes()]
        elif kind == BITMASK:
            cell, mask = payload
            h, w = mask.shape
            out += [struct.pack("<fii", cell, w, h),
                    np.packbits(mask.reshape(-1).astype(np.uint8), bitorder="little").tobytes()]
        else:
            raise ValueError(f"Bilinmeyen katman türü {kind}")
    Path(path).write_bytes(b"".join(out))


def read_world(path: Path) -> dict:
    raw = Path(path).read_bytes()
    if raw[:4] != MAGIC:
        raise ValueError("world.bin değil")
    version, count = struct.unpack_from("<ii", raw, 4)
    if version != VERSION:
        raise ValueError(f"Desteklenmeyen world.bin sürümü {version}")
    pos, result = 12, {}

    def take(fmt):
        nonlocal pos
        v = struct.unpack_from(fmt, raw, pos)
        pos += struct.calcsize(fmt)
        return v

    def arr(dtype, n, cols=None):
        nonlocal pos
        a = np.frombuffer(raw, dtype, count=n * (cols or 1), offset=pos)
        pos += a.nbytes
        return a.reshape(-1, cols) if cols else a

    for _ in range(count):
        kind, n_id = take("<BB")
        layer_id = raw[pos:pos + n_id].decode("utf-8")
        pos += n_id
        if kind == MESH:
            (nv,) = take("<i")
            verts = arr("<f4", nv, 2)
            (ni,) = take("<i")
            result[layer_id] = (verts, arr("<i4", ni))
        elif kind == RINGS:
            (nr,) = take("<i")
            rings = []
            for _ in range(nr):
                (n,) = take("<i")
                rings.append(arr("<f4", n, 2))
            result[layer_id] = rings
        elif kind == INSTANCES:
            (n,) = take("<i")
            result[layer_id] = arr("<f4", n, 6)
        elif kind == BITMASK:
            cell, w, h = take("<fii")
            nbytes = (w * h + 7) // 8
            bits = np.unpackbits(np.frombuffer(raw, np.uint8, nbytes, pos), bitorder="little")[:w * h]
            pos += nbytes
            result[layer_id] = (cell, bits.astype(bool).reshape(h, w))
        else:
            raise ValueError(f"Bilinmeyen katman türü {kind}")
    return result


def build_world_layers(land, water, parks, roads, districts, w_m: float, h_m: float,
                       pop=None, cell: float = 250.0, seed: int = 0):
    """Katmanları LAYER_ORDER sırasıyla üretir. roads: [(sınıf, LineString)], districts: [(ad, MultiPolygon)]."""
    def road_layer(classes):
        parts = [ribbons([l for c, l in roads if c == cls], ROAD_WIDTHS_M[cls]) for cls in classes]
        return unary_union(parts)   # karaya kırpılmaz: köprüler görünür

    major_r = road_layer(MAJOR_ROADS)
    minor_r = road_layer([c for c in ROAD_WIDTHS_M if c not in MAJOR_ROADS])
    borders = ribbons([p.exterior for _, mp in districts for p in _polygons(mp)], DISTRICT_BORDER_M)
    # Kıyıyı izleyen sınır parçaları atılır: yalnızca karanın iç kısmında kalan sınırlar çizilir.
    borders = borders.intersection(land.buffer(-DISTRICT_BORDER_M)) if not borders.is_empty else borders
    buildings = np.zeros((0, 6), np.float32)
    if pop is not None:
        from .buildings import place_buildings
        blockers = unary_union([g for g in (unary_union(water) if water else None,
                                            unary_union(parks) if parks else None, major_r, minor_r)
                                if g is not None and not g.is_empty])
        buildings = place_buildings(pop, cell, land, blockers, seed)
    return [
        ("land", MESH, triangulate(land)),
        ("water", MESH, triangulate(unary_union(water) if water else Polygon())),
        ("parks", MESH, triangulate(unary_union(parks) if parks else Polygon())),
        ("roads_major", MESH, triangulate(major_r)),
        ("roads_minor", MESH, triangulate(minor_r)),
        ("district_borders", MESH, triangulate(borders)),
        ("coast_rings", RINGS, coast_rings(land)),
        ("buildings", INSTANCES, buildings),
        ("landmask", BITMASK, (LANDMASK_CELL_M, landmask(land, w_m, h_m, LANDMASK_CELL_M))),
    ]
