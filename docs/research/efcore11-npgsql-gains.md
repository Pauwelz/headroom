# EF Core 11 and Npgsql 11: gains for Headroom (Pauwelz/headroom#175)

Date: 2026-12-13. Map: #170 (upgrade to .NET 11).
Tags: [docs] = from the official docs or release notes. [code] = Headroom source in this repo. [nuget] = NuGet feed.

## Answer

EF Core 11 gives Headroom one real query gain and several small ones. It gives no bulk-update gain.
Headroom has no Include, no split query and no JSON column today. Most headline features do not apply.
The upgrade work is small: the provider default and exception changes are the only items to check.

## Versions

- Headroom uses EF Core 10.0.15 and Npgsql provider 10.0.4. [code] src/Headroom/Headroom.csproj:24-30
- Npgsql.EntityFrameworkCore.PostgreSQL 11.0.0 is on NuGet, after rc.1 to rc.3. [nuget] https://api.nuget.org/v3-flatcontainer/npgsql.entityframeworkcore.postgresql/index.json
- The EF Core 11 "What's new" page still says "in development". Its last update is 2026-08-10. [docs] https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-11.0/whatsnew
- The EF Core 11 breaking-changes page was updated 2026-11-23. [docs] https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-11.0/breaking-changes
- The Npgsql 11.0 release notes give no date. [docs] https://www.npgsql.org/efcore/release-notes/11.0.html
- EF Core 11 needs the .NET 11 SDK and runtime. [docs] What's new, first paragraph.
- Not checked: the exact GA date of EF Core 11.0.0. Pin versions from NuGet at upgrade time.

## Gains that apply

### 1. Redundant to-one joins and ORDER BY keys removed (EF Core 11)

- Source: "Better SQL for to-one joins". Split queries lose the unneeded join. Reference-navigation keys leave the ORDER BY. Microsoft reports 29% faster (split) and 22% faster (single) in one benchmark. [docs] What's new, "LINQ and SQL translation".
- Headroom code: none today. The code has no `Include` and no `AsSplitQuery`. [code] grep over src/Headroom, excluding Migrations.
- Gain: none now. It would apply if a future query adds `Include`. Headroom joins by hand instead, for example src/Headroom/Endpoints/ProjectEndpoints.cs:55-56 and src/Headroom/Events/EventSender.cs:40-42.

### 2. Stripped no-op CASTs (EF Core 11)

- Source: "Stripping of no-op CASTs". EF removes a CAST to the type a column already has. This lets the database use an index. [docs] What's new.
- Headroom code: value-converted enum columns stored as string. [code] src/Headroom/Data/HeadroomDbContext.cs:77-78 (TimeOff StartPart and EndPart) and :106 (Project Status).
- Gain: small. Not shown to apply: the docs describe a SQL Server example. Not checked: whether Npgsql 10 emits a CAST for these columns. Test with `ToQueryString()` before you claim a gain.

### 3. GroupBy translation (EF Core 11)

- Source: "GroupBy enhancements". Aggregates over reference navigations use joins before grouping. [docs] What's new.
- Headroom code: [code] src/Headroom/Endpoints/ProjectEndpoints.cs:115-118 and src/Headroom/Events/EventRecorder.cs:97-99. Both group Allocations by ProjectId with Min, Max and Count.
- Gain: none expected. Both queries group on a scalar key and use no navigation. The listed changes target navigation and top-per-group cases.

### 4. Npgsql 11 default PostgreSQL version is 16

- Source: the default target moves from PostgreSQL 14 to 16. Use `SetPostgresVersion` to target another version. [docs] Npgsql 11.0 release notes, "Breaking changes".
- Headroom code: [code] src/Headroom/Program.cs:14-16 calls `UseNpgsql` with no `SetPostgresVersion`.
- Gain: EF can emit SQL for PostgreSQL 16 features. The notes do not list a specific saving for Headroom. Risk: an operator on PostgreSQL 14 or 15 must set `SetPostgresVersion(14, 0)`. Check the supported PostgreSQL range in the Headroom docs before the upgrade.

### 5. Migration tooling (EF Core 11 and Npgsql 11)

