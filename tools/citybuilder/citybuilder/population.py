"""GHSL nüfus rasterını oyun ızgarasına aktarır.

Her piksel SUPERSAMPLE x SUPERSAMPLE alt noktaya bölünür; her alt nokta piksel değerinin eşit payını
taşır ve düştüğü hücreye eklenir. Böylece ~70x90 m'lik pikseller 250 m'lik hücrelere düzgün dağılır
(merkez ataması hücre başına 3-4 sütun / 2-3 satır alıp 2 kata varan çizgilenme yaratıyordu).
Alt noktaların yerel koordinatları piksel köşelerinin projeksiyonundan çift doğrusal enterpolasyonla bulunur.
"""
from __future__ import annotations

from pathlib import Path

import numpy as np
import rasterio
from rasterio.windows import Window, from_bounds

from .projection import LocalProjection

SUPERSAMPLE = 8


def _grid_bounds_wgs84(proj: LocalProjection, cell: float, w: int, h: int):
    n = 101
    xs, ys = np.linspace(0, w * cell, n), np.linspace(0, h * cell, n)
    bx = np.concatenate([xs, xs, np.zeros(n), np.full(n, w * cell)])
    by = np.concatenate([np.zeros(n), np.full(n, h * cell), ys, ys])
    lon, lat = proj.to_wgs84(bx, by)
    return float(np.min(lon)), float(np.min(lat)), float(np.max(lon)), float(np.max(lat))


def rasterize_population(tif_path: Path, proj: LocalProjection, cell: float, w: int, h: int) -> np.ndarray:
    with rasterio.open(tif_path) as src:
        b = src.bounds
        min_lon, min_lat, max_lon, max_lat = proj.bbox
        if min_lon < b.left or max_lon > b.right or min_lat < b.bottom or max_lat > b.top:
            raise ValueError(f"Nüfus rasterı ({b.left:.3f},{b.bottom:.3f})-({b.right:.3f},{b.top:.3f}) "
                             f"şehir kutusunu {proj.bbox} kapsamıyor; doğru GHSL parçasını seçin.")
        # Pencere, bbox'ı değil ızgara kutusunun tamamını (kenar taşmaları dahil) kapsar.
        win = from_bounds(*_grid_bounds_wgs84(proj, cell, w, h), transform=src.transform)
        win = win.round_offsets(op="floor").round_lengths(op="ceil")
        win = Window(win.col_off - 1, win.row_off - 1, win.width + 2, win.height + 2)
        win = win.intersection(Window(0, 0, src.width, src.height))
        values = np.ma.filled(src.read(1, window=win, masked=True).astype(np.float64), 0.0)
        values[~np.isfinite(values) | (values < 0)] = 0.0
        t = src.window_transform(win)

    grid = np.zeros(w * h, dtype=np.float64)
    rows, cols = np.nonzero(values)
    if rows.size == 0:
        return grid.reshape(h, w)
    rh, cw = values.shape
    lon_m, lat_m = np.meshgrid(t.c + np.arange(cw + 1) * t.a, t.f + np.arange(rh + 1) * t.e)
    cx, cy = proj.to_local(lon_m.ravel(), lat_m.ravel())
    cx = np.asarray(cx).reshape(rh + 1, cw + 1)
    cy = np.asarray(cy).reshape(rh + 1, cw + 1)

    corners = [(a[rows, cols], a[rows, cols + 1], a[rows + 1, cols], a[rows + 1, cols + 1]) for a in (cx, cy)]
    share = values[rows, cols] / (SUPERSAMPLE * SUPERSAMPLE)
    for i in range(SUPERSAMPLE):
        v = (i + 0.5) / SUPERSAMPLE                       # satır yönü (kuzeyden güneye)
        for j in range(SUPERSAMPLE):
            u = (j + 0.5) / SUPERSAMPLE                   # sütun yönü (batıdan doğuya)
            wts = ((1 - u) * (1 - v), u * (1 - v), (1 - u) * v, u * v)
            x = sum(wt * c for wt, c in zip(wts, corners[0]))
            y = sum(wt * c for wt, c in zip(wts, corners[1]))
            ix = np.floor(x / cell).astype(np.int64)
            iy = np.floor(y / cell).astype(np.int64)
            inside = (ix >= 0) & (ix < w) & (iy >= 0) & (iy < h)
            grid += np.bincount(iy[inside] * w + ix[inside], weights=share[inside], minlength=w * h)
    return grid.reshape(h, w)
