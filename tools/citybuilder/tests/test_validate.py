import numpy as np
from shapely import box
from shapely.geometry import MultiPolygon

from citybuilder import config
from citybuilder.package import write_city_json, write_geometry, write_grid
from citybuilder.projection import LocalProjection
from citybuilder.validate import check
from citybuilder.world import build_world_layers, write_world

REQUIRED = ["Kadıköy", "Beşiktaş", "Fatih", "Üsküdar", "Şişli", "Bakırköy"]


def make_package(tmp_path, total_pop=15_000_000, bosphorus_is_land=False):
    cfg = config.load("istanbul")
    proj = LocalProjection(cfg.bbox)
    w, h = proj.grid_size(cfg.cell_size_m)
    gx, gy = w * cfg.cell_size_m, h * cfg.cell_size_m

    def local_box(lon0, lat0, lon1, lat1):
        x0, y0 = proj.to_local(lon0, lat0)
        x1, y1 = proj.to_local(lon1, lat1)
        return box(x0, y0, x1, y1)

    land = box(0, 0, gx, gy).difference(local_box(28.4, 40.80, 29.6, 40.95))      # Marmara şeridi su
    if not bosphorus_is_land:
        land = land.difference(local_box(29.000, 41.00, 29.070, 41.30))           # Boğaz şeridi su
    land = land.union(local_box(29.10, 40.85, 29.14, 40.875))                     # Büyükada
    land = MultiPolygon(list(getattr(land, "geoms", [land])))

    pop = np.zeros((h, w))
    fx, fy = proj.to_local(28.95, 41.015)                                          # Fatih: en yoğun hücre
    pop[int(fy // cfg.cell_size_m), int(fx // cfg.cell_size_m)] = total_pop * 0.5
    pop[int(fy // cfg.cell_size_m) + 2, int(fx // cfg.cell_size_m) + 2] = total_pop * 0.5
    attr = pop.copy()

    names = REQUIRED + [f"İlçe {i}" for i in range(25 - len(REQUIRED))]
    districts = [(n, MultiPolygon([box(i * 10, 0, i * 10 + 5, 5)])) for i, n in enumerate(names)]
    out = tmp_path / "istanbul"
    out.mkdir()
    write_grid(out / "grid.bin", pop, attr, cfg.cell_size_m)
    write_city_json(out / "city.json", cfg, proj, w, h, pop.sum(), "2026-11-18")
    write_geometry(out / "geometry.json", {"land": land, "water": [], "parks": [],
                                           "districts": districts, "roads": []})
    write_world(out / "world.bin", build_world_layers(land, [], [], [], districts, gx, gy, pop=pop, cell=cfg.cell_size_m))
    return out


def synthetic_checks():
    # Sentetik pakette nüfus iki hücrede: bina alt sınırı 1.
    return dict(config.load("istanbul").checks, buildings=[1, 60_000])


def test_valid_package_passes(tmp_path):
    assert check(make_package(tmp_path), synthetic_checks()) == []


def test_low_population_fails(tmp_path):
    errors = check(make_package(tmp_path, total_pop=5_000_000))
    assert any("nüfus" in e.lower() for e in errors)


def test_bosphorus_as_land_fails(tmp_path):
    errors = check(make_package(tmp_path, bosphorus_is_land=True))
    assert any("Boğaz" in e for e in errors)


def test_missing_district_fails(tmp_path):
    pkg = make_package(tmp_path)
    text = (pkg / "geometry.json").read_text(encoding="utf-8").replace("Kadıköy", "Kadikoy")
    (pkg / "geometry.json").write_text(text, encoding="utf-8")
    assert any("Kadıköy" in e for e in check(pkg))


def test_checks_come_from_city_config(tmp_path):
    # Aynı paket, İstanbul'un kurallarıyla geçer; eşikleri değiştirilmiş kurallarla nüfus hatası verir.
    pkg = make_package(tmp_path)
    checks = dict(config.load("istanbul").checks, population=[1, 2])
    assert any("nüfus" in e.lower() for e in check(pkg, checks))


def test_missing_world_fails(tmp_path):
    pkg = make_package(tmp_path)
    (pkg / "world.bin").unlink()
    assert any("world.bin" in e for e in check(pkg))


def test_world_land_mismatch_fails(tmp_path):
    pkg = make_package(tmp_path)
    write_world(pkg / "world.bin", build_world_layers(box(0, 0, 1000, 1000), [], [], [], [], 1000, 1000))
    assert any("world.bin" in e and "kara" in e for e in check(pkg))


def test_building_in_water_fails(tmp_path):
    pkg = make_package(tmp_path)
    layers = build_world_layers(box(0, 0, 1, 1), [], [], [], [], 1, 1)   # yalnız biçim için
    from citybuilder.world import read_world, INSTANCES, MESH, RINGS, BITMASK
    world = read_world(pkg / "world.bin")
    kinds = {lid: kind for lid, kind, _ in layers}
    world["buildings"] = np.array([[100, 100, 30, 30, 20, 0]], np.float32)   # güneybatı köşesi: Marmara
    write_world(pkg / "world.bin", [(lid, kinds[lid], world[lid]) for lid, _, _ in layers])
    assert any("bina" in e.lower() for e in check(pkg))


def test_building_count_range_from_config(tmp_path):
    pkg = make_package(tmp_path)
    checks = dict(config.load("istanbul").checks, buildings=[5, 10])
    assert any("bina" in e.lower() for e in check(pkg, checks))
