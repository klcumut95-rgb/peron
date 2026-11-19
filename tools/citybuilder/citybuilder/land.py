"""Kıyı çizgilerinden kara poligonu (yerel metre koordinatları).

OSM kuralı: kıyı çizgisi yönünde ilerlerken kara SOLDA, su sağda kalır.
Açık kıyı çizgileri kutuyla kesilip kutu sınırıyla birlikte yüzlere bölünür; her kıyı segmentinin
hemen solundaki ve sağındaki birer "sonda" noktası, içine düştüğü yüze kara/su oyu verir.
Kapalı halkalar (adalar) ayrıca işlenir: saat yönünün tersi (CCW) = kara, saat yönü (CW) = su.
"""
from __future__ import annotations

from collections import defaultdict

import numpy as np
import shapely
from shapely.geometry import LineString, MultiLineString, MultiPolygon, Point, Polygon
from shapely.ops import linemerge, polygonize, unary_union
from shapely.strtree import STRtree

MIN_PART_AREA_M2 = 1.0
PROBE_OFFSET_M = 0.5


def _lines(geom) -> list[LineString]:
    if geom is None or geom.is_empty:
        return []
    if isinstance(geom, LineString):
        return [geom]
    if isinstance(geom, MultiLineString):
        return list(geom.geoms)
    if hasattr(geom, "geoms"):
        out = []
        for g in geom.geoms:
            out.extend(_lines(g))
        return out
    return []


def _as_multipolygon(geom) -> MultiPolygon:
    geom = shapely.make_valid(geom)
    polys = []
    for g in getattr(geom, "geoms", [geom]):
        if isinstance(g, Polygon) and g.area >= MIN_PART_AREA_M2:
            polys.append(g)
        elif isinstance(g, MultiPolygon):
            polys.extend(p for p in g.geoms if p.area >= MIN_PART_AREA_M2)
    return MultiPolygon(polys)


def _label_faces(faces: list[Polygon], lines: list[LineString]) -> list[bool]:
    tree = STRtree(faces)
    votes = defaultdict(int)   # yüz -> (+ kara, - su)
    for line in lines:
        coords = np.asarray(line.coords)
        for (ax, ay), (bx, by) in zip(coords[:-1], coords[1:]):
            dx, dy = bx - ax, by - ay
            length = (dx * dx + dy * dy) ** 0.5
            if length == 0:
                continue
            off = min(PROBE_OFFSET_M, length * 0.1)
            nx, ny = -dy / length * off, dx / length * off   # sol normal
            mx, my = (ax + bx) / 2, (ay + by) / 2
            for px, py, sign in ((mx + nx, my + ny, 1), (mx - nx, my - ny, -1)):
                for idx in tree.query(Point(px, py), predicate="within"):
                    votes[int(idx)] += sign
    labels = [None] * len(faces)
    for i in range(len(faces)):
        if votes.get(i, 0) != 0:
            labels[i] = votes[i] > 0
    # Oyu olmayan yüzler (kıyıya değmeyen) komşu yüzün etiketini devralır.
    changed = True
    while changed and any(l is None for l in labels):
        changed = False
        for i, f in enumerate(faces):
            if labels[i] is not None:
                continue
            for j in tree.query(f, predicate="touches"):
                if labels[int(j)] is not None and f.intersection(faces[int(j)]).length > 0:
                    labels[i] = labels[int(j)]
                    changed = True
                    break
    return [bool(l) if l is not None else True for l in labels]


def build_land(coast_lines: list[LineString], box: Polygon) -> MultiPolygon:
    merged = _lines(linemerge(coast_lines)) if coast_lines else []
    rings = [l for l in merged if l.is_ring]
    opens = [l for l in merged if not l.is_ring]

    clipped = []
    for l in opens:
        clipped.extend(_lines(l.intersection(box)))
    clipped = [l for l in clipped if l.length > 0]

    if clipped:
        noded = unary_union(clipped + [box.exterior])
        faces = [f for f in polygonize(noded) if f.area > 0]
        labels = _label_faces(faces, clipped)
        land = unary_union([f for f, is_land in zip(faces, labels) if is_land]) if any(labels) else Polygon()
    else:
        land = box if not rings else Polygon()

    islands, holes = [], []
    for r in rings:
        poly = Polygon(r.coords)
        if not poly.is_valid:
            poly = shapely.make_valid(poly)
        (islands if shapely.Polygon(r.coords).exterior.is_ccw else holes).append(poly)
    if islands:
        land = unary_union([land] + [p.intersection(box) for p in islands])
    if holes:
        land = land.difference(unary_union(holes))
    return _as_multipolygon(land)
