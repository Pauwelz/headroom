# /mcp keeps the own OAuth server

`/mcp` does not accept Microsoft Entra ID tokens. Headroom keeps its own OAuth server (OpenIddict), with Entra ID behind its web login. [ADR 0008](0008-headroom-is-its-own-oauth-server-with-pre-registered-connected-apps.md) stays. Access tokens stay too.

A spike on 2026-11-28 and 2026-11-29 tried Entra ID tokens on `/mcp`. See [the research notes](../research/entra-mcp-bearer.md). Claude Code and claude.ai signed in and acted as the member. Neither could refresh the token, so the member had to sign in again after about an hour.

The sign-in logs show AADSTS90009 on each refresh: Entra ID refuses an app that asks a token for itself by URL. The Login app was also the client of Claude. A test script gave the same error for a refresh without `scope`, so Claude probably refreshes without one (not verified). The likely ways out need a tenant admin: a second app registration, or GUID scope names with admin consent for the app's own scopes. Neither is tested.

[A second research note](../research/mcp-authorization-server.md) compares the other options and the maintenance cost.

## Considered Options

- **Entra ID tokens with a separate client registration:** one token issuer and less code. Each company that hosts Headroom must create two app registrations and grant consent. We could not create the second one, so it is not proven.
- **Entra ID tokens with the shared registration:** GUID scope names with admin consent may fix the refresh (not tested). As tested, members sign in again each hour.
- **Access tokens only for MCP:** no OAuth server at all. It works for Claude Code. A claude.ai connector needs OAuth, or a request header that is the same for every member.

## Consequences

- A member signs in with Entra ID only. There is no second account. The member allows "Can change" in Headroom and can revoke a Connection there.
- Headroom stays a second token issuer, beside Entra ID.
- A member who is disabled in Entra ID keeps their Connections. A refresh token works for 30 days, and each refresh restarts the 30 days. So a Connection in use does not end by itself. A Planner must set the end date of the Person.
- Removing OpenIddict (#101) is closed as not planned.
