"""Cazibe (yolculuk çeken yerler) ağırlıkları ve ızgarası. Değerler ilk tahmindir; oyun testinde ayarlanır."""
from __future__ import annotations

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


def classify_poi(tags) -> str | None:
    """Etiketlerden POI türünü bulur; eşleşme yoksa None."""
    for kind, (key, value, _) in WEIGHTS.items():
        if value != "*" and tags.get(key) == value:
            return kind
    for kind, (key, value, _) in WEIGHTS.items():
        if value == "*" and tags.get(key) is not None:
            return kind
    return None
