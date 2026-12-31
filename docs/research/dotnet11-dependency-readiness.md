# .NET 11 readiness of gated dependencies

Ticket: #172. Map: #170. Research date: 2026-12-13.

## Answer

The gate passes for all dependencies.
Six dependencies have a stable release with a `net11.0` target.
OpenIddict has a preview with a `net11.0` target, and the gate allows a preview there.
Three dependencies have no `net11.0` target, but the .NET 10 build works on .NET 11:
ModelContextProtocol.AspNetCore, Azure.Monitor.OpenTelemetry.AspNetCore and Testcontainers.PostgreSql.
The test in "Evidence for packages without a net11.0 target" confirms this.
dotnet-ef 11.0.1 is a .NET 10 tool with `rollForward: Major`. It runs on a .NET 11 runtime.

.NET 11 is an STS release. GA was 2026-11-10. The latest patch is 11.0.1 (2026-12-08).

## Table

"Current" is the version in the repo. "net11 TFM" means the package has a `net11.0` target group.

| Dependency | Current | .NET 11 release | Date | Stable? | net11 TFM | Verdict |
|---|---|---|---|---|---|---|
| ASP.NET Core packages (`Microsoft.AspNetCore.*`) | 10.0.15 | 11.0.1 (11.0.0 is the first GA) | 2026-12-08 | Stable | Yes | Pass |
| EF Core (`Microsoft.EntityFrameworkCore.Design`) | 10.0.15 | 11.0.1 | 2026-12-08 | Stable | Yes | Pass |
| Npgsql.EntityFrameworkCore.PostgreSQL | 10.0.4 | 11.0.0 | 2026-11-20 | Stable | Yes | Pass |
| OpenIddict.AspNetCore and OpenIddict.EntityFrameworkCore | 8.0.0-preview.8.3250 | 8.0.0-preview.8.3250 (current; first with net11 was preview.6) | 2026-12-03 | Preview | Yes | Pass (preview allowed). No 8.0.0 stable exists yet. |
| MudBlazor | 9.14.0 | 9.14.0 (current); 9.15.0 is latest | 2026-11-16 | Stable | Yes | Pass. No upgrade needed. |
| ModelContextProtocol.AspNetCore | 2.4.1 | None. 2.4.1 targets net8.0, net9.0, net10.0. | 2026-12-04 | Stable | No | Pass. The .NET 10 build works on .NET 11 (tested). |
| Azure.Monitor.OpenTelemetry.AspNetCore | 1.6.0 | None. 1.6.0 targets net8.0, net10.0, netstandard2.0. | 2026-07-27 | Stable | No | Pass. The .NET 10 build works on .NET 11 (tested). |
| Testcontainers.PostgreSql | 4.17.0 | None. 4.17.0 targets net8.0, net9.0, net10.0, netstandard2.0/2.1. | 2026-11-16 | Stable | No | Pass. The .NET 10 build works on .NET 11 (tested). |
| Microsoft.Extensions.TimeProvider.Testing | 10.11.1 | 11.0.0 first; 11.1.0 latest | 2026-11-10 (11.0.0), 2026-12-08 (11.1.0) | Stable | Yes | Pass |
| dotnet-ef (tool) | 10.0.14 | 11.0.1 | 2026-12-08 | Stable | Tool is built for net10.0 with `rollForward: Major` | Pass |

## Sources

All pages were read on 2026-12-13.

- .NET release index, channel 11.0: latest release 11.0.1 on 2026-12-08, `release-type` sts, `support-phase` active.
  https://raw.githubusercontent.com/dotnet/core/main/release-notes/releases-index.json
- dotnet/runtime-family GitHub releases (dotnet/core): v11.0.0 published 2026-11-10, v11.0.1 published 2026-12-09, both not pre-release.
  https://github.com/dotnet/core/releases
