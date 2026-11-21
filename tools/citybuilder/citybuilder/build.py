"""Uçtan uca şehir paketi üretimi: indir → ayıkla → projekte et → kara/katmanlar → ızgaralar → yaz."""
from __future__ import annotations

import datetime as dt
import hashlib
import importlib.metadata
import inspect
import math
import pickle
import time
import zlib
from pathlib import Path

import numpy as np
import osmium
import shapely
from shapely import box
from shapely.geometry import LineString, MultiPolygon, Point, Polygon

from . import config, download, transit
from .attraction import attraction_grid
from .land import build_land
from .osm_extract import OsmLayers, extract, extract_routes
from .package import write_city_json, write_geometry, write_grid, write_network
from .transit import LineDraft, clip, merge_stations, merge_variants, reorder_stops, select
from .population import rasterize_population
from .projection import LocalProjection
from .world import build_world_layers, write_world

REPO_ROOT = Path(__file__).resolve().parents[3]
RAW_DIR = REPO_ROOT / "data" / "raw"
WORK_DIR = REPO_ROOT / "data" / "work"
OUT_ROOT = REPO_ROOT / "Assets" / "StreamingAssets" / "Cities"
MIN_POLY_AREA_M2 = {"water": 500.0, "parks": 2000.0, "district": 100.0}


def _log(msg: str) -> None:
    print(f"[{time.strftime('%H:%M:%S')}] {msg}", flush=True)


def _osm_date(pbf: Path) -> str:
    try:
        header = osmium.io.Reader(str(pbf), osmium.osm.osm_entity_bits.NOTHING).header()
        ts = header.get("osmosis_replication_timestamp")
        if ts:
            return ts[:10]
    except Exception:
        pass
    return dt.date.fromtimestamp(pbf.stat().st_mtime).isoformat()


EXTRACT_MARGIN_DEG = 0.02   # kıyı çizgileri kutu dışına taşmalı ki kesilince kutu sınırına ulaşsın


def _extract_source_digest() -> str:
    """Ayıklamayı etkileyen kaynak kodu ve kütüphane sürümleri; değişince önbellek geçersizleşir."""
    here = Path(__file__).resolve().parent
    h = hashlib.sha1()
    for name in ("osm_extract.py", "attraction.py"):
        h.update((here / name).read_bytes())
    h.update(f"{shapely.__version__}|{importlib.metadata.version("osmium")}|{EXTRACT_MARGIN_DEG}".encode())
    return h.hexdigest()


def cache_key(pbf: Path, cfg) -> str:
    st = pbf.stat()
    raw = f"{st.st_size}|{st.st_mtime_ns}|{cfg.bbox}|{cfg.road_classes}|{_extract_source_digest()}"
    return hashlib.sha1(raw.encode()).hexdigest()[:12]


def _cached_extract(pbf: Path, cfg) -> OsmLayers:
    cache = WORK_DIR / f"{cfg.id}-layers-{cache_key(pbf, cfg)}.pkl"
    if cache.is_file():
        try:
            layers = pickle.loads(cache.read_bytes())
            _log(f"OSM katmanları önbellekten: {cache.name}")
            return layers
        except Exception as e:   # bozuk ya da uyumsuz önbellek: yeniden ayıkla
            _log(f"Önbellek okunamadı ({e.__class__.__name__}); yeniden ayıklanıyor.")
    _log("OSM ayıklanıyor (birkaç dakika sürebilir)...")
    m = EXTRACT_MARGIN_DEG
    min_lon, min_lat, max_lon, max_lat = cfg.bbox
    layers = extract(pbf, (min_lon - m, min_lat - m, max_lon + m, max_lat + m), cfg.road_classes)
    WORK_DIR.mkdir(parents=True, exist_ok=True)
    cache.write_bytes(pickle.dumps(layers))
    return layers


