# DocLedger

Upload financial PDFs, have a local model find the values you care about, and chart them.
ASP.NET Core REST API (.NET 10), EF Core + SQLite, JWT auth, React (Vite) + Recharts.

## How it works

1. **Upload**: the API checks the file is a PDF (10 MB, 50 pages max) and reads its text with PdfPig.
2. **Extract**: a local LLM, run by [Ollama](https://ollama.com), is asked for each field you track.
3. **Verify**: a value is kept only if it appears whole in the PDF's own text. Amounts are parsed by C#, not the model.
4. **Store**: values, source line and page go into SQLite. The PDF is not saved.
5. **Query and chart**: per-field series, monthly totals and summary figures.

Verification stops invented values. It cannot tell that the model picked the *wrong* real number
(say, year-to-date instead of current), so check the "Found in" line and use field hints.

## Run it

Needs the .NET 10 SDK, Node 20.19+ and Ollama.

```bash
ollama pull qwen2.5:3b          # about 2 GB, once
dotnet test
dotnet run --project src/DocLedger.Api      # http://localhost:5080, docs at /scalar/v1
```

```bash
cd client && npm install && npm run dev     # http://localhost:5173
```

Register an account; it starts with three example fields (Net Pay, Total Amount Due, Ending Balance).

If uploads time out, set `Ollama:Model` in `src/DocLedger.Api/appsettings.json` to `qwen2.5:1.5b`.

`samples/` has six fictional statements, an answer key and `add-fields.mjs`, which adds matching fields
(run it with `DL_EMAIL` and `DL_PASSWORD` set while the API is running).

## Transaction categories

Activity rows are read directly from the statement text and sorted by keyword rules in `Categories.cs`.
The model is asked only about descriptions no rule matches. Account headings are listed in `TransactionParser.cs`.

## Statements to CSV

Tabula-style table extraction (`StatementTableExtractor.cs`): no model, nothing saved. Image-only PDFs need a
text layer first. Rows whose amount disagrees with the running balance are marked `CHECK`.

## Privacy

- The app only accepts a localhost Ollama address and refuses models named `*cloud`.
- Each user sees only their own fields, documents and values.
- `docledger.db` is **not encrypted** and holds amounts and the lines they came from. It is git-ignored.
- The JWT key in `appsettings.Development.json` is for local development only.

## API

All except auth need `Authorization: Bearer <token>`.

| Method | Route | Notes |
|---|---|---|
| POST | `/api/auth/register`, `/api/auth/login` | Returns a JWT |
| GET, POST | `/api/fields` | What to look for. Kinds: Money, Number, Date, Text |
| DELETE | `/api/fields/{id}` | Also removes its values |
| GET | `/api/fields/{id}/insights?from=&to=` | Summary, series, monthly totals |
| POST | `/api/documents` | Multipart `file`, optional `documentDate` |
| GET | `/api/documents?search=&page=&pageSize=` | Search covers file names and source lines |
| GET, DELETE | `/api/documents/{id}` | |
| PUT | `/api/documents/{id}/date` | Correct the document date |
| POST | `/api/tables/csv` | Multipart `files`; returns CSV text and a per-file summary |
| GET | `/api/transactions?month=yyyy-MM` | Categorized transactions; latest month by default |

## Limits

- Digital PDFs only (no OCR). US number and date formats.
- One value per field per document.
- Upload waits for the model, which can take a while on CPU.
- Schema is created with `EnsureCreated()` in Development. Use EF migrations before changing the model on data you want to keep.
