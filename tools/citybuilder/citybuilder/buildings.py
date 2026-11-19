"""Maket bina yerleşimi: nüfus yoğunluğuna göre hücre başına blok binalar.

Her hücre 4x3 alt yuvaya bölünür; adaylar rastgele seçilen yuvalara (çakışmasız) yerleşir. Ayak izi
karanın içinde olmalı ve engellerle (su, park, yol şeritleri) kesişmemeli. Yükseklik yoğunluğun karekökü.
"""
from __future__ import annotations

import numpy as np
import shapely

MAX_PER_CELL = 12
PEOPLE_PER_BUILDING = 400.0
SLOTS_X, SLOTS_Y = 4, 3
FOOTPRINT_M = (28.0, 60.0)
BASE_HEIGHT_M = 9.0
EXTRA_HEIGHT_M = 70.0
HEIGHT_NOISE = 0.2
ROT_JITTER_DEG = 8.0


def _footprints(b: np.ndarray):
    x, y, w, d, rot = b[:, 0], b[:, 1], b[:, 2], b[:, 3], np.radians(b[:, 5])
    c, s = np.cos(rot), np.sin(rot)
    corners = []
    for px, py in ((-0.5, -0.5), (0.5, -0.5), (0.5, 0.5), (-0.5, 0.5)):
        dx, dy = px * w, py * d
        corners.append(np.stack([x + dx * c - dy * s, y + dx * s + dy * c], axis=1))
    rings = np.stack(corners + [corners[0]], axis=1)          # (n, 5, 2)
    return shapely.polygons(rings)


def place_buildings(pop: np.ndarray, cell: float, land, blockers, seed: int,
                    max_count: int = 60_000) -> np.ndarray:
    h, w = pop.shape
    positive = pop[pop > 0]
    if positive.size == 0:
        return np.zeros((0, 6), np.float32)
    p99 = float(np.percentile(positive, 99))
    sw, sh = cell / SLOTS_X, cell / SLOTS_Y

    rows, cells = [], []
    for idx in np.flatnonzero(pop.ravel() > 0):
        iy, ix = divmod(int(idx), w)
        value = float(pop[iy, ix])
        n = int(round(min(MAX_PER_CELL, value / PEOPLE_PER_BUILDING)))
        if n == 0:
            continue
        rng = np.random.default_rng([seed, int(idx)])
        slots = np.sort(rng.choice(SLOTS_X * SLOTS_Y, size=n, replace=False))
        ratio = min(1.0, value / p99)
        for slot in slots:
            sy, sx = divmod(int(slot), SLOTS_X)
            bw, bd = rng.uniform(*FOOTPRINT_M, size=2)
            rot = (90.0 if rng.random() < 0.5 else 0.0) + rng.uniform(-ROT_JITTER_DEG, ROT_JITTER_DEG)
            ex, ey = (bd, bw) if rot > 45 else (bw, bd)        # dönmüş ayak izinin yuvadaki kapladığı
            jx = max(0.0, (sw - ex) / 2) * rng.uniform(-1, 1)
            jy = max(0.0, (sh - ey) / 2) * rng.uniform(-1, 1)
            x = ix * cell + (sx + 0.5) * sw + jx
            y = iy * cell + (sy + 0.5) * sh + jy
            height = (BASE_HEIGHT_M + EXTRA_HEIGHT_M * np.sqrt(ratio)) * rng.uniform(1 - HEIGHT_NOISE, 1 + HEIGHT_NOISE)
            rows.append((x, y, bw, bd, height, rot))
            cells.append(idx)
    if not rows:
        return np.zeros((0, 6), np.float32)

    b = np.asarray(rows, np.float64)
    cells = np.asarray(cells)
    fp = _footprints(b)
    shapely.prepare(land)
    keep = shapely.contains(land, fp)
    if blockers is not None and not blockers.is_empty:
        shapely.prepare(blockers)
        keep &= ~shapely.intersects(blockers, fp)
    b, cells = b[keep], cells[keep]

    if len(b) > max_count:
        flat = pop.ravel()
        order = np.lexsort((np.arange(len(b)), cells, -flat[cells]))   # yoğun hücre önce, sonra kararlı
        chosen = np.sort(order[:max_count])
        b = b[chosen]
    return b.astype(np.float32)
