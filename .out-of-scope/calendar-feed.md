# Calendar feed

Headroom does not publish a Calendar feed: a URL that a Person adds to Outlook or Google Calendar to see Time off, public holidays and Company days off there.

## Why this is out of scope

The maintainer decided there is no need for it. People see Time off, public holidays and Company days off on the Time off calendar in Headroom.

A feed would also add a new attack surface. Calendar apps cannot log in, so the URL must carry a secret. That needs answers for:

- which Time off the feed shows: only the Person's own, or everyone's;
- whether the secret is a new kind of secret or an Access token (ADR 0006);
- how a Person revokes or rotates the URL;
- what happens to the feed when a Person leaves or their personal details are erased (ADR 0016).

The value does not justify that cost.

## When to look again

When People ask to see Headroom Time off in their own calendar app, and the Time off calendar in Headroom is not enough.

## Prior requests

- #53: "Calendar feed"
