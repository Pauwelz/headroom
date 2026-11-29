# People come from an Entra ID group

A Planner typed each Person and their email, and that email had to equal the user name in Entra ID. [ADR 0020](0020-entra-id-is-the-only-login.md) makes Entra ID the only login, so the data already exists there. A Planner chooses one Entra ID group in Settings. A button imports every member of that group who is not yet a Person. A Planner can still add an **Unlinked Person** by name, because a future hire often has no account or email yet.

## The rules

- The import uses delegated Microsoft Graph permissions only: `GroupMember.Read.All` and `User.ReadBasic.All`. An administrator consents to them once.
- Headroom calls Graph only when a Planner chooses the group or runs the import. It keeps no Graph token. The Planner may see a short redirect to Entra ID.
- The import takes direct members only. An app assignment does not reach nested groups.
- The imported email is the `userPrincipalName`, and matching by email uses it, never `mail` alone.
- Headroom does not check that the chosen group is the group assigned to the app. The Operator guide says so.
- The login still links a Person who has an email and is not linked yet, as [ADR 0020](0020-entra-id-is-the-only-login.md) says.
- The import shows the new members before the Planner confirms. The Planner can say that a member is an existing Unlinked Person. Headroom then links them, and the Person keeps all records. An existing Person with the same email is linked too.
- An imported Person is linked at once by `tid` and `oid`. They get a Contract of 8 hours, Monday to Friday, from the date of the import.
- Manual add, in the app and in the MCP tool `add_person`, asks for a name and no email.
- The name and email of a linked Person come from Entra ID and are read only. Headroom updates them at each login and at each import.
- The import stores profile photos. Photos refresh only at an import.
- The import flags each linked Person who is no longer in the group. A Planner decides on the end date. The flag shows in the import result only and is not stored. Headroom never sets an end date or deletes a Person because of the group.

## Considered Options

- **Delete a Person who left the group:** leaving a group does not mean leaving the company, and [Delete](0019-a-person-is-deleted-not-erased.md) cannot be undone.
- **A stored Graph token, or application permissions:** fresher data, but a token per session to protect, or a new consent and a background job.
- **Pick single members:** nobody needs to import only part of the group.
- **A separate app registration for each Instance:** better separation, but more requests to the tenant administrator. See Consequences.
- **"Assignment required" off, so that users consent to more permissions:** it removes the gate that limits who can reach the app.
- **The Planner right from the `groups` claim:** not needed while one group has access. The claim may serve this later.

## Consequences

- A disabled account stays in its groups, and the basic profile does not show that it is disabled. The import does not flag that Person. They cannot log in, and an open session ends within 12 hours.
- A deleted Person who is still in the group appears again at the next import. We do not delete People who are still in the group, and Headroom does not enforce this.
- A Person who was imported can use an Entra ID token without a first web login. This removes that limit of the draft ADR 0021.
- With "Assignment required" on, Microsoft states that users cannot consent. Each new Graph permission needs an administrator.
- A Test Instance and a production Instance may share one app registration. An Instance that accepts Entra ID access tokens then also accepts a token that was issued for the other one. A faulty or hostile Test build could replay such a token. We accept this risk for our own Instances.
- The Operator guide must name the Graph permissions.
- Tested in [#112](https://github.com/Pauwelz/headroom/issues/112): the group search, the direct members and the photos work with these permissions, without a consent screen. The group search with `$search` needs the header `ConsistencyLevel: eventual`. The member list also returns nested groups, and the import skips them.
- Not tested: the photo response for a member without a photo, the `userPrincipalName` of a guest, and one app registration with an identifier URI for each Instance.
