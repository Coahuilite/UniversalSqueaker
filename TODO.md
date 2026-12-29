# TODO

## 0.8.x embedded framework

**Feature-frozen slim baseline (`US 0.8.6` / `Framework 0.8.7`, Bootstrap protocol `1`).** Core architecture slimming, 6-domain parallel verification (`26` offline + Gate `37` native), and specification consolidation into [docs/specification.md](docs/specification.md) are complete.

### Release checklist (before publishing 0.8.6)

- [ ] **Launch companion integration check (in game).** Verify `US 0.8.6` / `Framework 0.8.7` together with launch companion mods: standalone embedded host without official US, co-installed multi-host election and `DelegateTo`, `AboutWindow` component `SHA-256` display, native `ModSettings` save/reload, main-menu language hot-reload, and multi-domain playback listening on a shared Pawn.
- [ ] **Release staging & audit.** Run `node scripts/release.mjs prepare`, inspect rendered EN/ZH Workshop copy, `SHA256SUMS.txt` and both ZIPs, and run `node scripts/privacy-audit.mjs --full-history` before maintainer-authorized push/publish.
- [ ] **Steam duplicate install check.** Verify selection recovery with duplicate local + Workshop installations (`_steam` suffix).
- [ ] **Hosted CI confirmation.** On the next authorized push, verify both GitHub Actions workflows pass on Node 24 with verified CI projections.
- [ ] **Close resolved GitHub issues on release.** Close `#9` (target-action tuning, filtered action list, recommended source UI), `#11` (protocol-1 Bootstrap/Framework coexistence), and confirm `#5` (1024×768 Chinese layout) in game.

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

*Retired 0.8.2 and 0.7 historical checklists remain in Git at `git show 84d50d5:TODO.md` and `git show 5377bc7:TODO.md`.*
