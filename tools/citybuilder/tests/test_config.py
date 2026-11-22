import pytest

from citybuilder import config


def test_load_istanbul_config():
    c = config.load("istanbul")
    assert c.id == "istanbul"
    assert c.name_tr == "İstanbul"
    assert c.bbox == (28.50, 40.83, 29.45, 41.28)
    assert c.cell_size_m == 250
    assert c.simplify_m["coast"] == 10
    assert "primary" in c.road_classes


def test_unknown_city_raises():
    with pytest.raises(FileNotFoundError):
        config.load("atlantis")


def test_bad_bbox_raises(tmp_path):
    (tmp_path / "bad.toml").write_text(
        'id="bad"\nname_tr="x"\nname_en="x"\nbbox=[29,41,28,40]\ncell_size_m=250\n'
        'osm_url="u"\nghsl_url="u"\nsimplify_m={coast=1,water=1,park=1,district=1,road=1}\nroad_classes=[]\n',
        encoding="utf-8")
    with pytest.raises(ValueError):
        config.load("bad", cities_dir=tmp_path)


def test_all_cities_load_with_checks():
    for city in ("istanbul", "ankara", "izmir"):
        c = config.load(city)
        v = c.checks
        assert v["population"][0] < v["population"][1]
        assert v["land_ratio"][0] < v["land_ratio"][1]
        assert len(v["required_districts"]) >= 3
        assert all(len(p) == 4 for p in v["points"])
        assert v["buildings"][0] >= 1000
        assert "R" in c.ghsl_url and c.ghsl_url.endswith(".zip")


def test_ankara_has_no_sea_points():
    assert all(is_land for _, _, _, is_land in config.load("ankara").checks["points"])


BASE_TOML = ('id="x"\nname_tr="x"\nname_en="x"\nbbox=[28,40,29,41]\ncell_size_m=250\n'
             'osm_url="u"\nghsl_url="u"\nsimplify_m={coast=1,water=1,park=1,district=1,road=1}\nroad_classes=[]\n')


def test_config_network_rules(tmp_path):
    from citybuilder.transit import NetworkRules
    (tmp_path / "x.toml").write_text(
        BASE_TOML + '\n[network]\nexclude_refs=["T5"]\nrequired=["M2"]\n'
        '[network.rename]\nB1="Marmaray"\n[network.elevation]\nB1="Underground"\n'
        '[network.mode]\nF2="Funicular"\n[network.colour]\nB1="#1E90FF"\n', encoding="utf-8")
    n = config.load("x", cities_dir=tmp_path).network
    assert n.exclude_refs == ["T5"] and n.required == ["M2"] and n.include_refs == []
    assert n.rename == {"B1": "Marmaray"} and n.elevation == {"B1": "Underground"}
    assert n.mode == {"F2": "Funicular"} and n.colour == {"B1": "#1E90FF"}
    (tmp_path / "y.toml").write_text(BASE_TOML.replace('"x"', '"y"', 1), encoding="utf-8")
    assert config.load("y", cities_dir=tmp_path).network == NetworkRules()


def test_config_network_merge_and_station_rules(tmp_path):
    (tmp_path / "x.toml").write_text(
        BASE_TOML + '\n[network]\nmerge=[["Şişli","Mecidiyeköy"],["Alaybey"]]\nkeep_order=["T3"]\n'
        '[network.station_rename]\nMaltepe="Ankara Gar"\n[network.drop_stops]\n"İZBAN"=["Egekent 2"]\n',
        encoding="utf-8")
    n = config.load("x", cities_dir=tmp_path).network
    assert n.merge == [["Şişli", "Mecidiyeköy"], ["Alaybey"]] and n.keep_order == ["T3"]
    assert n.station_rename == {"Maltepe": "Ankara Gar"} and n.drop_stops == {"İZBAN": ["Egekent 2"]}
