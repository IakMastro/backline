"""Decides when two names are the same. Must match the API's SearchText.Normalize exactly,
or the tool and the API would disagree about duplicates.

normalize_expr() holds the rules, and normalize() reuses it, so there is only one version.
"""

import polars as pl


def normalize_expr(expr: pl.Expr) -> pl.Expr:
    """Same pipeline as the API's SearchText.Normalize, as a Polars expression: trim,
    collapse whitespace, NFD, drop combining marks (category Mn), lowercase, map 'ς' to 'σ',
    NFC. Null or blank → ''."""
    return (
        expr.str.strip_chars()
        .str.replace_all(r"\s+", " ")
        .str.normalize("NFD")
        .str.replace_all(r"\p{Mn}", "")
        .str.to_lowercase()
        # After lowercasing, because that turns a 'Σ' at the end of a word into 'ς'.
        .str.replace_all("ς", "σ", literal=True)
        .str.normalize("NFC")
        .fill_null("")
    )


def normalize(value: str | None) -> str:
    """normalize_expr() applied to a single value. '' for None/blank."""
    expr = normalize_expr(pl.lit(value, dtype=pl.String))
    return pl.select(expr).item()
