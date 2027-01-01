# Instances run on Azure

ADR 0013 kept Headroom free of any cloud: any container host and any PostgreSQL. [ADR 0020](0020-entra-id-is-the-only-login.md) already made Microsoft Entra ID required. Staying cloud-neutral now costs more than it gives, because it blocks Azure features such as managed identity. An Instance now runs in an Azure subscription, on Azure Database for PostgreSQL Flexible Server, with Entra ID. The compute host stays the Operator's choice: Container Apps Express, Container Apps Consumption, AKS or another Azure host.

This supersedes the host-neutral part of [ADR 0013](0013-the-public-repo-publishes-the-image-only.md). The rest of ADR 0013 stays valid: the repo publishes the image only and no deploy template.

## Considered Options

- **Stay cloud-neutral and offer managed identity as an option:** every Azure feature needs a second path for other hosts. We cannot test those paths, so they break without notice (see ADR 0007).
- **Publish our Bicep:** each Operator picks another compute host, so one template fits few of them.

## Consequences

- The app logs in to PostgreSQL with a managed identity. If `ConnectionStrings__Headroom` has no `Password`, the app gets an Entra token for the identity in `AZURE_CLIENT_ID`. The same setting selects the identity for the Company login. Empty means the system-assigned identity, only on hosts that have one. Container Apps Express has none. The app logs which mode it uses at start.
- A connection string with a `Password` still works. Tests, `scripts/preview.sh` and local development use it.
- The managed identity must own the tables, or be a member of the owner role, because the app runs the migrations at start.