def _project(geom, proj: LocalProjection):
    return shapely.transform(geom, lambda c: np.column_stack(proj.to_local(c[:, 0], c[:, 1])))


def _polys(geom, min_area: float) -> list[Polygon]:
    geom = shapely.make_valid(geom)
    out = []
    for g in getattr(geom, "geoms", [geom]):
        if isinstance(g, Polygon) and g.area >= min_area:
            out.append(g)
        elif isinstance(g, MultiPolygon):
            out.extend(p for p in g.geoms if p.area >= min_area)
    return out


def _lines(geom) -> list[LineString]:
    if isinstance(geom, LineString):
        return [geom] if geom.length > 0 else []
    return [g for g in getattr(geom, "geoms", []) if isinstance(g, LineString) and g.length > 0]


HEADWAY_DEFAULT_MIN = {"Metro": 5.0, "Tram": 6.0, "CommuterRail": 10.0, "Metrobus": 3.0,
                       "Funicular": 5.0, "Ferry": 20.0}
COLOUR_DEFAULT = {"Metro": "#E2231A", "Tram": "#0071BC", "CommuterRail": "#4A4A9C", "Metrobus": "#B5121B",
                  "Funicular": "#6D6E71", "Ferry": "#1B75BB"}
_MODE_ORDER = ["CommuterRail", "Metro", "Metrobus", "Tram", "Funicular", "Ferry"]
_CSS_COLOURS = {"red": "#FF0000", "blue": "#0000FF", "green": "#008000", "orange": "#FFA500",
                "yellow": "#FFFF00", "purple": "#800080", "brown": "#A52A2A", "grey": "#808080",
                "gray": "#808080", "black": "#000000", "white": "#FFFFFF", "pink": "#FFC0CB"}


def normalise_colour(colour: str | None, mode: str) -> str:
    """OSM colour → "#RRGGBB"; #RGB açılır, CSS adı çevrilir, geçersizse tür varsayılanı."""
    c = (colour or "").strip().lower()
    if c in _CSS_COLOURS:
        return _CSS_COLOURS[c]
    if c.startswith("#") and len(c) in (4, 7) and all(ch in "0123456789abcdef" for ch in c[1:]):
        return ("#" + "".join(ch * 2 for ch in c[1:]) if len(c) == 4 else c).upper()
    return COLOUR_DEFAULT[mode]


# osm_extract.extract_routes'un transit.py'den kullandıkları; önbellek anahtarına girer
_ROUTES_EXTRACT_DEPS = (transit.Stop, transit.Route, transit.is_metrobus_text)


def _routes_cache_key(pbf: Path, cfg) -> str:
    here = Path(__file__).resolve().parent
    h = hashlib.sha1()
    h.update((here / "osm_extract.py").read_bytes())
    # transit.py'den yalnız ayıklamanın kullandıkları (veri sınıfları ve metrobüs süzgeci): kural/birleştirme
    # kodu değişince pahalı ayıklama yinelenmesin
    h.update("".join(inspect.getsource(o) for o in _ROUTES_EXTRACT_DEPS).encode())
    st = pbf.stat()
    h.update(f"{st.st_size}|{st.st_mtime_ns}|{cfg.bbox}|{importlib.metadata.version('osmium')}".encode())
    return h.hexdigest()[:12]


def _cached_routes(pbf: Path, cfg):
    cache = WORK_DIR / f"{cfg.id}-routes-{_routes_cache_key(pbf, cfg)}.pkl"
    if cache.is_file():
        try:
            routes = pickle.loads(cache.read_bytes())
            _log(f"OSM rotaları önbellekten: {cache.name}")
            return routes
        except Exception as e:
            _log(f"Rota önbelleği okunamadı ({e.__class__.__name__}); yeniden ayıklanıyor.")
    _log("OSM rotaları ayıklanıyor (birkaç dakika sürebilir)...")
    routes = extract_routes(pbf, cfg.bbox)
    WORK_DIR.mkdir(parents=True, exist_ok=True)
    cache.write_bytes(pickle.dumps(routes))
    return routes


