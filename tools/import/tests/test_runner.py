"""Part C: run(), from source to summary and exit code (rules 3.3.12, 3.3.15, 3.3.16)."""

import json
from collections.abc import Callable

import gspread
import httpx
import polars as pl
import pytest

from backline_import.clean import clean
from backline_import.client import BacklineClient
from backline_import.runner import Summary, run
from backline_import.sources import CsvSource, GoogleSheetSource
from conftest import FIXTURE

# The fixture: 8 rows = 5 payloads + 1 blank + 2 skipped (rating 0, same day and venue).
# 4 warnings: placeholder, duplicate artist, rating, same day and venue.
SENDABLE = 5


class FakeApi:
    """Answers with `answer(request)` and keeps every request."""

    def __init__(self, answer: Callable[[httpx.Request], httpx.Response]) -> None:
        self._answer = answer
        self.requests: list[httpx.Request] = []

    def _handle(self, request: httpx.Request) -> httpx.Response:
        self.requests.append(request)
        return self._answer(request)

    @property
    def client(self) -> BacklineClient:
        return BacklineClient(
            "http://backline.test", "test-token", transport=httpx.MockTransport(self._handle)
        )

    @property
    def titles(self) -> list[str]:
        return [json.loads(r.content)["title"] for r in self.requests]


class FrameSource:
    def __init__(self, frame: pl.DataFrame) -> None:
        self._frame = frame

    def read(self) -> pl.DataFrame:
        return self._frame


def title_of(request: httpx.Request) -> str:
    return json.loads(request.content)["title"]


# --- Must pass ------------------------------------------------------------------------


def test_AC08_first_run_creates_every_row_in_sheet_order(fixture_frame) -> None:
    api = FakeApi(lambda _: httpx.Response(201))

    summary, exit_code = run(CsvSource(FIXTURE), api.client, dry_run=False)

    assert [json.loads(r.content) for r in api.requests] == [
        p.to_json() for p in clean(fixture_frame).payloads
    ]
    assert {(r.method, r.url.path) for r in api.requests} == {("POST", "/v1/concerts")}
    assert {r.headers["Authorization"] for r in api.requests} == {"Bearer test-token"}
    assert summary == Summary(
        read=8, blank=1, skipped=2, sent=5, created=5, already=0, failed=0, warnings=4
    )
    assert exit_code == 0


def test_AC09_second_run_creates_nothing(errors_logged) -> None:
    api = FakeApi(lambda _: httpx.Response(409))

    summary, exit_code = run(CsvSource(FIXTURE), api.client, dry_run=False)

    assert summary == Summary(
        read=8, blank=1, skipped=2, sent=5, created=0, already=5, failed=0, warnings=4
    )
    assert exit_code == 0
    assert errors_logged() == [], "already imported is normal on a re-run, not an error"


def test_AC10_dry_run_needs_no_client_and_sends_nothing(capsys) -> None:
    summary, exit_code = run(CsvSource(FIXTURE), None, dry_run=True)

    assert summary == Summary(
        read=8, blank=1, skipped=2, sent=0, created=0, already=0, failed=0, warnings=4
    )
    assert exit_code == 0
    assert capsys.readouterr().out.splitlines()[-1] == (
        "Read 8 rows · 1 blank · 2 skipped · 0 sent · 0 created · "
        "0 already imported · 0 failed · 4 warnings (dry run)"
    )


def test_AC10_dry_run_ignores_a_client_it_is_given() -> None:
    """Rule 3.3.15: --dry-run makes no HTTP requests, even with a working client."""
    api = FakeApi(lambda _: httpx.Response(201))

    run(CsvSource(FIXTURE), api.client, dry_run=True)

    assert api.requests == []


def test_AC11_summary_is_the_last_line_on_stdout(capsys) -> None:
    api = FakeApi(lambda _: httpx.Response(201))

    run(CsvSource(FIXTURE), api.client, dry_run=False)

    assert capsys.readouterr().out.splitlines()[-1] == (
        "Read 8 rows · 1 blank · 2 skipped · 5 sent · 5 created · "
        "0 already imported · 0 failed · 4 warnings"
    )


