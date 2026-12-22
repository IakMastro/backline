"""Command line entry point: settings from env, then the runner."""

import logging
import tomllib
from pathlib import Path
from typing import Annotated

import typer
from dotenv import load_dotenv

from backline_import.client import BacklineClient
from backline_import.runner import run
from backline_import.sources import CsvSource, GoogleSheetSource

# Logs go to stderr, which leaves stdout for the summary line.
logging.basicConfig(format="%(levelname)s %(name)s: %(message)s")
logger = logging.getLogger(__name__)

app = typer.Typer()


def is_inside_git_repo(file: Path) -> bool:
    """exists() rather than is_dir(), because .git is a file in a git worktree."""
    return any((folder / ".git").exists() for folder in file.parents)


@app.command()
def import_concerts(
    google_sa_key: Annotated[
        Path | None,
        typer.Option(
            envvar="GOOGLE_SA_KEY",
            exists=True,
            dir_okay=False,
            readable=True,
            # Follows symbolic links, so a link to a key inside a repository is refused too.
            resolve_path=True,
        ),
    ] = None,
    api_url: Annotated[str | None, typer.Option(envvar="BACKLINE_API_URL")] = None,
    # Hidden, because a token typed as an option ends up in the shell history.
    token: Annotated[str | None, typer.Option(envvar="BACKLINE_TOKEN", hidden=True)] = None,
    sheet_id: Annotated[str | None, typer.Option(envvar="BACKLINE_SHEET_ID")] = None,
    worksheet: Annotated[str | None, typer.Option(envvar="BACKLINE_WORKSHEET")] = "Sheet1",
    dry_run: Annotated[
        bool,
        typer.Option("--dry-run"),
    ] = False,
    csv: Annotated[Path | None, typer.Option("--csv", exists=True, dir_okay=False)] = None,
    corrections: Annotated[
        Path | None, typer.Option("--corrections", exists=True, dir_okay=False)
    ] = None,
):
    """Import concerts from a Google Sheet, or a CSV file, into Backline."""
    if google_sa_key is not None and is_inside_git_repo(google_sa_key):
        logger.error(
            f"The service-account key must live outside the repository: {google_sa_key}",
        )
        return 2

    # typer can't check these itself, because --dry-run and --csv need fewer settings.
    required = [
        ("BACKLINE_API_URL", api_url, True),
        ("BACKLINE_TOKEN", token, not dry_run),
        ("BACKLINE_SHEET_ID", sheet_id, not csv),
        ("GOOGLE_SA_KEY", google_sa_key, not csv),
    ]
    for name, value, needed in required:
        if needed and not value:
            logger.error(f"Missing setting: {name}")
            return 2

    corrections_map = None
    if corrections:
        with corrections.open("rb") as file:
            try:
                corrections_map = tomllib.load(file)
            # Invalid TOML, or a file that isn't UTF-8.
            except ValueError as err:
                logger.error(f"Cannot read the corrections file {corrections}: {err}")
                return 2

    client = None if dry_run else BacklineClient(base_url=api_url, token=token)
    source = CsvSource(csv) if csv else GoogleSheetSource(google_sa_key, sheet_id, worksheet)
    _, exit_code = run(source, client, dry_run=dry_run, corrections=corrections_map)
    return exit_code


def main(argv: list[str] | None = None) -> int:
    """backline-import [--dry-run] [--csv PATH] [--corrections PATH]. Settings come from env
    (or a .env file): BACKLINE_API_URL, BACKLINE_TOKEN, BACKLINE_SHEET_ID,
    BACKLINE_WORKSHEET (default 'Sheet1'), GOOGLE_SA_KEY."""
    # Before typer runs, or it wouldn't see the settings from .env.
    load_dotenv()

    try:
        # standalone_mode=False makes typer raise its errors and return the exit code,
        # instead of ending the program itself.
        return typer.main.get_command(app).main(args=argv, standalone_mode=False)
    except typer.TyperException as err:
        logger.error(err)
        return 2
