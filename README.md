# Backline

[![CI](https://github.com/IakMastro/backline/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/IakMastro/backline/actions/workflows/ci.yml)

Backline keeps track of your music hobbies: the CDs, DVDs and vinyl you own, and the concerts you've been to.

It's a personal project in early development. So far there's the API and a tool that imports concerts, and both run locally.

## Parts

| Part | Status | Where |
|---|---|---|
| API | 0.1.0 | [`api/`](api/README.md) |
| Import tool, to load concerts from a Google Sheet | 0.1.0, not released yet | [`tools/import/`](tools/import/README.md) |
| Web app | planned | |

## Getting started

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and Docker with Compose.

```bash
git clone https://github.com/IakMastro/backline.git
```

Then follow the [quick start of the API](api/README.md#quick-start). It takes you from an empty database to your first saved concert.

If your concerts are already in a Google Sheet, the [import tool](tools/import/README.md) can load them. It needs [uv](https://docs.astral.sh/uv/getting-started/installation/) as well.

## Repository layout

| Path | What's in it |
|---|---|
| `api/` | The API, its tests and its docs |
| `tools/import/` | The import tool, its tests and its docs |
| `deploy/` | Docker Compose file for the local database |
| `.github/` | CI, CodeQL and Dependabot |

## More

- [CHANGELOG.md](CHANGELOG.md): what changed
- [CONTRIBUTING.md](CONTRIBUTING.md): how to make a change

## Licence

[AGPL-3.0](LICENSE), version 3 only. You can use, change and share Backline. If you share a changed version, or let others use it over a network, you have to offer them its source code under the same licence.
