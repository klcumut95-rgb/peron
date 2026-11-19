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
