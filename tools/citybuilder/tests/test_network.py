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
