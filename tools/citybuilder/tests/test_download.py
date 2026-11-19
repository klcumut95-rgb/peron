import io

import pytest

from citybuilder import download


class FakeResponse(io.BytesIO):
    def __init__(self, body, length):
        super().__init__(body)
        self.headers = {"Content-Length": str(length)}

    def __enter__(self):
        return self

    def __exit__(self, *a):
        self.close()


def test_truncated_download_rejected(tmp_path, monkeypatch):
    monkeypatch.setattr(download.urllib.request, "urlopen", lambda req, timeout: FakeResponse(b"x" * 50, 100))
    with pytest.raises(IOError, match="eksik"):
        download.fetch("https://example.invalid/data.pbf", tmp_path)
    assert not (tmp_path / "data.pbf").exists()
    assert not (tmp_path / "data.pbf.part").exists()


def test_complete_download_kept(tmp_path, monkeypatch):
    monkeypatch.setattr(download.urllib.request, "urlopen", lambda req, timeout: FakeResponse(b"x" * 100, 100))
    path = download.fetch("https://example.invalid/data.pbf", tmp_path)
    assert path.read_bytes() == b"x" * 100
