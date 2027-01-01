# LESSONS

Active, un-automated engineering pitfalls for the current `0.8.x` codebase.

**Maintenance rule:** Encode repeatable invariants into compiler checks, `pack-dev.mjs` PE checks or the 6-domain verification suites first—do not log already-gated items here. Delete an entry as soon as a gate enforces it or its subsystem is retired (Git history preserves provenance; earlier logs remain at `git show e7d2b57:LESSONS.md`).

## Build, packaging and release

- **Inspect rendered Workshop copy.** [scripts/workshop.mjs](scripts/workshop.mjs) injects the changelog version but keeps body lines verbatim from `docs/workshop/description*.md`. Keep descriptions version-independent and inspect both rendered languages before release.
- **Strip debug symbols on distributable external host builds.** Default `dotnet build` embeds absolute local PDB paths into compiled host DLLs even when `.pdb` files are omitted. Build distributable external hosts with `-p:DebugType=None -p:DebugSymbols=false` and inspect the output bytes.
- **C# collection expressions can break standalone allowlists.** Collection expressions (`[...]`) may emit `CollectionsMarshal` references rejected by [scripts/pack-dev.mjs](scripts/pack-dev.mjs). Prefer explicit initializers in standalone/Bootstrap boundaries.

## RimWorld 1.7 runtime and native adapters

- **Test recovery across a real game transition when an assigned pack goes silent.** A clean launch misses the case where the first native pool check fails and the filtered playback list outlives that failure. In an isolated game, hold back pool completion at startup, then restore only the native resource before world entry. Let the game trigger recovery. Check the exact-age candidates and reopen settings to verify availability with the same assignment. Gate 18 exercises the selector directly. The lifecycle and settings handoff still need this live check. Keep the cause of the first rejection open until a diagnostic or earlier loader error identifies it. See [the 0.8.7 recovery incident](https://github.com/Coahuilite/UniversalSqueaker/commit/b2426c4) · Seen 1.
- **Reacquire native UI textures after language reload.** RimWorld 1.7 language switches rebuild native resources; resolve UI textures per window in [NativeSettingsPage.cs](Source/UniversalSqueaker.RimWorld.Entry/NativeSettingsPage.cs) rather than caching static lazy references.
- **Do not identify races by framework class.** HAR 1.7 can put vanilla `Human` on the same class as a third-party race. Use [VerseDefinitionCollector.cs](Source/UniversalSqueaker/Catalog/VerseDefinitionCollector.cs) reference checks and keep race `Human` distinct from xenotype `Baseliner`.
- **Check audio stream codecs, not just `.ogg` extensions.** Files named `.ogg` can contain Ogg FLAC instead of Vorbis. Verify actual codecs and decoded peaks before packaging audio clips.
- **Keep reflection method names unambiguous.** Existing `DefinitionDirectory` reflection calls `GetMethod("Refresh", flags)` without parameter types; keep `Refresh` overload-free ([RefreshWithAdmissions](Source/UniversalSqueaker/Game/VoicePackDirectory.cs) carries the two-input path).
- **Treat saving as reentrant (`BeforeFinalize`).** Callbacks during save can mutate settings; keep [GameSettings.ExposeData](Source/UniversalSqueaker/Settings/GameSettings.ExposeData.cs) reading staged snapshots rather than swapping live fields.
- **Guard against `Pawn.DeSpawn` prefix vetoes.** Capture map and component before `DeSpawn`, and verify in [Patch_Pawn_DeSpawn_PeriodicPopulation.cs](Source/UniversalSqueaker/Patches/Patch_Pawn_DeSpawn_PeriodicPopulation.cs) that the original ran, the pawn left and the `Game` instance is unchanged.
- **Verify real host state and teardown boundaries.** An Odyssey background is not `WorldSelected`; `AreImmediateContentsReal` checks only one container (inspect ancestors for suspended, corpse or minified holders); attach sustainers for carried equipment to the live spawned holder; and stop at the main menu before reloading to actually observe session teardown.
