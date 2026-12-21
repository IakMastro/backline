"""Text normalisation that matches the API's SearchText.Normalize exactly (D-43).

The Polars expression is the single source of truth (D-49); normalize() reuses it.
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
        .str.replace_all("ς", "σ", literal=True)
        .str.normalize("NFC")
        .fill_null("")
    )


def normalize(value: str | None) -> str:
    """normalize_expr() applied to a single value. '' for None/blank."""
    expr = normalize_expr(pl.lit(value, dtype=pl.String))
    return pl.select(expr).item()
