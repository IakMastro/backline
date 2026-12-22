# Changelog: Backline

Each part of Backline has its own version and changelog:

| Part | Version | Changelog |
|---|---|---|
| API | 0.1.0 | [api/CHANGELOG.md](api/CHANGELOG.md) |
| Import tool | 0.1.0, not released yet | [tools/import/CHANGELOG.md](tools/import/CHANGELOG.md) |

This file covers what the parts share: CI, the local database, docs and repository settings. These have no version, so they're listed by date.

## 2026-12-22

### Added

- The import tool in `tools/import/`, with its own README, changelog and contributing guide.
- A CI job for the import tool: linting, formatting and tests.
- Dependabot updates for its Python packages, once a week.
- VS Code settings that format Python with Ruff, and a recommendation for its extension.

## 2026-12-17

### Added

- README, changelog and contributing guide, for the project and for the API.
- The AGPL-3.0 licence.

## 2026-12-08

### Added

- CI on GitHub Actions: formatting, build and tests for every pull request and every push to `main`.
- CodeQL security scans, on every change and once a week.
- Dependabot updates for NuGet packages and GitHub Actions, once a week.
- NuGet lock files, so CI uses exactly the package versions that were tested.

### Security

- Workflows have read-only access unless they need more, and actions are pinned to a commit.

## 2026-11-30

### Added

- The repository, the .NET solution, and a Docker Compose file with PostgreSQL 17 for local development.
