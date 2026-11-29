# Entra v2 as authorization server for /mcp: desk research (Pauwelz/headroom#100)

Tags: [docs] = from Microsoft/MCP docs or source. [users] = reported by users. [probe] = curl against login.microsoftonline.com on 2026-11-28.

## 1. RFC 8707 `resource` next to `scope` on Entra v2

- The v2 auth-code reference documents no `resource` parameter on /authorize or /token. `scope` is the resource selector, and on /token it is "a Microsoft extension ... to declare the resource they want the token for". [docs] https://learn.microsoft.com/en-us/entra/identity-platform/v2-oauth2-auth-code-flow
- Microsoft's current MCP guide says Entra matches `resource` against the app's Application ID URI. Set the Application ID URI to the canonical MCP URL (https, non-empty path, no trailing slash, e.g. `https://mcp.contoso.com/mcp`). `resource` must equal that value, and scopes must be fully qualified (`<appIdUri>/<scope>`). [docs] https://learn.microsoft.com/en-us/entra/agent-id/secure-mcp-server-with-entra-id
- Entra rejects a mismatch with AADSTS9010010 ("The resource parameter provided in the request doesn't match with the requested scopes"). It rejects at /authorize, before any sign-in, and writes no sign-in log entry. [users] https://github.com/anthropics/claude-ai-mcp/issues/977 . AADSTS9010010 is not in the Microsoft error-code reference (not found in docs).
- Issue #977 (open): Entra v2, Application ID URI = MCP URL, PRM `scopes_supported: ["Tasks.Read"]` (short) failed with 9010010. Changing it to `https://<mcp-url>/Tasks.Read` made the flow work. [users] Same report lists related reports: microsoft/powerbi-modeling-mcp#68, microsoft/azure-devops-mcp#1293, microsoft/Dataverse-MCP#15.
- A Power BI MCP report says the error started around 2026-03-07 and suggests dropping `resource`. That is one unverified report. [users] https://github.com/microsoft/powerbi-modeling-mcp/issues/68
- Conclusion: `resource` is not ignored. It is validated, and it must resolve to the same app registration as the scope.
- The MCP spec says clients MUST send `resource` in both requests, "regardless of whether authorization servers support it". [docs] https://modelcontextprotocol.io/specification/2025-11-25/basic/authorization
- Consequence for Headroom: the Application ID URI must be the exact canonical URL Claude sends as `resource`. That is the PRM `resource` value, e.g. `https://<host>/mcp`. The spike's example `api://<client-id>` will NOT match what Claude sends. Not found: a source that says `api://<client-id>` with `resource=https://host/mcp` passes. One user did add the MCP URL to `identifierUris` so `resource=` was accepted (issue #122 comment, though that flow failed later for another reason).
- Check: the app can hold several identifierUris. Keep `api://<client-id>` and add `https://<host>/mcp`. The spec on manifest URI formats: https://learn.microsoft.com/en-us/entra/identity-platform/reference-app-manifest . A verified custom domain or the tenant initial domain is required for https URIs. Untested here.

## 2. aud / iss / claims on v2 tokens

