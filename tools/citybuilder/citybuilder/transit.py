"""OSM toplu taşıma rotalarını oyun hatlarına çevirir: tür eşleme, varyant birleştirme, kırpma, istasyon birleştirme.
Hepsi saf fonksiyondur; OSM okuma osm_extract.extract_routes'tadır. Tür/yükseklik dizeleri C# enum adlarıdır."""
from __future__ import annotations

import math
from dataclasses import dataclass, field


@dataclass
class Stop:
    osm_id: int
    name: str
    lon: float
    lat: float
    stop_area: int | None = None


@dataclass
class Route:
    rel_id: int
    route: str
    ref: str
    name: str
    network: str
    colour: str | None
    interval_min: float | None
    service: str | None
    stops: list[Stop] = field(default_factory=list)


@dataclass
class NetworkRules:
    """Şehir toml'unun [network] bölümü. Hepsi boş olabilir."""
    include_refs: list[str] = field(default_factory=list)
    exclude_refs: list[str] = field(default_factory=list)
    rename: dict[str, str] = field(default_factory=dict)
    mode: dict[str, str] = field(default_factory=dict)
    elevation: dict[str, str] = field(default_factory=dict)
    colour: dict[str, str] = field(default_factory=dict)
    required: list[str] = field(default_factory=list)
    merge: list[list[str]] = field(default_factory=list)          # aynı istasyon sayılacak ad grupları
    station_rename: dict[str, str] = field(default_factory=dict)  # birleşik istasyonun adı → görünen ad
    keep_order: list[str] = field(default_factory=list)           # durak sırası düzeltilmeyecek hatlar
    drop_stops: dict[str, list[str]] = field(default_factory=dict)  # hat adı → atılacak durak adları


@dataclass
class LineDraft:
    key: str
    name: str
    mode: str
    elevation: str
    colour: str
    interval_min: float | None
    stops: list[Stop]


_MODE_BY_ROUTE = {"subway": "Metro", "light_rail": "Metro", "tram": "Tram", "train": "CommuterRail",
                  "funicular": "Funicular", "ferry": "Ferry"}
_INTERCITY = {"high_speed", "long_distance"}
_UNDERGROUND_MODES = {"Metro", "Funicular"}


def is_metrobus_text(*texts: str) -> bool:
    """Ad/ağ metninde "metrob" geçiyor mu (büyük/küçük harf, Türkçe İ/I duyarsız)."""
    text = " ".join(texts).replace("İ", "i").replace("I", "ı").lower()
    return "metrob" in text


def _rule(table: dict[str, str], r: Route) -> str | None:
    """Düzeltme listesi anahtarı önce ref, ref eşleşmezse ilişki adıdır (ref'siz rotalar için)."""
    if r.ref and r.ref in table:
        return table[r.ref]
    return table.get(r.name) if r.name else None


def _is_metrobus(r: Route) -> bool:
    """Metrobüs ağı: ağ etiketi ya da adın başı "Metrobüs". Adında yalnız bir Metrobüs durağı geçen
    besleme otobüsleri (ör. "11 Altunizade Metrobüs → Yenidoğan") alınmaz."""
    return is_metrobus_text(r.network) or is_metrobus_text(r.name.split(" ", 1)[0])


def route_mode(r: Route, rules: NetworkRules) -> str | None:
    """Rotanın oyun türü; oyuna girmeyecekse None."""
    forced = _rule(rules.mode, r)
    if forced:
        return forced
    if r.route == "train":
        return None if r.service in _INTERCITY else "CommuterRail"
    if r.route == "bus":
        return "Metrobus" if _is_metrobus(r) else None
    return _MODE_BY_ROUTE.get(r.route)


def select(routes: list[Route], rules: NetworkRules) -> list[Route]:
    out = []
    for r in routes:
        if ((r.ref and r.ref in rules.exclude_refs) or (r.name and r.name in rules.exclude_refs)
                or f"rel:{r.rel_id}" in rules.exclude_refs):   # ref'siz, adsız rota: ilişki kimliği
            continue
        if rules.include_refs and r.ref not in rules.include_refs and r.name not in rules.include_refs:
            continue
        if route_mode(r, rules) is None:
            continue
        out.append(r)
    return out


def merge_variants(routes: list[Route], rules: NetworkRules) -> list[LineDraft]:
    """Aynı (tür, ref|ad) grubunu tek hat yapar; en çok duraklı varyant temel alınır."""
    groups: dict[str, list[Route]] = {}
    for r in routes:
        mode = route_mode(r, rules)
        if mode is None:
            continue
        groups.setdefault(f"{mode}:{r.ref or r.name}", []).append(r)
    lines = []
    for key, rs in groups.items():
        base = max(rs, key=lambda r: len(r.stops))   # eşitlikte ilk
        mode = key.split(":", 1)[0]
        lines.append(LineDraft(
            key=key,
            name=_rule(rules.rename, base) or base.ref or base.name,
            mode=mode,
            elevation=_rule(rules.elevation, base) or ("Underground" if mode in _UNDERGROUND_MODES else "Surface"),
            colour=_rule(rules.colour, base) or base.colour or "",
            interval_min=base.interval_min,
            stops=list(base.stops)))
    return lines


