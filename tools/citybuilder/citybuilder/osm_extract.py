"""OSM dosyasından (pbf veya xml) oyunun ihtiyaç duyduğu katmanları ayıklar. Çıktılar WGS84 (lon, lat)."""
from __future__ import annotations

import math
from dataclasses import dataclass, field
from pathlib import Path

import osmium
from shapely import box as make_box
from shapely.geometry import LineString, MultiPolygon, Point, Polygon
from shapely.validation import make_valid

from .attraction import LANDUSE_WEIGHT_PER_HA, classify_poi
from .transit import Route, Stop, is_metrobus_text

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


ROUTE_VALUES = {"subway", "light_rail", "tram", "train", "bus", "funicular", "ferry"}
_TYPE_CHAR = {"n": "n", "w": "w", "node": "n", "way": "w", "relation": "r", "r": "r"}


def _interval(tags) -> float | None:
    raw = tags.get("interval")
    if not raw:
        return None
    try:
        if ":" in raw:   # "00:05" / "00:05:00"
            parts = [float(p) for p in raw.split(":")]
            return parts[0] * 60 + parts[1] + (parts[2] / 60 if len(parts) > 2 else 0)
        return float(raw)
    except ValueError:
        return None


def _same_stop(prev: Stop, name: str, lon: float, lat: float) -> bool:
    """stop_position + platform çifti: art arda aynı adlı (adsızsa ~80 m içindeki) üye tek durak sayılır."""
    d = math.hypot((lon - prev.lon) * 111000 * math.cos(math.radians(lat)), (lat - prev.lat) * 111000)
    if prev.name and name:
        return prev.name == name and d <= 300
    return d <= 80


FERRY_SNAP_M = 300.0   # yol zinciri ucunu iskeleye bağlama yarıçapı


def _is_ferry_terminal(tags) -> bool:
    if tags.get("amenity") == "ferry_terminal":
        return True
    return tags.get("ferry") == "yes" and tags.get("public_transport") in ("stop_position", "platform", "station")


def _dist_m(lon1, lat1, lon2, lat2) -> float:
    return math.hypot((lon2 - lon1) * 111000 * math.cos(math.radians(lat1)), (lat2 - lat1) * 111000)


def _chain_ends(way_ends: list) -> list[tuple[float, float]]:
    """Yol üyelerinin uçlarını üye sırasıyla zincirler (yön düzeltilerek): bacak uçları = iskele adayları."""
    seq: list[tuple[int, float, float]] = []
    for a, b in way_ends:
        if not seq:
            seq = [a, b]
        elif seq[-1][0] == a[0]:
            seq.append(b)
        elif seq[-1][0] == b[0]:
            seq.append(a)
        elif len(seq) == 2 and seq[0][0] in (a[0], b[0]):   # ilk yol ters yönde
            seq.reverse()
            seq.append(b if seq[-1][0] == a[0] else a)
        else:                                               # boşluk: iki ucu da ekle
            seq.extend([a, b])
    return [(lon, lat) for _, lon, lat in seq]


def _snap_ferry(points, terminals) -> list[Stop]:
    """Zincir noktalarını FERRY_SNAP_M içindeki en yakın adlı iskeleye bağlar; bağlanamayan nokta atılır."""
    stops: list[Stop] = []
    for lon, lat in points:
        best = None
        for sid, name, tlon, tlat in terminals:
            if abs(tlat - lat) > 0.005 or abs(tlon - lon) > 0.007:
                continue
            d = _dist_m(lon, lat, tlon, tlat)
            if d <= FERRY_SNAP_M and (best is None or d < best[0]):
                best = (d, sid, name, tlon, tlat)
        if best and not (stops and stops[-1].osm_id == best[1]):
            stops.append(Stop(best[1], best[2], best[3], best[4]))
    return stops