- `requestedAccessTokenVersion` (manifest; `accessTokenAcceptedVersion` in the Graph model) is set on the API's app registration. null or 1 gives v1.0 tokens. 2 gives v2.0 tokens. The endpoint the client calls does not matter. [docs] https://learn.microsoft.com/en-us/entra/identity-platform/reference-app-manifest and https://learn.microsoft.com/en-us/entra/identity-platform/access-tokens
- Set it to 2. The default is 1 (null).
- v2 token: `ver`=2.0, `iss` = `https://login.microsoftonline.com/<tid>/v2.0`, `aud` = the API's client-ID GUID, `azp` = client app ID, `scp` = space-separated short scope names (`mcp.read mcp.write`), `tid`, `oid`. [docs] https://learn.microsoft.com/en-us/entra/agent-id/secure-mcp-server-with-entra-id (table: iss, aud GUID, scp short) and the v2 example token in access-tokens doc.
- v1 token: `iss` = `https://sts.windows.net/<tid>/`, `aud` = the App ID URI, or the GUID if the client requested the GUID. Also carries `appid`. Exact aud for v1 depends on how the client requested the scope. [docs] access-tokens doc example (iss sts.windows.net). I did not find a doc sentence that fully specifies v1 `aud`; treat as "not confirmed".
- The access-tokens doc also says an API "must only accept tokens containing one of their AppId URIs as the `aud` claim". That sentence conflicts with the MCP guide's GUID `aud` for v2. Validate against both the GUID and the URI to be safe. [docs]
- Validation: use the tenant-specific OIDC doc `https://login.microsoftonline.com/<tid>/v2.0/.well-known/openid-configuration` for keys and issuer. Read `ver` first, since v1 tokens need the v1 metadata. Check `tid` equals the expected tenant. [docs] access-tokens doc.
- Microsoft.Identity.Web `AddMicrosoftIdentityWebApiAuthentication` handles this. The doc sample checks `scp` by splitting on spaces. [docs] secure-mcp-server doc.
- Headroom note: `oid` is the stable per-tenant user id. Map (`tid`, `oid`) to the Headroom person. `sub` is pairwise per app.

## 3. Discovery document

- MCP 2025-06-18: client MUST use RFC 8414 (`/.well-known/oauth-authorization-server`). No OIDC mentioned. [docs] https://modelcontextprotocol.io/specification/2025-06-18/basic/authorization
- MCP 2025-11-25: server must provide RFC 8414 or OIDC Discovery. Client MUST try, for an issuer with a path: (1) `/.well-known/oauth-authorization-server/<path>`, (2) `/.well-known/openid-configuration/<path>`, (3) `<issuer>/.well-known/openid-configuration`. The client MUST refuse to proceed if `code_challenge_methods_supported` is absent from the metadata. [docs] https://modelcontextprotocol.io/specification/2025-11-25/basic/authorization
- Probe, issuer `https://login.microsoftonline.com/common/v2.0` [probe]:
  - `/.well-known/oauth-authorization-server/common/v2.0` gives 404.
  - `/common/v2.0/.well-known/oauth-authorization-server` gives 404.
  - `/.well-known/openid-configuration/common/v2.0` gives 404.
  - `/common/v2.0/.well-known/openid-configuration` gives 200 (only the path-append form works).
  - That OIDC doc has no `code_challenge_methods_supported` and no `registration_endpoint`.
  - So a strict 2025-11-25 client refuses the plain `/v2.0` issuer. Claude behaviour here not confirmed.
- Newer versioned issuer `https://login.microsoftonline.com/<tenant>/oauth21/2026-08` [probe]:
  - RFC 8414 path insertion `/.well-known/oauth-authorization-server/organizations/oauth21/2026-08` gives 200.
  - OIDC path insertion gives 200 and path-append gives 200.
  - `code_challenge_methods_supported` = plain, S256.
  - `client_id_metadata_document_supported` = true.
  - No `registration_endpoint`.
  - Microsoft documents it for CIMD: "The ordinary /v2.0 discovery identifier ... doesn't select the versioned CIMD endpoints". [docs] secure-mcp-server doc, "authorization_servers" bullet. Tenant form is `<tenant>/oauth21/2026-08`; I probed `organizations`; a tenant GUID not probed.
  - Not found: whether this endpoint accepts `resource` differently or issues the same v2 tokens. Test it before relying on it.
- Entra has no DCR (`registration_endpoint` absent) [probe]. Users say the same. [users] issue #506 comment by nalamo1234.

## 4. Issues in anthropics/claude-ai-mcp

