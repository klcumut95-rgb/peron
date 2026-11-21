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
        if (r.ref and r.ref in rules.exclude_refs) or (r.name and r.name in rules.exclude_refs):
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


def _norm_name(name: str) -> str:
    """Karşılaştırma için ad: Türkçe büyük/küçük ve ı/i farkı yok sayılır, noktalama boşluk olur."""
    t = name.replace("İ", "i").replace("I", "i").replace("ı", "i").lower()
    return " ".join("".join(ch if ch.isalnum() else " " for ch in t).split())


def _alias(a: str, b: str) -> bool:
    """Aynı yerin adı mı: normalize adlar eşit ya da biri ötekinin baştaki tam sözcükleri."""
    na, nb = _norm_name(a), _norm_name(b)
    if not na or not nb:
        return False
    short, long_ = sorted((na, nb), key=len)
    return long_ == short or long_.startswith(short + " ")


def merge_stations(lines: list[LineDraft], proj, merge_m: float = 250.0, near_m: float = 200.0,
                   alias_m: float = 400.0) -> tuple[list[dict], list[dict]]:
    """Aynı stop_area ya da aynı ad + <= merge_m olan durakları tek istasyon yapar; ardından farklı
    hatların yakın duraklarını aktarma istasyonunda birleştirir (bkz. near_m / alias_m)."""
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

    # Aktarma: farklı hatların durakları. Ad benzerse (Kadıköy~Kadiköy, Konak~Konak İskele) <= alias_m,
    # değilse <= near_m. En yakın çift önce; aynı hattın iki durağını tek istasyona indiren birleşme yapılmaz.
    lines_of: dict[int, set[int]] = {}
    for root in {find(i) for i in ids}:
        lines_of[root] = set()
    for li, ln in enumerate(lines):
        for s in ln.stops:
            lines_of[find(s.osm_id)].add(li)
    cand = []
    for a in range(len(ids)):
        for b in range(a + 1, len(ids)):
            ia, ib = ids[a], ids[b]
            d = math.dist(xy[ia], xy[ib])
            if d > alias_m:
                continue
            if d <= near_m or _alias(stops[ia].name, stops[ib].name):
                cand.append((d, a, b))
    for _, a, b in sorted(cand):
        ra, rb = find(ids[a]), find(ids[b])
        if ra == rb or lines_of[ra] & lines_of[rb]:
            continue
        parent[ra] = rb
        lines_of[rb] |= lines_of.pop(ra)

    station_of: dict[int, int] = {}   # küme kökü -> istasyon id (ilk görülme sırası)
    members: dict[int, list[int]] = {}
    for i in ids:
        sid = station_of.setdefault(find(i), len(station_of))
        members.setdefault(sid, []).append(i)
    stations = [{"id": sid, "name": stops[ms[0]].name,
                 "x": sum(xy[m][0] for m in ms) / len(ms),
                 "y": sum(xy[m][1] for m in ms) / len(ms)}
                for sid, ms in sorted(members.items())]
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
