# Releasing

This repo builds and publishes Headroom. It deploys nothing.
Operators host Headroom themselves (see the [Hosting requirements](guides/operator-guide.md)).
The maintainer's own Test Instance and production deploys live in a private repo.

The cycle:

1. A PR builds the image `headroom:pr-<number>`.
2. The merge to `main` builds `headroom:dev`.
3. A release PR changes the CHANGELOG. You tag `main`.
4. The tag publishes `headroom:X.Y.Z`, `headroom:latest` and a GitHub Release.
5. The private repo rolls the images to the Test Instance and to production, by digest.

The decisions are in ADR 0010 and [ADR 0013](adr/0013-the-public-repo-publishes-the-image-only.md).

## Images

All images are in one public package: `ghcr.io/<owner>/headroom`.

| Tags | Built by | Meaning |
| --- | --- | --- |
| `X.Y.Z`, `X.Y.Z-rc.N` | the workflow `release`, for each tag | A release. Never moves |
| `latest` | the workflow `release`, for a final version only | A pointer for people. A deploy never uses it |
| `dev`, `<version>-dev.<yyyyMMddHHmmss>` | the workflow `image-dev`, for each push to `main` that changes the app | `dev` moves to the newest build. The other tag never moves |
| `pr-<number>`, `<version>-pr.<number>.<run>` | the `image` job of the workflow `ci`, for each PR of this repo that is not a draft | `pr-<number>` moves to the newest build. The other tag never moves |

`<version>` is the latest tag on `main`, without `v` (`0.0.0` without a tag).
Forks get no image: their token is read-only.
The workflow `cleanup-test-images` runs every week. It deletes untagged versions and old PR and dev builds.
It never deletes a release, `dev`, `latest`, the image of an open PR, or the 10 newest dev builds.
All three workflows build with the composite action `.github/actions/publish-image`.
A draft PR gets no image: mark the PR ready for review. A PR or a push that does not change the app gets no image.

## Release

1. Open a PR that changes `CHANGELOG.md` only.
   Rename `## [Unreleased]` to `## [X.Y.Z] - YYYY-MM-DD`. Add a new empty `## [Unreleased]` above it.
   The job `build-and-test` skips its build and tests for this PR, so it passes in seconds.
2. Merge the PR (squash).
3. Tag the merge commit on `main` and push the tag:
   `git tag -a vX.Y.Z -m vX.Y.Z && git push origin vX.Y.Z`.
   Use `vX.Y.Z-rc.N` for a release candidate. It becomes a pre-release on GitHub.
   An rc needs no CHANGELOG section: its notes are the `[Unreleased]` section.

The `release` workflow starts on the tag. It:

1. checks that the commit of the tag is on `main`.
   It checks that the tag is `vX.Y.Z` or `vX.Y.Z-rc.N`. Other pre-release shapes are refused.
   For a final version, it also checks that `CHANGELOG.md` has a line that starts with `## [X.Y.Z]`;
2. builds the image and pushes it as `X.Y.Z`, and for a final version also as `latest`;
3. attests the build provenance of the image. The attestation stays in the attestation store of GitHub, not in the registry;
4. creates the GitHub Release with the CHANGELOG section as notes.
   It attaches the attestation as `headroom-X.Y.Z.sigstore.json`. OpenSSF Scorecard reads this file as a signed release.

Anyone can check an image: `gh attestation verify oci://ghcr.io/pauwelz/headroom:X.Y.Z --owner Pauwelz`.
To check it against the release file, add `--bundle headroom-X.Y.Z.sigstore.json`.

The csproj has no release version. `Directory.Build.props` holds the dev default `0.0.0-dev`.
A build for a tag sets the real version from the tag.
A tag that fails a check creates nothing. Delete the tag, fix the cause and tag again.

## Production

The private repo of the maintainer rolls `headroom:<version>` to production, by digest.
Other Operators do the same on their own host (see the [Hosting requirements](guides/operator-guide.md)).
The workflows of this repo cannot deploy. An rc is for the Test Instance only.

## Package setup

After the first image is pushed, set the visibility of the GHCR package `headroom` to public.
Give this repo the role Admin on the package (Manage Actions access), so `cleanup-test-images` can delete versions.

Rules for migrations are in `docs/migrations.md`.