# --- Must fail cleanly ----------------------------------------------------------------


def test_F01_rejected_token_stops_after_one_request(errors_logged, caplog) -> None:
    api = FakeApi(lambda _: httpx.Response(401))

    _, exit_code = run(CsvSource(FIXTURE), api.client, dry_run=False)

    assert len(api.requests) == 1
    assert exit_code == 2
    assert errors_logged() == [
        "Token rejected (401): create one with `dotnet user-jwts create` and set BACKLINE_TOKEN."
    ]
    assert "test-token" not in caplog.text, "rule 3.3.18: the token is never logged"


def test_F02_one_bad_row_does_not_stop_the_others(errors_logged) -> None:
    errors = {"Rating": ["The field Rating must be between 1 and 5."]}
    api = FakeApi(
        lambda r: (
            httpx.Response(400, json={"errors": errors})
            if title_of(r) == "Βραδιά Ροκ"  # sheet row 3, the second one sent
            else httpx.Response(201)
        )
    )

    summary, exit_code = run(CsvSource(FIXTURE), api.client, dry_run=False)

    assert len(api.requests) == SENDABLE
    assert errors_logged() == [
        "Row 3 (Βραδιά Ροκ): 400: Rating: The field Rating must be between 1 and 5."
    ]
    assert (summary.sent, summary.created, summary.failed) == (5, 4, 1)
    assert exit_code == 1


def test_F03_server_error_is_retried_then_failed(errors_logged, sleeps) -> None:
    api = FakeApi(lambda r: httpx.Response(503 if title_of(r) == "Doom Night" else 201))

    summary, exit_code = run(CsvSource(FIXTURE), api.client, dry_run=False)

    assert api.titles.count("Doom Night") == 3
    assert len(api.requests) == SENDABLE + 2
    assert sleeps == [0.5, 1.0]
    assert errors_logged() == ["Row 4 (Doom Night): 503 after 3 attempts"]
    assert (summary.sent, summary.created, summary.failed) == (5, 4, 1)
    assert exit_code == 1


def test_F06_wrong_columns_exit_2_with_no_requests(make_frame, errors_logged) -> None:
    """The second half of F-06; test_clean.py has the first."""
    api = FakeApi(lambda _: httpx.Response(201))
    source = FrameSource(make_frame({}).rename({"Τοποθεσία": "Venue"}))

    _, exit_code = run(source, api.client, dry_run=False)

    assert exit_code == 2
    assert api.requests == []
    [message] = errors_logged()
    assert message.startswith("Unexpected columns: ")


@pytest.mark.parametrize(
    "error",
    [
        pytest.param(gspread.SpreadsheetNotFound("404"), id="no-such-sheet"),
        pytest.param(PermissionError(), id="sheet-not-shared"),  # what gspread raises on a 403
        pytest.param(gspread.WorksheetNotFound("Concerts"), id="no-such-worksheet"),
    ],
)
def test_R3312_unreachable_sheet_is_a_one_line_error(
    monkeypatch, tmp_path, errors_logged, error
) -> None:
    """Rule 3.3.12 has no case in §6: one line naming the sheet id and the worksheet."""

    class Client:
        def open_by_key(self, key: str):
            if isinstance(error, gspread.WorksheetNotFound):
                return self
            raise error

        def worksheet(self, name: str):
            raise error

    monkeypatch.setattr("gspread.service_account", lambda **_: Client())
    source = GoogleSheetSource(tmp_path / "sa.json", "fake-sheet-id", "Concerts")

    _, exit_code = run(source, None, dry_run=True)

    assert exit_code == 2
    [message] = errors_logged()
    assert "fake-sheet-id" in message
    assert "Concerts" in message
    assert "\n" not in message
