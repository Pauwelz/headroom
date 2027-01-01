# Hosting requirements

This guide is for the Operator of a Headroom Instance.
The Operator hosts, upgrades and backs up the Instance for a company.
An Operator is not a role in the app. The Operator does not need to be a Person in the Instance.
Terms follow [GLOSSARY.md](../../GLOSSARY.md). Planners and People read the [user guide](user-guide/README.md).

## License

Headroom uses the MIT license. See [LICENSE](../../LICENSE).
It comes with no warranty. Support is best effort.

## What you need

Headroom is one container image. It does not depend on a cloud. You choose how to host it.

- A container host that runs one Linux container. The app listens on port 8080.
  Put HTTPS termination in front of it, for example a reverse proxy or the ingress of your platform.
- A host CPU that supports x86-64-v2 or better. .NET 11 does not run on an older CPU.
- PostgreSQL 17 or later, or Azure Database for PostgreSQL Flexible Server. The app creates and migrates its schema at start.
- A Microsoft Entra ID tenant. Every login goes through it (see [Microsoft Entra ID](#microsoft-entra-id)).
- Optional telemetry: any OTLP backend or collector, or Azure Monitor through Application Insights, or both (see [Telemetry](#telemetry)).

### Image

The image is `ghcr.io/pauwelz/headroom:<version>`. It is public: it needs no pull secret.
Pin a version or a digest. `latest` is a pointer for people. Never deploy it.
[`CHANGELOG.md`](../../CHANGELOG.md) lists the released versions.

### Verify an image

Each release image has a build provenance attestation. Check it before you deploy:

```sh
gh attestation verify oci://ghcr.io/pauwelz/headroom:<version> --owner Pauwelz
```

### One replica

Run exactly one replica. Each replica runs the daily delete (`DailyDeleteCheck.cs`).
Two replicas that delete the same Person at the same time can make one of the two requests fail.
The app may scale to zero when idle: the first request after that is slow (see ADR 0004).
Sending Webhook Events is safe with more replicas, because a replica claims an Event before it sends.
OAuth tokens and login cookies use the Data Protection key ring in the database, so they work on every replica.

### Configuration

ASP.NET Core reads `__` in an environment variable name as `:`.

| Setting | Value |
| --- | --- |
| `ConnectionStrings__Headroom` | The Npgsql connection string. Recommended: `Host=<server>.postgres.database.azure.com;Database=<database>;Username=<identity name>;SSL Mode=Require;Maximum Pool Size=20`, without `Password`. Headroom then logs in with a managed identity (see [PostgreSQL login](#postgresql-login)). For local use, add `Password=<password>`. Use letters and digits only in the password: a `;` breaks the string. Keep `Maximum Pool Size` below the connection limit of the server: the Burstable B1ms tier allows 50, and Azure uses some of them |
| `AZURE_CLIENT_ID` | Optional. The client ID of a user-assigned managed identity, for PostgreSQL and for the Company login. Empty means the system-assigned identity. That works only on hosts that have one: Container Apps Express has none |
| `EntraId__TenantId` | Required. The tenant (directory) ID, a GUID. Headroom refuses a login from another tenant. The app does not start without it |
| `EntraId__ClientId` | Required. The application (client) ID of the app registration |
| `EntraId__ClientSecret` | Optional. When set, Headroom sends this secret and does not use the managed identity. Use it when the Instance runs in another Entra tenant than the app registration, and for local development. Store it in Key Vault |
| `EntraId__Authority` | Optional. The default is `https://login.microsoftonline.com/{TenantId}/v2.0`. Only a local mock provider needs another value |
| `BaseUri` | The public URL of the Instance, with `https://` and without a path |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | `true`. TLS ends in front of the app, so it must trust `X-Forwarded-Proto` |
| `APPLICATIONINSIGHTS_CONNECTION_STRING` | Optional. Sends telemetry to Azure Monitor |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | Optional (also `OTEL_EXPORTER_OTLP_TRACES_ENDPOINT`, `OTEL_EXPORTER_OTLP_METRICS_ENDPOINT` or `OTEL_EXPORTER_OTLP_LOGS_ENDPOINT`). Sends telemetry to an OTLP backend or collector. Headroom reads the other standard `OTEL_EXPORTER_OTLP_*` variables too, such as `OTEL_EXPORTER_OTLP_HEADERS` and `OTEL_EXPORTER_OTLP_PROTOCOL` |
| `Logging__LogLevel__OpenIddict` | Optional. Default `Warning`. At `Information`, OpenIddict logs each OAuth request, including one-time values such as `code_verifier` |
| `Seed__PlannerEmail` | Test Instances only. Never set it in production: it seeds demo data into an empty database |

The Instance uses one URL. A custom domain is your choice, as long as `BaseUri` matches it.
If you change the domain, change the redirect URI of the app registration too (see [Microsoft Entra ID](#microsoft-entra-id)).

### PostgreSQL login

Without a `Password` in the connection string, Headroom logs in to PostgreSQL with an Entra token of the managed identity.
At start, it logs `PostgreSQL login: managed identity` or `PostgreSQL login: password`.
The start fails when Headroom cannot get a token.

1. Make the identity of the app a Microsoft Entra admin of the PostgreSQL server. Its PostgreSQL role then has the identity name.
2. Set that name as `Username` in the connection string.
3. If the database already has tables, run this once as the current table owner:

   ```sql
   GRANT <current table owner> TO "<identity name>";
   ```

The app runs the migrations at start, so the identity must own the tables or be a member of the owner role.
Tables from later migrations belong to the identity. A rollback to password login cannot migrate those tables.
Turn off password login on the server only when you need no rollback to password login.

### Health probe

Configure three probes. The endpoints need no login.

| Probe | Endpoint | Answer |
| --- | --- | --- |
| Startup, readiness | `/health` | `200 Healthy` when the database answers, `503 Unhealthy` when it does not |
| Liveness | `/alive` | `200 Healthy` when the app can answer a request. It does not use the database |

Give the startup probe up to 5 minutes: the .NET start can wait for a cold database.

Do not use `/health` for the liveness probe. A failed liveness probe restarts the app, and a restart does not repair the database.
With `/alive`, the app keeps running during a short database problem, and the readiness probe takes the replica out of traffic until the database answers.

When `/health` fails, the app cannot reach the database.
Check that the PostgreSQL server is up and that the app may connect to it. Then read the logs of your host.


### Backups

Back up the database. Backups, point-in-time restore and retention are the job of your database host.
Test a restore before you need one. Changes made after the restore time are lost.
After a restore, the app connects again by itself.

## Upgrade and rollback

1. Read [`CHANGELOG.md`](../../CHANGELOG.md) for the new version.
   Any older version upgrades directly to the newest.
   Only a major version may need an intermediate step. Its release notes say so.
2. Note the time, so that you can restore to it if the upgrade goes wrong.
3. Run the newer image.

The app applies the database migrations when it starts. You do not run them yourself.

To roll back, run the older image. This does not roll back the database schema.
Every migration works with the previous release (expand and contract, see [docs/migrations.md](../migrations.md)).
So the previous release runs on the newer schema.
To go back further than one release, restore the database to a time before the upgrade.

## Microsoft Entra ID

Entra ID is the only login. Set it up before the first start.

1. In the Microsoft Entra admin center, open **App registrations** and select **New registration**.
   Choose **Accounts in this organizational directory only** (single tenant).
2. Under **Redirect URI**, choose the type **Web**. Enter the URL of the Instance followed by `/signin-oidc`, for example `https://headroom.company.be/signin-oidc`.
3. Copy the **Application (client) ID** and the **Directory (tenant) ID** from the overview page.
   Set them as `EntraId__ClientId` and `EntraId__TenantId`.
4. Choose how Headroom proves itself to Entra ID:
   - **Managed identity (no secret).** Use this only when the subscription of the Instance is in the same Entra tenant as the app registration. Entra ID refuses a managed identity from another tenant.
     1. Give the Container App a user-assigned managed identity. Set its client ID as `AZURE_CLIENT_ID`.
     2. In the app registration, open **Certificates & secrets**, then **Federated credentials**, and select **Add credential**. Choose **Other issuer** and enter:
        - Issuer: `https://login.microsoftonline.com/{tenant id}/v2.0`
        - Subject identifier: the principal ID (object ID) of the managed identity
        - Audience: `api://AzureADTokenExchange`
   - **Client secret.** Use this when the Instance runs in another Entra tenant.
     1. In the app registration, open **Certificates & secrets** and add a client secret.
     2. Store it in Key Vault. Set `EntraId__ClientSecret` as a Key Vault reference.
     3. Note the expiry date. Replace the secret before it expires, or nobody can log in.
5. In **Enterprise applications**, open the app. Under **Properties**, set **Assignment required?** to **Yes**. Under **Users and groups**, assign the group of the people who may log in.
   Do this before the first start. On an empty Instance, the first person who logs in becomes the first Planner.

Headroom matches a login with a Person who is already in the Instance. It uses the `tid` and `oid` claims of the token.
The first time, a Person without a stored identifier matches on the `preferred_username` claim, without case.
Headroom never uses the `email` claim, because a user can change it.
A Planner adds a Person by name only. Each login takes the name from the `name` claim and the email from the `preferred_username` claim.
A missing or invalid claim keeps the stored value.
Another Person can already have the new email. Then Headroom keeps the old email and the login succeeds.
Headroom logs a warning with the Person id.
Every session lasts 12 hours and does not extend.

### Graph permissions for the import

A Planner imports People from one Entra ID group (see ADR 0022). The import reads Microsoft Graph with delegated permissions.

1. In the app registration, open **API permissions** and select **Add a permission**.
2. Choose **Microsoft Graph**, then **Delegated permissions**.
3. Add `GroupMember.Read.All` and `User.ReadBasic.All`.
4. Select **Grant admin consent**. With "Assignment required" on, users cannot consent themselves.

Headroom asks for these permissions only when a Planner searches for a group or starts the import.
The Planner may see a short redirect to Entra ID. Headroom keeps no Graph token.
The import uses the same redirect URI `/signin-oidc` as the login.

Headroom does not check that the chosen group is the group that you assigned to the app.
Tell the Planners which group to choose. A member who is not assigned to the app cannot log in.

## First run

1. Deploy the Instance with the `EntraId__*` settings. The app does not start without `EntraId__TenantId` and `EntraId__ClientId`.
2. Open the URL from the deploy run. For example `https://<container app>.<environment>.westeurope.azurecontainerapps.io`.
3. Select **Log in with Microsoft** and log in.

The first person of the configured tenant who logs in on an empty Instance becomes the first Planner.
Headroom takes the name from the `name` claim and the email from the `preferred_username` claim.
Every later person who is not in the Instance is refused. Let the right person log in first, right after the first start.
The company name is empty until the first Planner sets it in Settings.
The first login also creates a default Contract for the Planner: 8 hours, Monday to Friday, from today.

Tell the first Planner to add a second Planner on the People page.
Then one Planner can still work when the other one leaves (see [Recover a Planner](#recover-a-planner)).

## Recover a login

When nobody can log in, for example after you delete the app registration or change the tenant, fix the data in the database.
Fix the Entra ID settings first. Then clear the stored identifiers, so that People match on their email again:

```sql
UPDATE "People" SET "CompanyLoginIssuer" = NULL, "CompanyLoginSubject" = NULL;
```

No restart is needed. Use [Recover a Planner](#recover-a-planner) when no Planner can log in.

## Export

Headroom has no export feature. The Operator makes a dump with `pg_dump`.

1. Allow your IP address to connect to the PostgreSQL server (on Azure: a firewall rule of the server).

2. Export with `pg_dump`:

   ```sh
   PGSSLMODE=require PGPASSWORD='<password>' pg_dump --host <server>.postgres.database.azure.com \
     --username <user> --format custom --file headroom.dump <database>
   ```

3. Remove your IP address from the PostgreSQL server again.

The file holds personal data. Store it with care.

A Planner answers an access request for one Person by hand.
A Planner answers a request for erasure with Delete. Delete removes the Person with their Contracts, Allocations and Time off.
Headroom also deletes a Person automatically 12 months after the end date.
Your database host sets how long backups keep data.

## Delete the Instance

Remove the container and the database. [Export](#export) first if you need the data.
Backups of your database host keep the data until their retention ends. Delete them too.

## Recover a Planner

The app keeps at least one Planner who can log in.
But two Planners can both have a future end date.
After those dates, nobody can log in and nobody can change the Instance.
Then the Operator sets the Planner flag and clears the end date in the database.

The columns `IsPlanner` and `EndDate` are in the table `People`.

1. Allow your IP address to connect to the PostgreSQL server.
2. Connect to the database `<database>` with an account that can write to it.
   Use `psql` or any other client.

   ```sh
   PGSSLMODE=require PGPASSWORD='<password>' psql --host <server>.postgres.database.azure.com --username <user> --dbname <database>
   ```

3. Find the Person:

   ```sql
   SELECT "Id", "Name", "Email", "IsPlanner", "EndDate" FROM "People" WHERE "Email" = 'person@example.com';
   ```

4. Set the flag and clear the end date:

   ```sql
   UPDATE "People"
   SET "IsPlanner" = true, "EndDate" = NULL, "DateModified" = now(), "LastChangedBy" = NULL
   WHERE "Email" = 'person@example.com';
   ```

   `"LastChangedBy" = NULL` marks the change as a system change.
5. Check that one row changed. Remove your IP address again.
6. Ask the Person to log in. The Person can now give the Planner flag to others.

The Person keeps their Contracts. A Person with no Contract from today still logs in, but has no Capacity.

## Move from SQL Server

Release 0.1.0 used SQL Server. Databases of that release cannot upgrade to PostgreSQL.
A one-time script copies the data. It needs the .NET 11 SDK.
The script empties the target tables, except `__EFMigrationsHistory`.
It copies every table in foreign-key order in one transaction, and converts times to UTC.

1. Stop the old app. Scale it to zero.
2. Create the PostgreSQL database.
3. Deploy the new version against the PostgreSQL database. Let it start once, so it creates the schema.
4. Stop the app again.
5. Run the script from the repo root:

   ```sh
   dotnet run scripts/migrate-sqlserver-to-postgres.cs -- "<SQL Server connection string>" "<PostgreSQL connection string>"
   ```

6. Start the app.
7. Log in and check the data. Delete the old SQL database when you are sure.

## Telemetry

Headroom can send traces, metrics and logs with OpenTelemetry. You choose the target:

- Any OTLP backend or collector: set `OTEL_EXPORTER_OTLP_ENDPOINT`. Set `OTEL_EXPORTER_OTLP_HEADERS` and `OTEL_EXPORTER_OTLP_PROTOCOL` if the target needs them.
- Azure Monitor: set `APPLICATIONINSIGHTS_CONNECTION_STRING` to the connection string of an Application Insights resource.
- Both together.

Without either setting, Headroom sends nothing. The data goes only to the targets that you set. Headroom sends it nowhere else.
The filter for personal data (below) runs before every exporter.
Database spans exist with Azure Monitor only.
Each MCP call gets its own span with the tool name, such as `get_schedule`.

The telemetry holds two personal values:
- The Person id, as `enduser.id` on each request of a logged-in Person. Azure Monitor shows it as `user_AuthenticatedId`. Only your database links it to a name or an email.
- The client IP address, as `client.address` on each request. Azure Monitor shows it as `client_IP`. It is the real client only when `ASPNETCORE_FORWARDEDHEADERS_ENABLED` is `true`.

Every target that you set receives both. Set the retention of each target for personal data.
No setting switches them off. To send neither value, set no target.
The telemetry holds no other personal data:
- Requests show the route template, such as `/api/people/{id}`. They show no path with ids and no query string.
- Database calls show no statement text.
- Headroom adds no name or email to spans, logs or log scopes.
- Headroom does not log email addresses.

Headroom exports every trace. It does not sample. If the volume grows, add tail-based sampling in an OpenTelemetry Collector.

### Metrics

Headroom exports these metrics under the meter name `Headroom`. They hold no Person id, name or email.
In Application Insights, a metric is a row in `customMetrics` with this name. Each dimension is a key in `customDimensions`.

| Metric | Kind | Dimension and values |
|---|---|---|
| `headroom.logins` | Counter | `result`: `success`, `failed` |
| `headroom.record_changes` | Counter | `type`: `headroom.Allocation.created`, `headroom.Allocation.changed`, `headroom.Allocation.deleted`, the same three for `headroom.TimeOff`, and `headroom.Project.changed` |
| `headroom.requests` | Counter | `surface`: `api`, `mcp` |
| `headroom.webhook_deliveries` | Counter | `result`: `success`, `failed` |
| `headroom.events.backlog` | Gauge | none |

`headroom.events.backlog` is the number of Events that are not delivered and not older than 24 hours.
The request counter counts every call to `/api` and `/mcp`, so it also counts the 401 and 404 answers.
A Webhook delivery counts each attempt, so a retry counts again.

### Share a result in a GitHub issue

Telemetry holds the Person id and the client IP address (see above). Check before you share (ADR 0012).
Copy the result of a query as text, or take a screenshot.
Check that it shows no Person id, IP address, email address or name. Remove anything else that identifies a Person or a client. Then paste it in the issue.
Do not share the connection string.
