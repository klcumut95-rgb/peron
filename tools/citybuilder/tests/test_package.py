import json
import struct

import numpy as np
from shapely import box
from shapely.geometry import LineString, MultiPolygon

from citybuilder import config
from citybuilder.package import read_grid, write_city_json, write_geometry, write_grid
from citybuilder.projection import LocalProjection


def tiny():
    pop = np.array([[1, 2, 3], [4, 5, 6]], dtype=float)
    attr = np.array([[6, 5, 4], [3, 2, 1]], dtype=float)
    return pop, attr


def test_grid_roundtrip(tmp_path):
    pop, attr = tiny()
    write_grid(tmp_path / "g.bin", pop, attr, 250)
    p2, a2, cell = read_grid(tmp_path / "g.bin")
    assert np.array_equal(p2, pop) and np.array_equal(a2, attr) and cell == 250


def test_grid_header_bytes(tmp_path):
    pop, attr = tiny()
    write_grid(tmp_path / "g.bin", pop, attr, 250)
    raw = (tmp_path / "g.bin").read_bytes()
    assert raw[:4] == b"PRNG"
    assert struct.unpack("<iiif", raw[4:20]) == (1, 3, 2, 250.0)
    assert len(raw) == 20 + 8 * 6
    # indeks y*width + x: (x=2, y=1) → 6
    assert struct.unpack("<f", raw[20 + 4 * 5:20 + 4 * 6])[0] == 6.0


def test_city_json_deterministic(tmp_path):
    cfg = config.load("istanbul")
    proj = LocalProjection(cfg.bbox)
    write_city_json(tmp_path / "a.json", cfg, proj, 10, 5, 123.4, "2026-11-18")
    write_city_json(tmp_path / "b.json", cfg, proj, 10, 5, 123.4, "2026-11-18")
    a, b = (tmp_path / "a.json").read_bytes(), (tmp_path / "b.json").read_bytes()
    assert a == b and b"\r\n" not in a
    d = json.loads(a)
    assert d["schema"] == 1 and d["name"]["tr"] == "İstanbul" and d["width"] == 10
    assert any("OpenStreetMap" in s for s in d["attribution"])
    assert any("GHSL" in s for s in d["attribution"])
    assert any("creativecommons.org/licenses/by/4.0" in s for s in d["attribution"])


def layers():
    return {
        "land": MultiPolygon([box(0, 0, 100.04, 50)]),
        "water": [box(10, 10, 20, 20)],
        "parks": [],
        "districts": [("Şile", MultiPolygon([box(0, 0, 5, 5)])), ("Üsküdar", MultiPolygon([box(5, 5, 9, 9)]))],
        "roads": [("primary", LineString([(0.123, 0.456), (10, 10)]))],
    }


def test_district_names_utf8(tmp_path):
    write_geometry(tmp_path / "g.json", layers())
    raw = (tmp_path / "g.json").read_bytes()
    assert "Üsküdar".encode("utf-8") in raw and "Şile".encode("utf-8") in raw
    assert b"\\u" not in raw
    names = [d["name"] for d in json.loads(raw)["districts"]]
    assert names == sorted(names)


def test_geometry_coordinates_rounded(tmp_path):
    write_geometry(tmp_path / "g.json", layers())
    d = json.loads((tmp_path / "g.json").read_text(encoding="utf-8"))
    assert d["schema"] == 1
    assert d["roads"][0] == {"class": "primary", "points": [[0.1, 0.5], [10.0, 10.0]]}
    xs = [pt[0] for pt in d["land"][0][0]]
    assert 100.0 in xs


def test_write_network_roundtrip(tmp_path):
    from citybuilder.package import write_network
    net = {"version": 1,
           "stations": [{"id": 0, "name": "Yenikapı", "x": 12345.64, "y": 7890.11},
                        {"id": 1, "name": "Üsküdar", "x": 1.0, "y": 2.0}],
           "lines": [{"name": "M2", "mode": "Metro", "elevation": "Underground", "colour": "#00A650",
                      "headway_min": 5.0, "stops": [0, 1]}]}
    write_network(tmp_path / "network.json", net)
    raw = (tmp_path / "network.json").read_bytes()
    assert "Üsküdar".encode("utf-8") in raw and b"\\u" not in raw and b"\r\n" not in raw
    d = json.loads(raw)
    assert d["version"] == 1
    assert set(d["stations"][0]) == {"id", "name", "x", "y"}
    assert d["stations"][0]["name"] == "Yenikapı" and d["stations"][0]["x"] == 12345.6
    ln = d["lines"][0]
    assert set(ln) == {"name", "mode", "elevation", "colour", "headway_min", "stops"}
    assert ln["mode"] == "Metro" and ln["elevation"] == "Underground" and ln["headway_min"] == 5.0
    assert ln["stops"] == [0, 1]