- NuGet registration and dependency groups, one per package (target groups and publish dates in the table come from these):
  - https://www.nuget.org/packages/Microsoft.AspNetCore.Components.WebAssembly (11.0.0, 11.0.1: net11.0)
  - https://www.nuget.org/packages/Microsoft.EntityFrameworkCore.Design (11.0.0, 11.0.1: net11.0)
  - https://www.nuget.org/packages/Npgsql.EntityFrameworkCore.PostgreSQL (11.0.0: net11.0)
  - https://www.nuget.org/packages/OpenIddict.AspNetCore and https://www.nuget.org/packages/OpenIddict.EntityFrameworkCore (8.0.0-preview.6 and later: net10.0 and net11.0)
  - https://www.nuget.org/packages/MudBlazor (9.14.0 and later: net11.0)
  - https://www.nuget.org/packages/ModelContextProtocol.AspNetCore (2.4.1: net8.0, net9.0, net10.0)
  - https://www.nuget.org/packages/Azure.Monitor.OpenTelemetry.AspNetCore (1.6.0: net8.0, net10.0, netstandard2.0)
  - https://www.nuget.org/packages/Testcontainers.PostgreSql (4.17.0: net8.0, net9.0, net10.0, netstandard2.0/2.1)
  - https://www.nuget.org/packages/Microsoft.Extensions.TimeProvider.Testing (11.0.0 and later: net11.0)
  - https://www.nuget.org/packages/dotnet-ef (11.0.1)
- GitHub releases:
  - Npgsql EF Core provider v11.0.0, 2026-11-20: https://github.com/npgsql/efcore.pg/releases
  - OpenIddict 8.0.0-preview.8 (pre-release), 2026-12-03; 7.10.1 is the latest stable 7.x: https://github.com/openiddict/openiddict-core/releases
  - MudBlazor v9.14.0: "MudBlazor now targets `net11.0` alongside .NET 8, 9 and 10." https://github.com/MudBlazor/MudBlazor/releases/tag/v9.14.0
  - ModelContextProtocol C# SDK v2.4.1, 2026-12-04: https://github.com/modelcontextprotocol/csharp-sdk/releases
  - Testcontainers for .NET 4.17.0, 2026-11-16: https://github.com/testcontainers/testcontainers-dotnet/releases
- Azure.Monitor.OpenTelemetry.AspNetCore changelog: 1.6.0 on 2026-07-27. The next release is 1.7.0-beta.1 (unreleased). No net11 entry exists.
  https://github.com/Azure/azure-sdk-for-net/blob/main/sdk/monitor/Azure.Monitor.OpenTelemetry.AspNetCore/CHANGELOG.md

## Evidence for packages without a net11.0 target

A .NET 11 app can use the `net10.0` assets of a package. NuGet picks the nearest lower target.
To confirm, I built and ran a throwaway `net11.0` web project on SDK 11.0.101 with runtime 11.0.1.
It referenced ModelContextProtocol.AspNetCore 2.4.1, Azure.Monitor.OpenTelemetry.AspNetCore 1.6.0 and Testcontainers.PostgreSql 4.17.0.

- `dotnet build`: 0 warnings, 0 errors.
- The app registered `AddMcpServer().WithHttpTransport()`, `MapMcp`, and `UseAzureMonitor`, started the host, and stopped it with exit code 0.
- The program loaded `Testcontainers.PostgreSql` 4.17.0.0 on runtime 11.0.1.

Limit: the test does not start a real MCP client, send telemetry to Azure, or start a Docker container. It checks restore, build, load and host start only.

## dotnet-ef

The `dotnet-ef` 11.0.1 package holds a `tools/net10.0/any` build.
Its `dotnet-ef.runtimeconfig.json` sets `rollForward: Major` and `framework` version 10.0.0.
The tool therefore runs on a .NET 11 runtime. Update the version in the tool manifest to 11.0.1 to match EF Core 11.

## Notes for the upgrade

- The ASP.NET Core and EF Core packages must move together to 11.0.x. Npgsql 11.0.0 pairs with EF Core 11.
- OpenIddict has no 8.0.0 stable release. Stay on the 8.0.0-preview line. Preview.8 already has a `net11.0` target.
- MudBlazor needs no version change. 9.14.0 has `net11.0`.
- Microsoft.Extensions.TimeProvider.Testing: move from 10.11.1 to 11.x with the rest of the framework packages.
- Watch for later releases of Azure.Monitor.OpenTelemetry.AspNetCore, ModelContextProtocol.AspNetCore and Testcontainers.PostgreSql. A `net11.0` target is not required.
