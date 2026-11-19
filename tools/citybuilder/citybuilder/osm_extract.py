"""OSM dosyasından (pbf veya xml) oyunun ihtiyaç duyduğu katmanları ayıklar. Çıktılar WGS84 (lon, lat)."""
from __future__ import annotations

from dataclasses import dataclass, field
from pathlib import Path

import osmium
from shapely import box as make_box
from shapely.geometry import LineString, MultiPolygon, Point, Polygon
from shapely.validation import make_valid

from .attraction import LANDUSE_WEIGHT_PER_HA, classify_poi

WATER_TAGS = {("natural", "water"), ("waterway", "riverbank"), ("landuse", "reservoir")}
PARK_TAGS = {("leisure", "park"), ("leisure", "garden"), ("leisure", "nature_reserve"),
             ("landuse", "forest"), ("landuse", "grass"), ("landuse", "recreation_ground"),
             ("natural", "wood")}
FILTER_KEYS = ("natural", "waterway", "landuse", "leisure", "boundary", "highway",
               "shop", "amenity", "office", "tourism")


@dataclass
class OsmLayers:
    coast: list = field(default_factory=list)       # LineString
    water: list = field(default_factory=list)       # Polygon
    parks: list = field(default_factory=list)       # Polygon
    districts: list = field(default_factory=list)   # (ad, MultiPolygon)
    roads: list = field(default_factory=list)       # (sınıf, LineString)
    pois: list = field(default_factory=list)        # (tür, Point)
    landuse: list = field(default_factory=list)     # (tür, Polygon)


def _has(tags, pairs) -> bool:
    return any(tags.get(k) == v for k, v in pairs)


def _way_line(way) -> LineString | None:
    try:
        coords = [(n.lon, n.lat) for n in way.nodes]
    except osmium.InvalidLocationError:
        return None
    return LineString(coords) if len(coords) >= 2 else None


def _area_polys(area) -> list[Polygon]:
    polys = []
    try:
        for outer in area.outer_rings():
            shell = [(n.lon, n.lat) for n in outer]
            holes = [[(n.lon, n.lat) for n in inner] for inner in area.inner_rings(outer)]
            if len(shell) >= 4:
                p = Polygon(shell, holes)
                polys.append(p if p.is_valid else make_valid(p))
    except osmium.InvalidLocationError:
        return []
    out = []
    for p in polys:
        out.extend(g for g in getattr(p, "geoms", [p]) if isinstance(g, Polygon) and g.area > 0)
    return out


def extract(pbf_path: Path, bbox, road_classes) -> OsmLayers:
    bb = make_box(*bbox)
    road_classes = set(road_classes)
    found = {name: [] for name in OsmLayers.__dataclass_fields__}

    fp = (osmium.FileProcessor(str(pbf_path))
          .with_locations()
          .with_areas()
          .with_filter(osmium.filter.KeyFilter(*FILTER_KEYS)))

    for obj in fp:
        tags = obj.tags
        if obj.is_node():
            kind = classify_poi(tags)
            if kind and obj.location.valid():
                pt = Point(obj.location.lon, obj.location.lat)
                if bb.intersects(pt):
                    found["pois"].append((("n", obj.id), (kind, pt)))
        elif obj.is_way():
            if tags.get("natural") == "coastline":
                line = _way_line(obj)
                if line is not None and line.intersects(bb):
                    found["coast"].append((("w", obj.id), line))
                continue
            hw = tags.get("highway")
            if hw is not None:
                cls = hw[:-5] if hw.endswith("_link") else hw
                if cls in road_classes:
                    line = _way_line(obj)
                    if line is not None and line.intersects(bb):
                        found["roads"].append((("w", obj.id), (cls, line)))
        elif obj.is_area():
            key = ("a", obj.id)
            polys = None

            def geoms():
                nonlocal polys
                if polys is None:
                    polys = [p for p in _area_polys(obj) if p.intersects(bb)]
                return polys

            if tags.get("boundary") == "administrative" and tags.get("admin_level") == "6":
                name = tags.get("name")
                if name and geoms():
                    found["districts"].append((key, (name, MultiPolygon(geoms()))))
                continue
            if _has(tags, WATER_TAGS):
                found["water"].extend((key, p) for p in geoms())
            elif _has(tags, PARK_TAGS):
                found["parks"].extend((key, p) for p in geoms())
            lu = tags.get("landuse")
            if lu in LANDUSE_WEIGHT_PER_HA:
                found["landuse"].extend((key, (lu, p)) for p in geoms())
            kind = classify_poi(tags)
            if kind and geoms():
                found["pois"].append((key, (kind, MultiPolygon(geoms()).centroid)))

    layers = OsmLayers()
    for name, items in found.items():
        items.sort(key=lambda kv: kv[0])   # (tür, id) — kararlı sıra
        setattr(layers, name, [v for _, v in items])
    return layers
