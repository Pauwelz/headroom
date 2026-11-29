# MCP authorization server: is OpenIddict the best option?

Research date: 2026-11-29. Question: is OpenIddict the best option, given maintenance cost and Entra ID onboarding?
Tags: [docs] = vendor or spec page. [code] = repo file or upstream source. [spike] = observed in `entra-mcp-bearer.md`. [probe] = curl on 2026-11-29. [user] = user report. "Judgment" = our conclusion.

## Short answer

- Judgment: keep OpenIddict. Add the cheap hardening. No other option is proven, and the Entra option needs a tenant admin per Operator.
- Judgment: Entra CIMD is the only option that could remove our OAuth server later. It is in preview, without SLA, and untested with refresh.
- Re-check Entra CIMD when it is generally available. See "What would change the recommendation".

## 1. Maintenance surface today

Counted with `wc -l` on 2026-11-29. [code]

| Item | Lines | Files |
|---|---|---|
| Server code | 482 | `src/Headroom/Auth/OAuthSetup.cs` 80, `OAuthAuth.cs` 61, `Connections.cs` 25; `src/Headroom/Endpoints/OAuthEndpoints.cs` 124, `ConnectedAppEndpoints.cs` 115, `ConnectionEndpoints.cs` 53, `ConsentPages.cs` 24 |
| Client code (Settings screen) | 143 | `ConnectedAppsSection.razor` 128, `ConnectedAppTypes.cs` 15 |
| Tests | 1,309 | `OAuthMcpTests.cs` 622, `ConnectedAppTests.cs` 234, `ConnectionTests.cs` 171, `OAuthRefreshTests.cs` 149, `OAuthFlow.cs` 133 |
| Packages | 2 | `OpenIddict.AspNetCore`, `OpenIddict.EntityFrameworkCore`, both 7.9.0 (`src/Headroom/Headroom.csproj:33-34`) |
| Tables | 4 | `OpenIddictApplications`, `OpenIddictAuthorizations`, `OpenIddictScopes`, `OpenIddictTokens` (`src/Headroom/Migrations/20261107005240_InitialCreate.cs`) |

