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


def test_select_exclude_by_relation_id():
    # ref'siz ve adsız rota yalnız ilişki kimliğiyle dışlanabilir
    s = [st(1, "A"), st(2, "B")]
    routes = [rt(326181, "ferry", "", stops=s), rt(2, "ferry", "", stops=s)]
    assert [r.rel_id for r in select(routes, NetworkRules(exclude_refs=["rel:326181"]))] == [2]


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


def test_feeder_bus_named_after_metrobus_stop_is_not_metrobus():
    s = [st(1, "A"), st(2, "B")]
    routes = [rt(1, "bus", "11", name="11 Altunizade Metrobüs → Yenidoğan", network="İETT", stops=s),
              rt(2, "bus", "34", name="34 Avcılar → Zincirlikuyu", network="Metrobus", stops=s),
              rt(3, "bus", "", name="Metrobüs (Istanbul)", network="", stops=s)]
    assert [r.rel_id for r in select(routes, NetworkRules())] == [2, 3]


def test_rules_match_relation_name_when_ref_empty():
    s = [st(1, "A"), st(2, "B")]
    routes = [rt(1, "ferry", "", name="Eminönü - Kadıköy Vapuru", stops=s),
              rt(2, "tram", "", name="Cevizli-Üsküdar", stops=s)]
    rules = NetworkRules(exclude_refs=["Cevizli-Üsküdar"], rename={"Eminönü - Kadıköy Vapuru": "Eminönü–Kadıköy"},
                         colour={"Eminönü - Kadıköy Vapuru": "#123456"})
    drafts = merge_variants(select(routes, rules), rules)
    assert [(d.name, d.colour) for d in drafts] == [("Eminönü–Kadıköy", "#123456")]


def test_extract_routes_accepts_station_and_terminal_roles():
    p = Path(__file__).parent / "fixtures" / "routes3.osm"
    got = {r.rel_id: [s.name for s in r.stops] for r in extract_routes(p, (28.9, 40.9, 29.1, 41.1))}
    assert got == {400: ["Karaköy", "Beyoğlu"], 401: ["Bosna Bulvarı", "Ümraniye"]}


def _ln(key, mode, stops):
    from citybuilder.transit import LineDraft
    return LineDraft(key, key, mode, "Surface", "", None, stops)


def _station_of(stations, out, line_idx, stop_idx):
    return out[line_idx]["stops"][stop_idx]


def test_merge_stations_near_transfer_different_names():
    proj = LocalProjection((29.0, 41.0, 29.1, 41.1))
    d = 0.0012   # ~100 m boylam
    m6 = [st(1, "Boğaziçi Üniversitesi/Hisarüstü", 29.05, 41.05), st(2, "Levent", 29.07, 41.05)]
    f4 = [st(3, "Rumeli Hisarüstü", 29.05 + d, 41.05), st(4, "Aşiyan", 29.05 + d, 41.03)]
    far = [st(5, "Uzak Ad", 29.07 + 3 * d, 41.05), st(6, "Öte", 29.09, 41.07)]   # Levent'e ~300 m
    stations, out = merge_stations([_ln("M6", "Metro", m6), _ln("F4", "Funicular", f4),
                                    _ln("T9", "Tram", far)], proj)
    assert out[0]["stops"][0] == out[1]["stops"][0]          # 100 m, farklı ad → aktarma
    assert out[2]["stops"][0] != out[0]["stops"][1]          # 300 m, farklı ad → ayrı
    s = next(s for s in stations if s["id"] == out[0]["stops"][0])
    assert s["name"] == "Boğaziçi Üniversitesi/Hisarüstü"   # ilk hattın adı


