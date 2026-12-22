"""Part A: clean() and ConcertPayload (rules 3.3.2-3.3.9)."""

import datetime

import pytest

from backline_import.clean import SheetFormatError, clean
from backline_import.models import ConcertPayload

# --- Must pass ------------------------------------------------------------------------


def test_AC02_fixture_becomes_expected_payloads(fixture_frame) -> None:
    result = clean(fixture_frame)

    assert result.payloads == [
        ConcertPayload(
            row=2,
            title="Summer Noise Fest",
            date=datetime.date(2023, 6, 25),
            venue="Lakeside Hall",
            city=None,
            promoter="Fake Promotions",
            rating=5,
            notes="Great sound",
            artists=("Iron Kettle", "The Paper Lanterns", "Glass Owls"),
        ),
        ConcertPayload(
            row=3,
            title="Βραδιά Ροκ",
            date=datetime.date(2023, 9, 3),
            venue="Αποθήκη 9",
            city=None,
            promoter=None,
            rating=4,
            notes=None,
            artists=("Βόρειος Άνεμος", "Σκιές της Πόλης"),
        ),
        ConcertPayload(
            row=4,
            title="Doom Night",
            date=datetime.date(2023, 11, 18),
            venue="Basement 21",
            city=None,
            promoter="Low End Live",
            rating=3,
            notes=None,
            artists=("Slow Tide", "Grey Monolith"),
        ),
        # row 5: rating 0, skipped
        ConcertPayload(
            row=6,
            title="Πανηγύρι Ήχων",
            date=datetime.date(2024, 6, 14),
            venue="Πλατεία Ανέμων",
            city=None,
            promoter="Άνεμοι Events",
            rating=4,
            notes="Outdoor",
            artists=("Λευκή Θάλασσα",),
        ),
        # row 7: same day and venue as row 6, skipped
        ConcertPayload(
            row=8,
            title="Winter Session",
            date=datetime.date(2024, 12, 7),
            venue="Αποθήκη 9",
            city=None,
            promoter="Fake Promotions",
            rating=5,
            notes="Encore twice",
            artists=("Velvet Static", "The Paper Lanterns"),
        ),
        # row 9: blank
    ]
    assert result.blank_rows == 1


def test_AC03_artist_cells_split_trim_and_drop_placeholders(make_frame) -> None:
    frame = make_frame(
        {"artists": "Megadeth, Blind Guardian,  Grand Magus "},
        {"artists": "Παπακωνσταντίνου, Νταλάρας, κ.α.", "date": "1/3/2024"},
    )

    result = clean(frame)

    assert [p.artists for p in result.payloads] == [
        ("Megadeth", "Blind Guardian", "Grand Magus"),
        ("Παπακωνσταντίνου", "Νταλάρας"),
    ]


def test_AC04_corrections_run_before_duplicate_detection(make_frame, warnings_logged) -> None:
    frame = make_frame({"artists": "Megadeth, Selputura, Sepultura"})

    result = clean(frame, corrections={"selputura": "Sepultura"})

    assert [p.artists for p in result.payloads] == [("Megadeth", "Sepultura")]
    assert warnings_logged() == ["Row 2: duplicate artist 'Sepultura' ignored."]


def test_AC05_to_json_is_exactly_the_concert_request() -> None:
    payload = ConcertPayload(
        row=7,
        title="Test Night",
        date=datetime.date(2024, 6, 14),
        venue="Test Hall",
        city=None,
        promoter="Test Promoter",
        rating=4,
        notes=None,
        artists=("Band A", "Band B"),
    )

    body = payload.to_json()

    assert body == {
        "title": "Test Night",
        "date": "2024-06-14",
        "venue": "Test Hall",
        "city": None,
        "promoter": "Test Promoter",
        "rating": 4,
        "notes": None,
        "artists": ["Band A", "Band B"],
    }
    assert list(body) == [
        "title",
        "date",
        "venue",
        "city",
        "promoter",
        "rating",
        "notes",
        "artists",
    ]


# --- Must fail cleanly ----------------------------------------------------------------


def test_F06_wrong_columns_raise_sheet_format_error(make_frame) -> None:
    frame = make_frame({}).rename({"Τοποθεσία": "Venue"})

    with pytest.raises(SheetFormatError, match=r"^Unexpected columns: .*\. Expected: .*\.$"):
        clean(frame)

    # The "run turns this into exit 2 with no requests" half of F-06 comes with Part C.


def test_F06_headers_equal_after_trimming_raise_sheet_format_error(make_frame) -> None:
    """Added in review: 'Event' and 'Event ' trim to the same name. Rule 3.3.7 allows only
    SheetFormatError, not Polars' DuplicateError."""
    frame = make_frame({}).rename({"Τοποθεσία": "Event "})

    with pytest.raises(SheetFormatError, match=r"^Unexpected columns: "):
        clean(frame)


def test_F06_padded_headers_are_accepted(make_frame) -> None:
    """Added in review: rule 3.3.2 compares after trimming, so ' Event ' is fine."""
    frame = make_frame({}).rename({"Event": " Event "})

    result = clean(frame)

    assert [p.title for p in result.payloads] == ["Test Night"]


# --- Must warn ------------------------------------------------------------------------


