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
