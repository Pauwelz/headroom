# Spike: Headroom on .NET 11

Ticket: #179 (map #170). Base commit: 164a023 on `main`. Same machine as the baseline (#178, branch `research/dotnet10-baseline`).

## Result

Headroom builds, tests and runs on `net11.0`. The build needs three code changes and two package pins. Two tests needed a fix. All 784 tests pass.

## Changes on this branch

- `TargetFramework` `net11.0` in the three projects.
- Packages: ASP.NET Core and EF Core 11.0.1, `Microsoft.Extensions.Http` 11.0.1, Npgsql EF 11.0.0, `Microsoft.Extensions.TimeProvider.Testing` 11.0.0. OpenIddict, MudBlazor, MCP, Azure Monitor and Testcontainers keep their versions.
- `dotnet-tools.json`: `dotnet-ef` 11.0.1.
- `ci.yaml` and `publish-image/action.yml`: `dotnet-version: 11.0.x`.
- The `packages.lock.json` files.

## Breaks and fixes

| # | Break | Spike fix | Decision for the spec |
| --- | --- | --- | --- |
| 1 | NU1903: `Microsoft.Bcl.Cryptography` 10.0.2 (GHSA-jhxf-6qff-p2jg), pulled by `Microsoft.IdentityModel.Tokens` 8.x. **Not a .NET 11 break**: a clean `main` fails restore the same way, and also on `Microsoft.Extensions.Validation` 10.0.15 (GHSA-rqwp-67g9-2w53). | Direct reference `Microsoft.Bcl.Cryptography` 11.0.1 in `Headroom.csproj`. 11.0.0 is also vulnerable. The ASP.NET Core 11.0.1 packages fix the Validation advisory. | Fix `main` now, apart from the upgrade. |
| 2 | BL0016 (new Blazor analyzer, error): JS interop call not guarded with try/catch. 5 call sites: `MainLayout.razor:105,115`, `ScheduleGrid.razor:199,201,206`. | `NoWarn` BL0016 in `Headroom.Client.csproj`. | Guard the calls, or suppress with a reason. |
| 3 | ASPDEPR011: `UseWebAssemblyDebugging` is obsolete. | Removed the call in `Program.cs` and the two `inspectUri` lines in `launchSettings.json`. | None: the message names the fix. |
| 4 | MSB3277 warning (not an error): the tests load EF Relational 11.0.0 (from Npgsql 11.0.0), the app is built against 11.0.1 (from `EF.Design`, which does not flow). | Direct reference `Microsoft.EntityFrameworkCore.Relational` 11.0.1 in `Headroom.csproj`. | Optional. |
| 5 | Test `Bands_are_fixed(0.90, "ideal")` fails: an explicit `double` to `decimal` cast is now exact (`(decimal)0.90` is `0.9000000000000000222...`, before: `0.9`). | The test parses the value as a decimal. | No production code casts `double` to `decimal`. Only the test changes. |
| 6 | `TheClientTagsFollowTheStoredValueThenTheEnvironment` fails: ASP.NET Core 11 sets `client.address` on the server span itself, when the request ends. With the setting "off", the client IP address is still exported. This breaks ADR 0016. | `UseClientTags` stores the allowed value as a custom property; `StripPersonalData` writes it over `client.address` on server spans. | The shape of the fix. A middleware `SetTag` does not work, because the tag is set after it. |

## Checks without a break

- Container image: the SDK picks `mcr.microsoft.com/dotnet/aspnet:11.0` from the TFM. No base image is set in the repo.
- Telemetry tags, with a User-Agent: the server span on .NET 11 adds `server.port`. `user_agent.original` was already exported on .NET 10. `url.path` stays removed by `ForbiddenTags`. Client spans (Npgsql) did not change.
- Automatic CSRF: cross-site POSTs (`Sec-Fetch-Site: cross-site`, foreign `Origin`) to `/connect/token`, `/signin-oidc` and `/api/settings/telemetry` get the same answer on .NET 10 and 11 (`probe.sh`). They reach the handlers. Unauthenticated requests only.
- MCP: `McpTests` and `OAuthMcpTests` use a real `McpClient` over HTTP against the test host. They pass. No external MCP client was run.
- OpenAPI: same 54 paths, 75 operations, 22 schemas. The document version changes from `3.1.1` to `3.2.0`, and the tags are sorted. Only `WalkingSkeletonTests` reads the document.
- EF: `dotnet ef migrations has-pending-model-changes` finds no changes. A probe migration builds (no CA1707). The first `migrations add` on EF 11 rewrites the whole model snapshot (file-scoped namespace, no BOM): about 1,450 changed lines of format only.
- Exception handlers: no code catches `DbUpdateException` or `DbUpdateConcurrencyException`. Nothing to change.
- PostgreSQL: tests, preview and the operator guide use PostgreSQL 17. Npgsql 11 assumes 16 by default, so no `SetPostgresVersion` is needed.
- `scripts/migrate-sqlserver-to-postgres.cs` builds with SDK 11 (0 errors). It keeps `Npgsql@10.0.3`.

## Measurements

Same method as the baseline. Release first render: .NET 10 and 11 alternated in one session.

| Metric | .NET 10 | .NET 11 | Change |
| --- | --- | --- | --- |
| Brotli `_framework` total (method of #178) | 3,807,833 B | 4,407,280 B | +599 KB (+16 %) |
| Same, without the two new `.map` files | 3,807,833 B | 3,989,571 B | +182 KB (+4.8 %) |
| First render, Release, median of 7 | 539 / 538 ms | 594 / 587 ms (first run 573) | about +50 ms (+9 %) |
| Transferred, Release | 4,216 KiB, 74 requests | 4,377 KiB, 76 requests | +161 KiB, +2 requests |
| First render, Debug (`preview.sh`) | 755 ms (baseline session) | 802 ms | check only |
| `dotnet test --no-build`, 784 tests | 20.5 s (baseline session) | 19.5–19.9 s | no change (other session) |

Where the size goes:
- `blazor.web.js.map` and `blazor.server.js.map` (418 KB Brotli) are new in the publish output. A browser fetches them only with the developer tools open.
- Two new assemblies load: `Microsoft.Extensions.Configuration.EnvironmentVariables` and `Microsoft.Extensions.Hosting.Abstractions` (WASM environment variables in `IConfiguration`). These are the +2 requests.
- `System.Private.CoreLib` +61 KB, `dotnet.native.wasm` +27 KB, `System.Text.Json` +19 KB, the ICU files +10 to +17 KB each, `blazor.web.js` +11 KB.

## Not verified

- CI with SDK 11.0.x: `ci.yaml` runs only on pull requests, and this branch has no PR.
- x86-64-v2: this machine has it (`sse4_2`, `popcnt`). The GitHub runner and the container host were not checked.
- Telemetry export to a real Azure Monitor or OTLP endpoint. The tests use the in-memory exporter.
- The container image was not built or started.
