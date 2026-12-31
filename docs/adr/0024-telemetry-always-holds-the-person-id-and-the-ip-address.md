# Telemetry always holds the Person id and the IP address

When an exporter is set, each traced request carries `client.address`, and each traced request of a logged-in Person carries `enduser.id`. No setting, stored value or environment variable changes this. ASP.NET Core 11 sets `client.address` itself when the request ends, so after that upgrade a switch in Headroom cannot keep the address out (spike #179, decision #180). A switch that does not work is worse than no switch.

This supersedes the switch-off parts of [ADR 0016](0016-telemetry-holds-the-person-id.md) and [ADR 0017](0017-planners-configure-the-instance-in-the-app.md). It also supersedes the consequence in ADR 0016 that the Operator finds the Person "only when the switch is on".

## Considered Options

- **Keep both switches and remove the framework tag in a processor:** it works against the framework, and it keeps a setting, a cache and a database read for each traced request.

## Consequences

- For a log line from a traced request of a logged-in Person, the Operator can always find the Person id through the request span.
- An Operator who wants neither value in telemetry sets no exporter.
- The Operator sets the retention in the monitoring service. Telemetry stays in the company's subscription ([ADR 0012](0012-telemetry-stays-in-the-company-subscription.md)).
- The privacy notice on the login screen names both values.
- A stored `false` from an older release has no effect after the upgrade.
- The columns `TelemetryEndUserId` and `TelemetryClientAddress` stay for now, unused. Release 0.8.0 reads them, and a rollback to the previous release must work (`docs/migrations.md`). A later release drops them.
