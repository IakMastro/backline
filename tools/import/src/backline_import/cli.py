"""Command line entry point: settings from env, then the runner."""


def main(argv: list[str] | None = None) -> int:
    """backline-import [--dry-run] [--csv PATH] [--corrections PATH]. Settings come from env
    (or a .env file): BACKLINE_API_URL, BACKLINE_TOKEN, BACKLINE_SHEET_ID,
    BACKLINE_WORKSHEET (default 'Sheet1'), GOOGLE_SA_KEY."""
    raise NotImplementedError
