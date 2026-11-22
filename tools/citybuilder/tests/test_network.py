import dataclasses
from pathlib import Path

import pytest

from citybuilder import config
from citybuilder.build import build_network
from citybuilder.projection import LocalProjection
from citybuilder.transit import NetworkRules

FIXTURES = Path(__file__).parent / "fixtures"
BBOX = (28.9, 40.9, 29.1, 41.1)
RULES = dict(rename={"B1": "Marmaray", "34": "Metrobüs", "34AS": "Metrobüs"},
             elevation={"B1": "Underground", "34": "Viaduct", "34AS": "Viaduct"})


def _run(rules, fixture="network.osm"):
    cfg = dataclasses.replace(config.load("istanbul"), bbox=BBOX, network=rules)
    proj = LocalProjection(BBOX)
    return build_network(FIXTURES / fixture, cfg, proj, proj.width_m, proj.height_m)


def test_required_lines_missing_fails():
    with pytest.raises(ValueError, match="Kayıp Hat"):
        _run(NetworkRules(required=["M2", "Kayıp Hat"], **RULES))


def test_build_network_schema_rules_and_defaults():
    net = _run(NetworkRules(required=["M2", "Marmaray", "Metrobüs"], **RULES))
    assert net["version"] == 1
    lines = {l["name"]: l for l in net["lines"]}
    assert sorted(lines) == ["M2", "Marmaray", "Metrobüs"]   # 34 + 34AS tek hat
    m2, mr, mb = lines["M2"], lines["Marmaray"], lines["Metrobüs"]
    assert (m2["mode"], m2["elevation"], m2["colour"], m2["headway_min"]) == ("Metro", "Underground", "#00A650", 5.0)
    assert (mr["mode"], mr["elevation"], mr["headway_min"]) == ("CommuterRail", "Underground", 15.0)
    assert (mb["mode"], mb["elevation"], mb["headway_min"]) == ("Metrobus", "Viaduct", 3.0)
    assert len(m2["stops"]) == 3 and len(mb["stops"]) == 2   # kutu dışındaki durak kırpıldı
    ids = [s["id"] for s in net["stations"]]
    assert ids == list(range(len(ids)))
    assert all(set(l["stops"]) <= set(ids) for l in net["lines"])
    assert all(l["colour"].startswith("#") for l in net["lines"])


def test_line_collapsed_by_station_merge_is_dropped():
    # routes.osm: M9'un iki durağı aynı stop_area'da → tek istasyon → hat düşer
    net = _run(NetworkRules(), fixture="routes.osm")
    assert net["lines"] == [] and net["stations"] == []


def test_colour_normalised_to_hex():
    from citybuilder.build import normalise_colour
    assert normalise_colour("#00a650", "Metro") == "#00A650"
    assert normalise_colour("#0a5", "Metro") == "#00AA55"
    assert normalise_colour("blue", "Metro") == "#0000FF"
    assert normalise_colour("", "Ferry") == normalise_colour(None, "Ferry")
    assert normalise_colour("not-a-colour", "Tram").startswith("#")


def test_zigzag_reordered_and_warnings():
    from citybuilder.build import line_warnings
    net = _run(NetworkRules(), fixture="zigzag.osm")
    t1 = next(l for l in net["lines"] if l["name"] == "T1")
    names = [net["stations"][i]["name"] for i in t1["stops"]]
    assert names == ["A", "B", "C", "D", "E", "F"]            # sona kaymış C yerine döndü
    assert line_warnings(net) == []
    kept = _run(NetworkRules(keep_order=["T1"]), fixture="zigzag.osm")
    k1 = next(l for l in kept["lines"] if l["name"] == "T1")
    assert [kept["stations"][i]["name"] for i in k1["stops"]][-1] == "C"
    warns = line_warnings(kept)
    assert len(warns) == 1 and warns[0].startswith("T1:")
    dropped = _run(NetworkRules(drop_stops={"T1": ["C"]}), fixture="zigzag.osm")
    d1 = next(l for l in dropped["lines"] if l["name"] == "T1")
    assert len(d1["stops"]) == 5


def test_ferry_lines_named_by_ends_and_deduplicated():
    net = _run(NetworkRules(), fixture="ferry2.osm")
    ferries = sorted((l["name"], len(l["stops"])) for l in net["lines"] if l["mode"] == "Ferry")
    assert ferries == [("Eminönü–Üsküdar", 2), ("Konak–Bostanlı", 3)]


def test_ferry_direction_pairs_and_partial_variants_merge():
    from citybuilder.transit import Route, Stop
    k, kr, e = Stop(1, "Kadıköy", 29.02, 40.99), Stop(2, "Karaköy", 28.975, 41.022), Stop(3, "Eminönü", 28.972, 41.017)
    kn, b, a = Stop(4, "Kınalıada", 29.05, 40.91), Stop(5, "Burgazada", 29.07, 40.88), Stop(6, "Adalar", 29.09, 40.87)
    bbox = (28.9, 40.85, 29.1, 41.1)

    def fr(rel, name, stops, ref="", colour=None):
        return Route(rel, "ferry", ref, name, "", colour, None, None, stops)

    routes = [fr(1, "Kadıköy - Karaköy - Eminönü", [k, kr, e]),
              fr(2, "Kadıköy - Eminönü - Karaköy", [k, e, kr]),              # aynı sefer, öbür yön
              fr(3, "Bostancı - Kınalıada", [b, kn]),                        # iskelesi eksik üye listesi
              fr(4, "Kabataş - Kadıköy - Büyükada", [k, kn, b, a], ref="Kabataş Adalar", colour="#123456"),
              fr(5, "Büyükada - Kadıköy - Kabataş", [a, b, kn, k], ref="Adalar Kabataş")]
    cfg = dataclasses.replace(config.load("istanbul"), bbox=bbox, network=NetworkRules())
    proj = LocalProjection(bbox)
    net = build_network(None, cfg, proj, proj.width_m, proj.height_m, routes=routes)
    name = {s["id"]: s["name"] for s in net["stations"]}
    ferries = sorted(tuple(sorted(name[i] for i in l["stops"])) for l in net["lines"])
    assert ferries == [("Adalar", "Burgazada", "Kadıköy", "Kınalıada"), ("Eminönü", "Kadıköy", "Karaköy")]
    adalar = next(l for l in net["lines"] if len(l["stops"]) == 4)
    assert adalar["colour"] == "#123456"                             # renksiz kalan, düşen yönden alır
