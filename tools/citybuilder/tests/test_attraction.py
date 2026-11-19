import numpy as np
import pytest
from shapely import box
from shapely.geometry import Point

from citybuilder.attraction import attraction_grid, classify_poi

W, H, CELL = 4, 2, 250


def uniform_pop(v=1.0):
    return np.full((H, W), v)


def test_mall_outweighs_cafe():
    pois = [("mall", Point(100, 100)), ("cafe", Point(300, 100))]
    a = attraction_grid(pois, [], CELL, W, H, uniform_pop())
    assert a[0, 0] > a[0, 1]


def test_specific_before_wildcard():
    assert classify_poi({"shop": "mall"}) == "mall"
    assert classify_poi({"shop": "bakery"}) == "shop"
    assert classify_poi({"amenity": "bench"}) is None


def test_landuse_split_by_overlap():
    lu = [("commercial", box(150, 0, 350, 100))]   # 2 ha, yarısı hücre 0, yarısı hücre 1
    a = attraction_grid([], lu, CELL, W, H, uniform_pop())
    assert a[0, 0] == pytest.approx(a[0, 1])
    assert a[0, 0] > a[0, 2]


def test_sum_equals_population_sum():
    pop = np.arange(W * H, dtype=float).reshape(H, W)
    pois = [("office", Point(600, 300)), ("school", Point(900, 100))]
    a = attraction_grid(pois, [], CELL, W, H, pop)
    assert a.sum() == pytest.approx(pop.sum())


def test_all_zero_inputs_zero_output():
    a = attraction_grid([], [], CELL, W, H, np.zeros((H, W)))
    assert np.all(a == 0) and np.all(np.isfinite(a))


def test_poi_outside_grid_ignored():
    a = attraction_grid([("mall", Point(-50, 100))], [], CELL, W, H, uniform_pop())
    assert np.allclose(a, a[0, 0])   # yalnız taban terim → düz
