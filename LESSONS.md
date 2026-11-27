# Universal Squeaker engineering lessons

- **Review owner:** ProjectManager, matched FL input and local package acceptance scope.
- **Reviewed at:** 2026-11-22T19:51:02+08:00 (Asia/Hong_Kong).
- **Reviewed through:** Local US `efc952d` net472 and net10.0 builds and packages, independent readback of compiler inputs and archives, and the unmodified consumer in both the ordinary-directory and deferred-discovery cases on RimWorld 1.6.4871 rev591 and 1.7.5014 rev1195. The earlier native review retains its own evidence at `git show 537e930:TODO.md`. This review does not cover hosted 1.6 CI, upgrade/migration, or native 1.7 sound and UI.

## Record what the compiler consumed and what the player gets

The two targets consumed different target-matched ordinary FL Release DLLs. Read the evaluated compiler reference receipt and inspect each package: the correct version and folder name can label the wrong DLL. A candidate source commit, the FL producer commit, the archive identity, and the eventual runtime carrier answer different questions. The US archive must not acquire another FL DLL through an implicit copy or fallback.

Use [build and debug](docs/build-and-debug.md) and the [current specification](docs/specification.md) for the existing routes. Hosted CI must separately show that its own checkout consumed the specified immutable FL input; a local archive and source privacy audit neither prove that nor cover the uploaded artifacts. **Seen:** 2026-11-22.

## A direct FL type reference is live during game discovery

In the real 1.6 consumer load, `GameSettingsWindow` derives from FL `UiWindowHost`; reflection can require that base type before any US constructor or runtime version check. Loading a carrier later does not retroactively enter the rejected consumer. The delayed-publication trial kept the same bytes and player order and reached the actual US Mod and a registered Def. The trial does not authorize moving author DLLs out of normal game discovery. Keep the main DLL in `Assemblies/` and the current standalone FL dependency. For an experimental packaging change, preserve the consumer bytes, compare the first bind to the elected Assembly object, and prove US entered with its own content pack.

A compile-time Harmony reference and the installed runtime version are separate inputs. Attribute a failure to the input that actually failed; matching member names or a successful compile is not native binding or patch evidence. **Seen:** 2026-11-22.

## Verify the reachable editor, not just its visibility binding

The final-fallback table exposed its sound editor after the complete action list. Split the table-list and selected-entry workspaces, keeping one selection owner and an independently scrollable sound inventory. A visible declaration did not ensure a reachable control: the version-aware static container check accepted an invalid child alignment that the real Host rejected, and the first valid author arrangement allocated only 12 units to an Auto-width close button. Use the production Host and the actual author page at the intended content size to establish both legal placement and usable control geometry; keep the entry title and close control outside inventory scrolling. Preserve the existing cancellation ladder when the input event has not actually reached it. **Seen:** 2026-11-25.

## A directory acceptance must follow the materialized roster

**Design error (third corrective pass, 2026-11-25).** The DefinitionDirectory consumer acceptance repeatedly read the superseded RaceBoard projection as if it were the shipped directory. The first repair restored the FL0.9 geometry and execution entry but still looked for the old band; the next repair followed the active Repeat for row identities and native enable/source actions, yet retained the old default scope and band geometry obligations (`80a6409`, 57 pass / 4 fail). Both were implementation changes to the same observation defect, not merely repeated checks. The accepted UI-02/03 contract now distinguishes the humanlike default from All, and uses the materialized parent/child roster instead of a physical xenotype section band.

The refactoring boundary is the existing DefinitionDirectory executable: the active `b-roster-keys` payload and arranged Repeat row own visible membership and geometry, the real FL execution owns mouse capture and paint, and the existing domain resolver owns exact domain state. The collector's published loaded identities supply independent expectations; no legacy UI toggle is used as an invalidation surrogate. Reuse the existing narrow legal-child fixture for the former A/B proof: compare the same parent's actual collapsed/expanded/restored rows, declared gap, following-row displacement and scroll content, paint the exact child title once, and preserve saved values. Do not revive an old widget to make an obsolete geometry assertion green. **Seen:** 2026-11-25.

The comparison initially exposed a real test-input difference: at a 760×720 logical viewport the actual content widths were 736 and 720 because expansion crossed the scrollbar threshold. Keep the same measurement width in both states, rather than relax the geometry relation. At 760×960 both content widths were 736; the 104.33-unit child plus the 2-unit declared gap displaced the following row and increased the Repeat and scroll content by 106.33 units, and closing restored the exact rectangles and stable node identities. The exact child title was painted 0/1/0 times; the original 760×524 input and saved-value checks remained active. DefinitionDirectory ran all existing cases with 61 passing observations and no failures on the fixed FL `96c93d7` Release/net472 carrier. Integration verification remains separate.
