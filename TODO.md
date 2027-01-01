# TODO

## 0.8.8 audio recovery patch

- [x] Preserve original assignments and rebuild playback candidates after native pool recovery. See [live checks](LESSONS.md#rimworld-17-runtime-and-native-adapters).
- [x] Verify automatic recovery at game entry and reopen settings in an isolated RimWorld 1.7 run with null audio.
- [ ] If an assigned pack stays silent, check the first rejection detail and preceding loader errors. The initial trigger on the affected installation remains unknown.

## 0.8.7 shipped & post-release wrap-up

**Shipped baseline:** `US v0.8.7` (`main` `6259253` / PR #15, built from `0.8.x` `3c25fd8`) shipped on GitHub (`UniversalSqueaker.zip`, `UniversalSqueaker.Framework.zip`, `SHA256SUMS.txt`) and Steam Workshop alongside `Squeaky Ratkin v1.0.1` (`Coahuilite/SqueakyRatkin#47`, closing `#46`) and `Meowing Kiiro 0.1` (`coahuilite.meowingkiiro`). `UsFrameworkVersion` remains `0.8.7` and `UniversalSqueaker.Bootstrap.dll` (`1.0.0.0`, `6e88a1ca...`) remains byte-identical.

**Verification recorded:** 26/26 offline gates across 6 domains (including Gate 38 IL + `.NET 10` Tier-1 PGO counterfactual + ZIP container metadata/gap privacy audit fix `9c7c2ab`), native `--release --zip` + Gate 37, isolated RW Harness RimWorld 1.7 UI/dual-order checks (`--audio null`), and post-release live RimWorld 1.7 confirmation from Steam Workshop players.

- [x] **Phase 1 — `.NET 10` Tier-1 PGO caller-identity fix & Gate 38 Shift-Left lock:** routed all 9 `UsClient` lookups through `[MethodImpl(MethodImplOptions.NoInlining)]` `UsClient.Resolve`, guarded Harmony notification wrappers/examples, locked frozen `Bootstrap 1.0.0.0` SHA-256 (`6e88a1ca...`), and added Gate 38 IL + dynamic PGO counterfactual + `AmbiguousImages` tests.
- [x] **Phase 2 — Unified `build=release` packaging & observability alignment:** collapsed `build=steam`/`build=github` into single `build=release`, aligned `Entry` `US_RELEASE` logging + Gate 4 variant, fixed `release.mjs replay` checksum lookup and container-level ZIP privacy auditing (`9c7c2ab`), and synced `build-and-debug.md` / `release-runbook-zh.md`.
- [x] **Phases 3–6 — Synchronized companion launch (`SR v1.0.1` & `MK 0.1`):** shipped `SR v1.0.1` (US `v0.8.7` framework pin, Scheme B `Common/` audio slimming, unified `release` package, PR #47) and `MK 0.1` (`coahuilite.meowingkiiro`); live RimWorld 1.7 confirmed via RW Harness UI checks and Steam Workshop players.

### Post-0.8.7 housekeeping

- [x] Align the active documentation with the 0.8.8 branch and preserve historical version requirements.
- [x] Fast-forward local `main` to `6259253` and synchronize `0.8.x` without changing its file tree.
- [ ] **Steam Workshop hygiene (maintainer-side):** double-check Workshop visibility and dependency panels, and keep `PublishedFileId.txt` strictly inside isolated upload copies (`dist/release-0.8.7/Delivery/Steam/UniversalSqueaker/`), never in Git.

### Offline authoring project

**[#10](https://github.com/Coahuilite/UniversalSqueaker/issues/10) is a separate post-release project.** The [SharedRecording](docs/examples/SharedRecording/) example and [recording workflow](docs/voice-packs-zh.md#同一条录音用于装备和闲置) are complete; offline tools stay independent of the runtime and target today's standard `SoundDef` + `UsVoicePackDef` XML.

- [ ] Generate standard XML from a recording inventory and action assignments; flag duplicate definitions, missing files and unused clips.
- [ ] Optional FFmpeg checks (codec, true peaks, duplicates, intra-group loudness) and pre-launch action auditioning with/without variant gain.

### Paused post-launch features

All items below live in live `Framework`, official UI or optional adapters and require no Bootstrap protocol break.

- [ ] **P2 session voices** ([implementation map](docs/development/specification/implementation.md#本局角色配音)): Per-game/per-Pawn personal and namesake voices in Kernel without save persistence.
- [ ] **P3 action lookup** ([implementation map](docs/development/specification/implementation.md#从判定回查当前动作)): Search past 100 instances and inspect live read-only resolution without triggering playback.
- [ ] **Optional Icespar sidebar:** Keep offline until provider and SDK are ready; share one settings session and preserve native fallback.
- [ ] **0.9.x compatibility cleanup:** Remove `[Obsolete]` zero-caller `0.8.x` APIs and deprecated CLI shims (`OneShotTests`, `ResetTests`, `--partial-observation`, `--equip-dev-entry`, `--da-select-missing-target`).

## After 0.8

Unscheduled explorations—revisit only when concrete creator or player demand emerges:

- **Audio:** Spatial improvements beyond [WaylithAudio.cs](Source/UniversalSqueaker.Kernel/WaylithAudio.cs) and a hearing-distance chart reusing native controls.
- **Creator tools:** Lightweight modulation previewer / DAW separated from runtime cooldowns and active slots.
- **Author APIs:** Simpler non-Pawn `Respond` / `Review` helpers via additive `Resolve` capabilities.
- **Performance:** Representative colony profiling focused on `ChooseAction`.
