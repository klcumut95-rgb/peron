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
