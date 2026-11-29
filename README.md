# fAInance

**fAInance** is a personal finance tracking application that helps users understand, control, and optimize their spending habits.

## Purpose

Unlike complex accounting systems, fAInance focuses on **clarity, simplicity, and everyday financial awareness**. It gives users an easy way to see where their money comes from, where it goes, and whether they are staying within their plans.

## Core Features

- **Income tracking** – record salaries, side income, and other earnings.
- **Expense tracking** – log everyday spending and organize it by category.
- **Monthly budgets** – set spending limits and see how actual spending compares.
- **Spending insights** – understand habits at a glance and spot opportunities to save.

## Guiding Principles

- **Clarity** – information is presented in a clear, readable way.
- **Simplicity** – no accounting knowledge required.
- **Everyday awareness** – quick, frequent check-ins instead of complex reports.

## Tech Stack

- **ASP.NET Core 8** + **Blazor** (Interactive Server render mode)
- **MongoDB** via the official `MongoDB.Driver`

## Architecture

```
src/
  fAInance.Web/        Web layer: Blazor pages & components, API controllers, exception → ProblemDetails mapping
  fAInance.Services/   Business layer: entities, services (business rules), MongoDB access, options
```

There is intentionally no repository layer — services talk to MongoDB directly through a small `MongoContext`.

### Entities

| Entity | Fields |
|---|---|
| **Category** | `Id`, `Name`, `Type` (Income/Expense), `Color`, `CreatedAt` |
| **Transaction** | `Id`, `Amount` (always positive), `Type` (Income/Expense), `CategoryId`, `Description`, `Date`, `CreatedAt` |

Business rules (enforced in the services layer):
- Category names are unique per type (case-insensitive).
- A transaction's category must exist and be of the same type as the transaction.
- A category that is used by transactions cannot be deleted or change its type.

## Getting Started

1. Start MongoDB on `localhost:27017`. Either:
   - **Without Docker** (Windows): run the helper script. On first run it downloads the official MongoDB
     Community Server zip (~800 MB) and keeps only `mongod.exe` in the git-ignored `.mongodb/` folder:
     ```
     .\scripts\mongo-local.ps1          # start (downloads on first run)
     .\scripts\mongo-local.ps1 -Status  # check
     .\scripts\mongo-local.ps1 -Stop    # stop
     ```
   - **With Docker**:
     ```
     docker compose up -d
     ```

   If MongoDB isn't reachable, the app still starts. Pages show a "Can't reach the database" message,
   the API returns `503`, and the app connects automatically once the server is up.
2. Run the app:
   ```
   dotnet run --project src/fAInance.Web
   ```
3. Open http://localhost:5115. A starter set of categories is seeded on first run.

Connection settings live in the `MongoDb` section of `src/fAInance.Web/appsettings.json`.

## Tests

```
dotnet test
```

`tests/fAInance.Services.Tests` holds xUnit integration tests for `CategoryService` and `TransactionService`.
They run against a real, throw-away MongoDB started by [EphemeralMongo](https://github.com/asimmon/ephemeral-mongo) —
no Docker or local MongoDB needed. On the first run EphemeralMongo downloads the MongoDB binaries from mongodb.org
and caches them (`%LOCALAPPDATA%\ephemeral-mongo` on Windows, `~/.local/share/ephemeral-mongo` on Linux).

A single `mongod` is shared by all tests through an xUnit collection fixture (`MongoFixture`), and every test
gets its own freshly created database that is dropped afterwards.

## REST API

| Method | Route | Description |
|---|---|---|
| GET | `/api/categories?type=Expense` | List categories (optionally by type) |
| GET/PUT/DELETE | `/api/categories/{id}` | Get, update, delete a category |
| POST | `/api/categories` | Create a category |
| GET | `/api/transactions?year=&month=&type=&categoryId=&limit=` | List transactions |
| GET/PUT/DELETE | `/api/transactions/{id}` | Get, update, delete a transaction |
| POST | `/api/transactions` | Create a transaction |
| GET | `/api/transactions/summary?year=&month=` | Monthly income, expenses, balance and per-category totals |

Validation errors return `400` and missing items `404`, both as RFC 7807 problem details.