def clip(lines: list[LineDraft], proj, w_m: float, h_m: float) -> list[LineDraft]:
    """Harita dışındaki durakları atar; <2 durak kalan hat düşer."""
    out = []
    for ln in lines:
        kept = []
        for s in ln.stops:
            x, y = proj.to_local(s.lon, s.lat)
            if 0 <= x <= w_m and 0 <= y <= h_m:
                kept.append(s)
        if len(kept) >= 2:
            out.append(LineDraft(ln.key, ln.name, ln.mode, ln.elevation, ln.colour, ln.interval_min, kept))
    return out


def _path_len(pts) -> float:
    return sum(math.dist(a, b) for a, b in zip(pts, pts[1:]))


def reorder_stops(stops: list[Stop], proj, min_gain_m: float = 1.0) -> list[Stop]:
    """OSM üye sırası bozuk olabilir (ör. İstanbul T1'de Zeytinburnu sonda). Yol uzunluğunu kısaltan
    2-opt (parça ters çevirme) ve or-opt (tek durak taşıma) adımları, kazanç kalmayana dek uygulanır.
    Doğrusal hatlarda en kısa yol gerçek sıradır; ilk durak uçta kalacak biçimde yön korunur."""
    n = len(stops)
    if n < 4:
        return list(stops)
    pts = [proj.to_local(s.lon, s.lat) for s in stops]
    order = list(range(n))

    def length(o):
        return _path_len([pts[i] for i in o])

    best = length(order)
    improved = True
    guard = 0
    while improved and guard < 200:
        improved = False
        guard += 1
        for i in range(n - 1):                      # 2-opt: order[i..j] ters
            for j in range(i + 1, n):
                cand = order[:i] + order[i:j + 1][::-1] + order[j + 1:]
                L = length(cand)
                if L < best - min_gain_m:
                    order, best, improved = cand, L, True
        for i in range(n):                          # or-opt: tek durağı başka yere taşı
            rest = order[:i] + order[i + 1:]
            for j in range(n):
                cand = rest[:j] + [order[i]] + rest[j:]
                L = length(cand)
                if L < best - min_gain_m:
                    order, best, improved = cand, L, True
                    break
            if improved:
                break
    if order.index(0) > (n - 1) / 2:              # OSM yönü korunur: ilk durak baş yarıda
        order.reverse()
    return [stops[i] for i in order]


def _norm_name(name: str) -> str:
    """Karşılaştırma için ad: Türkçe büyük/küçük ve ı/i farkı yok sayılır, noktalama boşluk olur."""
    t = name.replace("İ", "i").replace("I", "i").replace("ı", "i").lower()
    return " ".join("".join(ch if ch.isalnum() else " " for ch in t).split())


def _alias(a: str, b: str) -> bool:
    """Aynı yerin adı mı: normalize adlar eşit (boşluk farkı dahil: Ata Sanayi~Atasanayi) ya da biri
    ötekinin baştaki tam sözcükleri (Konak~Konak İskele)."""
    na, nb = _norm_name(a), _norm_name(b)
    if not na or not nb:
        return False
    if na.replace(" ", "") == nb.replace(" ", ""):
        return True
    short, long_ = sorted((na, nb), key=len)
    return long_.startswith(short + " ")


# İstasyon adı: birleşen duraklardan en "ağır" türün adı (Sıhhiye > Yenişehir)
_NAME_PRIORITY = {"Metro": 0, "CommuterRail": 1, "Metrobus": 2, "Tram": 3, "Funicular": 4, "Ferry": 5}


