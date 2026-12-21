"""Part A: normalize() must equal the API's SearchText.Normalize (D-43, rule 3.3.1)."""

import polars as pl
import pytest

from backline_import.normalize import normalize, normalize_expr

CASES = pytest.mark.parametrize(
    ("value", "expected"),
    [
        pytest.param("  Κύτταρο ", "κυτταρο", id="greek-trim-accent"),
        pytest.param("ΚΥΤΤΑΡΟ", "κυτταρο", id="greek-upper"),
        pytest.param("Motörhead", "motorhead", id="umlaut"),
        pytest.param("Sigur   Rós", "sigur ros", id="collapse-spaces"),
        pytest.param("Ημισκούμπρια", "ημισκουμπρια", id="greek-tonos"),
        pytest.param("ΟΔΥΣΣΕΑΣ", "οδυσσεασ", id="final-sigma"),
        pytest.param("Λunatics", "λunatics", id="mixed-script"),
        pytest.param("Mötley Crüe", "motley crue", id="two-umlauts"),
        pytest.param("Røyksopp", "røyksopp", id="o-slash-is-not-a-mark"),
        # Added in review: parity cases read off SearchText.cs, not listed in rule 3.3.1.
        pytest.param("ΑΝΕΜΟΣ ΚΑΙ ΗΛΙΟΣ", "ανεμοσ και ηλιοσ", id="two-final-sigmas"),
        pytest.param("क्षि", "कषि", id="spacing-mark-kept"),
        pytest.param(None, "", id="none"),
        pytest.param("   ", "", id="blank"),
    ],
)


@CASES
def test_AC01_normalize_matches_api(value: str | None, expected: str) -> None:
    assert normalize(value) == expected


@CASES
def test_AC01_normalize_expr_matches_api(value: str | None, expected: str) -> None:
    """The same cases through the expression inside a frame, the way clean() uses it."""
    frame = pl.DataFrame({"name": [value, "padding"]}, schema={"name": pl.String})

    result = frame.select(normalize_expr(pl.col("name")))

    assert result.to_series()[0] == expected
