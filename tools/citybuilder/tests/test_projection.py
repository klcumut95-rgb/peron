import random

import numpy as np
import pytest
from pyproj import Geod

from citybuilder.config import load
from citybuilder.projection import LocalProjection

BBOX = (28.50, 40.83, 29.45, 41.28)


def test_roundtrip_under_1mm():
    p = LocalProjection(BBOX)
    rng = random.Random(1)
    for _ in range(100):
        lon = rng.uniform(BBOX[0], BBOX[2])
        lat = rng.uniform(BBOX[1], BBOX[3])
        x, y = p.to_local(lon, lat)
        lon2, lat2 = p.to_wgs84(x, y)
        assert abs(lon2 - lon) < 1e-8 and abs(lat2 - lat) < 1e-8


def _edge_points(n=200):
    lo, la = np.linspace(BBOX[0], BBOX[2], n), np.linspace(BBOX[1], BBOX[3], n)
    lons = np.concatenate([lo, lo, np.full(n, BBOX[0]), np.full(n, BBOX[2])])
    lats = np.concatenate([np.full(n, BBOX[1]), np.full(n, BBOX[3]), la, la])
    return lons, lats


def test_whole_bbox_inside_local_envelope():
    # Güney paraleli orta meridyende köşelerin altına sarkar; zarf yalnız köşelerden kurulursa kesilir.
    p = LocalProjection(BBOX)
    x, y = p.to_local(*_edge_points())
    assert x.min() == pytest.approx(0, abs=1.0) and y.min() == pytest.approx(0, abs=1.0)
    assert x.min() >= -1e-6 and y.min() >= -1e-6
    assert x.max() <= p.width_m + 1e-6 and y.max() <= p.height_m + 1e-6


def test_accepts_numpy_arrays():
    p = LocalProjection(BBOX)
    x, y = p.to_local(np.array([28.6, 29.0]), np.array([40.9, 41.1]))
    assert x.shape == (2,) and y.shape == (2,)


def test_distance_matches_geodesic():
    p = LocalProjection(BBOX)
    a, b = (28.9770, 41.0150), (29.0230, 40.9920)   # Sirkeci, Kadıköy iskelesi
    ax, ay = p.to_local(*a)
    bx, by = p.to_local(*b)
    local = ((ax - bx) ** 2 + (ay - by) ** 2) ** 0.5
    _, _, geodesic = Geod(ellps="WGS84").inv(a[0], a[1], b[0], b[1])
    assert abs(local - geodesic) / geodesic < 0.001


def test_istanbul_grid_size():
    w, h = LocalProjection(BBOX).grid_size(250)
    assert 320 <= w <= 330
    assert 198 <= h <= 204


def test_proj_string_is_tmerc():
    assert "+proj=tmerc" in LocalProjection(BBOX).proj_string
