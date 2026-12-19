# Contributing to the API

Start with the [general guide](../CONTRIBUTING.md) for branches, commits and pull requests. This page covers what is specific to the API. To get it running, follow the [quick start](README.md#quick-start).

## Code

- Code is grouped by kind, not by feature: entities in `Models/`, EF mappings in `Data/Configurations/`, request and response records in `Dtos/` (one record per file, in a subfolder per resource; `PagedResponse` stays at the top), endpoint groups in `Endpoints/`, and injected helpers such as the resolvers in `Services/`. Each folder is its own namespace, except the `Dtos/` subfolders: every DTO is in `Backline.Api.Dtos`.
- A new endpoint group needs `RequireAuthorization()`, and a call in `Program.cs`.
- **Every query filters on `OwnerId`.** If an item belongs to someone else, return the same `404` as for a missing one.
- Never return an entity from an endpoint. Use a DTO, and leave `OwnerId` out of it.
- Find or create artists and venues through `IArtistResolver` and `IVenueResolver`. They handle two requests that create the same name at once.
- If a request saves more than once, put it in a transaction.
- Compare names with `SearchText.Normalize`, and log user text through `LogSafe.Value`.
- Use `AsNoTracking()` only for reading. Changes to an untracked entity are never saved.

### Comments

Explain **why**, not what. If the code already says it, leave the comment out. Use `///` on types and members, and `//` inside methods.

## Migrations

Install the tool once:

```bash
dotnet tool install --global dotnet-ef --version "10.*"
```

After changing an entity or its mapping, add a migration:

```bash
dotnet ef migrations add YourMigrationName --project api/src/Backline.Api --output-dir Data/Migrations
```

- Read the generated code before you run it. Renames and moved data usually need changes by hand.
- A new required column on a table with data takes four steps: add it as nullable, fill it, make it required, then drop what it replaces. `ArtistsFromMedia` is an example.
- Test `Up` **and** `Down` with existing rows.
- Never edit a migration that is already on `main`. Add a new one.

## Tests

Run everything with `dotnet test`, or only the tests whose name contains some text:

```bash
dotnet test --filter-method "*Concurrent*"
```

- New behaviour needs a test, and a bug fix needs a test that fails without the fix.
- Test through HTTP where possible, and check the database as well when something is saved. A correct response doesn't prove that it was.
- Cover the refusals too (`400`, `404`, `409`), and check that they leave nothing behind.
- Names start with an ID for the requirement they check: `AC` must pass, `F` must fail cleanly, `W` must warn. For example `F02_Same_date_and_venue_returns_409_and_leaves_nothing_behind`.

## Packages

Package versions are locked in `packages.lock.json`. When you add or update a package, run `dotnet restore` and commit the changed lock files. CI fails if they don't match.

## Before you push

CI runs the same checks:

```bash
dotnet restore --locked-mode
```

```bash
dotnet format --verify-no-changes
```

```bash
dotnet build -c Release
```

```bash
dotnet test -c Release
```

Warnings count as errors. Then describe your change under `Unreleased` in [CHANGELOG.md](CHANGELOG.md).

## Releasing a version

1. Choose the number: a new minor version for features and breaking changes, a patch version for fixes.
2. Change `<Version>` in `src/Backline.Api/Backline.Api.csproj`.
3. In [CHANGELOG.md](CHANGELOG.md), move the `Unreleased` entries under the new version and date.
4. Update the version in [README.md](README.md) and in the [root changelog](../CHANGELOG.md).