def test_merge_stations_alias_names_up_to_400m():
    proj = LocalProjection((29.0, 41.0, 29.1, 41.1))
    d = 0.0036   # ~300 m boylam
    m4 = [st(1, "Kadıköy", 29.05, 41.05), st(2, "Ayrılık Çeşmesi", 29.06, 41.04)]
    ferry = [st(3, "Kadiköy", 29.05 + d, 41.05), st(4, "Beşiktaş", 29.05, 41.08)]
    m1 = [st(5, "Konak", 29.02, 41.02), st(6, "Çankaya", 29.02, 41.03)]
    t2 = [st(7, "Konak İskele", 29.02 + d, 41.02), st(8, "Gazi", 29.03, 41.01)]
    m11 = [st(9, "Gayrettepe", 29.08, 41.06), st(10, "Kağıthane", 29.08, 41.07)]
    m2 = [st(11, "Gayrettepe", 29.08 + d, 41.06), st(12, "Levent", 29.08, 41.08)]
    _, out = merge_stations([_ln("M4", "Metro", m4), _ln("V", "Ferry", ferry), _ln("M1", "Metro", m1),
                             _ln("T2", "Tram", t2), _ln("M11", "Metro", m11), _ln("M2", "Metro", m2)], proj)
    assert out[0]["stops"][0] == out[1]["stops"][0]   # Kadıköy ~ Kadiköy
    assert out[2]["stops"][0] == out[3]["stops"][0]   # Konak ~ Konak İskele
    assert out[4]["stops"][0] == out[5]["stops"][0]   # aynı ad, 300 m


def test_merge_stations_never_merges_two_stops_of_same_line():
    proj = LocalProjection((29.0, 41.0, 29.1, 41.1))
    d = 0.0008   # ~67 m
    m4 = [st(1, "Kadıköy", 29.05, 41.05), st(2, "Ayrılık Çeşmesi", 29.07, 41.04)]
    t3 = [st(3, "Kadıköy - İDO- Metro", 29.05 + d / 2, 41.05), st(4, "İskele Cami", 29.05 - d, 41.05),
          st(5, "Moda", 29.04, 41.03)]
    _, out = merge_stations([_ln("M4", "Metro", m4), _ln("T3", "Tram", t3)], proj)
    assert out[1]["stops"][0] == out[0]["stops"][0]
    assert len(out[1]["stops"]) == 3 and len(set(out[1]["stops"])) == 3


def test_extract_ferry_without_stop_members_snaps_way_chain_to_terminals():
    p = Path(__file__).parent / "fixtures" / "ferry.osm"
    got = {r.rel_id: [s.name for s in r.stops] for r in extract_routes(p, (28.9, 40.9, 29.1, 41.1))}
    assert got[500] == ["Konak", "Karşıyaka", "Bostanlı"]   # ara nokta (iskele yok) atıldı, ters yol düzeldi
    assert got[501] == ["Kabataş İskelesi", "Kadıköy İskelesi"]   # tek stop üyesi → platformlar


def test_reorder_stops_fixes_misplaced_and_reversed_stops():
    from citybuilder.transit import reorder_stops
    proj = LocalProjection((29.0, 41.0, 29.1, 41.1))
    line = [st(i, f"S{i}", 29.01 + 0.008 * i, 41.05 + 0.0005 * (i % 2)) for i in range(10)]
    # T1 gibi: S3 sona kaymış; S6-S7 ters
    bad = line[:3] + line[4:6] + [line[7], line[6]] + line[8:] + [line[3]]
    got = [s.name for s in reorder_stops(bad, proj)]
    assert got in ([s.name for s in line], [s.name for s in reversed(line)])
    # baş/son korunur yönü: ilk durak hâlâ uçta
    assert got[0] == "S0"


def test_merge_stations_rule_groups_and_names():
    proj = LocalProjection((29.0, 41.0, 29.1, 41.1))
    d = 0.0085   # ~700 m
    m2 = [st(1, "Şişli", 29.05, 41.05), st(2, "Osmanbey", 29.05, 41.04)]
    m7 = [st(3, "Mecidiyeköy", 29.05 + d, 41.05), st(4, "Çağlayan", 29.07, 41.06)]
    izb = [st(5, "Atasanayi", 29.02, 41.02), st(6, "Yenişehir", 29.03, 41.03)]
    t3 = [st(7, "Ata Sanayi", 29.02 + d, 41.02), st(8, "Evka", 29.01, 41.01)]
    m1 = [st(9, "Sıhhiye", 29.0315, 41.0300), st(10, "Kızılay", 29.04, 41.02)]
    lines = [_ln("B", "CommuterRail", izb), _ln("M2", "Metro", m2), _ln("M7", "Metro", m7),
             _ln("T3", "Tram", t3), _ln("M1", "Metro", m1)]
    stations, out = merge_stations(lines, proj, groups=[["Şişli", "Mecidiyeköy"], ["Atasanayi"]],
                                   rename={"Şişli": "Şişli-Mecidiyeköy"})
    name = {s["id"]: s["name"] for s in stations}
    assert out[1]["stops"][0] == out[2]["stops"][0]                 # grup kuralı, 700 m
    assert name[out[1]["stops"][0]] == "Şişli-Mecidiyeköy"          # istasyon adı kuralı
    assert out[0]["stops"][0] == out[3]["stops"][0]                 # Atasanayi ~ Ata Sanayi (boşluksuz eş ad)
    assert out[0]["stops"][1] == out[4]["stops"][0]                 # Yenişehir+Sıhhiye ~125 m
    assert name[out[4]["stops"][0]] == "Sıhhiye"                    # Metro adı banliyöye üstün


