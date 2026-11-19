import numpy as np
from shapely import box
from shapely.geometry import Point, Polygon

from citybuilder.buildings import place_buildings

CELL = 250.0


def footprint(b):
    x, y, w, d, _, rot = b
    a = np.radians(rot)
    c, s = np.cos(a), np.sin(a)
    pts = [(-w / 2, -d / 2), (w / 2, -d / 2), (w / 2, d / 2), (-w / 2, d / 2)]
    return Polygon([(x + px * c - py * s, y + px * s + py * c) for px, py in pts])


def city(pop_value=8000.0, w=8, h=8):
    return np.full((h, w), pop_value)


def test_no_building_in_water():
    land = box(0, 0, 8 * CELL, 4 * CELL)                      # güney yarısı kara
    b = place_buildings(city(), CELL, land, None, seed=1)
    assert len(b) > 0
    assert all(land.contains(footprint(x)) for x in b)


def test_no_building_on_blocker():
    land = box(0, 0, 8 * CELL, 8 * CELL)
    blocker = box(0, 900, 8 * CELL, 1100)                     # yatay yol şeridi
    b = place_buildings(city(), CELL, land, blocker, seed=1)
    assert len(b) > 0
    assert not any(footprint(x).intersects(blocker) for x in b)


def test_denser_cells_taller():
    pop = np.zeros((8, 8))
    pop[:, :4] = 1000.0
    pop[:, 4:] = 20000.0
    b = place_buildings(pop, CELL, box(0, 0, 8 * CELL, 8 * CELL), None, seed=3)
    sparse = b[b[:, 0] < 4 * CELL][:, 4]
    dense = b[b[:, 0] >= 4 * CELL][:, 4]
    assert len(sparse) > 0 and dense.mean() > sparse.mean() * 1.5


def test_deterministic():
    land = box(0, 0, 8 * CELL, 8 * CELL)
    a = place_buildings(city(), CELL, land, None, seed=7)
    b = place_buildings(city(), CELL, land, None, seed=7)
    assert np.array_equal(a, b)
    assert not np.array_equal(a, place_buildings(city(), CELL, land, None, seed=8))


def test_cap_respected():
    pop = np.arange(64, dtype=float).reshape(8, 8) * 500 + 1000
    b = place_buildings(pop, CELL, box(0, 0, 8 * CELL, 8 * CELL), None, seed=1, max_count=50)
    assert len(b) == 50
    ix = (b[:, 0] // CELL).astype(int)
    iy = (b[:, 1] // CELL).astype(int)
    assert pop[iy, ix].min() >= np.sort(pop.ravel())[-20]    # en yoğun hücreler kalır


def test_empty_population_no_buildings():
    b = place_buildings(np.zeros((8, 8)), CELL, box(0, 0, 8 * CELL, 8 * CELL), None, seed=1)
    assert b.shape == (0, 6)


def test_footprint_and_height_ranges():
    b = place_buildings(city(), CELL, box(0, 0, 8 * CELL, 8 * CELL), None, seed=2)
    assert b[:, 2].min() >= 28 and b[:, 2].max() <= 60
    assert b[:, 3].min() >= 28 and b[:, 3].max() <= 60
    assert b[:, 4].min() >= 9 * 0.8 and b[:, 4].max() <= 79 * 1.2
    assert b.dtype == np.float32
