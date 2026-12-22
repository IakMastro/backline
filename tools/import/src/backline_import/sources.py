"""Where the sheet rows come from. Thin adapters: no cleaning here."""

import collections
from pathlib import Path
from typing import Protocol

import gspread
import polars as pl

from backline_import.clean import SheetFormatError


class SheetSource(Protocol):
    def read(self) -> pl.DataFrame:
        """All cells as strings, header from row 1."""
        ...


class GoogleSheetSource:
    """Reads one worksheet, as the text that the sheet shows. Never writes to it."""

    def __init__(self, key_file: Path, sheet_id: str, worksheet: str) -> None:
        self._key_file = key_file
        self._sheet_id = sheet_id
        self._worksheet = worksheet

    def read(self) -> pl.DataFrame:
        try:
            sheet = gspread.service_account(filename=self._key_file).open_by_key(self._sheet_id)
            data = sheet.worksheet(self._worksheet).get_all_values()
        except (
            gspread.exceptions.WorksheetNotFound,
            # What gspread raises when the sheet isn't shared with the service account.
            PermissionError,
            gspread.exceptions.SpreadsheetNotFound,
        ) as err:
            raise SheetFormatError(
                f"Cannot open worksheet '{self._worksheet}' in sheet '{self._sheet_id}'."
                " Check both names, and that the sheet is shared with the service account's email"
                " and that the Google Sheets API is enabled."
            ) from err

        if not data:
            raise SheetFormatError(f"Worksheet '{self._worksheet}' is empty.")

        headers = data[0]
        # gspread makes all rows equally wide, so stray cells to the right of the table add
        # empty headers. Polars would refuse repeated names too, but with a less helpful message.
        repeated_headers = collections.Counter(headers)

        if any(count > 1 for count in repeated_headers.values()):
            column_names = [
                header for header in dict.fromkeys(headers) if repeated_headers[header] > 1
            ]
            raise SheetFormatError(
                f"Worksheet '{self._worksheet}' has repeated column names: {column_names}."
                " Delete stray cells to the right of the table."
            )

        # gspread already pads the rows. This check is for the day that it doesn't.
        width = len(headers)
        for row_number, row in enumerate(data[1:], start=2):
            if len(row) > width:
                raise SheetFormatError(
                    f"Worksheet '{self._worksheet}' has values to the right of"
                    f" the table in row {row_number}."
                    " Delete stray cells to the right of the table."
                )

        schema = [(header, pl.String) for header in headers]
        padded = [row + [""] * (width - len(row)) for row in data[1:]]
        return pl.DataFrame(padded, orient="row", schema=schema)


class CsvSource:
    """Reads a CSV export of the sheet, for tests and for runs without Google."""

    def __init__(self, path: Path) -> None:
        self._path = path

    def read(self) -> pl.DataFrame:
        # Without these two, Polars guesses types and turns empty cells into null, and the
        # result would differ from GoogleSheetSource.
        return pl.read_csv(self._path, empty_string_is_null=False, infer_schema=False)