- #122 (CLOSED, not planned, 2026-06-07): Entra upstream, DCR. After Microsoft sign-in, Claude's callback fails: `code: Field required` and an `ofid_` error. The server's /token is never called. Maintainer (localden): the callback arrived without a `code` query param. Check `response_type=code`, no `response_mode=form_post`, redirect URI exact match, consent granted. Workarounds in comments: absolute `resource_metadata` URL in WWW-Authenticate. A later commenter with spec-compliant Entra setup (static client, absolute URLs, aligned scopes) still failed. Entra sign-in logs show no token exchange. Not fixed.
- #506 (OPEN): claude.ai custom connector, Entra, static client. OAuth callback succeeds, Claude never POSTs to /token. Same server and Entra app work in ChatGPT Dev Mode. More reports for Azure Container Apps, Azure Functions and Easy Auth: same. Workaround that worked: put your own OAuth 2.1 AS in front and federate to Entra as upstream IdP (token-broker). Claude then only talks to your AS. One commenter notes Claude calls /authorize and /token at the resource host root regardless of metadata. A commenter with the 2026-06/07 data points says a confidential-client registration is the working lane in another thread (see #632 tail); and a public-client Fabric report got no non-interactive sign-ins. Not reported fixed.
- #344 (CLOSED, completed 2026-05-28): not Entra. Oracle Integration Cloud. Client ID and secret fields did not persist; reporter says "Issue is on the Oracle side." Relevant only as: Advanced settings OAuth ID/secret exist and are persisted in the UI. Not reported fixed as a Claude bug.
- #632 (OPEN): Business Central, Power BI, Fabric and Dataverse first-party Entra servers. Same signature as #506 (Entra sign-in succeeds, no /token). Retested 2026-08-03 after MCP 2026-07-28 spec, still failing. Reported working: Claude Code, mcp-remote bridge in Desktop (sends explicit `resource`), ChatGPT Dev Mode, and a self-hosted OAuth adapter. A later comment in the thread (Fabric, public client) fixed AADSTS7000218 by moving redirect URIs to the "Mobile and desktop" platform; still fails. A tail comment from the issue author reports a confidential-client (Web platform, with secret) connector that keeps refreshing for days; this is from a user, not Anthropic. Not reported fixed by Anthropic.
- Extra, found by search: #977 (OPEN) AADSTS9010010 with short `scopes_supported`; fixed by fully-qualified scopes in PRM (see section 1). #1077 (OPEN): when no scope is advertised, Claude requests `openid profile email`; no `offline_access` is sent unless the AS or PRM advertises it. That ends the session after the 1-hour access token. [users] https://github.com/anthropics/claude-ai-mcp/issues/1077
- Net: no thread shows a Claude + Entra v2 direct-AS success except #977 (after scope fix) and the confidential-client report. Treat as a risk to prove with a live test.

## 5. Copilot Studio

- Wizard: Tools > Add a tool > New tool > Model Context Protocol. OAuth 2.0 types: Dynamic discovery (DCR), Dynamic (DCR, manual endpoints), Manual. [docs] https://learn.microsoft.com/en-us/microsoft-copilot-studio/mcp-add-existing-server-to-agent
- Manual fields: Client ID, Client secret, Authorization URL, Token URL template, Refresh URL, Scopes (optional, space-separated). After Create, a callback URL appears. Add it as a redirect URI on the Entra app registration. [docs] same page.
- OAuth is per user: "OAuth 2.0 lets individual users authenticate with the server". A connection is created per user via "Create a new connection". [docs] same page.
- Does Copilot Studio send `resource`? Not found in the docs. The wizard has no `resource` field. Uses Power Platform custom connector OAuth. Not confirmed.
- Because the scopes field is free text, enter fully qualified scopes (`https://<host>/mcp/mcp.read ...`). If `resource` is not sent, the 9010010 check does not apply.
- Power Platform data policies (DLP) apply to MCP servers because access goes through connectors. [docs] same page.
- Also: community Q&A reports re-prompts for sign-in when the access token expires; suggestion is to admin-consent offline_access. [users] https://learn.microsoft.com/en-us/answers/questions/5922525/copilot-studio-mcp-server-with-manual-oauth-2-0-pr

## 6. C# SDK (ModelContextProtocol.AspNetCore)