- Latest migration ID in the model snapshot. Two branches that add migrations now conflict in git. [docs] What's new, "Migrations". Headroom code: [code] src/Headroom/Migrations/HeadroomDbContextModelSnapshot.cs. Gain: catches diverged migration trees early. The expand-and-contract rule in docs/migrations.md stays the same.
- `dotnet ef database update --add`, `--connection` on `migrations remove`, `.config/dotnet-ef.json`. [docs] What's new. Gain: convenience only. Headroom applies migrations at start-up with `Database.Migrate()`. [code] src/Headroom/Program.cs:48
- `IsCreatedConcurrently()` indexes are dropped concurrently by migrations. [docs] Npgsql 11.0 notes. Headroom code: none. No index uses `IsCreatedConcurrently` today. [code] src/Headroom/Data/HeadroomDbContext.cs:41-131 lists the indexes.

## Features that do not apply

| Feature | Why it does not apply |
|---|---|
| Bulk update: no new `ExecuteUpdate`/`ExecuteDelete` feature appears in either source. | Headroom already uses both. [code] src/Headroom/Events/EventSender.cs:47, src/Headroom/Events/EventRetention.cs:15, src/Headroom/Auth/DbTicketStore.cs:16 and :50, src/Headroom/Auth/Connections.cs:19-20. No change needed. |
| Complex types and JSON columns with TPT/TPC. Indexes over JSON members (Npgsql). `JsonContains` and `JsonExists` with `ToJson()` (Npgsql). `EF.Functions.JsonPathExists` (PostgreSQL 17+). | The model has no JSON column and no inheritance. `Event.Payload` is a plain `string`. [code] src/Headroom/Data/Event.cs:10 |
| `MaxBy` and `MinBy` translation. | The one `MaxBy` runs on in-memory data. [code] src/Headroom/Capacity/CapacityRules.cs:33 |
| `FullJoin`, `JSON_CONTAINS`, vector search, full-text, temporal tables, `DateTrunc`. | The docs describe them for SQL Server, except `DateTrunc` and `JsonPathExists`, which Npgsql also lists. Headroom uses none of them. |
| PostgreSQL 18 `WITHOUT OVERLAPS` and `PERIOD` keys (Npgsql). | These need PostgreSQL 18. Headroom checks Allocation overlap in code, not in the database. Not evaluated: whether a temporal key would replace that check. This is a design question, not a gain from the upgrade. |
| Cosmos DB, SQLite, SQL Server changes. | Headroom uses PostgreSQL only. |

## Breaking changes to check at upgrade

- Npgsql: serialization failures (`40001`) and deadlocks (`40P01`) in `SaveChanges` now throw `DbUpdateConcurrencyException`. The default strategy no longer wraps transient errors in `InvalidOperationException`. [docs] Npgsql 11.0 notes. Check: any `catch` for these exceptions. A grep for `DbUpdateConcurrencyException` and `InvalidOperationException` handlers around SaveChanges is still to do.
- Npgsql: DI class rename to `NpgsqlEntityFrameworkServiceCollectionExtensions`. Rebuild is enough. [docs] Npgsql 11.0 notes.
- Npgsql: rolling back an initial migration drops enum, range and collation definitions. Headroom's first migration is old, so it does not matter. [docs] Npgsql 11.0 notes.
- EF Core: `Migrate()` throws when it finds no migrations. Headroom has migrations. No impact. [docs] Breaking changes. [code] src/Headroom/Migrations
- EF Core: new scaffolded migration class names include the timestamp, for example `_20261118152232_AddBlog`. The underscore can trigger CA1707 if warnings are errors. [docs] Breaking changes. Existing migrations do not change.
- EF Core: split queries throw `DbQueryConcurrencyException` on concurrent change. Headroom uses no split query. [docs] Breaking changes.
- EF Core: owned JSON collections without a key warn; same owned instance on two navigations throws. Headroom has no owned types in its own model. The OpenIddict model is out of scope here. [docs] Breaking changes.
- `Microsoft.EntityFrameworkCore.Tools` no longer references `Design`. Headroom already references `Design` directly. [docs] Breaking changes. [code] src/Headroom/Headroom.csproj:26
- Dependent packages: `Microsoft.AspNetCore.DataProtection.EntityFrameworkCore` (csproj:24) and `OpenIddict.EntityFrameworkCore` (csproj:34, currently 8.0.0-preview) must ship EF Core 11 builds. Not checked in this ticket.

## Optional follow-ups (not part of the upgrade)

- src/Headroom/Events/EventRecorder.cs:127 scans `Payload` with `Contains` on a text column. Its own comment says it is a deliberate shortcut. The Npgsql 11 JSON features need a jsonb column with `ToJson()`. They do not apply to a string column. No action now.

## Not verified

- No benchmark ran against Headroom. All speed numbers come from Microsoft's SQL Server benchmarks.
- No Npgsql 11 build or test ran. The claims come from the release notes only.
