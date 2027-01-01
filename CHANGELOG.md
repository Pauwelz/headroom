# Changelog

All notable changes to this project are in this file.
The format follows [Keep a Changelog 1.1.0](https://keepachangelog.com/en/1.1.0/).
This project follows [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.0.0] - 2027-01-01

### Added

- Headroom logs in to PostgreSQL with a managed identity when the connection string has no `Password`. A connection string with a `Password` works as before. At start, Headroom logs which login it uses. See the Operator guide.
- The endpoint `/alive` is for the liveness probe. It does not use the database, so a short database problem no longer restarts the app. Keep `/health` for the startup and the readiness probe. Change your liveness probe to `/alive`. See the Operator guide.

### Changed

- **Breaking:** `AZURE_CLIENT_ID` replaces `EntraId__ManagedIdentityClientId`. It selects the managed identity for the Company login and for PostgreSQL. If you set the old name, set `AZURE_CLIENT_ID` to the same value.
- Headroom runs on .NET 11. The host CPU must support x86-64-v2 or better.
- The database keeps four unused columns, so you can roll back to 0.9.0. A later release drops them.

### Fixed

- On the Schedule, the name column scrolls behind the page header. It showed on top of it.
- Every page fits a phone and a tablet. No page scrolls sideways, and the page header shows all its controls. Wide grids and tables scroll inside their own box.
- The calendar of the Schedule range shows whole weeks and both months. It cut off Sunday and the second month.

## [0.9.0] - 2026-12-31

### Changed

- The sidebar has two sections. **Planning** holds Schedule, Time off, Projects, Utilisation and People. **Settings** holds **My account** and **Company**. The Settings page is now the Company page. Its URL stays `/settings`.
- Every page opens with the same header bar. It shows the page name, then the period, the filters and the actions, and it stays in view when you scroll. Schedule, Time off, Utilisation and Company use the same arrows to move between periods.
- On the Schedule, a day at 100% or more fills the whole cell, as public holidays and Time off do.
- Time off is purple on every screen: the Schedule, the Time off calendar, the year heatmap and Utilisation.
- Utilisation uses the band colours of the Schedule, so a colour means the same on both screens. Days without a Contract show as an empty outline. The heatmap is easier to read in light mode.
- The Time off calendar and the Utilisation grid sit on a white panel, like the Schedule.
- Hours show as "40 h". The add buttons say **Add Client** and **Add Contract**.
- Every date shows as ISO 8601, for example 2027-02-22. This replaces 22/02/2027 and "22 Feb". You can type a date in this form in each date field.
- Webhooks, Connected apps, Company days off and Access tokens have an **Add** button that opens a dialog, instead of a row at the bottom of the table.
- **Add Person** and **Import from Entra ID** are in the header of the People page. **Add Person** opens a dialog, instead of the Add a Person box.
- Row actions look the same everywhere. A row with one or two actions has icon buttons with a tooltip. A row with more actions has a ⋮ menu. Delete and Revoke are red.
- The People page, the menu of the Company page, the Utilisation breakdown and the Contracts table use the standard components of the app.
- Today has one marker on the Schedule, Utilisation and Time off: lines at the sides of the day. The Time off calendar marks today's date. Day cells have the same corners and gaps.
- Headroom writes log lines for a failed webhook send, a refused Company login with its reason, app start, a People import and the daily delete. No log line holds a Person id, a name, an email or a webhook URL.
- Telemetry: when an exporter is set, each request carries the client IP address, and each request of a logged-in Person carries the Person id. A switch-off from an older release has no effect. The Operator still sets the retention in the monitoring service. See ADR 0024.
- The privacy notice on the login screen names the Person id and the IP address in telemetry.

### Removed

- The Telemetry section of the Company page, its endpoint `/api/settings/telemetry`, and the variables `Telemetry__EndUserId` and `Telemetry__ClientAddress`. The columns `InstanceSettings.TelemetryEndUserId` and `InstanceSettings.TelemetryClientAddress` stay unused. A later release drops them.

### Fixed

- Public holidays in **Company > Company days off** are readable again.
- The hint under the Utilisation grid and the version on the Help page were purple. They are grey now.
- The browser tab of Account and Company shows "- Headroom" after the page name.
- Account shows a line when you have no Connections, instead of an empty table.

## [0.8.0] - 2026-12-08

### Added

- Utilisation shows one calendar year as a heatmap, with a **Day / Week / Month** switch and arrows for the previous and next year. Select a cell for a breakdown of its hours under the grid. A **Year** column shows the Utilisation of the whole year.
- `GET /api/utilisation` accepts a range of one calendar year (366 days) and `period=day`.
- Each Project row of an expanded Person on the Schedule shows the span of the Person's Allocations on that Project, for example "Acme · 2026-02-03 – 2026-06-28". The span also counts Allocations outside the shown days. GET /api/schedule returns it as `FirstStartDate` and `LastEndDate`.
- An expanded Person also shows Projects with an Allocation that ends today or later, even when that Allocation is outside the shown days. The row has an empty grid and the span.
- Under an expanded Person, "Show N earlier Projects" shows the Projects whose Allocations all ended before today, newest first. A Planner edits these rows like any other row, unless the Project is Archived. GET /api/schedule returns them as `EarlierProjects`.
- Schedule: a Planner takes a Person off a Project with the X next to the Project name. This deletes all Allocations of the Person on that Project, also those outside the shown days. The API has `DELETE /api/allocations?personId=&projectId=` for it.
- A Person manages their own Time off on the Time off calendar, with a year list and a heatmap. The Schedule's Time off dialog now offers whole day, morning or afternoon for one day, and first-day and last-day half options for a range.
- Your browser can add Headroom to your computer or phone. Headroom then opens in its own window, with the Headroom icon. It still needs a network connection.

### Removed

- Utilisation no longer has a Table tab or a quarter picker. The heatmap replaces them.

## [0.7.0] - 2026-11-30

### Changed

- The Schedule is easier to read. Rows are taller, with space between People and larger photos. The daily load bar has the band colour of the Utilisation heatmap, and a legend above the grid names the colours. So 90% (green) and 100% (amber) look different. Today has a teal header and a teal frame through every row.
- The People page puts adding People first. A Planner adds a Person in the page, with a preset for the hours. Boxes show who is new or starts soon and who leaves soon, each only when it has People. Each row edits the hours and the Planner flag in place. Everyone shows below with their photo or initials, and the People who left show on request. The Details, Contracts and Employment cards open in a side panel.
- The Projects page shows the selected Project as a timeline. Each Person has one row with a bar per Allocation and its percentage, under a month axis with a teal line for today. People are in order of their first Allocation. The status is one toggle group, and the Project list shows when each Project ends.

## [0.6.0] - 2026-11-30

### Added

- Settings: a Planner can change the company name. See ADR 0017.
- A Planner switches "Send Person id" and "Send client IP address" in Settings (Instance, Telemetry). A change applies to the next request, with no restart.
- The Operator sets Microsoft Entra ID in the environment: `EntraId__TenantId` and `EntraId__ClientId` are required. Headroom does not start without them. Without `EntraId__ClientSecret`, Headroom proves itself to Entra ID with the managed identity of the Container App (optional `EntraId__ManagedIdentityClientId`). See ADR 0020 and the Operator guide.
- On an empty Instance, the first person of the tenant who logs in becomes the first Planner. The company name stays empty until the Planner sets it in Settings.
- The MCP tools that make a record return its id, for example `Client created. Id: <guid>`. These are `add_company_day_off`, `add_contract`, `add_person`, `add_time_off`, `create_allocation`, `create_client`, `create_project` and `split_allocation`. `add_person` gives the Person id and the Contract id. `add_time_off` also gives the saved dates, which a merge can extend. `split_allocation` gives the id of the second part.
- A Planner chooses an Entra ID group in Settings and imports its members on the People page. The import links existing People, adds new People with a Contract of 8 hours, Monday to Friday, and updates name, email and photo. It lists linked People who left the group. The Schedule shows the photos. The Operator grants the delegated Graph permissions `GroupMember.Read.All` and `User.ReadBasic.All`. See ADR 0022 and the Operator guide.
- `scripts/preview.sh` starts a mock OpenID Connect provider. The developer enters the `tid`, `oid` and `preferred_username` claims at its login form.

### Changed

- A Connection ends 30 days after the member allows the Connected app. A refresh no longer extends it. The member then connects the app again. See ADR 0021.
- A Planner adds a Person by name only, in the app, the REST API and the MCP tool `add_person`. Edit and `change_person` no longer set an email. A REST request that sends an email is not refused, and Headroom ignores the email. The name of a linked Person is read only. Each login updates their name and email from Entra ID. See ADR 0022.
- Headroom uses OpenIddict 8.0 preview 6 (was 7.9.0). The upgrade changes the database: back up before you update. A rollback to an earlier release needs a restore of that backup.
- Microsoft Entra ID is the only way to log in. The login page has one button, "Log in with Microsoft". Every session lasts 12 hours and does not slide. Headroom refuses a login from another tenant. See ADR 0020.
- Delete replaces Erase personal details. A Planner can delete a Person at any time. Delete removes the Person with their Contracts, Allocations, Time off, Access tokens and Connections. Headroom sends a deleted Event for each Allocation and Time off, with no name and no email. The dialog shows what goes. Past Utilisation and Project hours drop. "Last changed by" keeps the id and shows "a deleted Person". The daily check deletes a Person 12 months after the end date. See ADR 0019.
- The user guide and the in-app Help have new screenshots. They now describe the Time off item in the side drawer.

### Deprecated

- `Telemetry__EndUserId` and `Telemetry__ClientAddress` are now a fallback for the Settings section. A later release removes them.

### Removed

- The Login code, Passkeys, the Email server (the `Smtp__*` variables, MailKit and the SMTP columns), the first-run screen, the generic OpenID Connect kind, "Company login only" and the Company login settings in Settings. The upgrade drops the Login code table, the Passkey table and the SMTP columns, with any stored SMTP password. A rollback to 0.5.0 needs a database restore. The upgrade ends all open sessions. See ADR 0020.
- Erase personal details: the erase endpoint, the dialog, the "Former Person N" name, the Erased status and the erase counter. The columns `People.ErasedNumber` and `InstanceSettings.ErasedCount` stay unused. A later release drops them.

## [0.5.0] - 2026-11-10

### Added

- Telemetry: each request of a logged-in Person carries the Person id as `enduser.id`. Azure Monitor shows it as `user_AuthenticatedId`. See ADR 0016.
- Telemetry: each MCP call exports a span with the tool name.
- Telemetry: each request carries the client IP address as `client.address`. Azure Monitor shows it as `client_IP`.
- Telemetry: set `Telemetry__EndUserId` or `Telemetry__ClientAddress` to `false` to keep the Person id or the client IP address out of telemetry.

### Changed

- Logs: OpenIddict logs at `Warning` by default. It no longer logs each OAuth request. Set `Logging__LogLevel__OpenIddict` to change it.

## [0.4.0] - 2026-11-09

### Added

- The browser tab shows the Headroom icon.

### Changed

- Schedule: the bars no longer have a "⋯" button. Right-click a bar, or focus it and press the Menu key or Shift+F10.

### Fixed

- Schedule: a bar that extends past the visible days shows its percentage and its "⋯" menu inside the visible days (#67). After a scroll, the grid stops on a whole day.
- The app no longer shows a blank screen after login. Each framework file read the session from the database, and one page load used up all database connections.

## [0.3.0] - 2026-11-08

### Added

- MCP: the new tools `list_company_days_off`, `add_company_day_off`, `change_company_day_off` and `delete_company_day_off` let a Planner manage Company days off.
- MCP: the new tool `list_people` gives a Planner every Person with their Contracts and ids. It does not need Can change.
- MCP: the new tools `add_person`, `change_person`, `add_contract`, `change_contract` and `delete_contract` let a Planner manage People and Contracts.
- MCP: the new tools `get_end_date_impact`, `set_end_date` and `remove_end_date` let a Planner set and remove the end date of a Person. The agent shows the impact first.
- Log in with a Passkey: select **Log in with a Passkey** on the login page. The Login code keeps working.
- Save and remove Passkeys on the new Account page.
- After a Login code login, Headroom offers to save a Passkey.
- MCP: the new tools `list_clients`, `create_client`, `rename_client`, `create_project` and `change_project` let a Planner manage Clients and Projects.
- MCP: the new tool `split_allocation` lets a Planner split an Allocation on a date. It needs **Can change**.
- Each Person can add, change and delete their own Time off in the Schedule.
- The new **Time off** page shows a month calendar of who is off on each day. It also shows public holidays and Company days off. Every Person can see it. Change Time off in the Schedule.

### Changed

- The Account page replaces the Access tokens page. It holds your Passkeys, Access tokens and Connections. The `/access-tokens` address is gone.
- **Split here** now checks the same rules as the other Allocation changes. It refuses an Allocation that covers a day after the end date of the Person.

## [0.2.0] - 2026-11-07

### Added

- Each GitHub Release carries the build provenance of its image as `headroom-X.Y.Z.sigstore.json`.

### Changed

- **Breaking:** Headroom now uses PostgreSQL instead of SQL Server. Databases of release 0.1.0 do not upgrade. Copy them once with the script in [Move from SQL Server](docs/guides/operator-guide.md#move-from-sql-server).
- The privacy notice no longer promises a backup period. It says that the database host of the company sets it.

### Security

- Erase personal details now blanks the name and email in stored Webhook Events.
- Headroom deletes delivered and given-up Events 30 days after it creates them.
- The OpenAPI document is served in Development only. Other environments return 404.
- The consent page encodes hidden-field names. It forwards only known OAuth parameters.
- The login, first-run, consent and help pages send a Content-Security-Policy that blocks script and framing.

## [0.1.0] - 2026-11-06

### Added

- First public release.
