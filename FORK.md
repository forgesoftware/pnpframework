# This fork

A fork of [pnp/pnpframework](https://github.com/pnp/pnpframework) carrying patches Forge Provisioning
depends on, published to forgesoftware's GitHub Packages feed rather than nuget.org. It is temporary:
Forge Provisioning moves to PnP.Core.Provisioning in Q1 2027, and until then the fork takes no change
but the ones listed here.

## Branches

- `dev` — untouched, tracks upstream.
- `forge` — an upstream **release tag** plus the patches below. Currently based on `1.20.0`, which is
  the release Forge Provisioning was already using. This is the branch that gets published.

Based on a release tag rather than on `dev` on purpose: `dev` is a moving unreleased target, and
Forge Provisioning runs this in production. The delta from what it ran before should be the patches
below and nothing else.

## Patches

| commit | what | why |
|---|---|---|
| `perf: batch the per-language list title lookups` | `ObjectListInstance.ProvisionObjects` ran one `ExecuteQueryRetry` per supported UI language, per created list. Now queues them all and executes once. | SharePoint Online reports every installed language pack, so a freshly created site has 51. Applying a three-library template cost 366 CSOM round trips; 150 were this loop. Measured 366 → 216, with a single-language control unchanged at 216. |
| `perf: ask for one property, not all of them` | `CheckContentTypes` called `LoadQuery(web.AvailableContentTypes)` with no `Include`, so CSOM returned every property of every content type on the site. It reads exactly one, `StringId`. Now included. | Measured on a site with a content type hub: **500ms per call → 88ms**, and it runs once per list. 4.0s → 0.7s, and the apply downloads 5.5MB less (20.8MB → 15.3MB). Round-trip count is unchanged — this is payload, not batching. |
| `Make the provisioning field XML cache thread safe` | Upstream [#1257](https://github.com/pnp/pnpframework/pull/1257), cherry-picked as it is. `FieldAndListProvisioningStepHelper`'s process-wide field schema cache becomes a `ConcurrentDictionary`. | Applies running at once in one worker corrupted the shared `Dictionary`, and every later apply in that worker then failed until it restarted. `FieldXmlCacheConcurrencyTests` failed 3 runs of 3 without it and passed 5 of 5 with it. |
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
Forge Provisioning ran before and what it runs now is the source patch above.

## Publishing

Pushing to `forge` runs `.github/workflows/publish-forge-package.yml`, which packs and publishes
`PnP.Framework` at the workflow's `FORGE_VERSION` to forgesoftware's GitHub Packages feed. The version
sorts above the `1.20.0` it is based on and below a real `1.20.1`.

**Rule:** a change to `forge` raises `FORGE_VERSION` in the same PR. GitHub Packages refuses a version
that exists, so a push without one fails instead of replacing a published package.

`forge.1` to `forge.4` were published to the fork's original owner's feed; `forge.5` is the first on
forgesoftware's.

## Taking a newer upstream release

```bash
git fetch upstream --tags
git checkout forge && git rebase <new-release-tag>   # resolve, then re-verify
git push --force-with-lease origin forge
```

Then re-pin the floated dependencies to whatever the new release's published nuspec records, bump the
version prefix in the publish workflow, and re-pin Forge Provisioning.

Rebase onto the tag rather than merging, so the patch list stays a readable series rather than being
buried in merge commits. Re-verify after rebasing: the patch is a performance change with no upstream
unit test, so a green build does not tell you it still works. Forge Provisioning's `ApplyRoundTripAnatomy`
measures it directly.
