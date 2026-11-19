import pytest
from shapely import box
from shapely.geometry import LineString, Point

from citybuilder.land import build_land

BOX = box(0, 0, 1000, 1000)


def ring(x0, y0, x1, y1, ccw=True):
    pts = [(x0, y0), (x1, y0), (x1, y1), (x0, y1), (x0, y0)]
    return LineString(pts if ccw else list(reversed(pts)))


def test_straight_coast_land_on_left():
    land = build_land([LineString([(0, 500), (1000, 500)])], BOX)
    assert land.area == pytest.approx(500_000, abs=1)
    assert land.contains(Point(500, 750))
    assert not land.contains(Point(500, 250))
    assert land.is_valid


def test_reversed_coast_flips_side():
    land = build_land([LineString([(1000, 500), (0, 500)])], BOX)
    assert land.area == pytest.approx(500_000, abs=1)
    assert land.contains(Point(500, 250))
    assert land.is_valid


def test_coast_split_into_pieces_is_merged():
    land = build_land([LineString([(0, 500), (400, 500)]), LineString([(400, 500), (1000, 500)])], BOX)
    assert land.area == pytest.approx(500_000, abs=1)


def test_coast_extending_beyond_box_is_clipped():
    land = build_land([LineString([(-200, 500), (1300, 500)])], BOX)
    assert land.area == pytest.approx(500_000, abs=1)


def test_island_ring_ccw_is_land():
    land = build_land([ring(400, 400, 600, 600, ccw=True)], BOX)
    assert land.area == pytest.approx(40_000, abs=1)
    assert land.contains(Point(500, 500))
    assert land.is_valid


def test_island_beside_open_coast():
    coast = LineString([(0, 500), (1000, 500)])
    land = build_land([coast, ring(400, 100, 600, 300, ccw=True)], BOX)
    assert land.area == pytest.approx(540_000, abs=1)
    assert land.contains(Point(500, 200))
    assert not land.contains(Point(100, 100))


def test_coast_crossing_box_twice():
    # Boğaz benzeri: batı kıyısı kuzeye (kara solda = batı), doğu kıyısı güneye (kara solda = doğu)
    west = LineString([(450, 0), (450, 1000)])
    east = LineString([(550, 1000), (550, 0)])
    land = build_land([west, east], BOX)
    assert land.area == pytest.approx(900_000, abs=1)
    assert len(getattr(land, "geoms", [land])) == 2
    assert not land.contains(Point(500, 500))
    assert land.contains(Point(100, 500)) and land.contains(Point(900, 500))
    assert land.is_valid


def test_no_coast_all_land():
    land = build_land([], BOX)
    assert land.area == pytest.approx(1_000_000, abs=1)
