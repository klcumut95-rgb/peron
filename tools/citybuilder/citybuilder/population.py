"""GHSL nüfus rasterını oyun ızgarasına aktarır: her pikselin merkezi hangi hücreye düşüyorsa oraya eklenir."""
from __future__ import annotations

from pathlib import Path

import numpy as np
import rasterio
from rasterio.windows import Window, from_bounds

from .projection import LocalProjection


def rasterize_population(tif_path: Path, proj: LocalProjection, cell: float, w: int, h: int) -> np.ndarray:
    grid = np.zeros((h, w), dtype=np.float64)
    with rasterio.open(tif_path) as src:
        min_lon, min_lat, max_lon, max_lat = proj.bbox
        win = from_bounds(min_lon, min_lat, max_lon, max_lat, transform=src.transform)
        win = win.round_offsets(op="floor").round_lengths(op="ceil")
        win = Window(win.col_off - 1, win.row_off - 1, win.width + 2, win.height + 2)
        win = win.intersection(Window(0, 0, src.width, src.height))
        data = src.read(1, window=win, masked=True).astype(np.float64)
        values = np.ma.filled(data, 0.0)
        values[~np.isfinite(values) | (values < 0)] = 0.0
        transform = src.window_transform(win)

    rows, cols = np.nonzero(values)
    if rows.size == 0:
        return grid
    lon = transform.c + (cols + 0.5) * transform.a
    lat = transform.f + (rows + 0.5) * transform.e
    x, y = proj.to_local(lon, lat)
    ix = np.floor(np.asarray(x) / cell).astype(np.int64)
    iy = np.floor(np.asarray(y) / cell).astype(np.int64)
    inside = (ix >= 0) & (ix < w) & (iy >= 0) & (iy < h)
    np.add.at(grid, (iy[inside], ix[inside]), values[rows[inside], cols[inside]])
    return grid
