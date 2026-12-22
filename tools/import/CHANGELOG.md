# Changelog: Backline import tool

All notable changes to the import tool. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow [Semantic Versioning](https://semver.org/spec/v2.0.0.html). Before `1.0.0`, a minor version can contain breaking changes.

Changes to the rest of the repository are in the [root changelog](../../CHANGELOG.md).

## [Unreleased]

## [0.1.0] - 2026-12-22

The first version.

### Added

- **Import:** reads concerts from a Google Sheet and saves them through the API. Running it again creates no duplicates.
- **Cleaning:** checks dates, ratings, venues and lengths, splits artist lists, and drops placeholders and repeated artists. Each problem gives a warning with the row in the sheet.
- **Loose name matching:** the same as in the API, for artists and venues.
- **Dry run:** `--dry-run` checks the whole sheet without sending anything.
- **CSV files:** `--csv` reads a file instead of Google Sheets.
- **Corrections:** `--corrections` fixes misspelled artist names from a TOML file.
- **Retries:** three attempts per concert when the API can't be reached or returns a `5xx` error.
- **Summary and exit codes:** one line with all the counts, and `0`, `1` or `2` for scripts.

### Security

- A service-account key inside a git repository is refused, also through a symbolic link.
- The API token is never logged, and its option is hidden from `--help`.

### Known issues

- Rows that changed after they were imported aren't updated in Backline.
- Some problems with Google, such as no network connection or a damaged key file, end in a stack trace instead of a one-line error.
