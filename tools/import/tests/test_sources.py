"""Part B: sheet sources and key hygiene (rules 3.3.10-3.3.13). Nothing here touches Google.

gspread is replaced by patching `backline_import.sources.gspread.service_account`, so
sources.py must `import gspread` and call `gspread.service_account(filename=...)`.
"""

import logging
from pathlib import Path

import polars as pl
import pytest
from polars.testing import assert_frame_equal

from backline_import import cli
from backline_import.clean import EXPECTED_COLUMNS, SheetFormatError
from backline_import.sources import CsvSource, GoogleSheetSource

HEADER = list(EXPECTED_COLUMNS)
FULL_ROW = ["Test Night", "Band A, Band B", "Test Hall", "Test Promoter", "1/2/2024", "4", "Fun"]
SHORT_ROW = ["Short Night", "Band C", "Test Hall", "", "1/3/2024"]  # Google drops trailing blanks

EXPECTED_FRAME = pl.DataFrame(
    [FULL_ROW, [*SHORT_ROW, "", ""]],
    schema={column: pl.String for column in EXPECTED_COLUMNS},
    orient="row",
)


class FakeWorksheet:
    """Answers get_all_values(); records every other attribute that is touched."""

    def __init__(self, values: list[list[str]]) -> None:
        self.values = values  # tests may replace this before read()
        self.touched: list[str] = []

    def get_all_values(self) -> list[list[str]]:
        self.touched.append("get_all_values")
        return self.values

    def __getattr__(self, name: str):
        # Any other method (update, append_row, clear, batch_update, ...) is recorded.
        self.touched.append(name)
        return lambda *args, **kwargs: None


class FakeSpreadsheet:
    def __init__(self, worksheet: FakeWorksheet) -> None:
        self._worksheet = worksheet
        self.opened: list[str] = []

    def worksheet(self, name: str) -> FakeWorksheet:
        self.opened.append(name)
        return self._worksheet


class FakeClient:
    def __init__(self, spreadsheet: FakeSpreadsheet) -> None:
        self._spreadsheet = spreadsheet
        self.keys: list[str] = []

    def open_by_key(self, key: str) -> FakeSpreadsheet:
        self.keys.append(key)
        return self._spreadsheet


@pytest.fixture
def fake_google(monkeypatch: pytest.MonkeyPatch):
    """Patches gspread.service_account; returns (worksheet, spreadsheet, client, calls)."""
    worksheet = FakeWorksheet([HEADER, FULL_ROW, SHORT_ROW])
    spreadsheet = FakeSpreadsheet(worksheet)
    client = FakeClient(spreadsheet)
    calls: list[dict[str, object]] = []

    def service_account(**kwargs: object) -> FakeClient:
        calls.append(kwargs)
        return client

    monkeypatch.setattr("backline_import.sources.gspread.service_account", service_account)
    return worksheet, spreadsheet, client, calls


# --- Must pass ------------------------------------------------------------------------


def test_AC06_google_source_reads_strings_and_pads_short_rows(fake_google, tmp_path) -> None:
    worksheet, spreadsheet, client, calls = fake_google
    key = tmp_path / "sa.json"

    frame = GoogleSheetSource(key, "fake-sheet-id", "Concerts").read()

    assert_frame_equal(frame, EXPECTED_FRAME)
    assert calls == [{"filename": key}]
    assert client.keys == ["fake-sheet-id"]
    assert spreadsheet.opened == ["Concerts"]
    assert worksheet.touched == ["get_all_values"], "only reads; never writes to the sheet"


def test_B_header_only_sheet_gives_an_empty_frame(fake_google, tmp_path) -> None:
    """Added in review: a header and no data is valid, not an error; clean() gets 0 rows."""
    worksheet, *_ = fake_google
    worksheet.values = [HEADER]

    frame = GoogleSheetSource(tmp_path / "sa.json", "fake-sheet-id", "Concerts").read()

    assert frame.columns == HEADER
    assert frame.height == 0
    assert set(frame.dtypes) == {pl.String}


def test_B_padding_follows_the_header_width(fake_google, tmp_path) -> None:
    """Added in review: the source pads to len(header), whatever it is. An 8th column must
    reach clean() (which reports 'Unexpected columns'), not crash with a ShapeError."""
    worksheet, *_ = fake_google
    worksheet.values = [[*HEADER, "Extra"], FULL_ROW, SHORT_ROW]

    frame = GoogleSheetSource(tmp_path / "sa.json", "fake-sheet-id", "Concerts").read()

    assert frame.columns == [*HEADER, "Extra"]
    assert frame.row(0) == (*FULL_ROW, "")
    assert frame.row(1) == (*SHORT_ROW, "", "", "")


def test_B_empty_worksheet_raises_sheet_format_error(fake_google, tmp_path) -> None:
    """Added in review: no header row at all is a sheet-format problem (exit 2 later),
    not an IndexError."""
    worksheet, *_ = fake_google
    worksheet.values = []

    with pytest.raises(SheetFormatError, match=r"^Worksheet 'Concerts' is empty\.$"):
        GoogleSheetSource(tmp_path / "sa.json", "fake-sheet-id", "Concerts").read()


