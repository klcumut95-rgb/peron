from pathlib import Path

from citybuilder.osm_extract import extract

FIXTURE = Path(__file__).parent / "fixtures" / "mini.osm"
BBOX = (29.0, 41.0, 29.1, 41.1)
ROADS = ("motorway", "trunk", "primary", "secondary")


def run():
    return extract(FIXTURE, BBOX, ROADS)


def test_coast_extracted():
    layers = run()
    assert len(layers.coast) == 1
    assert list(layers.coast[0].coords)[0] == (29.0, 41.05)


def test_water_and_park():
    layers = run()
    assert len(layers.water) == 1 and layers.water[0].area > 0
    assert len(layers.parks) == 1


def test_district_name_and_area():
    layers = run()
    assert [name for name, _ in layers.districts] == ["Üsküdar"]
    assert layers.districts[0][1].area > 0


def test_roads_filtered_and_links_folded():
    layers = run()
    assert [cls for cls, _ in layers.roads] == ["primary", "primary"]


def test_pois_typed():
    layers = run()
    assert sorted(kind for kind, _ in layers.pois) == ["cafe", "mall"]


def test_outside_bbox_dropped():
    layers = run()
    assert all(p.bounds[0] >= 28.9 for p in layers.parks)


def test_output_sorted_deterministic():
    a, b = run(), run()
    assert [g.wkt for g in a.coast] == [g.wkt for g in b.coast]
    assert [(k, g.wkt) for k, g in a.pois] == [(k, g.wkt) for k, g in b.pois]
    assert [(k, g.wkt) for k, g in a.roads] == [(k, g.wkt) for k, g in b.roads]
