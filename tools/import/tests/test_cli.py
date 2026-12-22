"""Part C: main(), settings and wiring (rules 3.3.9, 3.3.15, 3.3.17). F-05 is in test_sources.py.

conftest's `isolated` fixture hides the real .env, clears the settings and blocks the network.
"""

import httpx
import pytest

from backline_import import cli
from conftest import FIXTURE


@pytest.fixture
def google_calls(monkeypatch) -> list[dict[str, object]]:
    calls: list[dict[str, object]] = []
    monkeypatch.setattr("gspread.service_account", lambda **kwargs: calls.append(kwargs))
    return calls


@pytest.fixture
def api_requests(monkeypatch) -> list[httpx.Request]:
    """A fake API behind the real httpx.Client that main() builds: 201 for everything."""
    requests: list[httpx.Request] = []

    def handle(self: httpx.HTTPTransport, request: httpx.Request) -> httpx.Response:
        requests.append(request)
        return httpx.Response(201)

    monkeypatch.setattr(httpx.HTTPTransport, "handle_request", handle)
    return requests


@pytest.fixture
def settings(monkeypatch, tmp_path) -> None:
    """Every setting present and valid; the key is outside any repository."""
    key = tmp_path / "sa.json"
    key.write_text("{}")
    monkeypatch.setenv("BACKLINE_API_URL", "http://backline.test")
    monkeypatch.setenv("BACKLINE_TOKEN", "test-token")
    monkeypatch.setenv("BACKLINE_SHEET_ID", "fake-sheet-id")
    monkeypatch.setenv("GOOGLE_SA_KEY", str(key))


@pytest.mark.parametrize(
    "name", ["BACKLINE_TOKEN", "BACKLINE_API_URL", "BACKLINE_SHEET_ID", "GOOGLE_SA_KEY"]
)
def test_F04_missing_setting_exits_2_before_any_call(
    monkeypatch, settings, google_calls, api_requests, errors_logged, name
) -> None:
    monkeypatch.delenv(name)

    assert cli.main([]) == 2
    assert errors_logged() == [f"Missing setting: {name}"]
    assert google_calls == []
    assert api_requests == []


def test_R3317_csv_dry_run_needs_only_the_api_url(monkeypatch, google_calls, capsys) -> None:
    """No token (--dry-run), no sheet id and no key (--csv)."""
    monkeypatch.setenv("BACKLINE_API_URL", "http://backline.test")

    assert cli.main(["--dry-run", "--csv", str(FIXTURE)]) == 0
    assert capsys.readouterr().out.splitlines()[-1].endswith("4 warnings (dry run)")
    assert google_calls == []


def test_R3315_csv_import_reaches_the_api(monkeypatch, api_requests) -> None:
    """The wiring: main() passes the URL and the token on to the client."""
    monkeypatch.setenv("BACKLINE_API_URL", "http://backline.test")
    monkeypatch.setenv("BACKLINE_TOKEN", "test-token")

    assert cli.main(["--csv", str(FIXTURE)]) == 0
    assert [str(r.url) for r in api_requests] == ["http://backline.test/v1/concerts"] * 5
    assert {r.headers["Authorization"] for r in api_requests} == {"Bearer test-token"}


def test_R339_corrections_file_is_applied(monkeypatch, tmp_path, warnings_logged) -> None:
    """A flat TOML file: normalised wrong name = "Right Name"."""
    monkeypatch.setenv("BACKLINE_API_URL", "http://backline.test")
    corrections = tmp_path / "corrections.toml"
    corrections.write_text('"glass owls" = "Iron Kettle"\n', encoding="utf-8")

    exit_code = cli.main(["--dry-run", "--csv", str(FIXTURE), "--corrections", str(corrections)])

    assert exit_code == 0
    assert "Row 2: duplicate artist 'Iron Kettle' ignored." in warnings_logged()


@pytest.mark.parametrize(
    "content",
    [
        pytest.param(b"not toml", id="bad-syntax"),
        pytest.param('"glass owls" = "Γιάννης"'.encode("iso-8859-7"), id="not-utf-8"),
    ],
)
def test_R3315_malformed_corrections_file_returns_2(
    monkeypatch, tmp_path, errors_logged, capsys, content
) -> None:
    """A config error: exit 2 and one line naming the file, before anything is read or sent."""
    monkeypatch.setenv("BACKLINE_API_URL", "http://backline.test")
    corrections = tmp_path / "corrections.toml"
    corrections.write_bytes(content)

    exit_code = cli.main(["--dry-run", "--csv", str(FIXTURE), "--corrections", str(corrections)])

    assert exit_code == 2
    [message] = errors_logged()
    assert str(corrections) in message
    assert "\n" not in message
    assert capsys.readouterr().out == ""


@pytest.mark.parametrize("problem", ["unknown-flag", "missing-key-file"])
def test_R3315_typer_errors_return_2(monkeypatch, settings, errors_logged, problem) -> None:
    """main() returns the code; typer's own exceptions must not escape as a stack trace."""
    args = ["--nope"] if problem == "unknown-flag" else []
    if problem == "missing-key-file":
        monkeypatch.setenv("GOOGLE_SA_KEY", "/no/such/key.json")

    assert cli.main(args) == 2
    assert len(errors_logged()) == 1
