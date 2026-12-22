"""The one place where source, cleaning and client meet."""

import logging
from collections.abc import Mapping
from dataclasses import dataclass

from backline_import.clean import SheetFormatError, clean
from backline_import.client import AuthError, BacklineClient, Outcome
from backline_import.sources import SheetSource

logger = logging.getLogger(__name__)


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
    client: BacklineClient,
    *,
    dry_run: bool,
    corrections: Mapping[str, str] | None = None,
) -> tuple[Summary, int]:
    """Returns the summary and the exit code: 0 ok (warnings allowed), 1 some rows failed,
    2 config or auth error."""
    try:
        raw_data = source.read()
        results = clean(raw_data, corrections=corrections)
    except SheetFormatError as err:
        logger.error(err)
        return Summary(0, 0, 0, 0, 0, 0, 0, 0), 2
    sent = created = already = failed = 0

    exit_code = 0
    if not dry_run:
        for payload in results.payloads:
            try:
                outcome, message = client.post_concert(payload)
            # The API would refuse the other rows too. The summary still counts what was sent.
            except AuthError as err:
                logger.error(err)
                exit_code = 2
                break
            sent += 1
            match outcome:
                case Outcome.CREATED:
                    created += 1
                case Outcome.ALREADY:
                    already += 1
                case Outcome.FAILED:
                    failed += 1
                    logger.error(f"Row {payload.row} ({payload.title}): {message}")
                    exit_code = 1

    summary = Summary(
        read=len(raw_data),
        blank=results.blank_rows,
        skipped=len(raw_data) - results.blank_rows - len(results.payloads),
        sent=sent,
        created=created,
        already=already,
        failed=failed,
        warnings=len(results.warnings),
    )
    summary_line = (
        f"Read {summary.read} rows · {summary.blank} blank · {summary.skipped} skipped ·"
        f" {summary.sent} sent · {summary.created} created · {summary.already} already imported ·"
        f" {summary.failed} failed · {summary.warnings} warnings"
    )
    if dry_run:
        summary_line += " (dry run)"
    print(summary_line)
    return summary, exit_code
