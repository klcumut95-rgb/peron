"""WGS84 <-> yerel metre. Kutu merkezinde Transverse Mercator; kutunun projekte güneybatı zarfı (0,0)."""
from __future__ import annotations

import math

import numpy as np
from pyproj import Transformer


class LocalProjection:
    def __init__(self, bbox: tuple[float, float, float, float]):
        self.bbox = tuple(bbox)
        min_lon, min_lat, max_lon, max_lat = self.bbox
        lat0 = (min_lat + max_lat) / 2
        lon0 = (min_lon + max_lon) / 2
        self.proj_string = (f"+proj=tmerc +lat_0={lat0:.6f} +lon_0={lon0:.6f} +k=1 "
                            f"+x_0=0 +y_0=0 +datum=WGS84 +units=m +no_defs")
        self._fwd = Transformer.from_crs("EPSG:4326", self.proj_string, always_xy=True)
        self._inv = Transformer.from_crs(self.proj_string, "EPSG:4326", always_xy=True)
        # Kenarlar sıklaştırılarak projekte edilir: paraleller köşelerin arasında sarkar/şişer.
        x0, y0, x1, y1 = self._fwd.transform_bounds(min_lon, min_lat, max_lon, max_lat, densify_pts=101)
        self._ox, self._oy = x0, y0
        self.width_m = x1 - x0
        self.height_m = y1 - y0

    def to_local(self, lon, lat):
        x, y = self._fwd.transform(lon, lat)
        if isinstance(x, (list, tuple)):
            x, y = np.asarray(x), np.asarray(y)
        return x - self._ox, y - self._oy

    def to_wgs84(self, x, y):
        return self._inv.transform(np.asarray(x) + self._ox if not np.isscalar(x) else x + self._ox,
                                   np.asarray(y) + self._oy if not np.isscalar(y) else y + self._oy)

    @property
    def origin_wgs84(self) -> tuple[float, float]:
        lon, lat = self._inv.transform(self._ox, self._oy)
        return float(lon), float(lat)

    def grid_size(self, cell: float) -> tuple[int, int]:
        return math.ceil(self.width_m / cell), math.ceil(self.height_m / cell)
