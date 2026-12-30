# TODO

## 0.8.7 release plan (Shift-Left SDK fix & unified release packaging)

**Baseline:** `US v0.8.6` (`Framework 0.8.7`, Bootstrap protocol `1`, SHA-256 `6e88a1ca...`) shipped on GitHub and `main` (PR #13/#14). `0.8.7` keeps `UsFrameworkVersion` at `0.8.7` (independent property; re-aligns product and framework versions without breaking hosts pinned to `[0.8.7, 1.0.0)`) and keeps `UniversalSqueaker.Bootstrap.dll` (`1.0.0.0`) byte-identical.

### Phase 1 — `.NET 10` Tier-1 PGO caller-identity fix & Gate 38 Shift-Left lock

- [x] **Route all `UsClient` capability calls through one `[MethodImpl(MethodImplOptions.NoInlining)]` gate** in [UsClient.cs](Source/UniversalSqueaker.SDK/UsClient.cs): consolidate all 9 `binding.Resolve(...)` calls into `[MethodImpl(MethodImplOptions.NoInlining)] internal Delegate? Resolve(string id, int major) => binding.Resolve(id, major);` (CoreCLR 10 prohibits implicit tailcalls from `NoInlining` methods, preserving host assembly identity even when `Assembly-CSharp.dll` GDV-inlines `SettingsCategory()`/`CanEdit`/`CanWrite`).
- [x] **Guard Harmony notification callers & examples:** mark host-side `SqueakerNotifications.TryProcess` wrappers with `[MethodImpl(MethodImplOptions.NoInlining)]` in [EmbeddedHost.cs](docs/examples/EmbeddedHost.cs), [DeclaredNotification.cs](docs/examples/DeclaredNotification.cs), and [CompanionMod.cs](docs/examples/Companion/CompanionMod.cs); fix `EmbeddedHost.cs` setting `announced` before `TryProcess` succeeds; document the rule in [framework-sdk-zh.md](docs/framework-sdk-zh.md) (and remove its stale "未发布的开发候选" header).
- [x] **Keep `Bootstrap 1.0.0.0` frozen:** add an explicit SHA-256 check (`6e88a1ca...`) in [pack-dev.mjs](scripts/pack-dev.mjs) so Bootstrap bytes and protocol 1 remain unchanged.
- [x] **Extend Gate 38 (Shift-Left offline PGO gate):**
  - Structural IL assertion verifying `UsClient.Resolve` has `MethodImplAttributes.NoInlining`, no explicit `tail.` prefix, and is the sole direct caller of `UsHostBinding.Resolve` (plus PE `NoInlining` enforcement in `pack-dev.mjs` for official Entry and Gate 37 authors).
  - Dynamic 3-assembly `.NET 10 x64 Release` test (`ForeignUiDriver.dll` → host assembly → production `UsHostBinding`) with TieredCompilation + TieredPGO + QuickJitForLoops enabled and ReadyToRun disabled, plus an isolated non-`NoInlining` mutant variant (failing if mutant does not reproduce the failure = anti-false-green).
  - Add election test covering same-version/same-timestamp dev vs release digest ambiguity (`AmbiguousImages`).

### Phase 2 — Unified `build=release` packaging & observability alignment

- [x] **Collapse `build=steam` / `build=github` into single `build=release`:** update [pack-dev.mjs](scripts/pack-dev.mjs), [release.mjs](scripts/release.mjs), [verify-local.mjs](scripts/verify-local.mjs), [AboutWindow.cs](Source/UniversalSqueaker.RimWorld.Entry/AboutWindow.cs) (display `Release` without `PublishedFileId.txt` heuristics; keep `_steam` normalization in [UsPackageIdentity.cs](Source/UniversalSqueaker/Models/UsPackageIdentity.cs)), and [SqueakLog.cs](Source/UniversalSqueaker/Logging/SqueakLog.cs) (remove obsolete `US_STEAM`/`US_GITHUB`). One verified `UniversalSqueaker/` directory feeds both GitHub `UniversalSqueaker.zip` and any isolated Steam upload copy.
- [x] **Fix `Entry` `US_RELEASE` log mismatch & `replay` checksum lookup:** pass/define `US_RELEASE` consistently for both `Kernel` and `RimWorld.Entry` release builds, add a real `US_RELEASE` variant to [UniversalSqueakerLogTests](tools/UniversalSqueakerLogTests/Program.cs) and Gate 4, and fix `release.mjs` replay `SHA256SUMS.txt` path mismatch.
- [x] **Sync build & release docs:** update [docs/build-and-debug.md](docs/build-and-debug.md) and [docs/release-runbook-zh.md](docs/release-runbook-zh.md).

### Synchronized companion follow-up — Squeaky Ratkin `1.0.1` (`Coahuilite/SqueakyRatkin#46`)

- [ ] **Phase 3 (Stop-bleeding SDK upgrade):** bump SR to `1.0.1`, consume US `v0.8.7` fixed `UniversalSqueaker.Framework.zip` (keep `Requirement [0.8.7, 1.0.0)`), add PE `NoInlining` verification for compiled `UsClient.Resolve` in `standalone-payload.ps1`, and add one-shot startup diagnostics in `SqueakyRatkinModStandalone.cs` without caching `CanWrite`.
- [ ] **Phase 4 (Unified SR `release` packaging):** unify SR 1.7 + outer `version.txt` to single `build=release` (keep frozen 1.6 C# untouched on a fixed existing production flavor, e.g., `GitHub`, so 1.6 never falls into `dev` log branch; update `stage-package.ps1` clean-tree check for `release`).
- [ ] **Phase 5 (Audio & layout slimming — Scheme B approved):** drop `Extras/SqueakyRatkinExampleVoices/` after merging public-domain rights into `Notices/AUDIO_RIGHTS.txt` + shipping root `LICENSE`; record intentional reuse (`Attack/attack_02.ogg` == `Wounded/wounded_01.ogg`, `cff43716...`) in manifest without deleting; move 52 OGGs + 20 vanilla `SoundDef`s to `Common/` (1.6 uses 15 base SoundDefs / 45 adult+wounded clips, no 1.6 age/egg expansion); flatten `1.7/Content/Defs/` → `1.7/Defs/` keeping `1.7/Standalone/` under `IfModNotActive="coahuilite.universalsqueaker"`; block legacy gitignored `1.7/Assemblies/` & `1.7/UsKernel/` contamination; update `KernelCharacterization` & `verify-voicepack-xml-abi.ps1` to validate mounted views.
- [ ] **Phase 6 (Joint verification & live UI acceptance):** offline gates + native build + live RimWorld 1.7 frame-verified acceptance (stay/hover/toggle/close/reopen/restart persistence — never accept `exitCode=0`/`ready=True` alone) + 1.6 smoke test + audible check.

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
