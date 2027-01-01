# MEMORY

Thin index of active baselines, authoritative documents and historical Git anchors. Workflow discipline lives in the installed WLAM skills (or [docs/development/specification/changes.md](docs/development/specification/changes.md)), not here.

## Active baseline

- **Target:** RimWorld 1.7 / `.NET 10` / Harmony (`UsBootstrapProtocol = 1`).
- **Current branch (`0.8.x`):** US `0.8.7` / Framework `0.8.7` slim baseline—live/dead layer split, transparent `SHA-256` candidate verification, `.NET 10` PGO `UsClient.Resolve` `NoInlining` lock, unified `build=release` packaging, container-level ZIP privacy audit, native `ModSettings` v2, `Enable`/`Disable` playback, per-domain isolation, P1 target-action tuning and 6-domain parallel verification (`26` offline + Gate `37` native).
- **Published releases:** `v0.8.7` (current Latest, RimWorld 1.7), `v0.8.6`, [0.8.1](docs/archive/0.8/evidence.md#081-正式交付) (first public stable), `v0.8.2` (last pre-slim release with legacy Hosting/Authoring/Kernel, 4-mode fallback and VF1 profiles), `0.8.0-rc2` (prerelease).

## Authoritative entries

- Architecture & redlines: [AGENTS.md](AGENTS.md#development-and-delivery-boundaries)
- External contract: [docs/specification.md](docs/specification.md)
- Subsystem map & code rules: [docs/development/subsystems.md](docs/development/subsystems.md)
- Build, 6-domain gates & packaging: [docs/build-and-debug.md](docs/build-and-debug.md)
- Voice pack & embedded host guides: [docs/voice-packs-zh.md](docs/voice-packs-zh.md) · [docs/framework-sdk-zh.md](docs/framework-sdk-zh.md)
- Release procedure & Workshop copy: [docs/release-runbook-zh.md](docs/release-runbook-zh.md)
- Post-release checklist & active pitfalls: [TODO.md](TODO.md) · [LESSONS.md](LESSONS.md)

## Historical archives

- Versioned evidence index: [docs/archive/README.md](docs/archive/README.md) (reuse native/offline evidence only within its recorded revision and scope).
- Pre-slim 0.8.2 baseline & checklists: `git show v0.8.2:docs/specification.md`, `git show 84d50d5:TODO.md`.
- Earlier 0.7 / pre-split records: `git show 5377bc7:docs/README.md`, `git show 537e930:TODO.md`.
