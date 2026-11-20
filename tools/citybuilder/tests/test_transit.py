from pathlib import Path

from citybuilder.projection import LocalProjection
from citybuilder.transit import (NetworkRules, Route, Stop, clip, merge_stations,
                                 merge_variants, select)
from citybuilder.osm_extract import extract_routes


def st(i, name, lon=29.0, lat=41.0, area=None):
    return Stop(i, name, lon, lat, area)


def rt(rel_id, route, ref="", name="", network="", stops=(), colour=None, service=None, interval=None):
    return Route(rel_id, route, ref, name, network, colour, interval, service, list(stops))


def test_select_maps_modes_and_drops_intercity():
    s = [st(1, "A"), st(2, "B")]
    routes = [
        rt(1, "subway", "M2", stops=s), rt(2, "light_rail", "T1", stops=s), rt(3, "tram", "T4", stops=s),
        rt(4, "train", "B1", stops=s), rt(5, "train", "YHT", service="high_speed", stops=s),
        rt(6, "train", "IC", service="long_distance", stops=s),
        rt(7, "bus", "34", network="İETT Metrobüs", stops=s), rt(8, "bus", "11", network="İETT", stops=s),
        rt(9, "funicular", "F1", stops=s), rt(10, "ferry", "V1", stops=s),
        rt(11, "aerialway", "TF1", stops=s),
    ]
    got = {r.rel_id for r in select(routes, NetworkRules())}
    assert got == {1, 2, 3, 4, 7, 9, 10}
    drafts = {d.key: d.mode for d in merge_variants(select(routes, NetworkRules()), NetworkRules())}
    assert sorted(drafts.values()) == sorted(
        ["Metro", "Metro", "Tram", "CommuterRail", "Metrobus", "Funicular", "Ferry"])


def test_select_exclude_and_include():
    s = [st(1, "A"), st(2, "B")]
    routes = [rt(1, "subway", "M1", stops=s), rt(2, "subway", "M2", stops=s)]
    assert [r.ref for r in select(routes, NetworkRules(exclude_refs=["M1"]))] == ["M2"]
    assert [r.ref for r in select(routes, NetworkRules(include_refs=["M1"]))] == ["M1"]


def test_merge_variants_direction_pair_one_line():
    a, b, c = st(1, "A"), st(2, "B"), st(3, "C")
    routes = [rt(1, "subway", "M2", stops=[a, b, c]), rt(2, "subway", "M2", stops=[c, b, a])]
    lines = merge_variants(routes, NetworkRules())
    assert len(lines) == 1 and len(lines[0].stops) == 3
    assert lines[0].mode == "Metro" and lines[0].elevation == "Underground"


def test_merge_variants_longest_wins():
    five = [st(i, f"S{i}") for i in range(5)]
    three = [st(i, f"S{i}") for i in range(3)]
    routes = [rt(1, "bus", "34", network="Metrobüs", stops=three),
              rt(2, "bus", "34", network="Metrobüs", stops=five)]
    lines = merge_variants(routes, NetworkRules())
    assert len(lines) == 1 and len(lines[0].stops) == 5
    assert lines[0].elevation == "Surface"


def test_rules_rename_colour_elevation():
    s = [st(1, "A"), st(2, "B")]
    routes = [rt(1, "subway", "M2", name="M2: A => B", colour="#00a651", stops=s),
              rt(2, "tram", "T1", name="T1", colour="#ff0000", stops=s),
              rt(3, "tram", "T4", name="T4", stops=s)]
    rules = NetworkRules(rename={"M2": "Yenikapı-Hacıosman"}, colour={"T1": "#123456"},
                         elevation={"M2": "Viaduct"})
    by = {d.key.split(":")[-1]: d for d in merge_variants(routes, rules)}
    assert by["M2"].name == "Yenikapı-Hacıosman" and by["M2"].elevation == "Viaduct"
    assert by["M2"].colour == "#00a651"        # kural yok -> OSM rengi
    assert by["T1"].colour == "#123456"        # kural OSM'yi ezer
    assert by["T4"].colour == ""               # ikisi de yok
    assert by["T4"].elevation == "Surface"