def _merge_same_name(drafts: list[LineDraft]) -> list[LineDraft]:
    """Düzeltme listesi farklı ref'leri aynı ada çevirdiyse (ör. 34, 34AS → Metrobüs) tek hat kalır:
    en çok duraklı varyant; rengi yoksa diğerlerinden tamamlanır."""
    groups: dict[tuple[str, str], list[LineDraft]] = {}
    for d in drafts:
        groups.setdefault((d.mode, d.name), []).append(d)
    out = []
    for ds in groups.values():
        base = max(ds, key=lambda d: len(d.stops))
        colour = base.colour or next((d.colour for d in ds if d.colour), "")
        out.append(LineDraft(base.key, base.name, base.mode, base.elevation, colour, base.interval_min,
                             base.stops))
    return out


_PIER_SUFFIXES = (" Vapur İskelesi", " İskelesi", " İskele", " Vapur Terminali", " Terminali")


def _pier(name: str) -> str:
    """Vapur hattı adı için iskele adı kısaltılır: "Bostanlı Vapur İskelesi" → "Bostanlı"."""
    for suf in _PIER_SUFFIXES:
        if name.endswith(suf) and len(name) > len(suf):
            return name[: -len(suf)]
    return name


def _merge_ferry_variants(lines: list[dict]) -> list[dict]:
    """Aynı vapur seferinin ayrı OSM ilişkileri (gidiş/dönüş, iskelesi eksik üye listesi, işletmeci farkı)
    tek hat olur. En çok iskeleli hat (eşitlikte adlandırılmış olan) kalır; iskele kümesi kalan bir hattın
    kümesinin alt kümesi olan ya da aynı iki uç iskeleyi bağlayan hat düşer. Rengi yoksa düşenden alır."""
    kept: list[dict] = []
    for l in sorted((l for l in lines if l["mode"] == "Ferry"), key=lambda l: (-len(set(l["stops"])), l["auto"])):
        ends = frozenset((l["stops"][0], l["stops"][-1]))
        host = next((k for k in kept if set(l["stops"]) <= set(k["stops"])
                     or ends == frozenset((k["stops"][0], k["stops"][-1]))), None)
        if host is None:
            kept.append(l)
        elif not host["colour"] and l["colour"]:
            host["colour"] = l["colour"]
    return [l for l in lines if l["mode"] != "Ferry" or any(l is k for k in kept)]