@pytest.mark.parametrize(
    ("header", "duplicates"),
    [
        pytest.param([*HEADER, "", ""], "['']", id="two-blank-headers"),
        pytest.param([*HEADER, "Event"], "['Event']", id="repeated-name"),
        # Two repeated names: a real list repr, each name once, in the order the header
        # first shows them (Event before Τοποθεσία), not by how often they repeat.
        pytest.param(
            [*HEADER, "Τοποθεσία", "Event", "Τοποθεσία"],
            "['Event', 'Τοποθεσία']",
            id="two-repeated-names-in-header-order",
        ),
    ],
)
def test_B_duplicate_headers_raise_sheet_format_error(
    fake_google, tmp_path, header, duplicates
) -> None:
    """Added in review: Polars can't build a frame with repeated column names. A stray value
    far to the right gives blank header cells; two blanks are a repeat. Report it, naming
    each repeated name once, instead of letting Polars raise DuplicateError."""
    worksheet, *_ = fake_google
    worksheet.values = [header, FULL_ROW]

    with pytest.raises(SheetFormatError) as raised:
        GoogleSheetSource(tmp_path / "sa.json", "fake-sheet-id", "Concerts").read()

    assert str(raised.value) == (
        f"Worksheet 'Concerts' has repeated column names: {duplicates}. "
        "Delete stray cells to the right of the table."
    )


def test_B_row_wider_than_header_raises_sheet_format_error(fake_google, tmp_path) -> None:
    """Added in review: real gspread pads to a rectangle (pad_values=True), so this only
    happens without that padding. The source must not depend on it: a row with cells beyond
    the header is reported by its sheet row number (header = row 1), the first one found."""
    worksheet, *_ = fake_google
    worksheet.values = [
        HEADER,
        FULL_ROW,
        SHORT_ROW,
        [*FULL_ROW, "", "", "stray note"],  # sheet row 4
        [*FULL_ROW, "another"],  # sheet row 5
    ]

    with pytest.raises(SheetFormatError) as raised:
        GoogleSheetSource(tmp_path / "sa.json", "fake-sheet-id", "Concerts").read()

    assert str(raised.value) == (
        "Worksheet 'Concerts' has values to the right of the table in row 4. "
        "Delete stray cells to the right of the table."
    )


def test_AC07_csv_source_gives_the_same_frame(tmp_path) -> None:
    """Written by hand the way a Google Sheets CSV export looks: empty cells unquoted (`,,`),
    numbers unquoted. Polars' own write_csv would quote "" and hide the null/inference traps."""
    csv = tmp_path / "sheet.csv"
    csv.write_text(
        ",".join(HEADER) + "\n"
        'Test Night,"Band A, Band B",Test Hall,Test Promoter,1/2/2024,4,Fun\n'
        "Short Night,Band C,Test Hall,,1/3/2024,,\n",
        encoding="utf-8",
    )

    frame = CsvSource(csv).read()

    assert_frame_equal(frame, EXPECTED_FRAME)


def test_AC07_csv_source_reads_the_fixture_as_strings() -> None:
    """Added in review: every column String, empty cells "" (never null), numbers untouched."""
    frame = CsvSource(Path(__file__).parent / "fixtures" / "fake_sheet.csv").read()

    assert frame.schema == pl.Schema({column: pl.String for column in EXPECTED_COLUMNS})
    assert frame.null_count().sum_horizontal().item() == 0
    assert frame.row(7) == ("", "", "", "", "", "0", "")


def test_AC07_csv_source_reads_on_read_not_on_construction(tmp_path) -> None:
    """Added in review: like GoogleSheetSource, building a source does no I/O; read() does."""
    source = CsvSource(tmp_path / "not-there-yet.csv")

    with pytest.raises(FileNotFoundError):
        source.read()


# --- Must fail cleanly ----------------------------------------------------------------


def _settings(monkeypatch: pytest.MonkeyPatch, key: Path) -> None:
    """Every setting present, so the key check is the only thing that can fail.
    Set explicitly: a real tools/import/.env must never leak into a test."""
    monkeypatch.setenv("BACKLINE_API_URL", "http://backline.test")
    monkeypatch.setenv("BACKLINE_TOKEN", "test-token")
    monkeypatch.setenv("BACKLINE_SHEET_ID", "fake-sheet-id")
    monkeypatch.setenv("BACKLINE_WORKSHEET", "Concerts")
    monkeypatch.setenv("GOOGLE_SA_KEY", str(key))


def _key_in_repo(tmp_path: Path, layout: str) -> tuple[Path, Path]:
    """Returns (GOOGLE_SA_KEY value, path the message must name)."""
    repo = tmp_path / "repo"
    (repo / ".git").mkdir(parents=True)
    if layout == "repo-root":
        key = repo / "sa.json"
    else:  # nested folders: the check must walk up
        key = repo / "tools" / "import" / "secrets" / "sa.json"
        key.parent.mkdir(parents=True)
    key.write_text("{}")  # contents never matter; never logged
    if layout == "symlink-into-repo":
        # A link that lives outside the repo but points into it: the *real* path counts.
        link = tmp_path / "outside" / "sa.json"
        link.parent.mkdir()
        link.symlink_to(key)
        return link, key.resolve()
    return key, key.resolve()


@pytest.mark.parametrize("layout", ["repo-root", "nested", "symlink-into-repo"])
def test_F05_key_inside_a_repo_is_refused(
    monkeypatch, caplog, capsys, fake_google, tmp_path, layout
) -> None:
    *_, calls = fake_google
    key, real = _key_in_repo(tmp_path, layout)
    _settings(monkeypatch, key)
    caplog.set_level(logging.ERROR, logger="backline_import")

    exit_code = cli.main([])

    expected = f"The service-account key must live outside the repository: {real}"
    assert exit_code == 2
    # The whole message, nothing after the path; a log prefix before it is fine.
    lines = [r.getMessage() for r in caplog.records] + capsys.readouterr().err.splitlines()
    assert any(line.endswith(expected) for line in lines), lines
    assert calls == [], "gspread must never be called"
