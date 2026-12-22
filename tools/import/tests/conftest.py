"""Shared test helpers. Nothing here touches the network."""

import logging
from collections.abc import Callable
from pathlib import Path

import httpx
import polars as pl
import pytest

from backline_import.clean import EXPECTED_COLUMNS

FIXTURE = Path(__file__).parent / "fixtures" / "fake_sheet.csv"

# Short names for building rows in tests -> the sheet's real headers.
_FIELDS = dict(
    zip(
        ("event", "artists", "venue", "promoter", "date", "rating", "notes"),
        EXPECTED_COLUMNS,
        strict=True,
    )
)
_DEFAULTS = {
    "event": "Test Night",
    "artists": "Test Band",
    "venue": "Test Hall",
    "promoter": "",
    "date": "1/2/2024",
    "rating": "4",
    "notes": "",
}


@pytest.fixture
def fixture_frame() -> pl.DataFrame:
    """The fake sheet as a frame of strings. Read with Polars directly so Part A does not
    depend on Part B's CsvSource; AC-07 later proves CsvSource gives the same shape."""
    return pl.read_csv(FIXTURE, infer_schema=False, empty_string_is_null=False)


@pytest.fixture
def make_frame() -> Callable[..., pl.DataFrame]:
    """make_frame({"rating": "0"}, {...}) -> one sheet row per dict, defaults elsewhere.
    The first row is sheet row 2."""

    def build(*rows: dict[str, str]) -> pl.DataFrame:
        records = [{**_DEFAULTS, **row} for row in rows]
        return pl.DataFrame(
            {_FIELDS[key]: [r[key] for r in records] for key in _DEFAULTS},
            schema={column: pl.String for column in EXPECTED_COLUMNS},
        )

    return build


@pytest.fixture
def warnings_logged(caplog: pytest.LogCaptureFixture) -> Callable[[], list[str]]:
    """Messages logged at WARNING by the backline_import logger (or its children)."""
    caplog.set_level(logging.WARNING, logger="backline_import")

    def messages() -> list[str]:
        return [
            r.getMessage()
            for r in caplog.records
            if r.name.split(".")[0] == "backline_import" and r.levelno == logging.WARNING
        ]

    return messages


@pytest.fixture(autouse=True)
def isolated(monkeypatch: pytest.MonkeyPatch) -> None:
    """No test sees the real .env or your shell's settings, and none reaches the network."""
    monkeypatch.setattr("backline_import.cli.load_dotenv", lambda *args, **kwargs: False)
    for name in (
        "BACKLINE_API_URL",
        "BACKLINE_TOKEN",
        "BACKLINE_SHEET_ID",
        "BACKLINE_WORKSHEET",
        "GOOGLE_SA_KEY",
    ):
        monkeypatch.delenv(name, raising=False)

    def no_network(self: httpx.HTTPTransport, request: httpx.Request) -> httpx.Response:
        raise AssertionError(f"a test tried to reach {request.url}")

    monkeypatch.setattr(httpx.HTTPTransport, "handle_request", no_network)


@pytest.fixture
def sleeps(monkeypatch: pytest.MonkeyPatch) -> list[float]:
    """Replaces time.sleep; returns the waits asked for. Call it as `time.sleep(...)`."""
    waits: list[float] = []
    monkeypatch.setattr("time.sleep", waits.append)
    return waits


@pytest.fixture
def errors_logged(caplog: pytest.LogCaptureFixture) -> Callable[[], list[str]]:
    """Messages logged at ERROR by the backline_import logger (or its children)."""
    caplog.set_level(logging.WARNING, logger="backline_import")

    def messages() -> list[str]:
        return [
            r.getMessage()
            for r in caplog.records
            if r.name.split(".")[0] == "backline_import" and r.levelno == logging.ERROR
        ]

    return messages