def line_warnings(net: dict, ratio_max: float = 2.0, hop_factor: float = 3.0, hop_min_m: float = 2000.0) -> list[str]:
    """Şüpheli hatlar: yol uzunluğu / uç-uca mesafe > ratio_max (zikzak) ya da en uzun aralık
    > hop_factor x medyan ve > hop_min_m (yanlış sıra ya da eksik istasyon)."""
    xy = {s["id"]: (s["x"], s["y"]) for s in net["stations"]}
    out = []
    for l in net["lines"]:
        pts = [xy[i] for i in l["stops"]]
        if len(pts) < 3:
            continue
        hops = sorted(math.dist(a, b) for a, b in zip(pts, pts[1:]))
        length, ends = sum(hops), math.dist(pts[0], pts[-1])
        median = hops[len(hops) // 2]
        msgs = []
        if len(pts) >= 4 and ends > 0 and length / ends > ratio_max:
            msgs.append(f"uzunluk/uç-uca {length / ends:.2f} ({length / 1000:.1f} km / {ends / 1000:.1f} km)")
        if hops[-1] > hop_factor * median and hops[-1] > hop_min_m:
            msgs.append(f"en uzun aralık {hops[-1] / 1000:.1f} km (medyan {median / 1000:.1f} km)")
        if msgs:
            out.append(f"{l['name']}: " + "; ".join(msgs))
    return out


def build_network(pbf: Path, cfg, proj, w_m: float, h_m: float, routes=None) -> dict:
    """OSM rotaları → oyun ağı (network.json sözlüğü). Zorunlu hat yoksa ValueError."""
    rules = cfg.network
    if routes is None:
        routes = extract_routes(pbf, cfg.bbox)
    drafts = _merge_same_name(merge_variants(select(routes, rules), rules))
    drafts = clip(drafts, proj, w_m, h_m)
    for d in drafts:
        drop = set(rules.drop_stops.get(d.name, []))
        if drop:
            d.stops = [s for s in d.stops if s.name not in drop]
        if d.name not in rules.keep_order:
            d.stops = reorder_stops(d.stops, proj)
    drafts = [d for d in drafts if len(d.stops) >= 2]
    drafts.sort(key=lambda d: (_MODE_ORDER.index(d.mode) if d.mode in _MODE_ORDER else 99, d.name))
    # ref'siz ve yeniden adlandırılmamış vapur: adı uç istasyonlardan üretilir
    auto_name = [d.mode == "Ferry" and d.key == f"Ferry:{d.name}" for d in drafts]
    stations, lines = merge_stations(drafts, proj, groups=rules.merge, rename=rules.station_rename)
    st_name = {s["id"]: s["name"] for s in stations}
    for l, auto in zip(lines, auto_name):
        l["auto"] = auto
        if auto and len(l["stops"]) >= 2:
            l["name"] = f"{_pier(st_name[l['stops'][0]])}–{_pier(st_name[l['stops'][-1]])}"
    lines = [l for l in lines if len(l["stops"]) >= 2]   # birleşince tek istasyona inen hat düşer
    lines = _merge_ferry_variants(lines)
    taken: dict[str, int] = {}
    for l in lines:                                      # aynı ada düşen farklı vapurlar ayrışsın
        n = taken[l["name"]] = taken.get(l["name"], 0) + 1
        if n > 1:
            l["name"] = f"{l['name']} {n}"

    used: dict[int, int] = {}   # eski istasyon id -> yeni (hat sırasıyla ilk görülme)
    for l in lines:
        for sid in l["stops"]:
            used.setdefault(sid, len(used))
    by_id = {s["id"]: s for s in stations}
    out_stations = [{"id": new, "name": by_id[old]["name"], "x": by_id[old]["x"], "y": by_id[old]["y"]}
                    for old, new in used.items()]
    out_lines = [{"name": l["name"], "mode": l["mode"], "elevation": l["elevation"],
                  "colour": normalise_colour(l["colour"], l["mode"]),
                  "headway_min": float(l["interval_min"] if l["interval_min"] else HEADWAY_DEFAULT_MIN[l["mode"]]),
                  "stops": [used[s] for s in l["stops"]]} for l in lines]

    names = {l["name"] for l in out_lines}
    missing = [n for n in rules.required if n not in names]
    if missing:
        raise ValueError(f"{cfg.id}: zorunlu hat(lar) bulunamadı: {', '.join(missing)}")
    return {"version": 1, "stations": out_stations, "lines": out_lines}


def build_network_only(city_id: str) -> Path:
    """Yalnız network.json'u yeniden üretir (öteki paket dosyalarına dokunmaz)."""
    cfg = config.load(city_id)
    proj = LocalProjection(cfg.bbox)
    w, h = proj.grid_size(cfg.cell_size_m)
    # İndirme yok: paketin geri kalanıyla aynı OSM anlık görüntüsü kullanılır
    pbf = RAW_DIR / cfg.osm_url.rsplit("/", 1)[-1]
    if not pbf.is_file():
        raise FileNotFoundError(f"OSM dosyası yok: {pbf} (önce 'build {city_id}' çalıştırın)")
    net = build_network(pbf, cfg, proj, w * cfg.cell_size_m, h * cfg.cell_size_m, _cached_routes(pbf, cfg))
    out = OUT_ROOT / cfg.id
    out.mkdir(parents=True, exist_ok=True)
    write_network(out / "network.json", net)
    for w in line_warnings(net):
        _log(f"UYARI şüpheli hat — {w}")
    _log(f"Ağ yazıldı: {out / 'network.json'} ({len(net['lines'])} hat, {len(net['stations'])} istasyon)")
    return out / "network.json"


def build_city(city_id: str) -> Path:
    cfg = config.load(city_id)
    proj = LocalProjection(cfg.bbox)
    cell = cfg.cell_size_m
    w, h = proj.grid_size(cell)
    grid_box = box(0, 0, w * cell, h * cell)
    tol = cfg.simplify_m
    _log(f"{cfg.name_tr}: ızgara {w}x{h} ({cell} m)")

    pbf = download.fetch(cfg.osm_url, RAW_DIR)
    tif = download.fetch_ghsl_tif(cfg.ghsl_url, RAW_DIR)
    layers = _cached_extract(pbf, cfg)
    _log(f"Ayıklandı: kıyı {len(layers.coast)}, su {len(layers.water)}, park {len(layers.parks)}, "
         f"ilçe {len(layers.districts)}, yol {len(layers.roads)}, POI {len(layers.pois)}, "
         f"arazi {len(layers.landuse)}")

    _log("Kara poligonu...")
    coast = [_project(l, proj) for l in layers.coast]
    land = build_land(coast, grid_box).simplify(tol["coast"], preserve_topology=True)
    land = MultiPolygon(_polys(land, 1.0))

    _log("Katmanlar projekte ediliyor ve sadeleştiriliyor...")
    water = [p for g in layers.water
             for p in _polys(_project(g, proj).intersection(grid_box).simplify(tol["water"]), MIN_POLY_AREA_M2["water"])]
    parks = [p for g in layers.parks
             for p in _polys(_project(g, proj).intersection(land).simplify(tol["park"]), MIN_POLY_AREA_M2["parks"])]
    districts = []
    for name, mp in layers.districts:
        parts = _polys(_project(mp, proj).intersection(land).simplify(tol["district"]), MIN_POLY_AREA_M2["district"])
        if parts:
            districts.append((name, MultiPolygon(parts)))
    roads = [(cls, l) for cls, g in layers.roads
             for l in _lines(_project(g, proj).intersection(grid_box).simplify(tol["road"]))]

    _log("Nüfus ve cazibe ızgaraları...")
    pop = rasterize_population(tif, proj, cell, w, h)
    pois = [(kind, _project(pt, proj)) for kind, pt in layers.pois]
    landuse = [(kind, p) for kind, g in layers.landuse
               for p in _polys(_project(g, proj).intersection(grid_box), 1.0)]
    attr = attraction_grid(pois, landuse, cell, w, h, pop)

    out = OUT_ROOT / cfg.id
    out.mkdir(parents=True, exist_ok=True)
    write_grid(out / "grid.bin", pop, attr, cell)
    write_city_json(out / "city.json", cfg, proj, w, h, float(pop.sum()), _osm_date(pbf))
    write_geometry(out / "geometry.json", {"land": land, "water": water, "parks": parks,
                                           "districts": districts, "roads": roads})
    _log("Dünya katmanları üçgenleniyor...")
    world_layers = build_world_layers(land, water, parks, roads, districts, w * cell, h * cell,
                                      pop=pop, cell=cell, seed=zlib.crc32(cfg.id.encode("utf-8")))
    write_world(out / "world.bin", world_layers)
    _log("Toplu taşıma ağı...")
    write_network(out / "network.json",
                  build_network(pbf, cfg, proj, w * cell, h * cell, _cached_routes(pbf, cfg)))
    _log(f"Paket yazıldı: {out} (nüfus {pop.sum():,.0f}, ilçe {len(districts)}, yol {len(roads)})")
    return out
