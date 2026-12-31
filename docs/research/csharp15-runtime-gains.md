# C# 15 and .NET 11 runtime gains for Headroom (Pauwelz/headroom#177)

Date: 2026-12-13. Map: #170. Tags: [docs] = Microsoft Learn page, with its `updated_at` date. [code] = this repo at commit 164a023. [not run] = no benchmark was run.

Sources:
- C# 15: https://learn.microsoft.com/en-us/dotnet/csharp/whats-new/csharp-15 (updated 2026-11-19)
- Runtime: https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-11/runtime (updated 2026-12-10, "last updated for the general availability (GA) release")
- Overview: https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-11/overview (updated 2026-12-01, ".NET 11 is generally available")
- Runtime async: https://learn.microsoft.com/en-us/dotnet/csharp/asynchronous-programming/runtime-async (updated 2026-12-10)

## Answer

No C# 15 feature and no .NET 11 runtime change gives Headroom a measurable gain today. Do not open an adoption issue for any of them. Two items are free after the upgrade and need no code change. One item is a risk to check. One item is optional and needs a measurement first.

## C# 15 features

Shipped in C# 15 (default for `net11.0`) [docs]: collection expression arguments, union types, closed hierarchies, extension indexers, labeled `break`/`continue`, non-virtual static interface members on older runtimes. Memory safety is preview only and needs `LangVersion=preview`. All of these are compile-time features. None changes run time or size of the output, so none can give a measured gain by itself.

| Feature | Code it could touch [code] | Gain for Headroom |
| --- | --- | --- |
| Collection expression arguments `[with(capacity: n), ..x]` | `new List<T>()` sites, e.g. `src/Headroom/Allocations/AllocationRules.cs:21`, `src/Headroom/Endpoints/PeopleEndpoints.cs:32` | None. No site knows its final size. No `HashSet`/`Dictionary` is built with a comparer. |
| Union types, closed hierarchies | `src/Headroom/Auth/CompanyLoginOutcome.cs:4` (two string constants and a `switch`) | None. The type has two cases and is a query-string value. A union would add code. It also needs the new `UnionAttribute` on the wire (`System.Text.Json` union support is in the .NET 11 libraries [docs]). |
| Extension indexers | No indexer-like helper found | None. |
| Labeled `break`/`continue` | Loops use plain `continue`, e.g. `src/Headroom/Allocations/AllocationWrites.cs:112`, `src/Headroom.Client/Schedule/ScheduleGrid.razor:264` | None. No nested loop uses a flag or `goto`. IDE0410 [docs] would report none. |
| Static interface members on older runtimes | None | None. Headroom has one runtime target. |
| Memory safety (preview) | No `unsafe` code found | None. |

Note on the union/closed rows: no `closed` hierarchy or discriminated result exists in the code today. Adopting one would be a design change, not a gain.

## .NET 11 runtime

| Change [docs] | Applies to Headroom? | Gain |
| --- | --- | --- |
| JIT: bounds-check elimination, switch folding, devirtualization, SequenceEqual folding, redundant-branch removal | Server (`src/Headroom`, CoreCLR). Free after the upgrade. | Not measurable here [not run]. The page gives no end-to-end numbers. Headroom's hot paths are EF Core queries and JSON, not tight loops. |
| ReadyToRun: specialized `Comparer<T>.Default` and `EqualityComparer<T>.Default`, "up to a 20x improvement" for collection operations on the default comparer | Only if the server is published ReadyToRun. No `PublishReadyToRun` setting exists [code]. | None today. |
| Runtime async (`<Features>runtime-async=on</Features>`) | Server has about 365 `async` hits [code]. Typical sites: `await db.SaveChangesAsync()` at `src/Headroom/Allocations/AllocationWrites.cs:115`. | Possible lower allocation and cleaner live stack traces. No numbers are published [docs]. Optional. See the risk below. |
| `ExecutionContext` capture skipped when nothing to restore | Server. Free after the upgrade. No `AsyncLocal` or `ConfigureAwait` in `src/` [code]. | Small, unmeasured. The page says it helps "high-throughput async code paths". |
| `Guid.NewGuid()` on Linux uses `getrandom()` with batch caching, about 12% faster | Server. `Guid.NewGuid()` appears only in tests [code]. | None. |
| Minimum hardware raised to x86-64-v2 and Arm64 `LSE` on Windows | Container host | Risk, not gain. See below. |
| GC | No GC change is listed in the runtime or overview page. | None found. The only GC line is a Windows fix for multiple CPU groups. Headroom has no GC settings [code]. |

## Risks and checks

1. Hardware baseline [docs]. .NET 11 stops with "The current CPU is missing one or more of the baseline instruction sets" on a CPU below x86-64-v2. Chips out of support around 2013 are affected. Check the CPU of the container host before "go". This is a gate item for #170, not a gain.
2. Runtime async status conflicts between two Microsoft pages. The runtime page (2026-12-10) says `EnablePreviewFeatures` is no longer needed. The runtime-async page (same date) says "available ... as a preview feature". Treat it as preview. Do not enable it in production without a baseline.
3. Blazor WebAssembly. The JIT and runtime-async items target CoreCLR. The pages list only CoreCLR-on-WebAssembly test progress. I found no source that says the client (`src/Headroom.Client`) gets any of them. I treat client gains as unproven. The Blazor size and startup question belongs to the other research tickets under #170.

## Recommendation for #170

- Gate: add the hardware check (risk 1).
- Adopt no C# 15 feature.
- Keep the free runtime gains. Do not count them as a reason to upgrade.
- Optional follow-up, only if the maintainer wants it: A/B `runtime-async=on` on the server with a .NET 10 baseline and `dotnet-counters` allocations on the schedule and utilisation endpoints. Cost: one MSBuild line. Skip it if there is no complaint about latency or memory.

## Not checked

- No benchmark or build ran. All gains are from Microsoft documentation.
- Mono versus CoreCLR in the Blazor client was not verified in a primary source.
- The GC claim is "not listed". I did not read the dotnet/runtime release notes for GC settings.
