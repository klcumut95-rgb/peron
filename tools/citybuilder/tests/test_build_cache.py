from citybuilder import build, config


def test_cache_key_tracks_extraction_code(tmp_path, monkeypatch):
    pbf = tmp_path / "t.pbf"
    pbf.write_bytes(b"x")
    cfg = config.load("istanbul")
    k1 = build.cache_key(pbf, cfg)
    monkeypatch.setattr(build, "_extract_source_digest", lambda: "baska")
    assert build.cache_key(pbf, cfg) != k1


def test_corrupt_cache_is_a_miss(tmp_path, monkeypatch):
    monkeypatch.setattr(build, "WORK_DIR", tmp_path)
    pbf = tmp_path / "t.pbf"
    pbf.write_bytes(b"x")
    cfg = config.load("istanbul")
    (tmp_path / f"{cfg.id}-layers-{build.cache_key(pbf, cfg)}.pkl").write_bytes(b"bozuk")
    monkeypatch.setattr(build, "extract", lambda *a: "yeniden-ayiklandi")
    assert build._cached_extract(pbf, cfg) == "yeniden-ayiklandi"


def test_routes_cache_key_covers_everything_extract_imports_from_transit():
    # extract_routes transit.py'den ne kullanıyorsa (ör. is_metrobus_text süzgeci) anahtara girmeli
    import ast
    import inspect
    from citybuilder import osm_extract
    tree = ast.parse(inspect.getsource(osm_extract))
    used = {a.name for n in ast.walk(tree) if isinstance(n, ast.ImportFrom) and n.module == "transit"
            for a in n.names}
    assert used == {o.__name__ for o in build._ROUTES_EXTRACT_DEPS}


def test_routes_cache_key_tracks_metrobus_filter(tmp_path, monkeypatch):
    pbf = tmp_path / "t.pbf"
    pbf.write_bytes(b"x")
    cfg = config.load("istanbul")
    k1 = build._routes_cache_key(pbf, cfg)
    deps = tuple(o for o in build._ROUTES_EXTRACT_DEPS if o.__name__ != "is_metrobus_text")
    monkeypatch.setattr(build, "_ROUTES_EXTRACT_DEPS", deps)
    assert build._routes_cache_key(pbf, cfg) != k1