def test_W01_rating_outside_range_warns_but_blank_row_is_silent(
    make_frame, warnings_logged
) -> None:
    blank = {k: "" for k in ("event", "artists", "venue", "promoter", "date", "notes")}
    frame = make_frame({"event": "Bad Rating Show", "rating": "0"}, {**blank, "rating": "0"})

    result = clean(frame)

    assert result.payloads == []
    assert result.blank_rows == 1
    assert warnings_logged() == ["Row 2: rating '0' is outside 1–5; row skipped."]


@pytest.mark.parametrize(
    ("rating", "date", "venue", "expected"),
    [
        pytest.param(
            "abc",
            "1/2/2024",
            "Test Hall",
            "Row 2: rating 'abc' is outside 1–5; row skipped.",
            id="rating-not-a-number",
        ),
        pytest.param(
            "300",
            "1/2/2024",
            "Test Hall",
            "Row 2: rating '300' is outside 1–5; row skipped.",
            id="rating-overflows-int8",
        ),
        pytest.param(
            "4",
            "13/45/2024",
            "Test Hall",
            "Row 2: invalid date '13/45/2024'; row skipped.",
            id="date-invalid",
        ),
        pytest.param(
            "4",
            "2024-06-14",
            "Test Hall",
            "Row 2: invalid date '2024-06-14'; row skipped.",
            id="date-iso-not-sheet-format",
        ),
        pytest.param("4", "1/2/2024", "", "Row 2: no venue; row skipped.", id="venue-empty"),
        pytest.param(
            "9", "nope", "", "Row 2: rating '9' is outside 1–5; row skipped.", id="first-rule-wins"
        ),
        pytest.param(
            "4", "nope", "", "Row 2: invalid date 'nope'; row skipped.", id="date-before-venue"
        ),
    ],
)
def test_R334_row_rules_in_order_one_warning_per_row(
    make_frame, warnings_logged, rating, date, venue, expected
) -> None:
    """Added in review: rules 3.3.4 (b)-(d) had no case in §6. One warning per row, the first
    rule that matches, and clean() never raises for bad data."""
    frame = make_frame({"rating": rating, "date": date, "venue": venue})

    result = clean(frame)

    assert result.payloads == []
    assert warnings_logged() == [expected]


def test_W02_duplicate_artist_by_normalize_is_ignored(make_frame, warnings_logged) -> None:
    frame = make_frame({"artists": "Opeth, opeth, Mothers of Million"})

    result = clean(frame)

    assert [p.artists for p in result.payloads] == [("Opeth", "Mothers of Million")]
    assert warnings_logged() == ["Row 2: duplicate artist 'opeth' ignored."]


def test_W03_placeholder_artist_is_dropped(make_frame, warnings_logged) -> None:
    frame = make_frame({"artists": "Παπακωνσταντίνου, Νταλάρας, κ.α."})

    clean(frame)

    assert warnings_logged() == ["Row 2: placeholder artist 'κ.α.' dropped."]


def test_W04_same_day_same_venue_keeps_the_first(make_frame, warnings_logged) -> None:
    frame = make_frame(
        {"date": "6/14/2024", "venue": "Πλατεία Νερού"},
        {"date": "6/14/2024", "venue": "ΠΛΑΤΕΙΑ ΝΕΡΟΥ"},
    )

    result = clean(frame)

    assert [p.row for p in result.payloads] == [2]
    assert warnings_logged() == [
        "Rows 2 and 3 share 2024-06-14 at Πλατεία Νερού; the API keeps one concert per venue "
        "and day, row 3 skipped (see OQ-7)."
    ]


def test_W05_only_a_placeholder_leaves_no_artists(make_frame, warnings_logged) -> None:
    frame = make_frame({"artists": "κ.α."})

    result = clean(frame)

    assert result.payloads == []
    assert warnings_logged() == [
        "Row 2: placeholder artist 'κ.α.' dropped.",
        "Row 2: no artists left; row skipped.",
    ]


# --- Added before Part B: rule 3.3.4(f), length limits ---------------------------------


@pytest.mark.parametrize(
    ("overrides", "expected"),
    [
        pytest.param(
            {"event": "x" * 301},
            "Row 2: title is too long (301 > 300); row skipped.",
            id="title-301",
        ),
        pytest.param(
            {"notes": "y" * 4001},
            "Row 2: notes is too long (4001 > 4000); row skipped.",
            id="notes-4001",
        ),
    ],
)
def test_R334f_too_long_fields_skip_the_row(
    make_frame, warnings_logged, overrides, expected
) -> None:
    """{field} uses the payload's field names (title, notes); {len} first, then the limit."""
    result = clean(make_frame(overrides))

    assert result.payloads == []
    assert warnings_logged() == [expected]


def test_R334f_limits_are_inclusive(make_frame, warnings_logged) -> None:
    result = clean(make_frame({"event": "x" * 300, "notes": "y" * 4000}))

    assert len(result.payloads) == 1
    assert warnings_logged() == []


def test_R334f_runs_after_the_artist_rules(make_frame, warnings_logged) -> None:
    """(e) comes before (f): with only a placeholder AND a too-long title, the row is skipped
    for having no artists, and the length rule never speaks."""
    clean(make_frame({"event": "x" * 301, "artists": "κ.α."}))

    assert warnings_logged() == [
        "Row 2: placeholder artist 'κ.α.' dropped.",
        "Row 2: no artists left; row skipped.",
    ]