- Total about 625 production lines and 1,309 test lines. The older count in `azure-native.md` (693 and 1,337) used a different file list.
- Not counted: the shared `ServerPages.cs` (79 lines) and the spike file `EntraTokenAuth.cs` (76 lines, PR #107, not merged).
- Headroom keeps its own rules on top of OpenIddict: one resource per token, "Can change" on the Connection, refresh refused for a Person who left. [code] `OAuthEndpoints.cs:41-49,107-111`, `OAuthAuth.cs:36-52`.
- Open shortcuts in the setup: ephemeral signing and encryption keys, so Headroom refuses `openid` (`OAuthSetup.cs:19,44`). [code]

### OpenIddict health

- Licence: Apache-2.0. [docs] https://github.com/openiddict/openiddict-core (GitHub API `license.spdx_id`, checked 2026-11-29).
- Maintainer: one person, Kévin Chalet. [docs] README, "OpenIddict is actively maintained by Kévin Chalet". Bus factor is 1.
- Releases: 7.0.0 on 2025-07-07, 7.9.0 on 2026-11-14. That is 13 stable 7.x releases in 16 months, including 3 patch releases. An 8.0 preview series runs since 2026-06-02 (preview.6 on 2026-11-14). [docs] https://github.com/openiddict/openiddict-core/releases
- Support policy: "Support is offered only for the latest stable version of OpenIddict." Older majors get fixes only through ABP or sponsor tiers. [docs] https://openiddict.com/support. Judgment: when 8.0 ships, we must move to 8.x to get fixes. Not found: an announced 8.0 date or its breaking changes.
- Security advisories, both "medium", no CVE id. [docs] https://github.com/openiddict/openiddict-core/security/advisories
  - GHSA-925x-4h4v-2792, 2026-09-06: client assertion audience check in `OpenIddict.Server`, fixed in 7.7. Needs clients that use client assertions. Headroom clients use secrets (`ConnectedAppEndpoints.cs:42-43`). Not exposed. [code]
  - GHSA-cxgj-hwwh-855g, 2026-11-14: authorization entry check skipped when token entry validation is off, fixed in 7.9.0. Headroom enables both checks (`OAuthSetup.cs:55`) and runs 7.9.0. Not exposed. [code]
  - Reporting channel is private email, answer "within 24 hours". [docs] SECURITY.md in the repo.
- Judgment: expect a dependency bump about every 5 to 6 weeks and one or two medium advisories per year. Each bump needs one test run.
- Hardening, cheap:
  - `DisableSlidingRefreshTokenExpiration()` exists: "refresh tokens are issued with a fixed expiration date: when they expire, a complete authorization flow must be started". [code] `src/OpenIddict.Server/OpenIddictServerBuilder.cs` in the upstream repo.
  - Today `SetRefreshTokenLifetime(30 days)` slides, so a used Connection never ends (ADR 0021 consequence). Adding the call is one line in `OAuthSetup.cs:37`. [code]
  - Cost: members sign in again every 30 days. Not tested here.

## 2. What MCP and the AI clients need now

- MCP draft spec: authorization servers and clients SHOULD support Client ID Metadata Documents (CIMD). Dynamic Client Registration (DCR) "is deprecated as of protocol version 2026-07-28". Clients prefer pre-registered credentials first, then CIMD, then DCR. [docs] https://modelcontextprotocol.io/specification/draft/basic/authorization/client-registration
- claude.ai and Claude Code support `oauth_dcr`, `oauth_cimd` and a client ID/secret entered by the customer. [docs] https://claude.com/docs/connectors/building/authentication
- Claude picks CIMD "normally ... only when your authorization server metadata advertises both" `client_id_metadata_document_supported: true` and `"none"` in `token_endpoint_auth_methods_supported`. Otherwise it falls back to DCR. [docs] same page, "DCR and CIMD details".
- Claude adds `offline_access` only if the authorization server metadata lists it. It refreshes on `401` and five minutes before expiry. [docs] same page.
- Claude Code supports CIMD and discovers it automatically. It also takes `--client-id`, `--client-secret` and `--callback-port`. [docs] https://code.claude.com/docs/en/mcp
- Entra ID, probe of `https://login.microsoftonline.com/organizations/oauth21/2026-08/.well-known/openid-configuration` [probe]:
  - `client_id_metadata_document_supported` is true. No `registration_endpoint`.
  - `token_endpoint_auth_methods_supported` is `client_secret_post, private_key_jwt, client_secret_basic, self_signed_tls_client_auth`. It has no `"none"`.
  - `scopes_supported` includes `offline_access`. `authorization_response_iss_parameter_supported` is true.
- Judgment: by Anthropic's rule, Claude would not choose CIMD against this Entra metadata. Microsoft's table says Claude and Claude Code are "Supported" for CIMD. [docs] https://learn.microsoft.com/en-us/entra/agent-id/client-id-metadata-documents. The two pages disagree. Untested.
- What this changes for an Operator today: with OpenIddict (no CIMD, no DCR), an Owner registers a Connected app in Headroom and pastes client ID and secret into claude.ai. ADR 0008 says the same. [code] `docs/adr/0008-...md`. With CIMD or DCR on the server, that step goes away.
- OpenIddict: CIMD is requested in issue 2552 (open). Maintainer: "something we'll want to support once the specification is closer to adoption" (2026-09-24). DCR is issue 2404 (open). [docs] https://github.com/openiddict/openiddict-core/issues/2552 and /2404. Not found: a release date.

## 3. Options

### Option 1: keep OpenIddict, add hardening

- Built and tested in the repo: the flow for pre-registered Connected apps. [code] `OAuthMcpTests.cs`, ADR 0008. The tests do not run Claude itself.
- Members sign in with Entra ID once in the Headroom web login, then consent in Headroom. No Entra admin step for MCP.
- Gaps: no CIMD, no DCR, Headroom is a second token issuer, a disabled Entra user keeps Connections until the Person gets an end date (ADR 0021). [code]
- Gap fix without Entra: none cheap. Writing CIMD ourselves needs a safe URL fetcher. ADR 0008 already lists this cost. `Microsoft.Security.AntiSSRF` is in the project (`Headroom.csproj:31`). Not scoped.

### Option 2: Entra ID as authorization server, separate client registration

- Shared registration: signs in, but cannot refresh (AADSTS90009). [spike] `entra-mcp-bearer.md`, "Refresh test and result".
- Separate registration and admin consent: untested. [spike]
- Entra setup per Operator, from Microsoft and Anthropic docs:
  - Register the API app. Set the Application ID URI to the exact MCP URL. Expose scopes. [docs] https://learn.microsoft.com/en-us/entra/agent-id/secure-mcp-server-with-entra-id
  - Add the MCP URL as an Application ID URI, or Entra answers AADSTS9010010. Setting `requestedAccessTokenVersion` to 2 is a prerequisite on an unverified domain. [docs] https://claude.com/docs/connectors/building/troubleshooting.md
  - Register Claude as a client: Web platform, secret, redirect `https://claude.ai/api/mcp/auth_callback`; for Claude Code a loopback redirect. [docs] https://claude.com/docs/connectors/building/authentication
  - Grant admin consent for the API scope. Not tested. [spike]
- CIMD variant (preview): Entra makes an agent identity per client. Default consent lets users grant only `openid` and `User.Read`. Other scopes need an admin, either through tenant consent policy or by adding the client with a Global Administrator, Agent ID Administrator or AI Administrator role. [docs] https://learn.microsoft.com/en-us/entra/agent-id/manage-client-id-metadata-document-clients
- CIMD limits in the preview: "public preview ... without a service-level agreement and isn't recommended for production workloads". Confidential-client auth is not supported. The CIMD client cannot be a token audience. [docs] https://learn.microsoft.com/en-us/entra/agent-id/client-id-metadata-documents
- Microsoft says: "Implementers should always prefer pre-registration of a client with Entra when possible." [docs] same page.
- Other facts: refresh tokens are supported for CIMD clients [docs]. Entra has no DCR [probe]. Reports of Claude and Entra failing after sign-in stay open (claude-ai-mcp #506, #632). [user] `entra-mcp-bearer.md` section 4.
- Mapping: a token gives (`tid`, `oid`), so a Person who never logged in gets 403 (spike code, `EntraTokenAuth.cs`). A Person cannot use MCP before their first web login. [code, judgment]
- Saves up to 625 production and 1,309 test lines, minus a validator, the metadata and the Person mapping. Judgment: net saving is below those numbers.

### Option 3: MCP C# SDK, ASP.NET Core, Microsoft.Identity.Web

- `ModelContextProtocol.AspNetCore` 2.4.0 is already used (`Headroom.csproj:32`). It acts as resource server: JWT or custom bearer handler plus RFC 9728 metadata. It has no authorization server. [docs] https://github.com/modelcontextprotocol/csharp-sdk/blob/main/docs/concepts/identity/identity.md (page names no authorization server). Not found: any SDK class that issues tokens.
- Open SDK issue 1446 asks for an "OAuth proxy / DCR facade for non-DCR providers (e.g. Entra ID + Claude Code)". Open. [docs] https://github.com/modelcontextprotocol/csharp-sdk/issues/1446
- `Microsoft.Identity.Web` validates Entra tokens (`AddMicrosoftIdentityWebApiAuthentication`). Microsoft's MCP guide uses it. [docs] secure-mcp-server page above. It replaces only the token check of option 2, not the server.
- Judgment: this option does not replace OpenIddict. It supports option 2 only.

### Option 4: Azure-provided

- App Service Authentication: protected resource metadata is "currently in preview". It publishes `resource`, `authorization_servers` and `scopes_supported` only. "Some providers support Dynamic Client Registration ... but many don't, including Microsoft Entra ID." [docs] https://learn.microsoft.com/en-us/azure/app-service/configure-authentication-mcp and https://learn.microsoft.com/en-us/azure/app-service/overview-authentication-authorization
- Easy Auth is not an authorization server. It validates tokens and signs in users. [docs] same pages.
- Container Apps built-in authentication: the page names no MCP support. Not found. [docs] https://learn.microsoft.com/en-us/azure/container-apps/authentication. Easy Auth is also not available on Container Apps Express (`azure-native.md`, seam 1).
- API Management: validates Entra tokens with `validate-azure-ad-token`. Its PRM and client-registration help is linked samples, one marked "(Experimental)". [docs] https://learn.microsoft.com/en-us/azure/api-management/secure-mcp-servers. Tiers and prices: see `azure-native.md` seam 10.
- Judgment: these options add a gateway or a sidecar in front of option 2. They remove no admin step, and they cost money (APIM) or need a host (Easy Auth).

### Option 5: other products, brief

- Duende IdentityServer: current plans Lite about $5,760/year (2 connected apps), Standard about $12,504/year (10), Advanced about $24,900/year (30). Free Community Edition for "qualifying startups and non-profits", criteria not listed. Redistribution is a separate licence. [docs] https://duendesoftware.com/pricing. Judgment: Headroom is shipped to many Operators, so redistribution terms apply. Not found: a redistribution price. Not viable for a free self-hosted product.
- Keycloak: Apache-2.0, release 26.8.2 on 2026-11-05. [docs] https://github.com/keycloak/keycloak. CIMD exists as a feature with open bugs, including a report of unauthenticated service-account creation (issue 55106) and an SSRF report (issue 53812, closed). [docs] Keycloak issue tracker. It is a separate Java service with its own database per Operator. Judgment: more to run than our 625 lines. Not viable.

## 4. Maintenance cost per option

| Option | Maintainer | Each Operator |
|---|---|---|
| 1. OpenIddict + hardening | About 625 prod + 1,309 test lines. Bump every 5 to 6 weeks. Move to 8.x when it ships. One-person upstream | Register a Connected app in Headroom. Paste client ID and secret in Claude. No Entra admin. 30-day re-login after hardening |
| 2. Entra, separate registration | Less code, but a validator, metadata and tests against a real tenant. Chases Entra and Claude behaviour (issues 506, 632) | App registrations, identifier URI, token version, consent for the API. An admin with enough rights per tenant. CIMD adds an agent-identity step |
| 3. SDK / Identity.Web | Same as option 2. Saves only the validator | Same as option 2 |
| 4. Easy Auth / APIM | Same as option 2, plus a Microsoft preview feature or a priced gateway | Same as option 2, plus the gateway or sidecar |
| 5. Duende / Keycloak | Replaces OpenIddict code with a licence or a Java service | Licence cost or a second service to run |

## Recommendation

1. Keep OpenIddict (option 1). Judgment.
2. Add `DisableSlidingRefreshTokenExpiration()` at `OAuthSetup.cs:37`. Accept a 30-day re-login. Decide the lifetime with the Owner of the product.
3. Keep Dependabot or a monthly bump for the two OpenIddict packages. Read the release notes for advisories.
4. Do not build CIMD ourselves yet. Track OpenIddict issue 2552.
5. Keep ADR 0021. Add the new facts: CIMD in Entra is preview, and Claude's CIMD rule needs `"none"` in the metadata.

## What would change the recommendation

- Entra CIMD reaches general availability, and a live test shows Claude and Claude Code sign in, refresh after 1 hour and act as the member. Then option 2 with a CIMD client removes the paste step and our OAuth code. Operators still need an admin for consent.
- Entra adds `"none"` to `token_endpoint_auth_methods_supported`, or Claude changes its CIMD rule. Both are needed for automatic selection.
- A separate registration with admin consent passes the refresh test (AADSTS90009) and Operators accept the admin step.
- OpenIddict ships CIMD. Then Operators skip the paste step with no Entra change.
- OpenIddict upstream goes quiet, 8.0 stalls, or advisories become frequent and severe.

## Untested

- Separate Entra registration with admin consent: refresh behaviour. [spike]
- Entra CIMD with Claude and Claude Code, with a tenant GUID, with tokens and with refresh. The probe used `organizations`.
- Whether Claude selects CIMD against Entra metadata that lacks `"none"`.
- Effect of `DisableSlidingRefreshTokenExpiration()` on Headroom's tests and on Claude's reconnect.
- OpenIddict 8.0 breaking changes and date.
- A second member acting as themselves through Entra tokens. [spike]
- Whether Container Apps built-in authentication adds any MCP feature. The page names none.
