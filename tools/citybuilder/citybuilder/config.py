"""Şehir yapılandırması: cities/<id>.toml dosyasını okur."""
from __future__ import annotations

import tomllib
from dataclasses import dataclass
from pathlib import Path

CITIES_DIR = Path(__file__).resolve().parent.parent / "cities"


@dataclass(frozen=True)
class CityConfig:
    id: str
    name_tr: str
    name_en: str
    bbox: tuple[float, float, float, float]   # min_lon, min_lat, max_lon, max_lat
    cell_size_m: float
    osm_url: str
    ghsl_url: str
    simplify_m: dict
    road_classes: tuple[str, ...]
    checks: dict   # [validate]: population, land_ratio, min_districts, required_districts, points


def load(city_id: str, cities_dir: Path = CITIES_DIR) -> CityConfig:
    path = Path(cities_dir) / f"{city_id}.toml"
    if not path.is_file():
        raise FileNotFoundError(f"Şehir yapılandırması yok: {path}")
    with path.open("rb") as f:
        d = tomllib.load(f)
    bbox = tuple(float(v) for v in d["bbox"])
    if len(bbox) != 4 or bbox[0] >= bbox[2] or bbox[1] >= bbox[3]:
        raise ValueError(f"Geçersiz bbox: {bbox}")
    return CityConfig(
        id=d["id"], name_tr=d["name_tr"], name_en=d["name_en"], bbox=bbox,
        cell_size_m=float(d["cell_size_m"]), osm_url=d["osm_url"], ghsl_url=d["ghsl_url"],
        simplify_m=dict(d["simplify_m"]), road_classes=tuple(d["road_classes"]),
        checks=_checks(d.get("validate", {})),
    )


def _checks(v: dict) -> dict:
    return {
        "population": tuple(v.get("population", (1, float("inf")))),
        "land_ratio": tuple(v.get("land_ratio", (0.0, 1.0))),
        "min_districts": int(v.get("min_districts", 1)),
        "buildings": tuple(v.get("buildings", (0, 60_000))),
        "required_districts": list(v.get("required_districts", [])),
        "points": [(str(n), float(lon), float(lat), bool(land)) for n, lon, lat, land in v.get("points", [])],
    }