- `ProtectedResourceMetadata` (ModelContextProtocol.Core) has `ScopesSupported` (`IList<string>`, JSON `scopes_supported`), `AuthorizationServers`, `Resource`. Set it through `McpAuthenticationOptions.ResourceMetadata`, or per request via `McpAuthenticationEvents`. [docs] https://csharp.sdk.modelcontextprotocol.io/api/ModelContextProtocol.Authentication.ProtectedResourceMetadata.html ; source https://github.com/modelcontextprotocol/csharp-sdk/blob/main/src/ModelContextProtocol.Core/Authentication/ProtectedResourceMetadata.cs
- The server challenge handler emits only `Bearer resource_metadata="<abs uri>"`. It has no `scope=` parameter. Source: McpAuthenticationHandler.HandleChallengeAsync in https://github.com/modelcontextprotocol/csharp-sdk/blob/main/src/ModelContextProtocol.AspNetCore/Authentication/McpAuthenticationHandler.cs . The `WwwAuthenticateScope` property is internal and used by the SDK client only. [docs/source]. To add `scope=`, override the challenge (own handler or `OnChallenge` event on the scheme).
- Claude and scope selection: Claude takes scopes from PRM `scopes_supported` when the 401 has no `scope`. #977 shows `scopes_supported` values went straight into the authorize `scope`. #1077 shows the AS-metadata list is used if PRM has none, and `openid profile email` if neither. [users]
- Spec rule for clients: use `scope` from WWW-Authenticate, else all of `scopes_supported`, else omit. [docs] 2025-11-25 spec.
- Headroom must list fully-qualified scopes, e.g. `https://<host>/mcp/mcp.read`, in `scopes_supported`. Ask for `offline_access` too (add it to `scopes_supported`; Entra scopes_supported in PRM may include it) to get refresh tokens. #1077 only shows the no-scopes case. Whether adding it works for Entra is untested.

## Risks and open tests (for the spike)

1. Application ID URI must equal the PRM `resource` (canonical MCP URL), not `api://<client-id>`. Test authorize with `resource` set in Claude.
2. `/v2.0` issuer fails strict 2025-11-25 discovery (no RFC 8414, no `code_challenge_methods_supported`). Try `oauth21/2026-08` as `authorization_servers` entry.
3. #506 and #632 are open: Claude may not complete /token against Entra. Plan B is a thin token broker or keeping OpenIddict as the AS and federating to Entra.
4. Redirect URIs: `https://claude.ai/api/mcp/auth_callback` and `https://claude.com/api/mcp/auth_callback`. Platform type (Web with secret vs public client) affects the result in the reports.
5. The desk research ran no live end-to-end test. See "Observed results" for the live tests.

## Spike code (PR #107, not merged)

- `EntraId__McpTokens=true` turns it on. It is off by default.
- `/mcp` then accepts Entra ID v2 access tokens: issuer = the `/v2.0` issuer of the tenant, `aud` = `EntraId__ClientId` (or the `/mcp` URL), `scp` contains `mcp.read` or `mcp.write`, `tid` = `EntraId__TenantId`.
- The token maps to a Person by `tid` + `oid` only. A Person who never logged in gets 403 (the text "Log in to Headroom once first" is only logged; the 403 has no body).
- `mcp.write` gives "Can change". OpenIddict tokens and Access tokens still work on `/mcp`.
- The `/mcp` resource metadata names the `/v2.0` issuer and lists `<BaseUri>/mcp/mcp.read` and `<BaseUri>/mcp/mcp.write` in `scopes_supported`.
- The switch changes the advertised authorization server for the whole Instance. Existing Connections must connect again.
- A refused token is logged with the reason (issuer, audience, signature or lifetime).

## Checklist for the human spike run

