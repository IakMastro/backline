# Changelog: Backline API

All notable changes to the API. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow [Semantic Versioning](https://semver.org/spec/v2.0.0.html). Before `1.0.0`, a minor version can contain breaking changes.

Changes to the rest of the repository are in the [root changelog](../CHANGELOG.md).

## [Unreleased]

### Changed

- **Code layout:** folders and namespaces are grouped by kind (`Models`, `Dtos`, `Endpoints`, `Services`, `Data`, `Auth`, `Options`, `Text`) instead of by feature. No change to the endpoints or the database.

## [0.1.0] - 2026-12-17

The first version.

### Added

- **Media:** create, read, replace, delete and list CDs, DVDs and vinyl, with search and a format filter. An item with a release year from before its format existed is saved, with a warning in the log.
- **Concerts:** create, read, replace, delete and list concerts, with a venue, a rating and a lineup in billing order. Filters for text, artist, venue, year and minimum rating.
- **Artists and venues:** lists with search and counts. Media and concerts share the same artists.
- **Loose name matching:** capitals, accents, extra spaces and the Greek final sigma don't matter when matching artists and venues.
- **Accounts:** every `/v1` endpoint needs a JWT, and each user sees only their own data.
- **Errors:** all in the Problem Details format, with `409` for duplicates.
- **Paging:** on every list, with a configurable default and maximum size.
- **Operations:** a health check, an OpenAPI document in development, and settings that are checked at startup.

### Security

- Line breaks in titles and names are removed before logging, so user text can't fake a log entry.
- `Microsoft.Bcl.Cryptography` is pinned to 10.0.16 because of [GHSA-jhxf-6qff-p2jg](https://github.com/advisories/GHSA-jhxf-6qff-p2jg).

### Upgrading a development database

The `ArtistsFromMedia` migration moves artist names from media items into their own table. Going back (`Down`) restores the names, but not different spellings: `opeth` comes back as `Opeth` if that was the oldest one.

### Known issues

- Artists and venues can't be renamed, merged or deleted through the API. They stay in the lists, with a count of 0, after their last concert or media item is gone.