def merge_stations(lines: list[LineDraft], proj, merge_m: float = 250.0, near_m: float = 200.0,
                   alias_m: float = 400.0, groups=(), group_m: float = 2000.0,
                   rename: dict[str, str] | None = None) -> tuple[list[dict], list[dict]]:
    """Aynı stop_area ya da aynı ad + <= merge_m olan durakları tek istasyon yapar; ardından
    düzeltme listesi grupları (`[network] merge`: aynı yerin adları) <= group_m içinde birleşir; ardından
    farklı hatların yakın duraklarını aktarma istasyonunda birleştirir (bkz. near_m / alias_m).
    Aynı hattın iki durağı tek istasyona yalnız stop_area / aynı ad ya da düzeltme grubu (<= merge_m) ile iner.
    İstasyon adı: en öncelikli türün durağı, eşitlikte en sık ad; `rename` bu adı değiştirir."""
    stops: dict[int, Stop] = {}
    for ln in lines:
        for s in ln.stops:
            stops.setdefault(s.osm_id, s)
    ids = list(stops)
    xy = {i: proj.to_local(stops[i].lon, stops[i].lat) for i in ids}
    parent = {i: i for i in ids}

    def find(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i

    for a in range(len(ids)):
        for b in range(a + 1, len(ids)):
            sa, sb = stops[ids[a]], stops[ids[b]]
            same_area = sa.stop_area is not None and sa.stop_area == sb.stop_area
            close_same_name = (sa.name and sa.name == sb.name and
                               math.dist(xy[ids[a]], xy[ids[b]]) <= merge_m)
            if same_area or close_same_name:
                parent[find(ids[a])] = find(ids[b])

    lines_of: dict[int, set[int]] = {find(i): set() for i in ids}
    for li, ln in enumerate(lines):
        for s in ln.stops:
            lines_of[find(s.osm_id)].add(li)

    def union_pairs(cand, same_line_m: float = -1.0):
        for d, a, b in sorted(cand):
            ra, rb = find(ids[a]), find(ids[b])
            if ra == rb or (lines_of[ra] & lines_of[rb] and d > same_line_m):
                continue
            parent[ra] = rb
            lines_of[rb] |= lines_of.pop(ra)

    # Düzeltme listesi: aynı yerin farklı adları (ya da uzak düşmüş aynı ad). Sezgilerden önce: açık kural
    # kazanır (ör. T4 Edirnekapı, yakındaki Şehitlik'ten önce Metrobüs Edirnekapı ile birleşir). Aynı yerin
    # adları olduğundan aynı hattın <= merge_m iki durağı da tek istasyona iner (ör. 90 m arayla iki iskele).
    for group in groups:
        norms = {_norm_name(g).replace(" ", "") for g in group}
        mem = [k for k, i in enumerate(ids) if _norm_name(stops[i].name).replace(" ", "") in norms]
        cand = [(math.dist(xy[ids[a]], xy[ids[b]]), a, b)
                for x, a in enumerate(mem) for b in mem[x + 1:]
                if math.dist(xy[ids[a]], xy[ids[b]]) <= group_m]
        union_pairs(cand, same_line_m=merge_m)

    # Aktarma: farklı hatların durakları. Ad benzerse <= alias_m, değilse <= near_m. En yakın çift önce.
    cand = []
    for a in range(len(ids)):
        for b in range(a + 1, len(ids)):
            ia, ib = ids[a], ids[b]
            d = math.dist(xy[ia], xy[ib])
            if d > alias_m:
                continue
            if d <= near_m or _alias(stops[ia].name, stops[ib].name):
                cand.append((d, a, b))
    union_pairs(cand)

    prio: dict[int, int] = {}      # durak → kullanan hatların en öncelikli türü
    uses: dict[int, int] = {}      # durak → kaç hat kullanıyor
    on_land: set[int] = set()      # vapur dışı bir hatta geçen duraklar
    for ln in lines:
        for s in {s.osm_id for s in ln.stops}:
            prio[s] = min(prio.get(s, 99), _NAME_PRIORITY.get(ln.mode, 9))
            uses[s] = uses.get(s, 0) + 1
            if ln.mode != "Ferry":
                on_land.add(s)

    station_of: dict[int, int] = {}   # küme kökü -> istasyon id (ilk görülme sırası)
    members: dict[int, list[int]] = {}
    for i in ids:
        sid = station_of.setdefault(find(i), len(station_of))
        members.setdefault(sid, []).append(i)
    rename = rename or {}
    stations = []
    for sid, ms in sorted(members.items()):
        named = [m for m in ms if stops[m].name] or ms
        count: dict[str, int] = {}
        for m in named:
            count[stops[m].name] = count.get(stops[m].name, 0) + uses.get(m, 1)
        top = min(named, key=lambda m: (prio.get(m, 99), -count[stops[m].name], ms.index(m)))
        name = stops[top].name
        # konum: kara duraklarının ortası (iskele suda olabilir; iskele kara istasyonunun kıyısına iner)
        at = [m for m in ms if m in on_land] or ms
        stations.append({"id": sid, "name": rename.get(name, name),
                         "x": sum(xy[m][0] for m in at) / len(at),
                         "y": sum(xy[m][1] for m in at) / len(at)})
    out = []
    for ln in lines:
        seq: list[int] = []
        for s in ln.stops:
            sid = station_of[find(s.osm_id)]
            if not seq or seq[-1] != sid:
                seq.append(sid)
        out.append({"name": ln.name, "mode": ln.mode, "elevation": ln.elevation,
                    "colour": ln.colour, "interval_min": ln.interval_min, "stops": seq})
    return stations, out
