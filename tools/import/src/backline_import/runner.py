"""The one place where source, cleaning and client meet."""

from collections.abc import Mapping
from dataclasses import dataclass

from backline_import.client import BacklineClient
from backline_import.sources import SheetSource


@dataclass(frozen=True)
class Summary:
    read: int
    blank: int
    skipped: int
    sent: int
    created: int
    already: int
    failed: int
    warnings: int


def run(
    source: SheetSource,
    client: BacklineClient | None,
    *,
    dry_run: bool,
    corrections: Mapping[str, str] | None = None,
) -> tuple[Summary, int]:
    """Returns the summary and the exit code: 0 ok (warnings allowed), 1 some rows failed,
    2 config or auth error."""
    raise NotImplementedError