def extract_routes(pbf_path: Path, bbox) -> list[Route]:
    """Toplu taşıma rotalarını ve duraklarını çıkarır. İki geçiş: önce ilişkiler, sonra düğüm/yol konumları.
    Durak üyesi olmayan vapur rotalarında yol zincirinin uçları en yakın iskeleye bağlanır."""
    min_lon, min_lat, max_lon, max_lat = bbox
    # Geçiş 1: rota ilişkileri + stop_area üyelikleri
    rels = []   # (id, etiketler, durak üyeleri, platform üyeleri, vapur yol üyeleri)
    area_of: dict[tuple[str, int], int] = {}
    for obj in osmium.FileProcessor(str(pbf_path), osmium.osm.RELATION):
        tags = {t.k: t.v for t in obj.tags}
        members = [(_TYPE_CHAR.get(m.type, m.type), m.ref, m.role) for m in obj.members]
        if tags.get("public_transport") == "stop_area":
            for t, ref, _ in members:
                area_of.setdefault((t, ref), obj.id)
        elif tags.get("type") == "route" and tags.get("route") in ROUTE_VALUES:
            if tags["route"] == "bus" and not is_metrobus_text(tags.get("name", ""), tags.get("network", "")):
                continue
            # "station"/"terminal": eski şema (ör. İstanbul M14, Tünel F2) durak rolü sayılır
            stop_m = [(t, ref) for t, ref, role in members
                      if role.startswith("stop") or role in ("station", "terminal")]
            plat_m = [(t, ref) for t, ref, role in members if role.startswith("platform")]
            way_m = ([ref for t, ref, role in members if t == "w" and not role.startswith(("stop", "platform"))]
                     if tags["route"] == "ferry" else [])
            rels.append((obj.id, tags, stop_m, plat_m, way_m))
    needed = {m for _, _, s, p, _ in rels for m in s + p}
    ferry_ways = {w for *_, ws in rels for w in ws}
    need_ferry = bool(ferry_ways)

    # Geçiş 2: gerekli düğümlerin / yolların konum ve adları; vapur yollarının uçları; iskeleler
    info: dict[tuple[str, int], tuple[str, float, float]] = {}
    ends: dict[int, tuple] = {}
    terminals: list[tuple[int, str, float, float]] = []

    def in_box(lon, lat):
        return min_lon <= lon <= max_lon and min_lat <= lat <= max_lat

    fp = (osmium.FileProcessor(str(pbf_path)).with_locations()
          .with_filter(osmium.filter.EntityFilter(osmium.osm.NODE | osmium.osm.WAY)))
    for obj in fp:
        if obj.is_node():
            if ("n", obj.id) in needed and obj.location.valid():
                info[("n", obj.id)] = (obj.tags.get("name", ""), obj.location.lon, obj.location.lat)
            if need_ferry and len(obj.tags) and obj.location.valid() and _is_ferry_terminal(obj.tags):
                name = obj.tags.get("name", "")
                if name and in_box(obj.location.lon, obj.location.lat):
                    terminals.append((obj.id, name, obj.location.lon, obj.location.lat))
            continue
        key_needed = ("w", obj.id) in needed
        is_ferry_way = obj.id in ferry_ways
        is_term = need_ferry and len(obj.tags) and _is_ferry_terminal(obj.tags) and obj.tags.get("name")
        if not (key_needed or is_ferry_way or is_term):
            continue
        try:
            nodes = [(n.ref, n.lon, n.lat) for n in obj.nodes]
        except osmium.InvalidLocationError:
            continue
        if not nodes:
            continue
        clon = sum(p[1] for p in nodes) / len(nodes)
        clat = sum(p[2] for p in nodes) / len(nodes)
        if key_needed:
            info[("w", obj.id)] = (obj.tags.get("name", ""), clon, clat)
        if is_ferry_way:
            ends[obj.id] = (nodes[0], nodes[-1])
        if is_term and in_box(clon, clat):
            terminals.append((-obj.id, obj.tags.get("name"), clon, clat))

    def resolve(members) -> list[Stop]:
        stops: list[Stop] = []
        for key in members:
            got = info.get(key)
            if got is None:
                continue
            name, lon, lat = got
            if not in_box(lon, lat):
                continue
            area = area_of.get(key)
            if stops and _same_stop(stops[-1], name, lon, lat):
                if stops[-1].stop_area is None:
                    stops[-1].stop_area = area
                continue
            # düğüm ve yol kimlikleri çakışmasın: yol kimliği negatif saklanır
            stops.append(Stop(key[1] if key[0] == "n" else -key[1], name, lon, lat, area))
        return stops

    terminals.sort()
    routes = []
    for rel_id, tags, stop_m, plat_m, way_m in sorted(rels, key=lambda r: r[0]):
        stops = resolve(stop_m)                 # stop_position varsa onlar; yoksa / eksikse platformlar
        if len(stops) < 2:
            stops = resolve(plat_m)
        if len(stops) < 2 and way_m:            # durak üyesiz vapur: yol zinciri → iskeleler
            stops = _snap_ferry(_chain_ends([ends[w] for w in way_m if w in ends]), terminals)
        if len(stops) >= 2:
            routes.append(Route(rel_id, tags["route"], tags.get("ref", ""), tags.get("name", ""),
                                tags.get("network", ""), tags.get("colour"), _interval(tags),
                                tags.get("service"), stops))
    return routes
