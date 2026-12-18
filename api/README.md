# Backline API

The API behind [Backline](../README.md). It stores your music collection (CDs, DVDs and vinyl) and the concerts you've been to.

**Version:** 0.1.0 ([changelog](CHANGELOG.md)). It's in early development, has only been run locally so far, and can still change in breaking ways.

Built with .NET 10, ASP.NET Core Minimal APIs, EF Core and PostgreSQL 17.

## Quick start

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and Docker with Compose. Run everything from the root of the repository.

1. Start the database. Change the password in `deploy/.env` first if you like.

   ```bash
   cp deploy/.env.example deploy/.env
   ```

   ```bash
   docker compose -f deploy/compose.yaml up -d --wait
   ```

2. Tell the API how to connect. User secrets are stored outside the repository, so the password never ends up in git.

   ```bash
   dotnet user-secrets set "ConnectionStrings:Backline" "Host=localhost;Port=5432;Database=backline;Username=postgres;Password=change-me" --project api/src/Backline.Api
   ```

3. Create a token for a made-up user. Do this before starting the API, because the first token also creates the signing key.

   ```bash
   TOKEN=$(dotnet user-jwts create --project api/src/Backline.Api --name alice --output token)
   ```

   This command also rewrites `appsettings.Development.json` in a different layout. Nothing important changes, so leave that file out of your commits.

4. Start the API. In development it creates and updates the tables by itself.

   ```bash
   dotnet run --project api/src/Backline.Api
   ```

5. In a second terminal, set `TOKEN` again as in step 3 and save a concert:

   ```bash
   curl -X POST http://localhost:5263/v1/concerts \
     -H "Authorization: Bearer $TOKEN" \
     -H "Content-Type: application/json" \
     -d '{"title": "Summer Night", "date": "2026-07-04", "venue": "Example Arena", "city": "Athens", "rating": 5, "artists": ["Headliner", "Support Act"]}'
   ```

## Endpoints

Everything under `/v1` needs a token.

| Method and path | What it does |
|---|---|
| `GET`, `POST /v1/media` | List items, or add one |
| `GET`, `PUT`, `DELETE /v1/media/{id}` | Read, replace or delete an item |
| `GET`, `POST /v1/concerts` | List concerts, or add one |
| `GET`, `PUT`, `DELETE /v1/concerts/{id}` | Read, replace or delete a concert |
| `GET /v1/artists` | List artists, with how many concerts and media items each one has |
| `GET /v1/venues` | List venues, with how many concerts each one has |
| `GET /health` | `Healthy` when the database can be reached |
| `GET /openapi/v1.json` | The OpenAPI document, with every field (development only) |

There's no endpoint to create an artist or a venue. They're created when a media item or concert first mentions them, and they stay in the lists when nothing uses them any more.

### Filters and order

Filters can be combined. Every list also takes `page` and `pageSize`.

| List | Filters | Order |
|---|---|---|
| `/v1/media` | `search` (title or artist), `format` (`cd`, `dvd`, `vinyl`) | Artist, then title |
| `/v1/concerts` | `search` (title, artist or venue), `artist`, `venue`, `year`, `minRating` | Newest first |
| `/v1/artists` | `search` | Most concerts first |
| `/v1/venues` | `search` | Most concerts first |

`search` finds part of a text. `artist` and `venue` match the whole name.

## How it behaves

- **Your data only.** Each user sees only their own data. Someone else's item returns `404`, as if it didn't exist.
- **Names are matched loosely.** Capitals, accents and extra spaces don't matter, so `Κύτταρο` and `ΚΥΤΤΑΡΟ` are the same venue. The first spelling is kept, and a different one is logged as a warning. Titles are different: there, accents do count.
- **Lineups keep their order.** `artists` is a list of 1 to 20 names, headliner first.
- **`PUT` replaces everything**, including the lineup. Optional fields you leave out become empty.
- **A city is only filled in, never changed.** It's saved if the venue doesn't have one yet.
- **Errors** use the [Problem Details](https://www.rfc-editor.org/rfc/rfc9457) format:

| Status | When |
|---|---|
| `400` | A field is missing or invalid, an artist is listed twice, or `page` or `pageSize` is below 1 |
| `401` | The token is missing or not valid |
| `404` | It doesn't exist, or it isn't yours |
| `409` | You already have it: the same concert date and venue, or the same format, artist, title and year |

## Configuration

Settings come from `appsettings.json`, user secrets (development only) and environment variables. In a variable name, write `__` instead of `:`.

| Setting | Default | Meaning |
|---|---|---|
| `ConnectionStrings:Backline` | none, required | The PostgreSQL connection string |
| `Backline:Paging:DefaultPageSize` | `20` | Used when a request has no `pageSize` |
| `Backline:Paging:MaxPageSize` | `100` | Larger requests are reduced to this. At most 500 |
| `Backline:Database:MigrateOnStartup` | `false`, `true` in development | Update the tables when the API starts |
| `Authentication:Schemes:Bearer:…` | development tokens only | Which tokens are accepted. Other environments need their own issuer, audience and signing key |

The API doesn't start if the connection string is missing or a paging value is out of range.

## Project layout

```
api/
├── src/Backline.Api/
│   ├── Auth/              The current user and the OpenAPI bearer scheme
│   ├── Data/              DbContext, EF mappings (Configurations/) and Migrations/
│   ├── Dtos/              Request and response records, one per file, in a folder per resource
│   ├── Endpoints/         One endpoint group per resource
│   ├── Models/            Entities and enums
│   ├── Options/           Settings bound from the Backline section
│   ├── Services/          Artist and venue resolvers
│   ├── Text/              Name matching and log-safe text
│   └── Program.cs         Services, settings and endpoint mapping
└── tests/Backline.Api.Tests/
    ├── Endpoints/         API tests per resource
    ├── HostSetup/         Startup and settings
    ├── Infrastructure/    Test host, database container, tokens
    └── Migrations/        Data migration tests
```

## Tests

```bash
dotnet test
```

The tests run the real API against a temporary PostgreSQL container, so Docker has to be running. They don't touch your local database.

To change the code, see [CONTRIBUTING.md](CONTRIBUTING.md).
