# ASP.NET Core 11 gains for authentication, OpenAPI and antiforgery (Pauwelz/headroom#176)

Map: #170. Date of research: 2026-12-13.

Source tags: [docs] = Microsoft Learn page, with its `updated_at` date. [news] = press report. [code] = Headroom source in this repo.
Not found: a page for .NET 11 GA that lists the final release notes in full. The release-notes page was read up to character 100000 of 105666.

## Status

- ASP.NET Core 11 shipped in mid-November 2026. It is a Standard Term Support release with two years of support. [news] https://infoq.com/news/2026/11/asp-net-11-release (2026-11-19)
- The Learn release notes are a living page, updated 2026-11-23. [docs] https://learn.microsoft.com/en-us/aspnet/core/release-notes/aspnetcore-11
- Headroom targets `net10.0` and uses 10.0.15 packages. [code] `src/Headroom/Headroom.csproj`, `src/Headroom.Client/Headroom.Client.csproj`
- Gist: no change forces new code in the Headroom login or cookie setup. Three items need a decision or a check: the OpenAPI package, the new CSRF middleware and `max_age`.

## Must follow (behaviour changes that touch Headroom)

### 1. OpenAPI: Microsoft.OpenApi 3.x and the 3.2 default

- `Microsoft.AspNetCore.OpenApi` now depends on `Microsoft.OpenApi` 3.x. Transformer types changed shape. [docs] https://learn.microsoft.com/en-us/aspnet/core/breaking-changes/11/microsoft-openapi-3x (2026-10-20)
- `OpenApiOptions.OpenApiVersion` now defaults to `OpenApi3_2`. Set `OpenApi3_1` to keep the old output. [docs] https://learn.microsoft.com/en-us/aspnet/core/breaking-changes/11/openapi-version-default-3-2 (2026-10-29)
- Headroom file: `src/Headroom/Program.cs`. It calls `AddOpenApi()` and `MapOpenApi()` in Development only, with no transformer and no version option. [code]
- Verdict: **must follow**, low impact. No code change is needed for the package bump. Check that no tool reads the Development document and needs 3.1. Not found: any such tool in `src/`.

### 2. OpenID Connect: `max_age` now validates `auth_time`

- When an authorization request carries `max_age`, the handler now fails the login if the ID token has no valid `auth_time`. Introduced in .NET 11 RC 2. [docs] https://learn.microsoft.com/en-us/aspnet/core/breaking-changes/11/openid-connect-max-age-validates-auth-time (2026-11-11)
- Process-wide opt-out: AppContext switch `Microsoft.AspNetCore.Authentication.OpenIdConnect.DisableMaxAgeValidation`. [docs] same page.
- Headroom files: `src/Headroom/Auth/CompanyLogin.cs`, `src/Headroom/Auth/GraphChallenge.cs`. Neither sets `MaxAge`, `max_age` or `AdditionalAuthorizationParameters`. `PrepareRedirect` sets only `ResponseMode` and `LoginHint`. [code]
- Verdict: **must follow** in principle, no effect today. If a later ticket adds `max_age` (for a fresh sign-in before a sensitive step), Entra ID must return `auth_time`. Test that first. Not found: a statement that Entra ID v2 ID tokens include `auth_time`.

### 3. New automatic CSRF protection (Fetch Metadata)

- `WebApplication.CreateBuilder` now adds a CSRF middleware by default. It reads `Sec-Fetch-Site` and `Origin`. It does not use tokens. Safe methods pass. A request with neither header passes. [docs] https://learn.microsoft.com/en-us/aspnet/core/security/anti-request-forgery?view=aspnetcore-11.0 (2026-12-04)
- It records a verdict on `IAntiforgeryValidationFeature`. Only form consumers turn a denied verdict into `400`. A JSON API endpoint is not rejected. [docs] same page.
- `DisableAntiforgery()` opts out of both the token check and the new check. [docs] same page.
- The token middleware runs after the new one and overwrites its verdict. Apps that keep `UseAntiforgery()` keep the old behaviour. [docs] https://andrewlock.net/exploring-the-dotnet-11-preview-6-automatic-csrf-protection-based-on-fetch-metadata-http-headers (preview 6, so details may differ from GA; the Learn page above is the GA reference)
- Blazor static SSR now trusts the recorded verdict. It generates tokens only when `UseAntiforgery()` ran. [docs] https://learn.microsoft.com/en-us/aspnet/core/breaking-changes/11/blazor-server-side-rendering-deferred-cross-site-request-forgery-protection (2026-10-31)
- Headroom files:
  - `src/Headroom/Program.cs` calls `app.UseAntiforgery()`. **Must follow:** keep that call. Removing it stops token generation for Razor components.
  - `src/Headroom/Auth/ApiAntiforgery.cs` checks the token for every non-safe `/api` call. **Must follow:** keep it. The new middleware does not reject JSON bodies, so it does not replace this check.
  - `src/Headroom/Endpoints/OAuthEndpoints.cs` maps `/connect/token` with `DisableAntiforgery()`. It now also skips the new check. This is the wanted result for a server-to-server token call.
  - `src/Headroom/Mcp/McpSetup.cs` has `UseMcpOriginCheck`. It rejects a foreign `Origin` on `/mcp`. It stays valid. The new middleware allows a request with no `Origin`, the same as this check.
