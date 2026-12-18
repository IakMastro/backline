# HTTP requests

Ready-made requests for the API, for the [REST Client](https://marketplace.visualstudio.com/items?itemName=humao.rest-client) extension in VS Code.

## Setup

1. Start the database and the API as in the [API quick start](../api/README.md#quick-start).
2. Copy the token file and paste a token into it. `requests/.env` is gitignored.

   ```bash
   cp requests/.env.example requests/.env
   ```

   ```bash
   dotnet user-jwts create --project api/src/Backline.Api --name alice --output token
   ```

3. Open a `.http` file and click **Send Request** above a request.

## Files

| File | Requests |
|---|---|
| `health.http` | Health check and the OpenAPI document (no token needed) |
| `media.http` | Media items: create, list with filters, read, replace, delete, errors |
| `concerts.http` | Concerts: create, list with filters, read, replace, delete, errors |
| `artists.http` | Artist list with search and paging |
| `venues.http` | Venue list with search and paging |

In `media.http` and `concerts.http`, send the create request first: the requests after it reuse the new id.

Each file sets `@baseUrl` at the top. Change it there if the API runs on another port.