def test_merge_stations_position_prefers_land_stops_over_piers():
    # Aktarma istasyonu iskele + kara durağından oluşuyorsa konum kara durağınınki (iskele suda kalabilir)
    proj = LocalProjection((29.0, 41.0, 29.1, 41.1))
    d = 0.0012   # ~100 m boylam
    m4 = [st(1, "Kadıköy", 29.05, 41.05), st(2, "Ayrılık Çeşmesi", 29.06, 41.04)]
    ferry = [st(3, "Kadıköy İskele", 29.05 + d, 41.05), st(4, "Beşiktaş", 29.05, 41.08)]
    stations, out = merge_stations([_ln("M4", "Metro", m4), _ln("V", "Ferry", ferry)], proj)
    s = next(s for s in stations if s["id"] == out[0]["stops"][0])
    x, y = proj.to_local(29.05, 41.05)
    assert out[1]["stops"][0] == s["id"]
    assert abs(s["x"] - x) < 0.01 and abs(s["y"] - y) < 0.01


def test_merge_stations_rule_group_beats_near_heuristic():
    # T4 Şehitlik Metrobüs Edirnekapı'ya 130 m (yakınlık sezgisi), T4 Edirnekapı ~450 m: grup kuralı önce
    # uygulanır, T4 iki ardışık "Edirnekapı" göstermez
    proj = LocalProjection((29.0, 41.0, 29.1, 41.1))
    mb = [st(1, "Edirnekapı", 29.05, 41.05), st(2, "Vatan", 29.05, 41.06)]
    t4 = [st(3, "Şehitlik", 29.05 - 0.00155, 41.05), st(4, "Edirnekapı", 29.05 + 0.00536, 41.05),
          st(5, "Topkapı", 29.07, 41.05)]
    lines = [_ln("Metrobüs", "Metrobus", mb), _ln("T4", "Tram", t4)]
    stations, out = merge_stations(lines, proj, groups=[["Edirnekapı"]])
    name = {s["id"]: s["name"] for s in stations}
    assert out[1]["stops"][1] == out[0]["stops"][0]
    assert [name[i] for i in out[1]["stops"]] == ["Şehitlik", "Edirnekapı", "Topkapı"]
    _, plain = merge_stations(lines, proj)                         # kural yoksa sezgi Şehitlik'i birleştirir
    assert plain[1]["stops"][0] == plain[0]["stops"][0]


def test_merge_stations_rule_group_collapses_same_line_piers():
    # Adalar vapurunda 90 m arayla "Heybeliada" ve "Heybeliada - Büyükada": grup kuralı tek iskele yapar
    proj = LocalProjection((29.0, 41.0, 29.1, 41.1))
    far = [st(1, "Kınalıada", 29.02, 41.02), st(2, "Heybeliada", 29.05, 41.05),
           st(3, "Heybeliada - Büyükada", 29.05 + 0.00107, 41.05), st(4, "Adalar", 29.07, 41.04)]
    lines = [_ln("V", "Ferry", far)]
    _, out = merge_stations(lines, proj, groups=[["Heybeliada", "Heybeliada - Büyükada"]])
    assert len(out[0]["stops"]) == 3
    _, plain = merge_stations(lines, proj)
    assert len(plain[0]["stops"]) == 4                              # kural yoksa aynı hattın durakları ayrı
    apart = [far[0], far[1], st(3, "Heybeliada - Büyükada", 29.05 + 0.004, 41.05), far[3]]   # ~340 m
    _, out2 = merge_stations([_ln("V", "Ferry", apart)], proj, groups=[["Heybeliada", "Heybeliada - Büyükada"]])
    assert len(out2[0]["stops"]) == 4                               # aynı hatta yalnız <= merge_m
