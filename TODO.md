# TODO

## 0.8.8 audio recovery patch

- [ ] If an assigned pack stays silent, check the first rejection detail and preceding loader errors. The original cause on the affected installation remains unknown. See the [player guide](docs/player-guide.md#check-versions-and-report-an-issue) and [controlled test results](docs/archive/0.8/evidence.md#088-音效恢复).
- [ ] Verify audible playback on a real output device when available. The isolated game tests used null audio.
- [ ] Follow the [release runbook](docs/release-runbook-zh.md#github-发布与-steam-人工上传) for publication. Check Workshop visibility and dependencies. Keep the item ID in a separate upload copy and leave the verified delivery untouched.

## After the patch

- [ ] Review the per-action controls for event probability and periodic frequency separately from audio recovery. Keep existing assignments and scheduling semantics.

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
