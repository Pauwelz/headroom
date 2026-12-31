# .NET 11 breaking changes that affect Headroom

Ticket: #173. Map: #170. Research date: 2026-12-13.

## Answer

No documented .NET 11, ASP.NET Core 11, Blazor 11 or EF Core 11 breaking change forces a code change in Headroom.
Four changes need a check or a test run after the upgrade. Six housekeeping items follow from the version bump.
Everything else does not touch Headroom. The three lists hold 111 items: 67 in .NET 11, 22 in ASP.NET Core 11 and 22 in EF Core 11 (including Microsoft.Data.Sqlite).

## Sources

All pages are on learn.microsoft.com. "Updated" is the `updated_at` date of the page.

| Page | Updated |
| --- | --- |
| [Breaking changes in .NET 11](https://learn.microsoft.com/en-us/dotnet/core/compatibility/11) | 2026-11-23 |
| [Breaking changes in ASP.NET Core 11](https://learn.microsoft.com/en-us/aspnet/core/breaking-changes/11/overview) | 2026-11-11 |
| [Breaking changes in EF Core 11](https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-11.0/breaking-changes) | 2026-11-23 |
| [Migrate from ASP.NET Core 10 to 11](https://learn.microsoft.com/en-us/aspnet/core/migration/100-to-110) | 2026-10-31 |

Item pages are cited in the tables. Their dates are from 2026-06-11 to 2026-11-23.
The .NET 11 page says it is a work in progress and not a complete list.

Not covered: third-party packages. Microsoft publishes no breaking-change list for them.
See "Open risks".

## Changes that need a check

| Change | Why it matters | Hit (file:line) | Action |
| --- | --- | --- | --- |
| [Automatic CSRF protection](https://learn.microsoft.com/en-us/aspnet/core/migration/100-to-110#automatic-csrf-protection) and [Blazor SSR defers antiforgery to middleware](https://learn.microsoft.com/en-us/aspnet/core/breaking-changes/11/blazor-server-side-rendering-deferred-cross-site-request-forgery-protection) (behavior) | `WebApplication.CreateBuilder` now adds a middleware. It checks `Sec-Fetch-Site` and `Origin` for endpoints that opt in to antiforgery. It covers Blazor SSR endpoints and minimal APIs that bind form data. Plain JSON endpoints do not change. | `src/Headroom/Program.cs:83` calls `app.UseAntiforgery()`: no change for the Blazor endpoint, which keeps token validation. `src/Headroom/Auth/ApiAntiforgery.cs:30` validates tokens by hand. `src/Headroom/Endpoints/OAuthEndpoints.cs:33` uses `DisableAntiforgery()` and reads the form with `ReadFormAsync` at lines 67 and 121. | Run the OAuth and MCP tests. A `400` on a cross-origin form post means the new check rejected it. Keep `UseAntiforgery()`. |
| [Hosting emits OpenTelemetry HTTP tags by default](https://learn.microsoft.com/en-us/aspnet/core/breaking-changes/11/http-activity-otel-semconv) (behavior, updated 2026-06-11) | The server `Activity` now carries the semantic-convention tags. Tags can appear twice with the OpenTelemetry instrumentation. `Activity.StatusDescription` is no longer set. `http.server.request.duration` gets an `error.type` dimension for 5xx. | `src/Headroom/Telemetry/HeadroomTelemetry.cs:62-67` filters `AspNetCoreTraceInstrumentationOptions`. `:78-79` adds `AddAspNetCoreInstrumentation()`. `src/Headroom/Telemetry/HeadroomTelemetry.cs:55-90` also holds the tag code for privacy (ADR 0016). | Upgrade `OpenTelemetry.Instrumentation.AspNetCore` and the Azure Monitor distro to versions that skip the built-in tags. Check that the privacy rule still holds: the new tags include `url.path` and `user_agent.original`. Check the telemetry tests. |
| [Uri parsing and UriBuilder validation](https://learn.microsoft.com/en-us/dotnet/core/compatibility/networking/11/uri-parsing-validation) (behavior) | Stricter IPv6 parsing, and `UriBuilder.Host` rejects composite values. | `src/Headroom.Client/Shell/UrlRules.cs:17` uses `Uri.TryCreate(..., UriKind.Absolute, ...)` on user input. `src/Headroom/Auth/OAuthSetup.cs:16,33` uses `new Uri(Instance)`. No `UriBuilder` use. | No code change. A URL such as `http://[::]extra` now fails `TryCreate`. That is the correct result. Add one `UrlRules` test for it only if you want proof. |
| [Empty strings in chained configuration](https://learn.microsoft.com/en-us/dotnet/core/compatibility/extensions/11/chained-configuration-empty-string) (behavior) | Affects `AddConfiguration` only. | No `AddConfiguration` call in `src/` or `tests/`. `src/Headroom/Program.cs:50` reads `Configuration["Seed:PlannerEmail"]` directly. | None. |

## Housekeeping from the version bump

| Item | Source | Hit | Action |
| --- | --- | --- | --- |
| Set `TargetFramework` to `net11.0` | [Migration guide](https://learn.microsoft.com/en-us/aspnet/core/migration/100-to-110#update-the-target-framework) | `src/Headroom/Headroom.csproj:4`, `src/Headroom.Client/Headroom.Client.csproj:4`, `tests/Headroom.Tests/Headroom.Tests.csproj:4` | Edit the three files. |
| Set `Microsoft.AspNetCore.*`, `Microsoft.EntityFrameworkCore.*`, `Microsoft.Extensions.*` to 11.0.0 or later | [Migration guide](https://learn.microsoft.com/en-us/aspnet/core/migration/100-to-110#update-package-references) | `src/Headroom/Headroom.csproj:23-26,38`, `src/Headroom.Client/Headroom.Client.csproj:13-14`, `tests/Headroom.Tests/Headroom.Tests.csproj:14` (all 10.0.15). `Microsoft.Extensions.TimeProvider.Testing` is at 10.11.1 (`tests/Headroom.Tests/Headroom.Tests.csproj:16`). | Bump together. |
| Update the `dotnet-ef` tool | [EF Core 11 docs](https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-11.0/breaking-changes) | `dotnet-tools.json` pins 10.0.14. | Bump to 11.0.x. |
| EF tools no longer pull in `Microsoft.EntityFrameworkCore.Design` (low) | [EF Core 11](https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-11.0/breaking-changes#ef-tools-packages-no-longer-reference-microsoftentityframeworkcoredesign) | `src/Headroom/Headroom.csproj:26` already references `Design` directly. | None. |
| Scaffolded migration class names include the timestamp, for example `_20261118152232_AddBlog` (low). CA1707 can fail the build. | [EF Core 11](https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-11.0/breaking-changes#scaffolded-migration-class-names-now-include-the-migration-id) | `Directory.Build.props:6` sets `TreatWarningsAsErrors=true`. No `.editorconfig` is tracked. Existing migrations are in `src/Headroom/Migrations/`. | On the first new migration, if CA1707 fires, add `[Migrations/*.cs] dotnet_diagnostic.CA1707.severity = none` to an `.editorconfig`. Update `docs/migrations.md` if it names classes. |
| CI SDK version | [Migration guide](https://learn.microsoft.com/en-us/aspnet/core/migration/100-to-110#update-the-net-sdk-version-in-globaljson) | `.github/workflows/ci.yaml:79` has `dotnet-version: 10.0.x`. `global.json` has no SDK pin. | Set `11.0.x`. Check the runtime image in the release workflow. |

Lock files: `RestorePackagesWithLockFile` is on (`Directory.Build.props:8`).
Three `packages.lock.json` files are tracked. The bump rewrites them. Commit the regenerated files in the upgrade PR.
The NuGet changes ([locks directory](https://learn.microsoft.com/en-us/dotnet/core/compatibility/sdk/11/nuget-locks-directory-linux), [global packages folder search](https://learn.microsoft.com/en-us/dotnet/core/compatibility/sdk/11/restore-global-packages-folder-version-search)) do not change the lock file format.
Use SDK 11.0.200 or later on every machine that restores at the same time. Mixed SDK versions use different lock directories.

## Changes checked and found not to hit

| Change | Evidence |
| --- | --- |
| [IHost.RunAsync throws when a BackgroundService fails](https://learn.microsoft.com/en-us/dotnet/core/compatibility/extensions/11/ihost-runasync-stopasync-throw-backgroundservice-failure) | `EventSenderService` (`src/Headroom/Events/EventSender.cs:95`) catches in `ExecuteAsync` (`:97-107`) and does not throw out. `EventBacklogGauge` is an `IHostedService`, not a `BackgroundService` (`src/Headroom/Telemetry/EventBacklogGauge.cs:9`). Low exposure. |
| [DI scope disposal aggregates exceptions](https://learn.microsoft.com/en-us/dotnet/core/compatibility/extensions/11/dependency-injection-disposal-exceptions) | 8 `CreateScope` calls in `src/`. No `catch` around scope disposal, and no throwing `Dispose`. No code change. |
| [OpenID Connect `max_age` validates `auth_time`](https://learn.microsoft.com/en-us/aspnet/core/breaking-changes/11/openid-connect-max-age-validates-auth-time) | `src/Headroom/Auth/CompanyLogin.cs:68-87` configures OpenID Connect. No `MaxAge` or `max_age` in `src/Headroom/Auth/`. Not triggered unless a request sets `max_age`. |
| [Microsoft.OpenApi upgraded to 3.x](https://learn.microsoft.com/en-us/aspnet/core/breaking-changes/11/microsoft-openapi-3x) | `AddOpenApi()` and `MapOpenApi()` run in Development only (`src/Headroom/Program.cs:18,58`). No transformers. |
| [Obsolete Blazor APIs removed](https://learn.microsoft.com/en-us/aspnet/core/breaking-changes/11/blazor-obsolete-apis-removed) | No use of `PreferExactMatches`, `AddDataAnnotationsValidation`, `SignOutSessionStateManager` or the other removed APIs. `src/Headroom.Client/Routes.razor:1` uses `Router` with `AppAssembly` and `NotFoundPage` only. |
| [WebAssemblyHostBuilder loads environment variables](https://learn.microsoft.com/en-us/aspnet/core/breaking-changes/11/wasm-env-vars-in-configuration) | `src/Headroom.Client/Program.cs:7` uses `CreateDefault`. The client reads no configuration keys. |
| [HttpClient metrics use observable counters](https://learn.microsoft.com/en-us/dotnet/core/compatibility/networking/11/http-metrics-observable-counters) | No `MeterListener` in `src/` or `tests/`. OpenTelemetry pulls these metrics. |
| [Kestrel tightens HTTP protocol compliance](https://learn.microsoft.com/en-us/aspnet/core/breaking-changes/11/kestrel-strict-protocol-compliance) | Affects non-compliant clients or proxies only. Not a code hit. Watch MCP clients and the reverse proxy after deploy. |
| [QuickGrid renders links](https://learn.microsoft.com/en-us/aspnet/core/breaking-changes/11/quickgrid-controls-render-as-links) | No `QuickGrid` in `src/`. The UI uses MudBlazor. |
| [DateOnly and TimeOnly TryParse throw for invalid input](https://learn.microsoft.com/en-us/dotnet/core/compatibility/core-libraries/11/dateonly-timeonly-tryparse-argumentexception) | No `DateOnly.TryParse` or `TimeOnly.TryParse` in `src/` or `tests/`. |
| [Math.Round returns correctly rounded results](https://learn.microsoft.com/en-us/dotnet/core/compatibility/core-libraries/11/math-round-digits) | Rounding calls exist: `src/Headroom.Client/Schedule/ScheduleGrid.razor:412`, `src/Headroom.Client/Utilisation/UtilisationBand.cs:23,36`, `tests/Headroom.Tests/Capacity/CapacityRulesTests.cs:138`, `tests/Headroom.Tests/Shell/ProjectTimelineTests.cs:41`. The doc concerns the `digits` overloads for double. The decimal values here are exact, so a change is unlikely. The unit tests cover them. |
| EF Core 11: no migrations found now throws | `src/Headroom/Program.cs:48` calls `Migrate()` and the project has migrations. Not hit. |
| EF Core 11: split queries throw on concurrent changes, owned JSON collections, `Property` for primitive collections, owned instance shared between navigations, `SqlVector` | No `AsSplitQuery`, `OwnsMany`, `OwnsOne`, `ToJson`, `ComplexCollection` or `PrimitiveCollection` in `src/Headroom/Data/` or elsewhere (grep). `HeadroomDbContext.cs` uses `Property(...)` only on scalar members. |
| EF Core 11: SQL Server compatibility level, Cosmos changes, `Microsoft.Data.SqlClient` 7.0, `EFOptimizeContext`, Microsoft.Data.Sqlite changes | The provider is Npgsql (`src/Headroom/Program.cs:15`). No SQL Server, Cosmos, SQLite or `EFOptimizeContext` in the app. `scripts/migrate-sqlserver-to-postgres.cs` is a one-off script. Check whether it still builds (it uses `SqlCommand`). |
| ASP.NET Core: ConcurrencyLimiter removed, MVC compatibility options, `ImageTagHelper`, `ModelMetadataIdentity`, Identity login keys, passkey sign-in, response compression `Vary`, HttpSys, OpenAPI document changes, Blazor custom event names, enhanced navigation preloading | None of these APIs appear in `src/` or `tests/`. Headroom has no MVC, ASP.NET Core Identity, HttpSys or response compression. |
| Other .NET 11 items: core libraries (CBOR, ZIP, TAR, Tensor, Complex, GZip, mutex), cryptography, deployment, globalization, interop, JIT, MAUI, containers, template engine, VSTest, NuGet pack | Not used. Not an API hit. |

Method: every item title was matched against a grep of `src/` and `tests/`. The item pages that are linked above were read in full.
Items without a link were judged from the title and the summary table only.

## Open risks (outside the Microsoft lists)

These were not verified. No primary source for them was checked.

- `Npgsql.EntityFrameworkCore.PostgreSQL` must have an 11.x release (now 10.0.4 in `src/Headroom/Headroom.csproj:30` and `tests/Headroom.Tests/Headroom.Tests.csproj:15`).
- `OpenIddict` is on `8.0.0-preview.8.3250` (`src/Headroom/Headroom.csproj:33-34`). Check which .NET 11 and EF Core 11 versions it supports.
- Also check `ModelContextProtocol.AspNetCore`, `MudBlazor`, `Azure.Monitor.OpenTelemetry.AspNetCore`, `Microsoft.Security.AntiSSRF` and `Testcontainers`.
- The Microsoft docs mark the lists as work in progress. Run the full `dotnet test` suite on `net11.0` as the final check.
