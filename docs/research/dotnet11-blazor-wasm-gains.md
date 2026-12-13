# Blazor WASM gains in .NET 11

Ticket: #174. Map: #170. Researched 2026-12-13. .NET 11.0.0 is GA (2026-11-10). 11.0.1 shipped 2026-12-08.

## Answer

.NET 11 gives Blazor WebAssembly almost no download-size or startup gain that Headroom.Client gets for free.
The runtime for Blazor WASM stays Mono. The gains are small trimmer wins and one render change that Headroom does not use.
No source states a size or startup number for Blazor WASM. A separate task must measure.

## Per change

| Change | Area | Headroom effect |
| --- | --- | --- |
| Metrics and tracing paths trim away when `Meter.IsSupported` is `false` | Size | Applies automatically. Headroom uses no OpenTelemetry in the client. |
| Hot Reload caches trim away through a feature switch | Size | Applies automatically in Release publish. |
| Runtime-async in the ASP.NET Core shared framework | Speed | Server only. Libraries that ship for WASM are excluded. No client effect. |
| `Features=runtime-async=on` for app code | Speed | Opt-in. The source does not say if it works on Mono WASM. Do not use it in the client. |
| CoreCLR on WebAssembly | Runtime | Not available for Blazor WASM. The runtime stays on Mono. |
| WebCIL V1, JS minification, native re-link | Size | Apply to CoreCLR WASM builds only. No effect. |
| `float[]`, `Span<float>` interop marshaling | Speed | Applies automatically. Headroom client uses no such interop. |
| `Virtualize` redesign, `OverscanCount` 3 to 15, `AnchorMode` | Render | No effect. No `Virtualize` or `QuickGrid` in `src`. |
| BL0010 analyzer (`InvokeVoidAsync`) | Code | New warning. No `InvokeAsync<object>` found in `src`. |
| `WebAssemblyHostBuilder` loads env vars into `IConfiguration` | Behavior | Applies automatically. No env var shadows an appsettings key found. |
| `Blazor.start()` `webAssembly` key, `WithBrowserOptions` | Startup | Opt-in. Needed only for `loadBootResource` or similar. Headroom sets none. |
| `Microsoft.AspNetCore.Components.Gateway` replaces DevServer | Dev | Standalone WASM only. Headroom is hosted. No effect. |
| Obsolete Blazor APIs removed | Code | No use found in `src` by grep. Compile will confirm. |
| Enhanced navigation no longer preloads resources | Behavior | Review. Applies to Blazor Web Apps. Headroom is WASM-only, so likely none. |
| `IHostedService` in WASM | Feature | Opt-in by code. Not needed. |

## Needs code or project changes

- `src/Headroom.Client/Headroom.Client.csproj`: set `TargetFramework` to `net11.0`.
- Same file: raise `Microsoft.AspNetCore.Components.WebAssembly` and `Microsoft.Extensions.Http` from 10.0.15 to 11.x.
- Same file: check that MudBlazor 9.14.0 supports net11. This research did not check.
- `src/Headroom/Headroom.csproj`: the host sets `BlazorDisableThrowNavigationException`. The sources do not mention it. Test it.
- Do not add `runtime-async=on` to the client.

## What no source covers

- No download-size or startup figure for Blazor WASM in .NET 11. Measure it.
- Brotli and fingerprinting changes for Blazor WASM: none documented. Zstandard is a general ASP.NET Core feature, not a Blazor one.
- The last 5,666 characters of the ASP.NET Core 11 page were skipped. They hold Kestrel, rate-limit and TLS notes.
- A WebFetch summarizer read the pages. Quotes are paraphrased, except the Mono sentence below.

## Sources

- [What's new in ASP.NET Core in .NET 11](https://learn.microsoft.com/en-us/aspnet/core/release-notes/aspnetcore-11), updated 2026-11-23, covers through RC1.
- [Breaking changes in ASP.NET Core 11](https://learn.microsoft.com/en-us/aspnet/core/breaking-changes/11/overview), updated 2026-11-11.
- [Env vars in IConfiguration](https://learn.microsoft.com/en-us/aspnet/core/breaking-changes/11/wasm-env-vars-in-configuration), updated 2026-10-29.
- [Obsolete Blazor APIs removed](https://learn.microsoft.com/en-us/aspnet/core/breaking-changes/11/blazor-obsolete-apis-removed), updated 2026-10-29.
- [What's new in the .NET 11 runtime](https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-11/runtime), updated 2026-12-10. Sections: Runtime Async, WebAssembly improvements.
- [What's new in the .NET 11 SDK](https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-11/sdk), updated 2026-12-01.
- [.NET 11 overview](https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-11/overview), updated 2026-12-01.
- [dotnet/core release index](https://github.com/dotnet/core/tree/main/release-notes/11.0), release dates.
- [CoreCLR progress and Mono timeline](https://devblogs.microsoft.com/dotnet/coreclr-progress-and-mono-timeline-dotnet-maui/), David Ortinau, 2026-07-14: "Blazor WebAssembly is not affected. WebAssembly continues to use Mono, and that is not changing in .NET 11."
