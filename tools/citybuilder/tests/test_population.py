import numpy as np
import pytest
import rasterio
from rasterio.transform import from_origin

from citybuilder.population import rasterize_population
from citybuilder.projection import LocalProjection

BBOX = (29.0, 41.0, 29.01, 41.01)
PX = 1 / 1200   # 3 açı saniyesi
NODATA = -200.0


def make_tif(path, data):
    h, w = data.shape
    with rasterio.open(path, "w", driver="GTiff", width=w, height=h, count=1, dtype="float32",
                       crs="EPSG:4326", transform=from_origin(BBOX[0], BBOX[3], PX, PX),
                       nodata=NODATA) as dst:
        dst.write(data.astype("float32"), 1)
    return path


def grid_for(tif):
    proj = LocalProjection(BBOX)
    w, h = proj.grid_size(250)
    return rasterize_population(tif, proj, 250, w, h), (w, h)


def test_total_population_preserved(tmp_path):
    data = np.arange(144, dtype="float32").reshape(12, 12)
    grid, _ = grid_for(make_tif(tmp_path / "p.tif", data))
    assert abs(grid.sum() - data.sum()) / data.sum() < 0.005


def test_nodata_ignored(tmp_path):
    data = np.ones((12, 12), dtype="float32")
    data[3, 3] = NODATA
    grid, _ = grid_for(make_tif(tmp_path / "p.tif", data))
    assert grid.sum() == pytest.approx(143)


def test_row0_is_south(tmp_path):
    data = np.zeros((12, 12), dtype="float32")
    data[-1, :] = 10          # rasterın son satırı = en güney
    grid, _ = grid_for(make_tif(tmp_path / "p.tif", data))
    assert grid[0].sum() == pytest.approx(120)
    assert grid[1:].sum() == 0


def test_shape(tmp_path):
    grid, (w, h) = grid_for(make_tif(tmp_path / "p.tif", np.ones((12, 12), dtype="float32")))
    assert grid.shape == (h, w)


def test_bbox_outside_tile_raises(tmp_path):
    tif = make_tif(tmp_path / "p.tif", np.ones((12, 12), dtype="float32"))
    proj = LocalProjection((29.005, 41.005, 29.02, 41.02))   # kutu rasterın kuzeydoğusuna taşıyor
    w, h = proj.grid_size(250)
    with pytest.raises(ValueError, match="kapsamıyor"):
        rasterize_population(tif, proj, 250, w, h)


def big_uniform_tif(path, bbox, margin=0.01):
    w = int(round((bbox[2] - bbox[0] + 2 * margin) / PX))
    h = int(round((bbox[3] - bbox[1] + 2 * margin) / PX))
    with rasterio.open(path, "w", driver="GTiff", width=w, height=h, count=1, dtype="float32",
                       crs="EPSG:4326", transform=from_origin(bbox[0] - margin, bbox[3] + margin, PX, PX),
                       nodata=NODATA) as dst:
        dst.write(np.ones((h, w), dtype="float32"), 1)
    return path


def test_uniform_density_has_no_moire(tmp_path):
    bbox = (28.9, 41.0, 29.0, 41.1)
    proj = LocalProjection(bbox)
    w, h = proj.grid_size(250)
    grid = rasterize_population(big_uniform_tif(tmp_path / "u.tif", bbox), proj, 250, w, h)
    interior = grid[1:-1, 1:-1]
    assert interior.std() / interior.mean() < 0.05


def test_edge_rows_not_undercounted(tmp_path):
    bbox = (28.9, 41.0, 29.0, 41.1)
    proj = LocalProjection(bbox)
    w, h = proj.grid_size(250)
    grid = rasterize_population(big_uniform_tif(tmp_path / "u.tif", bbox), proj, 250, w, h)
    mid = grid[1:-1, 1:-1].mean()
    assert abs(grid[-1].mean() - mid) / mid < 0.05      # kuzey satırı
    assert abs(grid[0].mean() - mid) / mid < 0.05       # güney satırı
