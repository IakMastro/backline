"""Where the sheet rows come from. Thin adapters: no cleaning here."""

from pathlib import Path
from typing import Protocol

import polars as pl


class SheetSource(Protocol):
    def read(self) -> pl.DataFrame:
        """All cells as strings, header from row 1."""
        ...


class GoogleSheetSource:
    def __init__(self, key_file: Path, sheet_id: str, worksheet: str) -> None:
        raise NotImplementedError

    def read(self) -> pl.DataFrame:
        raise NotImplementedError


class CsvSource:
    def __init__(self, path: Path) -> None:
        raise NotImplementedError

    def read(self) -> pl.DataFrame:
        raise NotImplementedError
