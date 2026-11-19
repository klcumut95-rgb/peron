"""Cazibe (yolculuk çeken yerler) ağırlıkları ve ızgarası. Değerler ilk tahmindir; oyun testinde ayarlanır."""
from __future__ import annotations

import math

import numpy as np
from shapely import box

# tür -> (OSM anahtarı, değeri ya da "*", ağırlık). Özel değerler genel "*"dan önce eşleşir.
WEIGHTS: dict[str, tuple[str, str, float]] = {
    "mall": ("shop", "mall", 80),
    "university": ("amenity", "university", 60),
    "hospital": ("amenity", "hospital", 40),
    "office": ("office", "*", 15),
    "school": ("amenity", "school", 10),
    "attraction": ("tourism", "attraction", 15),
    "museum": ("tourism", "museum", 15),
    "marketplace": ("amenity", "marketplace", 10),
    "supermarket": ("shop", "supermarket", 5),
    "shop": ("shop", "*", 2),
    "restaurant": ("amenity", "restaurant", 2),
    "cafe": ("amenity", "cafe", 1),
}

LANDUSE_WEIGHT_PER_HA: dict[str, float] = {"commercial": 20, "retail": 20, "office": 30, "industrial": 8}


RESIDENTIAL_BASELINE = 0.2


def attraction_grid(pois, landuse, cell: float, w: int, h: int, population: np.ndarray) -> np.ndarray:
    """pois: [(tür, Point)], landuse: [(tür, Polygon)] — yerel metre. Çıktı (h, w), satır 0 = güney.
    Toplam cazibe toplam nüfusa ölçeklenir (talep modelinin ölçeği sabit kalsın)."""
    raw = np.zeros((h, w), dtype=np.float64)
    for kind, pt in pois:
        ix, iy = int(math.floor(pt.x / cell)), int(math.floor(pt.y / cell))
        if 0 <= ix < w and 0 <= iy < h:
            raw[iy, ix] += WEIGHTS[kind][2]
    for kind, poly in landuse:
        weight_per_m2 = LANDUSE_WEIGHT_PER_HA[kind] / 10_000.0
        minx, miny, maxx, maxy = poly.bounds
        for iy in range(max(0, int(miny // cell)), min(h, int(maxy // cell) + 1)):
            for ix in range(max(0, int(minx // cell)), min(w, int(maxx // cell) + 1)):
                part = poly.intersection(box(ix * cell, iy * cell, (ix + 1) * cell, (iy + 1) * cell)).area
                if part > 0:
                    raw[iy, ix] += part * weight_per_m2

    pop_sum = float(population.sum())
    if pop_sum <= 0:
        return np.zeros((h, w), dtype=np.float64)
    raw += RESIDENTIAL_BASELINE * population / population.mean()
    total = float(raw.sum())
    if total <= 0:
        return np.zeros((h, w), dtype=np.float64)
    return raw * (pop_sum / total)


def classify_poi(tags) -> str | None:
    """Etiketlerden POI türünü bulur; eşleşme yoksa None."""
    for kind, (key, value, _) in WEIGHTS.items():
        if value != "*" and tags.get(key) == value:
            return kind
    for kind, (key, value, _) in WEIGHTS.items():
        if value == "*" and tags.get(key) is not None:
            return kind
    return None
