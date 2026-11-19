"""Uçtan uca şehir paketi üretimi: indir → ayıkla → projekte et → kara/katmanlar → ızgaralar → yaz."""
from __future__ import annotations

import datetime as dt
import hashlib
import importlib.metadata
import pickle
import time
import zlib
from pathlib import Path

import numpy as np
import osmium
import shapely
from shapely import box
from shapely.geometry import LineString, MultiPolygon, Point, Polygon

from . import config, download
from .attraction import attraction_grid
from .land import build_land
from .osm_extract import OsmLayers, extract
from .package import write_city_json, write_geometry, write_grid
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
    _log(f"Paket yazıldı: {out} (nüfus {pop.sum():,.0f}, ilçe {len(districts)}, yol {len(roads)})")
    return out
