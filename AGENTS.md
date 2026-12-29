# Universal Squeaker

**US is an embeddable, voice-agnostic RimWorld 1.7 sound framework.** Independent hosts need no official Mod, window or settings file; the official product manages itself and ordinary XML packs as a peer consumer. Keep companion mods (such as Squeaky Ratkin `coahuilite.squeakyratkin` and any other voice packs or hosts) independent—never ship companion identity, keys, types, assemblies or audio in US.

## Development and delivery boundaries

- **Separate live and dead layers.** `UniversalSqueaker.Bootstrap.dll` (`1.0.0.0`) and the ~200-line source `SDK` are frozen dead layers inside external hosts: keep them thin, stateless, and free of disk I/O or retry pumps. The elected `UniversalSqueaker.Framework.dll` is the sole live layer per process, owning pure-BCL `Core`, native adapters, runtime domains, XML syntax evolution and `Resolve(id, major)` capabilities.
- **Use transparent integrity, not in-process PKI.** RimWorld mods share one unsandboxed process. Verify candidates independently of host admission by target, protocol, version, PE identity and `SHA-256` (no offline ECDSA signing or trust channels). Publish `SHA256SUMS.txt` on GitHub Releases and surface loaded component versions, origins and digests in `AboutWindow`.
- **Prefer native `ModSettings` and peer separation.** Plain XML packs need no C#, Bootstrap or SDK. Embedded hosts stay autonomous with native RimWorld `ModSettings` + `UsClient`, or call `DelegateTo` to join another host. Official US uses native `ModSettings` (`SafeSaver.Save`) on the v2 baseline with lightweight guards (`Scribe.mode == LoadSaveMode.Inactive` deferral and read-only refusal for future format numbers)—no custom XML scanners, merge journals or reflection UI hijacking.

## Verification boundaries

- **Product identity & license:** Preserve `Coahuilite/UniversalSqueaker`, `coahuilite.universalsqueaker`, namespace `UniversalSqueaker`, Def/log/debug prefix `US_`, diagnostic prefix `usdiag`, and byte-identical [LICENSE](LICENSE) (MPL-2.0 without secondary-license exclusion).
- **Tests & evidence:** Select affected checks across the 6 verification domains (`node scripts/verify-local.mjs --list-domains`). Add or update targeted tests when fixing bugs or changing contracts; never weaken assertions or accept stub-only false greens. Report offline, native build and in-game evidence separately. Prefer Node `.mjs` entry points directly; use PowerShell 7 (`pwsh`) only when running `.ps1` wrappers on Windows.
- **Privacy & publication:** Never commit personal paths, logs, credentials, keys, tokens or `PublishedFileId.txt`. Run `node scripts/privacy-audit.mjs` (`--staged`, `--pre-push`, `--full-history`). Local commits are permitted; remote changes, pushes, PRs, tags, releases, publication and edits to other repositories require explicit maintainer authorization.

## Where to look

Keep one authoritative source per topic—do not duplicate procedures or workflow rules here.

| Need | Authoritative source |
| --- | --- |
| Product & Framework versions, Bootstrap protocol | [Directory.Build.props](Directory.Build.props) & [About/About.xml](About/About.xml) |
| External behavior specification (0.8.x baseline) | [docs/specification.md](docs/specification.md) |
| Subsystem ownership & code constraints | [docs/development/subsystems.md](docs/development/subsystems.md) |
| Build, 6-domain checks & packaging | [docs/build-and-debug.md](docs/build-and-debug.md) |
| Release & Workshop runbook / Privacy gate | [docs/release-runbook-zh.md](docs/release-runbook-zh.md) · [docs/push-privacy-gate.md](docs/push-privacy-gate.md) |
| Pre-release checklist & roadmap | [TODO.md](TODO.md) |
| Active un-automated pitfalls / Index & archives | [LESSONS.md](LESSONS.md) · [MEMORY.md](MEMORY.md) · [docs/archive/README.md](docs/archive/README.md) |

**Workflow discipline:** Follow installed WLAM skills by risk tier (`L0` zero-semantic fast lane, `L1` routine code via `verify-change`, `L2` external seams / six high-risk contracts via `gate-spec-merge`, doc/lesson sync via `curate-project-memory`); without the plugin, see [docs/development/specification/changes.md](docs/development/specification/changes.md). Maintain `AGENTS.md`, `MEMORY.md`, `TODO.md` and `LESSONS.md` in concise English.
