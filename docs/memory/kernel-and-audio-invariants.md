# Kernel and audio invariants

- **Owner:** US Kernel and native-adapter maintainers.
- **Applicability:** Adopted US `0.6.x` contracts; native results remain limited to their verified target and carrier.
- **Authoritative sources:** [Specification](../specification.md), [official actions](../openspec/specs/official-actions/spec.md), [core contracts](../openspec/specs/core-contracts/spec.md), [audio selection](../openspec/specs/audio-selection/spec.md), [configuration publication](../openspec/specs/configuration-publication/spec.md), [VF1 adoption](../openspec/specs/fallback-adoption/spec.md).
- **Review triggers:** A change to the official inventory, fact admission, response owner, configuration schema, selector publication, native-host scope or player release decision.

## Keep facts, decisions and output separate

Start with the [Kernel/Core caller map](../development/specification/implementation.md#kernel-与-core) to find the actual entry, the state it consumes and the matching readback. Use the [affected checks](../build-and-debug.md#select-the-checks-affected-by-a-local-change) at their stated evidence level.

For embedded development, use the [split candidate comparison](../development/specification/kernel-evolution.md) before carrying a finding across versions. The package supplying the Kernel, the mod controlling settings and the object responding to an event can all be different.

- The platform-free Core consumes separate definition, configuration and audio snapshots. One owner per stable service instance serializes opportunity, decision, cooldown and settlement. A change of Race, Xenotype or display name does not create a new owner. Native observation, resources, lifetime and playback belong to the adapters. Processed notification, dispatch and audible output are different results.
- The fifteen official contracts are **Select, Wounded, Death, Attack, Move, Equip, Call, Eat, Sleep, Social, Joy, Work, Draft, Undraft and MentalBreak**. Each has its own declared facts, selected role, parameters and settlement. The retired Crying/Giggling responses neither alter vanilla audio nor reserve those names against independent author roots. An XML or one-time C# declaration must precede notification.
- Pawn uses exact Race and legal Race/Xenotype domains; admission requires a VoicePack declaration or a final Race fallback table. New table-only comp admission needs a restart; edits to an admitted race can reach the live selector. Keep canonical loaded identity independent of pack supply and preserve author-installed comps. The neutral NonPawn model has its own Family/Namespace/Target, config and audio domains; no implicit Pawn qualification, Talking gate or Race fallback. A complete NonPawn native host is not promised by this line.
- **Select:** Observe actual acceptance, feedback intent and committed final membership; do not infer it from a call or re-deduplicate it. The three independently adjustable official Pawn qualifiers (player-controlled, awake, not downed) default true; they do not propagate to generic Select or independent children.
- **Eat:** Keep the actual ingester and WholeProcess/Execution separate from nutrition and drug axes; default WholeProcess/Any/Any. A normal result goes only to explicitly compiled Result consumers; the ordinary Eat state opportunity is unchanged.
- **Work:** Use the [exact Core Work fact set](../openspec/specs/game-work/spec.md) (20 WorkTypes, 105 givers, 78 Job/driver pairs covering 73 types; the three patient-rest entries are excluded). Use the current Pawn, Job, driver and live Toil; ordinary AnyOccurrence is a response scope, not a broader observation rule. No name-scan fallback.

## Preserve persistence and real adoption

- No permanent data in game saves. Keep settings and profiles in Config, preserve sparse presence and exact Reset, and do not silently parse old-format configuration as current. Ordinary edits publish then debounce physical saves; source selection and atomic-row changes persist first. Preserve source intent and last-good values on global Reset.
- VF1 owns a separate file; Reset does not clear it. Publish a committed VF1 table for an admitted race through the actual audio owner so the existing selector receives the new AudioCatalog. Failed writes do not adopt; publication failure after a successful write is distinct from write failure and does not justify replaying the write. Missing override and explicit empty audio differ.
- `US06-PREPUBLICATION-COMPAT-20261019 r4` permits breaking US 0.6 API/XML/config updates until explicit maintainer confirmation of public release to players. Repository visibility, tags and release candidates neither end the exception nor authorize publication. It does not extend to FL/SR contracts, user Config or saves. Decision trace: `git show 537e930:MEMORY.md`.
