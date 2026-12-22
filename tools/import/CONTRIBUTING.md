# Contributing to the import tool

Start with the [general guide](../../CONTRIBUTING.md) for branches, commits and pull requests. This page covers what is specific to the import tool. To get it running, see [Try it without Google](README.md#try-it-without-google). Run all commands from `tools/import/`.

## Code

- `clean.py`, `normalize.py` and `models.py` do no I/O besides logging. Only `sources.py` talks to Google, and only `client.py` talks to the API. `runner.py` is where they meet.
- Import only through the API, never straight into the database. The API's checks then apply to imported concerts too.
- Clean with Polars expressions, not with a Python loop over the rows.
- **Bad data gives a warning, not an exception.** Name the row as the sheet shows it, so the header is row 1.
- Something that makes the whole sheet unusable raises `SheetFormatError`. `run` turns it into one line and exit code `2`.
- Compare names with `normalize_expr`, or `normalize` for a single value. They must give the same result as `SearchText.Normalize` in the API, so change both together, with the same test cases.
- Read every cell as text. Google Sheets and CSV files have to give `clean` the same input.
- Call `time.sleep(...)` through `import time`. The tests replace it there.

### Comments

Explain **why**, not what. If the code already says it, leave the comment out. Use docstrings on modules, classes and functions, and `#` inside them.

## Keep private things out

- The service account's key stays outside the repository, and your settings go in `.env`. Git ignores `.env` and `*.json` in this folder, but that's only the safety net.
- Never log the token or anything from the key.
- The test sheet, `tests/fixtures/fake_sheet.csv`, is made up. Don't copy rows from a real one.

## Tests

Run everything with `uv run pytest`, or only the tests whose name contains some text:

```bash
uv run pytest -k AC09
```

- New behaviour needs a test, and a bug fix needs a test that fails without the fix.
- No test uses the network, your `.env` or your settings. `conftest.py` takes care of that. Fake the API with `httpx.MockTransport`, and Google by replacing `gspread.service_account`.
- Check the exact text of warnings and errors. It's what people use to find the row.
- Most names start with an ID for the requirement they check: `AC` must pass, `F` must fail cleanly, `W` must warn, and `R` is a detailed rule. For example `test_F02_one_bad_row_does_not_stop_the_others`.

## Packages

Add a package with `uv add`, or `uv add --dev` for one that only development needs. Commit `uv.lock` together with `pyproject.toml`.

## Before you push

CI runs the same checks:

```bash
uv sync --locked
```

```bash
uv run ruff check
```

```bash
uv run ruff format --check
```

```bash
uv run pytest
```

`uv run ruff format` fixes the formatting. Then describe your change under `Unreleased` in [CHANGELOG.md](CHANGELOG.md).

## Releasing a version

1. Choose the number: a new minor version for features and breaking changes, a patch version for fixes.
2. Set it with `uv version 0.2.0`, which changes `pyproject.toml` and `uv.lock`.
3. In [CHANGELOG.md](CHANGELOG.md), move the `Unreleased` entries under the new version and date.
4. Update the version in [README.md](README.md), the [root README](../../README.md) and the [root changelog](../../CHANGELOG.md).