def test_clip_drops_outside_and_short():
    proj = LocalProjection((29.0, 41.0, 29.1, 41.1))
    from citybuilder.transit import LineDraft
    inside = [st(i, f"I{i}", 29.01 + 0.01 * i, 41.05) for i in range(3)]
    out = [st(10, "Out", 30.0, 41.05), st(11, "Out2", 28.0, 41.05)]
    long_line = LineDraft("a", "a", "Metro", "Underground", "", None, [out[0]] + inside + [out[1]])
    short = LineDraft("b", "b", "Metro", "Underground", "", None, [out[0], inside[0]])
    res = clip([long_line, short], proj, proj.width_m, proj.height_m)
    assert [l.key for l in res] == ["a"]
    assert [s.osm_id for s in res[0].stops] == [0, 1, 2]


def test_merge_stations_shares_transfer():
    proj = LocalProjection((29.0, 41.0, 29.1, 41.1))
    from citybuilder.transit import LineDraft
    # ~120 m ayrı (0.0014 derece boylam ~ 117 m)
    m2 = [st(1, "Yenikapı", 29.0500, 41.05), st(2, "Vezneciler", 29.0600, 41.05)]
    mar = [st(3, "Yenikapı", 29.0514, 41.05), st(4, "Sirkeci", 29.0400, 41.05),
           st(5, "Başka", 29.0514, 41.0501)]
    lines = [LineDraft("m2", "M2", "Metro", "Underground", "#0a0", 3.0, m2),
             LineDraft("mar", "Marmaray", "CommuterRail", "Surface", "", None, mar)]
    stations, out = merge_stations(lines, proj)
    assert len(stations) == 4
    assert out[0]["stops"][0] == out[1]["stops"][0]
    assert out[1]["stops"][2] != out[1]["stops"][0]     # farklı ad, 120 m -> ayrı
    assert out[0]["name"] == "M2" and out[0]["interval_min"] == 3.0
    s0 = next(s for s in stations if s["id"] == out[0]["stops"][0])
    assert s0["name"] == "Yenikapı" and 0 < s0["x"] < proj.width_m


def test_merge_stations_by_stop_area_and_consecutive_dedupe():
    proj = LocalProjection((29.0, 41.0, 29.1, 41.1))
    from citybuilder.transit import LineDraft
    stops = [st(1, "A", 29.05, 41.05, area=7), st(2, "A2", 29.07, 41.05, area=7),
             st(3, "B", 29.09, 41.05)]
    stations, out = merge_stations([LineDraft("k", "K", "Tram", "Surface", "", None, stops)], proj)
    assert len(stations) == 2 and len(out[0]["stops"]) == 2


def test_extract_routes_xml():
    p = Path(__file__).parent / "fixtures" / "routes.osm"
    routes = extract_routes(p, (28.9, 40.9, 29.1, 41.1))
    assert [r.rel_id for r in routes] == [100]          # 101 metrobüs değil
    r = routes[0]
    assert (r.route, r.ref, r.colour, r.interval_min) == ("subway", "M9", "#ff0000", 5.0)
    assert [s.name for s in r.stops] == ["A", "B"]      # platform+stop tek, bbox dışı yok
    assert r.stops[0].stop_area == 102


def test_extract_routes_stops_first_then_platforms():
    p = Path(__file__).parent / "fixtures" / "routes2.osm"
    r = next(r for r in extract_routes(p, (28.9, 40.9, 29.1, 41.1)) if r.rel_id == 200)
    assert [s.name for s in r.stops] == ["A", "B", "C"]


def test_extract_routes_node_and_way_same_id_stay_distinct():
    p = Path(__file__).parent / "fixtures" / "routes2.osm"
    r = next(r for r in extract_routes(p, (28.9, 40.9, 29.1, 41.1)) if r.rel_id == 201)
    assert len(r.stops) == 2 and r.stops[0].osm_id != r.stops[1].osm_id
    proj = LocalProjection((28.9, 40.9, 29.1, 41.1))
    from citybuilder.transit import LineDraft
    stations, _ = merge_stations([LineDraft("t", "T1", "Tram", "Surface", "", None, r.stops)], proj)
    assert len(stations) == 2
