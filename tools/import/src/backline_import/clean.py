"""Sheet rows -> payloads and warnings. Pure: no I/O besides logging."""

import logging
from collections.abc import Mapping
from dataclasses import dataclass

import polars as pl

from backline_import.models import ConcertPayload
from backline_import.normalize import normalize, normalize_expr

EXPECTED_COLUMNS = (
    "Event",
    "Καλλιτέχνης/ες",
    "Τοποθεσία",
    "Διοργανωτής",
    "Ημερομηνία",
    "Βαθμολογία",
    "Παρατηρήσεις",
)
# Compared after normalize().
PLACEHOLDER_ARTISTS = frozenset({"κ.α.", "κ.α", "και άλλους πολλούς που δεν τους θυμάμαι"})
normalized_placeholder_artists = frozenset([normalize(a) for a in PLACEHOLDER_ARTISTS])

# The API's own limits. Checking them here means that a dry run finds these rows too.
MAX_TITLE = 300
MAX_NOTES = 4000

logger = logging.getLogger(__name__)


class SheetFormatError(Exception):
    """The sheet's columns are not the ones this tool understands."""


@dataclass(frozen=True)
class CleanResult:
    payloads: list[ConcertPayload]
    warnings: list[str]
    blank_rows: int


def clean(frame: pl.DataFrame, corrections: Mapping[str, str] | None = None) -> CleanResult:
    """Validate columns, then turn sheet rows into payloads. Never raises for bad *data*:
    bad rows become warnings. Raises SheetFormatError if the columns don't match
    EXPECTED_COLUMNS."""
    if corrections is None:
        corrections = {}

    col_names = [col.strip() for col in frame.columns]
    if tuple(col_names) != EXPECTED_COLUMNS:
        raise SheetFormatError(
            f"Unexpected columns: {frame.columns}. Expected: {EXPECTED_COLUMNS}."
        )
    frame = frame.rename(str.strip)

    # offset=2 gives the row numbers that the sheet shows: the header is row 1.
    trimmed = frame.with_columns(pl.all().str.strip_chars()).with_row_index("row", offset=2)
    # strict=False turns a bad value into null, so it becomes a warning instead of an exception.
    rating = pl.col("Βαθμολογία").cast(pl.Int8, strict=False)
    date = pl.col("Ημερομηνία").str.to_date("%m/%d/%Y", strict=False)

    # The first rule that matches wins, so a row gets only one of these.
    # Blank rows go first: they can have a leftover rating of 0, which isn't worth a warning.
    checked = trimmed.with_columns(
        rating.alias("rating"),
        date.alias("date"),
        pl.when((pl.col("Event") == "") & (pl.col("Καλλιτέχνης/ες") == ""))
        .then(pl.lit("blank"))
        .when(rating.is_null() | ~rating.is_between(1, 5))
        .then(pl.format("Row {}: rating '{}' is outside 1–5; row skipped.", "row", "Βαθμολογία"))
        .when(date.is_null())
        .then(pl.format("Row {}: invalid date '{}'; row skipped.", "row", "Ημερομηνία"))
        .when(pl.col("Τοποθεσία") == "")
        .then(pl.format("Row {}: no venue; row skipped.", "row"))
        .alias("warning"),
    )

    blank = checked.filter(pl.col("warning") == "blank").height
    row_rules = checked.filter(pl.col("warning").is_not_null() & (pl.col("warning") != "blank"))
    kept = checked.filter(pl.col("warning").is_null()).drop("warning")

    # One line per artist, only for rows that are still kept: a skipped row needs no
    # artist warnings. pos is the place in the lineup.
    artists = (
        kept.select("row", pl.col("Καλλιτέχνης/ες").str.split(",").alias("artist"))
        .explode("artist")
        .with_columns(pl.col("artist").str.strip_chars())
        .filter(pl.col("artist") != "")
        .with_columns(pl.int_range(pl.len()).over("row").alias("pos"))
    )

    key = normalize_expr(pl.col("artist"))
    # Correct names before looking for duplicates, because a corrected name can be one.
    artists = artists.with_columns(
        is_placeholder=key.is_in(normalized_placeholder_artists)
    ).with_columns(
        artist=pl.when(pl.col("is_placeholder"))
        .then("artist")
        .otherwise(key.replace_strict(corrections, default=pl.col("artist")))
    )
    artists = artists.with_columns(
        is_dup=~pl.col("is_placeholder")
        & ~normalize_expr(pl.col("artist")).is_first_distinct().over("row", "is_placeholder")
    )

    artist_warnings = artists.filter(pl.col("is_placeholder") | pl.col("is_dup")).select(
        "row",
        "pos",
        pl.when(pl.col("is_placeholder"))
        .then(pl.format("Row {}: placeholder artist '{}' dropped.", "row", "artist"))
        .otherwise(pl.format("Row {}: duplicate artist '{}' ignored.", "row", "artist"))
        .alias("warning"),
    )

    good = (
        artists.filter(~pl.col("is_placeholder") & ~pl.col("is_dup"))
        .group_by("row", maintain_order=True)
        .agg(pl.col("artist").sort_by("pos").alias("artists"))
    )

    # A left join keeps the rows that have no artists left, so they get a warning too.
    joined = kept.join(good, on="row", how="left").with_columns(
        pl.when(pl.col("artists").is_null())
        .then(pl.format("Row {}: no artists left; row skipped.", "row"))
        .when(pl.col("artists").list.len().gt(20))
        .then(
            pl.format(
                "Row {}: {} artists, the API allows 20; row skipped.",
                "row",
                pl.col("artists").list.len(),
            )
        )
        .when(pl.col("Event").str.len_chars().gt(MAX_TITLE))
        .then(
            pl.format(
                "Row {}: title is too long ({} > {}); row skipped.",
                "row",
                pl.col("Event").str.len_chars(),
                MAX_TITLE,
            )
        )
        .when(pl.col("Παρατηρήσεις").str.len_chars().gt(MAX_NOTES))
        .then(
            pl.format(
                "Row {}: notes is too long ({} > {}); row skipped.",
                "row",
                pl.col("Παρατηρήσεις").str.len_chars(),
                MAX_NOTES,
            )
        )
        .alias("warning"),
    )

    list_rules = joined.filter(pl.col("warning").is_not_null())
    venue_key = normalize_expr(pl.col("Τοποθεσία"))

    group = ("date", venue_key)
    # Compare only rows that are still kept, so a skipped row can't push out a good one.
    venue_checked = (
        joined.filter(pl.col("warning").is_null())
        .drop("warning")
        .with_columns(
            same_day_venue=~venue_key.is_first_distinct().over("date"),
            first_row=pl.col("row").first().over(*group),
            first_venue=pl.col("Τοποθεσία").first().over(*group),
        )
    )
    venue_rule = venue_checked.filter(pl.col("same_day_venue")).select(
        "row",
        pl.format(
            "Rows {} and {} share {} at {}; "
            "the API keeps one concert per venue and day, row {} skipped (see OQ-7).",
            "first_row",
            "row",
            "date",
            "first_venue",
            "row",
        ).alias("warning"),
    )
    final = (
        venue_checked.filter(~pl.col("same_day_venue"))
        .drop("same_day_venue", "first_row", "first_venue")
        .with_columns(
            # Send an empty optional field as null, not as an empty text.
            pl.col("Διοργανωτής", "Παρατηρήσεις").replace("", None),
        )
    )

    # Sort by sheet row, then in the order the rules ran (stage), then by place in the lineup.
    all_warnings = pl.concat(
        [
            row_rules.select(
                "row", pl.lit(0).alias("stage"), pl.lit(0, pl.Int64).alias("pos"), "warning"
            ),
            artist_warnings.select("row", pl.lit(1).alias("stage"), "pos", "warning"),
            list_rules.select(
                "row", pl.lit(2).alias("stage"), pl.lit(0, pl.Int64).alias("pos"), "warning"
            ),
            venue_rule.select(
                "row", pl.lit(3).alias("stage"), pl.lit(0, pl.Int64).alias("pos"), "warning"
            ),
        ],
        how="vertical",
    ).sort("row", "stage", "pos")
    warnings = all_warnings["warning"].to_list()

    payloads = []
    for row in final.iter_rows(named=True):
        payloads.append(
            ConcertPayload(
                row=row["row"],
                title=row["Event"],
                date=row["date"],
                venue=row["Τοποθεσία"],
                city=None,  # the sheet has no city column
                promoter=row["Διοργανωτής"],
                rating=row["rating"],
                notes=row["Παρατηρήσεις"],
                artists=tuple(row["artists"]),
            )
        )

    for warning in warnings:
        logger.warning(warning)
    return CleanResult(payloads=payloads, warnings=warnings, blank_rows=blank)
