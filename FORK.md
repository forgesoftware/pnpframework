# This fork

A fork of [pnp/pnpframework](https://github.com/pnp/pnpframework) carrying patches Crucible depends
on, published to GitHub Packages rather than nuget.org.

## Branches

- `dev` — untouched, tracks upstream.
- `forge` — an upstream **release tag** plus the patches below. Currently based on `1.20.0`, which is
  the release Crucible was already using. This is the branch that gets published.

Based on a release tag rather than on `dev` on purpose: `dev` is a moving unreleased target, and
Crucible runs this in production. The delta from what Crucible ran before should be the patches
below and nothing else.

## Patches

| commit | what | why |
|---|---|---|
| `perf: batch the per-language list title lookups` | `ObjectListInstance.ProvisionObjects` ran one `ExecuteQueryRetry` per supported UI language, per created list. Now queues them all and executes once. | SharePoint Online reports every installed language pack, so a freshly created site has 51. Applying a three-library template cost 366 CSOM round trips; 150 were this loop. Measured 366 → 216, with a single-language control unchanged at 216. |
| `build: pin PnP.Core` / `pin CSOM` | `PnP.Core` floated `1.17.*-*` and CSOM floated `16.1.*`. Both pinned to the versions the released 1.20.0 nuspec records. | Reproducibility — see below. |

## Why the dependency pins exist

Upstream floats two dependencies with wildcards, one of them including prereleases. That makes an
old tag impossible to rebuild:

- Rebuilding `1.20.0` today fails outright. `PnP.Core 1.17.*-*` resolves to the newest nightly, which
  requires AngleSharp ≥ 1.5.2, while the tag pins AngleSharp 0.17.0 — `NU1605`, downgrade detected.
- Rebuilding `1.21.0` today fails too, and worse: it compiles against a newer `PnP.Core 1.18.x`
  nightly that has removed API it uses (`PageLayoutType.Topic`, `IPage.EntityId`).

The released packages record what the wildcards actually resolved to at build time — `PnP.Core 1.17.0`
and `Microsoft.SharePointOnline.CSOM 16.1.27424.12000` for 1.20.0 — and both are stable versions.
Pinning those reproduces what shipped instead of guessing.

**Verified:** the package this branch produces has a dependency set identical to the released
PnP.Framework 1.20.0 — all 51 dependencies, exact version match. So the only difference between what
Crucible ran before and what it runs now is the source patch above.

## Publishing

Pushing to `forge` runs `.github/workflows/publish-forge-package.yml`, which packs and publishes
`PnP.Framework 1.20.1-forge.<run number>` to this account's GitHub Packages feed. The version sorts
above the `1.20.0` it is based on and below a real `1.20.1`; the run number auto-increments because
GitHub Packages will not overwrite an existing version.

## Taking a newer upstream release

```bash
git fetch upstream --tags
git checkout forge && git rebase <new-release-tag>   # resolve, then re-verify
git push --force-with-lease origin forge
```

Then re-pin the floated dependencies to whatever the new release's published nuspec records, bump the
version prefix in the publish workflow, and re-pin Crucible.

Rebase onto the tag rather than merging, so the patch list stays a readable series rather than being
buried in merge commits. Re-verify after rebasing: the patch is a performance change with no upstream
unit test, so a green build does not tell you it still works. Crucible's `ApplyRoundTripAnatomy`
measures it directly.
