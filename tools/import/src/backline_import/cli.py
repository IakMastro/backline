"""Command line entry point: settings from env, then the runner."""

import logging
from pathlib import Path
from typing import Annotated

import typer
from dotenv import load_dotenv

logger = logging.getLogger(__name__)

app = typer.Typer()


def is_inside_git_repo(file: Path) -> bool:
    return any((folder / ".git").exists() for folder in file.parents)


@app.command()
def backup(
    google_sa_key: Annotated[
        Path | None,
        typer.Option(
            envvar="GOOGLE_SA_KEY",
            exists=True,
            dir_okay=False,
            readable=True,
            resolve_path=True,
        ),
    ] = None,
    api_url: Annotated[str | None, typer.Option(envvar="BACKLINE_API_URL")] = None,
    token: Annotated[str | None, typer.Option(envvar="BACKLINE_TOKEN", hidden=True)] = None,
    sheet_id: Annotated[str | None, typer.Option(envvar="BACKLINE_SHEET_ID")] = None,
    worksheet: Annotated[str | None, typer.Option(envvar="BACKLINE_WORKSHEET")] = "Sheet1",
    dry_run: Annotated[
        bool,
        typer.Option("--dry-run"),
    ] = False,
    csv: Annotated[Path | None, typer.Option("--csv")] = None,
    corrections: Annotated[Path | None, typer.Option("--corrections")] = None,
):
    if google_sa_key is not None and is_inside_git_repo(google_sa_key):
        logger.error(
            f"The service-account key must live outside the repository: {google_sa_key}",
        )
        return 2

    return 0


def main(argv: list[str] | None = None) -> int:
    """backline-import [--dry-run] [--csv PATH] [--corrections PATH]. Settings come from env
    (or a .env file): BACKLINE_API_URL, BACKLINE_TOKEN, BACKLINE_SHEET_ID,
    BACKLINE_WORKSHEET (default 'Sheet1'), GOOGLE_SA_KEY."""
    load_dotenv()
    return typer.main.get_command(app).main(args=argv, standalone_mode=False)
