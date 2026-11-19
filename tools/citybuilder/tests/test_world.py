import struct

import numpy as np
import pytest
from shapely import box
from shapely.geometry import LineString, Point, Polygon

from citybuilder.world import (LAYER_ORDER, MESH, RINGS, INSTANCES, BITMASK, landmask, read_world,
                               ribbons, triangulate, write_world)


def tri_areas(verts, idx):
    t = verts[idx.reshape(-1, 3)].astype(np.float64)
    a, b, c = t[:, 0], t[:, 1], t[:, 2]
    return 0.5 * ((b[:, 0] - a[:, 0]) * (c[:, 1] - a[:, 1]) - (b[:, 1] - a[:, 1]) * (c[:, 0] - a[:, 0]))


def test_triangulate_square_area():
    v, i = triangulate(box(0, 0, 100, 100))
    areas = tri_areas(v, i)
    assert areas.sum() == pytest.approx(10_000, abs=0.01)
    assert np.all(areas > 0)                       # hepsi CCW
    assert v.dtype == np.float32 and i.dtype == np.int32


def test_triangulate_hole_respected():
    poly = Polygon([(0, 0), (100, 0), (100, 100), (0, 100)], [[(40, 40), (60, 40), (60, 60), (40, 60)]])
    v, i = triangulate(poly)
    assert tri_areas(v, i).sum() == pytest.approx(10_000 - 400, abs=0.01)
    for tri in v[i.reshape(-1, 3)]:
        assert not Polygon(tri).contains(Point(50, 50))


def test_triangulate_concave():
    l_shape = Polygon([(0, 0), (100, 0), (100, 30), (30, 30), (30, 100), (0, 100)])
    v, i = triangulate(l_shape)
    assert tri_areas(v, i).sum() == pytest.approx(l_shape.area, abs=0.01)


def test_triangulate_multipolygon_and_empty():
    v, i = triangulate(box(0, 0, 10, 10).union(box(20, 0, 30, 10)))
    assert tri_areas(v, i).sum() == pytest.approx(200, abs=0.01)
    v, i = triangulate(Polygon())
    assert len(v) == 0 and len(i) == 0


def test_ribbons_width():
    r = ribbons([LineString([(0, 0), (1000, 0)])], 20)
    assert r.area == pytest.approx(20_000, rel=0.01)


def test_landmask_bits():
    mask = landmask(box(0, 50, 100, 100), 100, 100, 10)
    assert mask.shape == (10, 10)
    assert mask[5:].all() and not mask[:5].any()   # satır 0 = güney


def sample_layers():
    v, i = triangulate(box(0, 0, 10, 10))
    rings = [np.array([[0, 0], [10, 0], [10, 10]], np.float32)]
    bld = np.array([[1, 2, 30, 40, 12, 90], [5, 6, 28, 28, 50, 0]], np.float32)
    mask = np.zeros((2, 4), bool)
    mask[0, 1] = mask[1, 3] = True
    return [
        ("land", MESH, (v, i)),
        ("coast_rings", RINGS, rings),
        ("buildings", INSTANCES, bld),
        ("landmask", BITMASK, (50.0, mask)),
    ]


def test_world_roundtrip(tmp_path):
    write_world(tmp_path / "w.bin", sample_layers())
    d = read_world(tmp_path / "w.bin")
    v, i = d["land"]
    assert tri_areas(v, i).sum() == pytest.approx(100)
    assert np.array_equal(d["coast_rings"][0], sample_layers()[1][2][0])
    assert np.array_equal(d["buildings"], sample_layers()[2][2])
    cell, mask = d["landmask"]
    assert cell == 50.0 and np.array_equal(mask, sample_layers()[3][2][1])


def test_world_header(tmp_path):
    write_world(tmp_path / "w.bin", sample_layers())
    raw = (tmp_path / "w.bin").read_bytes()
    assert raw[:4] == b"PRNW"
    assert struct.unpack("<ii", raw[4:12]) == (1, 4)
    assert raw[12] == MESH and raw[13] == 4 and raw[14:18] == b"land"
    assert LAYER_ORDER == ["land", "water", "parks", "roads_major", "roads_minor", "district_borders",
                           "coast_rings", "buildings", "landmask"]


def test_world_mask_bit_order(tmp_path):
    write_world(tmp_path / "w.bin", [sample_layers()[3]])
    raw = (tmp_path / "w.bin").read_bytes()
    # başlık 12 + kind 1 + idLen 1 + "landmask" 8 + cell 4 + w 4 + h 4 = 34; bitler: i=1 ve i=7 → 0b10000010
    assert raw[34] == 0b10000010


def test_world_deterministic(tmp_path):
    write_world(tmp_path / "a.bin", sample_layers())
    write_world(tmp_path / "b.bin", sample_layers())
    assert (tmp_path / "a.bin").read_bytes() == (tmp_path / "b.bin").read_bytes()


def test_coast_rings_land_on_left():
    from citybuilder.world import coast_rings
    # Saat yönünde verilmiş dış halka + delik: çıktıda dış CCW, delik CW olmalı (kara hep solda)
    poly = Polygon([(0, 0), (0, 100), (100, 100), (100, 0)], [[(40, 40), (60, 40), (60, 60), (40, 60)]])
    rings = coast_rings(poly)

    def signed(r):
        x, y = r[:, 0], r[:, 1]
        return 0.5 * np.sum(x * np.roll(y, -1) - np.roll(x, -1) * y)

    assert signed(rings[0]) > 0 and signed(rings[1]) < 0