1. In the Login app registration (#92), add the identifier URI `<BaseUri>/mcp`. Check that the tenant allows that host (verified domain).
2. Set `requestedAccessTokenVersion` to 2 in the manifest.
3. Expose the scopes `mcp.read` and `mcp.write`.
4. Register Claude as a client: redirect URIs `https://claude.ai/api/mcp/auth_callback` and `https://claude.com/api/mcp/auth_callback`, Web platform with a secret.
5. Register Copilot Studio as a client with the callback URL that its wizard shows. Enter the full scope names in its Scopes field.
6. Deploy the branch to the test instance (ADR 0010) with `EntraId__McpTokens=true`.
7. Connect from Claude (Team or Enterprise custom connector, client ID and secret in Advanced settings). Record: AADSTS9010010 or not, whether Claude calls `/token`, whether the connector refreshes after 1 hour.
8. Connect from Copilot Studio. Record the same.
9. For each client, connect as two members. Check with `get_me` that each acts as themselves. Check that `mcp.read` cannot write and `mcp.write` can.
10. Record the result in a new ADR. If it fails, close #101 and keep ADR 0008.

## Open questions for the ADR

- Discovery: the `/v2.0` issuer has no RFC 8414 document and no `code_challenge_methods_supported`. A strict MCP 2025-11-25 client stops there. The `oauth21/2026-08` issuer is a probe result only, not tested with a tenant GUID or with tokens.
- An app ID URI equal to the `/mcp` URL sits badly with one registration that also carries `api.read` and `api.write` for `/api`.
- `offline_access` in `scopes_supported` may be needed for refresh tokens (#1077). Untested.

## Observed results (2026-11-28, test instance with the PR #107 image)

Setup:

- One app registration: the Login app. It is the resource and also the client of both Claude tests.
- Identifier URI `<BaseUri>/mcp`, `requestedAccessTokenVersion` 2, user-consent scopes `mcp.read` and `mcp.write`.
- Web platform with a second client secret. Redirect URIs for claude.ai, claude.com and `http://localhost:8765/callback` (Claude Code).
- Entra ID accepted the identifier URI on `azurecontainerapps.io`, which is not a verified domain of the tenant.
- The authorization server in the metadata is the `/v2.0` issuer.

| Check | Result |
|---|---|
| Claude Code: sign-in and `get_me` | Works. The Person is the member who signed in. |
| claude.ai custom connector: sign-in and `get_me` | Works. Same Person. |
| claude.ai: add and delete a Company day off | Works. The token holds `mcp.write`. |
| Shared registration (AADSTS90009) | No error. |
| AADSTS9010010 | No error. |
| A second member acts as themselves | Not tested. |
| A token with `mcp.read` only cannot write | Not tested live. Local tests cover it. |
| Refresh after 1 hour | Failed: Claude asked to sign in again. `scopes_supported` had no `offline_access`. Added after this test. Not retested. |
| Copilot Studio | Out of scope. We will not use it (decided 2026-11-28). Skip its steps in the checklist. |

The sign-in failures of #506 and #632 did not occur. The tests do not show which setting prevents them.

The checklist above says to register each client separately. For Claude, the shared registration also works.

## Consent and "Can change" (2026-11-28)

Observed:

- The member saw no consent screen when they connected Claude.
- Entra ID holds no consent grant for `mcp.read` or `mcp.write`. The only grant is for Microsoft Graph scopes.
- The token holds `mcp.write`: a write from claude.ai worked.
- The app has "Assignment required" on.

Not verified: the likely reason is that one app is both client and API, so Entra ID asks for no consent.

Effect: the triage decision "Entra consent shows them" is not met. A member does not see or choose "Change Headroom". Every member who connects gets `mcp.write`. The Headroom rights of the Person still limit what they can change.

Decision (2026-11-28): keep the shared registration. Assignment to the app in Entra ID is the only gate to connect. The ADR must say that "Can change" is no longer a choice of the member.

## Refresh test and result (2026-11-29)

Observed:

- Claude Code and claude.ai could not refresh. Entra ID sign-in logs show AADSTS90009 for both.
- `offline_access` in `scopes_supported` did not change this.
- A local PKCE script reproduced the error: with URL scopes, a refresh without `scope` gives AADSTS90009. A refresh with `scope` works.
- With GUID scopes (`<clientId>/mcp.read`) the refresh without `scope` gives no error, but the token holds no `mcp.*` scope. `/mcp` then answers 401.

Not verified: Claude probably refreshes without `scope`. Admin consent for the app's own scopes, and a separate client registration, are not tested.

This replaces the "Decision" under "Consent and Can change". Result: OpenIddict stays. See ADR 0021.