- Verdict: **must follow** (keep both calls). **Can use** the new middleware as a second layer for form posts. No gain for the JSON API.

## Can use (new features)

| Change | Headroom file | Verdict |
| --- | --- | --- |
| Identity uses `TimeProvider`. [docs] release notes | none. Headroom does not use ASP.NET Core Identity. It has its own `TimeProvider` (`Program.cs`). | Not relevant |
| Identity external login keys use ordinal equality. [docs] https://learn.microsoft.com/en-us/aspnet/core/breaking-changes/11/identity-login-ordinal-equality (2026-11-11) | none (no Identity stores) | Not relevant |
| Passkey sign-in checks confirmation and lockout; passkey display names. [docs] release notes, breaking-change list | none. Passkeys use Fido2NetLib (ADR 0015). | Not relevant |
| Device Bound Session Credentials, package `Microsoft.AspNetCore.Authentication.DeviceBoundSessions`, experimental and prerelease through .NET 11. [docs] release notes | `src/Headroom/Auth/AuthSetup.cs` (cookie, 12 h session) | **Can use** later. Not now: experimental and needs a browser flag. |
| SignalR authentication refresh. [docs] release notes | none. Headroom has no SignalR. | Not relevant |
| `[ShortCircuit]` attribute on endpoints. [docs] release notes | `Program.cs` uses `MapStaticAssets().ShortCircuit()` | Already in use |
| Consistent authorization metadata (`IAuthorizeData`, `IAuthorizationRequirementData`). [docs] release notes | `src/Headroom/Auth/PlannerPolicy.cs` | No change needed |
| OpenAPI: `[Obsolete]` becomes `deprecated`, QUERY method, SSE `itemSchema`, multiple `Produces` per status. [docs] release notes and https://learn.microsoft.com/en-us/aspnet/core/breaking-changes/11/openapi-multiple-produces-per-status | `Program.cs`, `src/Headroom/Endpoints/` | **Can use**. The Development-only document gets more detail. No action. |
| Filters run when parameter binding fails. [docs] release notes | `src/Headroom/Endpoints/` | Check only if an endpoint filter assumes a bound value. Not found: such a filter. |
| `mcpserver` template ships in the SDK. [docs] release notes | `src/Headroom/Mcp/` | Not relevant. Headroom uses `ModelContextProtocol.AspNetCore`. |

## Other breaking changes on the Learn list (not verified in detail)

The list of 22 items is at https://learn.microsoft.com/en-us/aspnet/core/breaking-changes/11/overview (2026-11-11). I did not read the pages for these. They may touch Headroom, so the upgrade ticket should check them:

- Hosting emits OpenTelemetry HTTP semantic-convention tags by default. This can change the telemetry in `src/Headroom/Telemetry/`.
- Response compression always emits `Vary: Accept-Encoding`.
- Kestrel tightens HTTP protocol compliance.
- `SqlClient` Active Directory authentication moved to a separate package. Headroom uses Npgsql, so this is not relevant.
- Blazor obsolete APIs removed. This can touch `src/Headroom.Client`.
- `WebAssemblyHostBuilder` loads environment variables into `IConfiguration`. This can touch `src/Headroom.Client`.

## Not found

- A Learn statement on OpenID Connect or cookie-handler API additions in .NET 11 other than `max_age`. The release notes list none.
- Data Protection changes. The release notes list none in the part I read.
- A third-party check: OpenIddict `8.0.0-preview` and `ModelContextProtocol.AspNetCore` 2.4.1 on net11. This belongs to another ticket.
