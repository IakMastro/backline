# Backline import tool

Loads concerts from a Google Sheet into [Backline](../../README.md), through its [API](../../api/README.md). You can run it again at any time: concerts that are already there are left alone.

**Version:** 0.1.0, not released yet ([changelog](CHANGELOG.md)).

Built with Python 3.12, Polars, gspread, httpx and typer.

## Try it without Google

You need [uv](https://docs.astral.sh/uv/getting-started/installation/), which also installs Python if needed. Run everything on this page from `tools/import/`, unless it says otherwise.

This reads a made-up sheet and sends nothing:

```bash
BACKLINE_API_URL=http://localhost:5263 uv run backline-import --dry-run --csv tests/fixtures/fake_sheet.csv
```

The last line sums up the run:

```text
Read 8 rows · 1 blank · 2 skipped · 0 sent · 0 created · 0 already imported · 0 failed · 4 warnings (dry run)
```

## Import your sheet

### 1. Create a Google service account

A service account is a Google account for a program. This one only needs to read your sheet.

1. In the [Google Cloud console](https://console.cloud.google.com/), create a project and enable the **Google Sheets API** for it.
2. Create a service account. It needs no roles in the project.
3. Add a JSON key to it, and save the downloaded file **outside the repository**, for example as `~/.config/backline/sheets-sa.json`. The tool refuses a key that is inside a git repository.
4. Let only your own user read the key:

   ```bash
   chmod 600 ~/.config/backline/sheets-sa.json
   ```

5. Share your sheet with the service account's email address, as **Viewer**.

### 2. Start the API and create a token

Follow the [quick start of the API](../../api/README.md#quick-start), up to starting it. Then create a token, from the root of the repository:

```bash
dotnet user-jwts create --project api/src/Backline.Api --name alice --output token
```

The imported concerts belong to the user in the token, so use the same name every time.

### 3. Fill in the settings

```bash
cp .env.example .env
```

Then edit `.env`, which git ignores. The sheet id is the part of the sheet's address between `/d/` and `/edit`.

| Setting | Needed | Meaning |
|---|---|---|
| `BACKLINE_API_URL` | always | Where the API runs |
| `BACKLINE_TOKEN` | unless `--dry-run` | The token from step 2 |
| `BACKLINE_SHEET_ID` | unless `--csv` | Which Google Sheet to read |
| `BACKLINE_WORKSHEET` | no, default `Sheet1` | The name of the tab |
| `GOOGLE_SA_KEY` | unless `--csv` | The path to the service account's key |

Environment variables work too, and win over `.env`.

### 4. Run it

Start with a dry run. It reads and checks the sheet, but sends nothing:

```bash
uv run backline-import --dry-run
```

Fix what the warnings point out, then import:

```bash
uv run backline-import
```

## Options

| Option | What it does |
|---|---|
| `--dry-run` | Read and check everything, send nothing |
| `--csv PATH` | Read a CSV file instead of Google Sheets |
| `--corrections PATH` | Correct artist names, see [below](#correcting-artist-names) |

`--help` also lists the settings that can be given as options.

## What the sheet looks like

The first row has exactly these columns, in this order:

| Column | Becomes | Rules |
|---|---|---|
| `Event` | Title | At most 300 characters |
| `Καλλιτέχνης/ες` | Artists | 1 to 20 names separated by commas, headliner first |
| `Τοποθεσία` | Venue | Required |
| `Διοργανωτής` | Promoter | Optional |
| `Ημερομηνία` | Date | Shown as month/day/year, such as `6/25/2023` |
| `Βαθμολογία` | Rating | A whole number from 1 to 5 |
| `Παρατηρήσεις` | Notes | Optional, at most 4000 characters |

There's no column for the city, so it stays empty in Backline.

## How it behaves

- **A bad row doesn't stop the import.** A row that breaks a rule above is skipped, with a warning that names the row in the sheet. Rows without an event and artists count as blank, and give no warning.
- **Artist lists are tidied.** A name that is listed twice is kept once, and placeholders such as `κ.α.` ("and others") are dropped. Both give a warning.
- **Names are matched loosely**, as in the API: capitals, accents and extra spaces don't matter.
- **One concert per venue and day**, because that's the API's rule. The first row wins, and later ones are skipped with a warning.
- **Existing concerts are never changed.** A concert with the same date and venue counts as already imported, even if you've edited its row since. Change it through the API instead.
- **Temporary problems are retried.** If the API can't be reached or returns a `5xx` error, each concert gets three attempts.
- **The sheet is only read**, never written to.

The summary goes to standard output, and warnings and errors to standard error. The exit code tells how it went:

| Exit code | Meaning |
|---|---|
| `0` | Done, possibly with warnings |
| `1` | Some concerts couldn't be saved. Each one has an error with its row and the reason |
| `2` | A setting, the sheet or the token is wrong. A wrong token stops the import at the first refused concert |

### Correcting artist names

If your sheet spells an artist wrong, you can correct the name during the import. Write a [TOML](https://toml.io/) file with the wrong name on the left and the right one on the right:

```toml
"glas owls" = "Glass Owls"
"βορειοσ ανεμοσ" = "Βόρειος Άνεμος"
```

The left side has to be in the simplified form that the tool compares: lowercase, without accents, and with `σ` instead of `ς`. This prints it for any name:

```bash
uv run python -c "from backline_import.normalize import normalize; print(normalize('Βόρειος Άνεμος'))"
```

## If something goes wrong

| Message | What to check |
|---|---|
| `Missing setting: …` | The setting is empty or missing in `.env` |
| `The service-account key must live outside the repository` | Move the key, and update `GOOGLE_SA_KEY` |
| `Cannot open worksheet …` | The sheet id, the name of the tab, that the sheet is shared with the service account, and that the Google Sheets API is enabled |
| `Unexpected columns: …` | The first row, against the [table above](#what-the-sheet-looks-like) |
| `Token rejected …` | Create a new token, and update `BACKLINE_TOKEN` |
| `… after 3 attempts` | That the API is running at `BACKLINE_API_URL` |

## Project layout

```
tools/import/
├── src/backline_import/
│   ├── cli.py             Options, settings and the exit code
│   ├── runner.py          One import from start to finish, and the summary
│   ├── sources.py         Reads the rows from Google Sheets or a CSV file
│   ├── clean.py           Turns rows into concerts and warnings
│   ├── normalize.py       Name matching, the same as in the API
│   ├── models.py          The concert that is sent to the API
│   └── client.py          Sends concerts to the API, with retries
├── tests/                 One file per module, and a made-up sheet in fixtures/
└── .env.example           Settings to copy to .env
```

## Tests

```bash
uv run pytest
```

The tests need no Google account, API or network.

To change the code, see [CONTRIBUTING.md](CONTRIBUTING.md).
