# MEMORY

## Working protocol

### Local map

Use the adopted Task state, Standards and verification, Lesson promotion and Review timezone entries here. Project state owns global goals, authorization and cross-change responsibilities; scoped records, such as OpenSpec changes, retain their work and evidence. Each fact has one authority at its proper scope: link details instead of maintaining copies. Current focus does not enlarge a record's scope. Preserve existing authorities, including START; use STATE.md only when a needed project-level authority is absent, through authorized adoption/migration. MEMORY / Knowledge holds cross-task knowledge; LESSONS holds active lessons. Optional todos are plans/views. Workers report through responsible owners, not new ledgers.


| Entry | Scoped authority and owner |
| --- | --- |
| Task state | The assigned published task / WO owns this execution's goal, authorization and acceptance routing; its responsible owner retains project-wide and cross-change decisions. [TODO](TODO.md) owns only this repository's open needs and retained acceptance. Existing scoped change records keep their evidence; implementation maps are facts, not authorization. No local START or STATE is adopted. US B / FL0.8 maintenance; retain c3-dev and inherited r6 native responsibilities. The 0.9 stage does not replace this line. |
| Standards and verification | [AGENTS](AGENTS.md), [specification](docs/specification.md) and [build and verification guidance](docs/build-and-debug.md), maintained by their authorized repository owners. Select checks by the actual task and permissions; existing no-new-unit-test/case/probe, runtime and external-state restrictions remain. No automatic build or full-suite gate is added. |
| Lesson promotion | No local LESSONS is currently set. Existing measured evidence remains in Knowledge; completed-review coverage is in [TODO](TODO.md#local-review-checkpoint). If an active lesson needs continuation, the authorized repository owner creates LESSONS and transfers the checkpoint with a pointer; actionable rules go to the applicable AGENTS, specification or existing procedure. Merge equivalent rules at their existing destination. |
| Review timezone | Asia/Hong_Kong, adopted for this local update on 2026-11-08. Read an actual clock and record completed reviews with a UTC offset; historical dates and Seen keep their original meaning. |

### Resume, update and close

Keep the agreed goal, scope, authorization and completion conditions distinct from findings and plans. State identifies usable artifacts/evidence, unmet conditions, dependencies, owner and next action. Separate facts from hypotheses. Use existing fields or compact prose; retain detailed plans only when order matters to safety, permission or coordination.

Before consequential retries, reconcile uncertain records against actual work. An active label proves neither a live process nor permission; a worker report is not acceptance. Check only uncertainties affecting the next action. Missing permission or unresolved conflict stops the affected operation, not independent authorized work. Explicitly deferred work stays deferred.

Update the responsible source on material changes, not every command. Before interruption/handoff, fill only gaps preventing safe continuation. Defects stay in task state; LESSONS does not replace repair. Blockers name affected work, resolver and resumption condition. Continue while authorized action can advance the goal; otherwise return the blocker without polling unchanged state. The host or existing goal runner supplies activation.

At substantive closeout, compare results with original acceptance and relevant checks; never weaken the contract to fit implementation. Label evidence static, build, runtime, not run or unobservable, with release separate when needed. Reuse it while artifact, inputs and conditions remain applicable; changed premises reopen only affected conclusions. Distinguish implementation, delivery and acceptance. Close satisfied scope, retain outstanding acceptance at its owner, and remove completed activity under retention permissions once results/evidence are accessible. Closing or archiving a scoped record must leave project routing and other obligations reachable. No permanent Done diary or mandatory per-session handoff document.

### Knowledge maintenance

Route work to task state, established specifications/decisions to their existing sources, and reusable failure rules to LESSONS. Admit to Knowledge only facts whose loss could change a future decision or cause costly rediscovery and which no better source sufficiently holds. Keep conclusion, scope/exceptions and necessary evidence; omit cheaply recoverable environment facts and routine success logs.

Merge or replace affected items rather than append session notes. Reassess when relevant versions, implementation, decisions or counterevidence change; age alone does not expire knowledge. Hypotheses stay with investigations. Mature knowledge moves to an existing specification or procedure, leaving a useful pointer only; a small independent fact needs no separate document.

Compact affected Knowledge on update; review remaining content at phase closure or when duplication, staleness or reading cost warrants it. A size budget triggers review, not truncation. Preserve identifiers, values, units, version boundaries, user decisions/exceptions, evidence limits, unmet acceptance and recovery; route obligations to task state rather than discard them. Consult original sources when unclear. Before removing sole necessary conclusions/evidence, establish an accessible responsible source and repair references. Retain history only for concrete evidence, recovery or accountability needs, not an overflow archive. Read the result for the next task; add no compaction diary.

### Review and lessons

Review uncovered work before substantive delivery, handoff or waiting. At start/resume, recover interrupted reviews and uncovered earlier workdays. Across midnight, use the next natural checkpoint, not clock polling. Inspect actual changes, artifacts, existing verification, corrections and rework for avoidable failures or thin verification; reassess relevant lessons. Reuse evidence; no new work means no review or marker rewrite. Issues and comments are optional inputs.

Use one owner and reviewed-through checkpoint per scope, with actual covered work/evidence and reviewed_at. Store it in LESSONS if present, otherwise existing task state; transfer it with a pointer when LESSONS is created. Include uncommitted work and relevant corrections; date or Git HEAD alone is insufficient. Start from the authorized baseline, advance only through reviewed work and expose gaps. Coverage is not acceptance or repair. Create no file solely for a marker without a need for persistent continuation.

Read an actual clock at start/resume and review checkpoints. Use the declared named Review timezone, not worker machine settings; record reviewed_at at completion in ISO 8601 with UTC offset. Count its local calendar date; cross-midnight reviews count only on completion, delayed reviews are not backdated. Record timezone changes without reinterpreting old dates. If clock/timezone is unknown, retain findings and defer date-based counting.

Active lessons need a usable rule, why, evidence and scope from real errors, rework, corrections or verification omissions; apply them immediately within permissions. Existing requirements need no Seen threshold. Merge equivalents. Seen counts distinct completed-review dates finding fresh supporting evidence, at most once per date; rereading one incident, duplicate reports or elapsed days do not count. At three such dates, move a valid, actionable rule into its mapped stable entry; merge existing equivalents or correct/retire invalid rules instead. If authority or destination blocks promotion, retain an owned pending action in task state; do not claim completion.

Promotion connects the rule to its work/review trigger, action and necessary passing evidence in the entry's existing format, without adding testing or other permissions. Keep only useful migration pointers and needed evidence in LESSONS. Later violations attach to the existing rule: check its reach, clarity or validity, without resetting Seen or duplicating it. Lack of recurrence alone does not justify retirement. Maintain lessons within retention permissions; review and ordinary success require no new lesson or report.

## Knowledge

New native development follows RimWorld **1.7** APIs/namespaces without a game minor-build whitelist. This integration tree adopts US0.6.x / FL0.9 with separate 1.6 net472 and 1.7 net10 inputs and payloads; engineering adoption is not native acceptance. See `docs/openspec/changes/us06-fl09-dual-target/proposal.md` and `docs/build-and-debug.md`. The B / FL0.8 and c3-dev material below retains its historical line and acceptance boundaries; it is not this tree's current dependency. Historical fixed-input evidence is not a support ceiling.

> Durable facts, rules and pointers only. Session narrative, finished-implementation detail, raw logs and
> commit chains live in `OBLIVIONIS.md` (cold archive); per-incident history lives in the git log. The action
> surface is `TODO.md`. Code and the carrier outrank this file.
> **Compaction history:** the pre-2026-09-21c text of this file and of `TODO.md` is archived byte-verbatim in
> `OBLIVIONIS.md` "Memory compaction 2026-09-21c"; the 2026-10-02 section summarizes substantive decisions
> removed in that consolidation. The 2026-10-04 HM1 consolidation compressed the landed
> V1/B3/DIAG-FIX/R4/R3/V2-V4/RPT1/XG1 round prose into the CURRENT STATE bullets and pointer lines below,
> keeping every durable rule; that removed prose remains in **Git history only** - the cold archive was NOT
> extended this round and a later round may archive it. Neither section is a verbatim copy. Read the cold
> archive only for a historical conflict.

### Integration and evidence boundaries

- Kernel service identity is broader than Pawn: preserve the stable subject owner and distinguish service object, participant role, facts and output. Pawn-specific qualifications do not define the generic subject boundary. The planned SR shared-core dual-mode direction is not an implemented SR integration or an exclusive/reservation capability; its compatibility and adoption remain separate decisions.
- The fixed r6 offline full-window preview is a historical carrier, not this integration source. This tree's `Source/UniversalSqueaker.Preview/UsBehaviorPreviewProvider.cs` registers `coahuilite.universalsqueaker/behavior` and `us.behavior.author` and requires the Legacy08 workbench; identify actual capability and carrier before pairing. Character-cell preview, real native context and game input are distinct evidence layers. UI/UX iteration remains with its designated expert.
- Preserve the observed context and sampling boundary: a same-Host/session position change in a Repaint sample establishes that observation only, not map-click routing, pointer pass-through, performance or physical-input qualification. Product defects and outstanding acceptance remain in their responsible task records, not this knowledge section.

### Development state (US0.6.x first-publication baseline)

The Legacy08 offline behavior provider uses the production finite source/bindings and author-document projection; the read-only diagnostics screen mark shares one author definition and painter between the thin game projection and preview. K4 caches only each evidence object's lazy technical body. Architecture and current native evidence/limits are in `docs/development/offline-workbench-20261106.md` and `diagnostics-screen-mark-20261106.md`; the offline preview does not replace game acceptance. The new accurate 1.6 engineering pair and its retained r6 checklist are linked from `docs/build-and-debug.md`; PM selection and native acceptance remain separate.

Current contract authority is `docs/specification.md`; source coverage, implementation gaps and evidence layers are linked there. Former full specifications are preserved in `docs/archive/specs-before-20261029/`. Documentation cutover did not repair production or change accepted payload identities. The 2026-10-29 contract repair connects protected named production diagnostics, committed VF1 tables to the existing audio publisher, and independent loaded canonical identity facts; current implementation/evidence status lives in the linked development pages.

The B r6 Dev pair at `dist/ui-diagnostics-20261105/delivery-r6-dev/` was received and locally accepted, then superseded by the PM-selected complete c3-dev candidate. Both remain paired recovery inputs for the new 1.6 engineering delivery; inherited native acceptance stays open. A009's original producer-r5-dev/US_DEV Host, independent-outline, shell/Remix and UiLogic evidence retains its identity. The old r5 Release stays withdrawn and unchanged. Current delivery, dirty source/check provenance and Report/sampler dynamic, source-list/O5/author-popup/native/1.7 limits are in `docs/development/ui-diagnostics-20261105.md`; no native performance or dedicated 1.7-reference build is established.

The RW17 basic-compatibility candidate adapts clip readiness to the loaded audio API while retaining the completed native-pool check and the 1.6 Loaded requirement. It consumes the cleared fixed FL Release producer at `ferritelib/dist/rw17-basic-compat-20261030/producer-release-r1/FerriteLib`, with both game versions explicitly sharing the 1.6 payload. The AudioBinding/author-log fidelity repair, C1 single-string CLR entry restoration and C2 author-field provenance boundary are recorded in `docs/development/specification/open-issues.md`; the current fixed US interface is `dist/rw16-17-pack-layout-20261101/INTERFACE-r1.md`. Ordinary stable phase remains adopted under POL-03; its original implementation and coverage boundaries are in `docs/development/specification/implementation.md`. Earlier packages retain their original evidence and known limitations. Native pack-layout, phase, sound and rendering acceptance remain separate; this is not a published release.

The maintainer accepted US ea610fa/FL833c14f4 in an overall internal trial. FL0.8.0-rc2 is now a published non-latest prerelease, and US has actually compiled/run the ordinary Release baseline against its fixed asset. Exact published coordinates, source/compiler/runtime identity and the new local pair are owned by docs/build-and-debug.md. US0.6.0-rc1 remains unpublished; this baseline does not authorize US main/publication or itemized native acceptance. Preserve the distinct accepted Dev and whole-pair recovery inputs.

Decision US06-PREPUBLICATION-COMPAT-20261019 r4 permits breaking US0.6 API/XML/configuration updates until the user explicitly confirms public release to players. GitHub visibility, pushes, tags and candidates do not terminate this authority or authorize publication. FL/SR contracts and user Config/save data remain outside it.

Ordinary Release startup now installs immutable UsResponsePolicy inputs at the existing main-thread definition/audio/configuration-ready boundary. Adopted ordinary defaults are W600/H216, independent fifteen-action intervals and explicit qualifications; see the current specification. Author/player values still fold after these defaults. Native speed and the existing shared audible population affect state soft waits only. Global activity uses the positive-finite, unclamped Output editor and existing publish/save/reset path. The retained Dev API can update an existing owner in place without clearing deadlines, occupied ticks or scheduled waits; active sustained authorization is reviewed by existing maintenance. Physical OneShot readiness is isolated from Sustainer-only hooks. Native playback/listening and all-fifteen human acceptance remain open.

The authorized breaking r2 cutover uses the whole platform-free production `Core`, three separately published definition/configuration/audio inputs, a three-reference RuntimeView and one stable-subject response owner. Native observation/output/lifecycle live in `Game`; the product remains one DLL. Notifications require an explicit XML or one-time C# declaration; TryProcess reports processed input, not playback. Mod TryCommit operations report physical commitment separately from publication diagnostics; GameSettings TryReplaceBehaviorOverride only adopts a candidate accepted by its caller, which may merely queue an ordinary edit. `SqueakerMod`/`GameSettings` use a new configuration identity and required format marker, with no legacy reader. Ordinary edits publish immediately and debounce physical saves; source/atomic-row writes persist first. Global reset preserves source intent/last-good and the separate final-fallback file. The current contract, author examples and deletion/capability map are in `docs/specification.md` and `docs/us-kernel-0.6-authoring-zh.md`; public result/help naming is in `docs/specification.md`. The voice-management home, direct secondary-tool navigation, compact source-disambiguated list, explicit page/field help and independent native-entry preferences are documented in `docs/openspec/specs/ui-consumption/spec.md`; the compact/filter contract now uses a centred864x640 opening at logical1024x768, bounded independent source/result browsing over complete snapshots and explicit fallback creation. HAR never overrides default humanlike admission; the actual-content1100x640 breakpoint remains fixed. The native Options row uses the packaged US microphone in the vanilla20x20 slot. The retained five-workspace baseline below is historical. Response details use the effective fold, while unconsumed timing/mood controls remain retired. This technical cutover does not settle native/human acceptance.

D-C uses the existing single owner for exactly fifteen official contracts, immutable independent roots/multilevel fixed-condition inheritance and complete ActionId configuration, audio mapping, protection and diagnostics. Per-selected-contract roles distinguish overlapping ingestion/sleep and attacker/victim subjects. Crying/Giggling dedicated MentalFit responses, notifications, patch, persisted opt-in and UI/help/log consumers are retired without altering vanilla states/voices or blacklisting independent author contracts. Current normative homes are `docs/openspec/specs/core-contracts/spec.md` (definitions and author adoption), `docs/openspec/specs/official-actions/spec.md` (all fifteen contracts), `docs/openspec/specs/behavior-configuration/spec.md` (effective parameters), and `docs/openspec/specs/game-facts/spec.md` (native fact scope). Source/implementation and acceptance evidence are mapped in `docs/development/specification/facts.md`, `docs/development/specification/implementation.md`, and `docs/development/specification/evidence.md`; `docs/specification.md` is the navigation/composition entry. Historical S1–S3 keep their original scopes.

Select observes resolved accepted feedback and committed final membership, without independent repeat deduplication. Paired cached Prepare isolates a missing target from unrelated capabilities. The official Pawn defaults are settled: three independently adjustable player-controlled/awake/not-downed qualifications, each true, sparse through author then player service/Race/legal-Xeno layers, persistence and exact Reset. These do not modify generic Select, NonPawn or independent/child parameter ownership. Eat WholeProcess/Any/Any remains settled; actual process/Toil entry-exit, ingester/item and normal-return result observations remain separate. Only explicit compiled Result consumers receive ingestion result opportunities; none means no owner creation, and ordinary Eat retains its state opportunity.

Ordinary coverage adopts the already documented exact Attack execution roots, PlayerCoreEquip plus ActiveCommand, and four successful MentalBreak sources. Core Work retains twenty WorkTypes/105 givers and78 exact Job/driver pairs (73 types), excluding three patient-rest entries; see docs/openspec/specs/game-work/spec.md. Working Pawn/current Job/driver/live Toil facts remain separate from response scope; ordinary Work defaults to AnyOccurrence. The seven-argument Dev policy still means Unselected Equip, while its explicit menu supplies PlayerCoreEquip. No name-scan fallback or unsupported source expansion is introduced. The installed DLL metadata1.6.9676.17735 maps to game1.6.4871 rev591; remote4850 is separate. Preserve the named Social Goto Core-Def gap. Native loading, real Scribe/Config, screen/audio/listening and every package contract/result human gate remain open; settings/ExposeData/atomic-file checks use Scribe/platform doubles.

The incremental-pipeline consumer candidate selects fixed FerriteLib833c14f4dcfd07daaf81532a3d90701888e75c9e Release/local.incremental4; 704c4c1/local.incremental3 is retained as not-cleared history. Changed-height multi-root layouts containing remaining-height consumers conservatively use the complete transaction; idle/equal-height reuse is unchanged. A009 r2 US68b30e3/FL36fa7ad payload/receipts and older recovery pairs are unchanged. Range[0.8.0,0.9.0), Private=false and one explicitly selected carrier remain required; local pairing does not change CI's approved release coordinates. The maintainer accepted the paired incremental4 performance on2026-10-27; do not reopen it through Host timing claims. Audio/all-fifteen and remaining native visual/input acceptance stay separate. The response audit is accepted and WO-US06-RESPONSE-CONTRACT-AUDIT-20261027 r3 authorizes a single explicit opportunity contract: accepted interaction seconds versus simulation ticks, without legacy fallback or an interaction tick additional gate. Known old binding snapshots retain non-executable rejected timing data and exact source/action diagnostics; only an explicit selected-domain atomic inherit/rebind replaces that rejected binding. The single-clock implementation and existing local evidence are at the audio checkpoint; the combined UI/package follow-up and native response acceptance remain open. The consumer boundaries are in docs/fl08-consumer-migration-zh.md; bounded window-local observation limits remain in docs/openspec/specs/ui-consumption/spec.md. Direct equal-width tools, current-text bottom help and the three data palettes remain unchanged. Remote integration/publishing stays PM-owned.
### Retained 0.5 baseline (2026-10-09)

- **UI refactor round (2026-10-14, WO-US-UI-REFACTOR-20261014 r1; uncommitted on top of the inherited
  Remix seven paths).** The settings page has FIVE workspaces: Overview / Packs / Tuning / Presets /
  Advanced. Distance retired as a workspace (the attenuation card is the Overview's secondary quick area
  with the volume card and camera indicator); diagnostics, the global restore and the theme picker are
  Advanced; the basics/timing rule bands are Tuning; the final-fallback editor migrated from the tuning
  tree's third AREA to the Packs page under its OWN `cancel-fallback-table` layer (the tree keeps two
  areas; `SetTuningArea` clamps the retired value to 0, and the tuning context exit no longer touches the
  fallback page's browse state). The Overview carries a first-open teaching (page state, one-press
  collapse) and the ALL-LOADED-RACE BOARD. (HISTORICAL FIRST VERSION: at this round rows came from
  `race != null` through the LoadedRaceSource/VerseLoadedRaceSource adapter; the OVT-001 round below
  SUPERSEDED that discovery - the collector is now the only def-database reader, the
  RaceDefinitionCatalog publishes the plain snapshot at the definition-ready entry, the adapter only
  merges facts, and the board's default view is the PLAYER RACES group (HAR first, chips/search/counts).
  Comp admission and routing authority remain untouched in both.) The card's open exit is a navigation intent (tab + clear masking filters +
  name the race + expand and scroll to the card; ZERO settings writes); its enable exit fires only for
  ONE unambiguous pack identity and rides the SAME `ToggleVoicePack` chain as the Packs row switch;
  neither can touch the sound-source mode. THEME: six official swatches (Core default + five DLC trial
  schemes, 24 role tokens each) live in `Themes/UsSwatches.cs` over the pure `UsSwatchIds` set - the PM
  palette input was `modding_documents/us-fl-development/ProjectManager/palettes/US-OFFICIAL-PALETTES-20261014.json`
  r1 - the OVT-004 round (below) replaced the Ideology/Anomaly/Odyssey tables with the PM candidate
  input US-THEME-CANDIDATES-20261015.json r1 (Core/Royalty/Biotech values kept). The manifest REGION COLOUR SCOPES (`us-flat-panel`, `us-command-button`) are RETIRED: a palette's
  own role values spell surface relationships, and the live switch (`UsKernelSettingsHost.ApplySwatchLive`)
  re-tints the page host's bag plus the ONE shared chrome bag (`UsTheme.ChromeTheme`) through the carrier
  ColourRevision clock - colours move, LayoutRevision/scroll/focus/popups do not. The persisted
  `uiSwatchId` is add-only (`core` omitted at Scribe), repaired by PostLoadInit and returned by the
  global restore; attention stays outside every palette (`UsAttention` alone spells the hue - the
  UiSourceInvariant gate forbids the retired FL type substring `Palette` anywhere in `UI/*.cs`, which is
  why the consumer vocabulary is named SWATCH). Game E2E was NOT run (no 1.6 environment) - every
  real-screen aspect of this round is awaiting_human.
  CORRECTIONS-R1 (same day) landed on top: the board reads ONE plain-facts projection
  (`RaceBoardProjection` + `UsRaceBoardFacts`, seam `IUsRaceBoardSource` beside its Verse adapter) with the
  supply/mode AXES kept separate (Disabled keeps every selection fact); the full state matrix runs in the
  zero-game UiLogic harness. Card navigation targets the FL-materialized `pack-card-row#<itemKey>` identity,
  keeps the race filter, clears masking filters, and falls back to the static `packs-fallback` destination
  without supply; the quick-enable button carries the exact pack + target labels and claims
  `us/race-board/enable`. The teaching collapse is the persisted UI preference `uiIntroCollapsed` (Scribe
  round-trip + omission-to-OPEN repair tested; never an audio write) and the collapsed band keeps a
  right-pinned re-open. The two board shortcuts ride the existing `scroll-to` action (attenuation button
  200px - the text-fit audit owns that width). All SIX tables are value-pinned per token with
  `document.Issues==0`, the eight FHI TPG references ship as data (`UsSwatches.CoreReferenceColors`, Bronze
  Mist #A0824D reserved IdentityMinor in NO role slot), and the theme-switch lane proves colour-only switching
  with real draws at the 760x524 policy box (identical hit bands, retained scroll/focus/popups).
  CORRECTIONS-R3 (final round) closed the review gaps: About.xml describes the FIVE PAGES in both
  languages; the intro-collapse help text states the persisted truth (saved with settings, no sound,
  global restore returns OPEN - and the Reset harness pollutes and verifies exactly that); the swatch
  NOTE KEY is declared, not composed (the old `labelKey + ".Note"` spelled a key no table ships - the
  REAL-SOURCE action-chain lane caught it); the theme lane now proves the full claim it always made:
  hit-band COUNT equality, five-page rect sweeps with FULL key-set equality (no silent skips), a real
  field edit opened by a real press surviving the switch on the SAME session node, and the production
  `UsKernelSettingsSource` chain (settings facade, picker bindings, status, note, both bags, layout
  clock) driven through the declarative `set-ui-swatch` action.

- **Overview-directory + three-theme round (2026-10-15, WO-US-OVERVIEW-THEMES-20261015 r1; same
  uncommitted tree).** The BROWSE definition directory is its own kernel capability: pure identity
  types (`Pure/UsDefinitionIdentity.cs` - source kind + package ID + package NAME + HAR flag +
  life-kind, snapshot COPIES its inputs), one Verse reader (`Catalog/VerseDefinitionCollector.cs`:
  living boundary = category Pawn AND thingClass Pawn-assignable AND race != null - the corpse
  generator copies `race` onto Item-category defs, so race!=null alone admits corpses (user-confirmed
  in-game failure); HAR identity walks the loaded def's OWN type chain to
  `AlienRace.ThingDef_AlienRace`, cached per Type, no HAR reference), published ONCE from Mod's
  ExecuteWhenFinished via `Catalog/RaceDefinitionCatalog` (Verse-free volatile slot; window reopen
  reuses the snapshot; NEVER merged into the sound `RaceDefNames`/admission). The board's browse
  policy (groups/chips/tier order/search) is UI/Model (`UsBoardBrowsePolicy`): HAR tier leads for
  EVERY life kind (mech-HAR keeps both axes), default Player races = HAR -> vanilla humanlike ->
  other humanlike, Creatures = animal/mech/entity, displayed/total counts always visible; the
  xenotype DIRECTORY comes from loaded XenotypeDefs (own axis, no invented race link) and its band
  rides the humanlike segment (measure == draw). `ResolveSelectedDomain` honours EXPLICIT identity
  (no first-domain fallback; readonly-struct FirstOrDefault default-vs-null trap closed) and answers
  the four honest xeno states (loaded+keys=Orphan, loaded+none=Available, unloaded=TargetUnavailable,
  Biotech off=Dormant) without touching the sound canonical. Filter options read the full directory.
  `LoadedRaceSource` is now a facts MERGER over the snapshot, not a discovery authority. Ideology/
  Anomaly/Odyssey tables were REPLACED by the PM candidate input (US-THEME-CANDIDATES-20261015 r1;
  Core/Royalty/Biotech byte-identical, pinned independently in FlatStyle); the selected-row fill is
  the DECLARED Selected role everywhere (the 0.57 accent-alpha fill is retired; picker = Selected
  fill + TextOnGold ink; the theme lane measures every identity mark against the ground actually drawn
  under it - body >=4.5, marks >=3, Selected-vs-Raised deliberately not gated). `UsRaceBoardFacts` carries
  a REQUIRED plain identity (no compatibility synthesis); the xeno directory quick-enable respects the
  Biotech dormant gate at the adapter (off = no candidate, data intact). The isolated
  `tools/UniversalSqueakerDefinitionDirectoryTests` runs the PRODUCTION collector over rawDef
  fixtures on an EXTENDED stub assembly (own output, hash recorded; frozen stubs untouched) and the
  real source+Host over the published directory. Five new `defs` exemptions (thingClass + four
  RaceProperties getters) carry per-member evidence; ThingCategory needs none (enum compare is
  constant-folded). Game E2E NOT run: awaiting_human.

- **Push privacy automation (2026-10-08).** The five-vector Mwah-derived scanner has automatic per-clone
  pre-push installation and all-branch GitHub CI. `docs/push-privacy-gate.md` defines its scope; current
  documentation uses portable installation/runner references. 2026-10-08 maintainer decision: preserve
  published history and continue development. FullHistory accepts only the independently reviewed 55
  blob+path+`personal-path` tuples in `scripts/privacy-history-exceptions.json` (reviewed installation
  directory, hosted-runner layout, or fictional test fixture). Filename-only matches are not exceptions.
  Current-tree text, names, messages, identities, credentials, metadata and runtime anonymity stay fully
  checked. History rewrite remains unauthorized. A clean current tree is not itself history success.
- **BH1 bottom help is integrated and its real-game acceptance PASSED (2026-10-06).** The measured
  3.04-screen enable-card scroll with the footer inset is DEFERRED by the user as nonblocking UX. Read a
  package's identity from its own stamp and the PM paired manifest, never infer it from HEAD; the
  retained BH1 package identity numbers are archived in `OBLIVIONIS.md` (2026-10-09 section).
- **Current checkpoint technical delivery (2026-10-07):** D4 = three independent name-search fields,
  race-following xenotypes and same-pass VisibleRows4.5 sizing; Tuning separates action rules, mood
  factors and the per-race final native fallback, with visible effective multipliers, suppliers and
  usable preset reset targets. The small settings developer panel serves ONLY its five pages /
  confirmation dialogs; in-game outline belongs ONLY to US diagnostics. DX1 = compact navigation at the
  minimum game screen. Player field-presence overrides survive maintainer version changes. The admission
  rule, Ratkin Core-sound data and restart semantics are standing product doctrine in `AGENTS.md`; the
  delivery narrative is archived in `OBLIVIONIS.md` (2026-10-09 section).
- **Interaction checkpoint closed and accepted in game (2026-10-09).** FL frozen `d5af4d8`; the four US
  requirements are PM-accepted at the source/controlled-stub level, Demo-IC1 is accepted, and the paired
  Dev candidate is staged from source `562fc47` and accepted - current state and receipt pointers live in
  `TODO.md`, the settled commit chain and defect narratives in `OBLIVIONIS.md`. The ONE native human short
  pass was accepted by the maintainer on 2026-10-09 (all seven items; the diagnostics layout and a quick
  kernel smoke in their scopes). The durable engineering facts the round leaves behind:
    - UI1/ESC1: the two diagnostic windows' two-press Esc rides the shell's `TryHandleUnansweredCancel`
      with a per-window native-eligibility opt-in (the DT1 panel recomputes its own eligibility at the
      TOP of `WindowOnGUI`; the two Diagnostics windows keep their constructor opt-in); Call wording
      zh 普通叫声 / EN Periodic occurrence; F07 draws the measured reset slot from STATE only; F06 gates
      layer/domain and empty-target context to the action/mood areas; tool windows on SubSuper, main on
      Dialog, confirmations on Super (measured 1.6 layer order - a main-window click cannot absorb a
      tool's input).
    - ESC1/PACK1: cancel layers ride FL-IC2 `CancelBind` with explicit cancelled marks, consulted only
      by the two projections that can show a cancelled selection (domain browse, fallback table;
      BuildTuningDomains never sees one because the context step rests the page on Global). A
      `CancelBind` INSIDE a Repeat template is item-qualified and can never name a page command
      (declare on an ancestor - US uses the Repeat itself); row controls record at their OWN group
      origin and the domain-row hit band is deliberately narrower than the row. The active tuning
      context is the NON-PERSISTED `TuningContextActive` flag, so the default Global/Actions branch also
      owns one context return; subject lanes use REAL clicks, never `SetCancelTarget`. Auto-expand is
      the ACTIVE XENOTYPE CONDITION (keyword domain hit OR the dropdown alone, empty keyword included).
      VISIBLE-branch cancel rules: the domain return answers only for a row of an EXPANDED card in the
      current projection; the result return only for a manual-ONLY visible card - masked/hidden manual
      state is retained for the query clear, never an invisible or empty layer; the root arrival IS the
      last branch layer's visible release (no fabricated empty layer; help answers as its own layer and
      cannot masquerade as the proof).
    - RESET1: the backend owns the single publish/persistence funnel and the field-set truth (its
      120-check harness is the funnel/identity/fallback-bytes boundary); the UI bumps only on Applied;
      confirm ceremonies are NOT write keys (raw-site gate + revision-clock contract) and live in the
      `us/reset-entry` composite and the scope-tree headers; the confirm shell sizes from the MEASURED
      body (per-Open `UiWindowOptions`, because `UiPageWindow` is sealed) with the body in a Scroll
      container, capped to the screen; the draft end is scoped to Applied + the operation's own fields
      (facades never touch edits); area ceremonies capture the layer/domain token and REFUSE on drift.
      Latent defect fixed at `a7e75c2`: `UsConfirmWindow.Open` nulled its `active` slot via
      `CloseCurrent` right after claiming it - Open now keeps one slot per stack, so a superseded
      question closes through the same catalog.
    - Consumer-slot rule: a consumer integrates against the frozen delivery in its OWN outputs - the
      harness builds the byte-pinned stub snapshot under `tools/FerriteLib.Stubs` (verify gate 16) and
      never writes the carrier's canonical `bin/stubs`. MEASURED LIMIT of that discipline: four ignored
      canonical outputs were OBSERVED with drifted identities during the consumer window; the
      historical writer is UNPROVEN - a directory mtime does not reflect content overwrite, save/copy
      can preserve mtimes, and `git status` says nothing about ignored artifacts (hash/size/mtime are
      IDENTITY checks, not write attribution). The FL owner restored byte-equality
      (`fl/post-consumer-restoration.md`); the current structure's before/after identity checks match;
      the unknown historical writer adds NO new development blocker.
    Cross-window field freshness under the real stack and native focus/IME/fonts rode the accepted ONE
    human pass (2026-10-09); no product failure was ever claimed from the simulation. FL-owned backlog
    (task-11, FL-17, FL-18/B6, FL-13/B10) stays out. `TODO.md` owns the remaining action surface.
- **Working direction:** specifications lead with purpose, ownership, main path and a few invariants. Validate
  at responsible boundaries, then use established internal contracts directly. Hashes identify payloads, not
  business correctness. Unexpected failures retain context and the original exception; isolation or recovery is
  not success. Add tolerance for observed faults and known business states.
- **Landed report/diagnosis rules (DIAG-FIX + R3-B; technical only).** `ConsumeLayoutReportRequest` clears on
  success or when capture is no longer `Active`/`Overlay`, and an off/unavailable request is refused at request
  time so a later enable cannot satisfy it; the production lane drives a real `UsKernelSettingsSource` on a real
  `UiHost`, and `TheSecondReportDescribesANewerPass` is the mutation proof (restoring the old production method
  measures first 2, second -1). Demo writes its complete retained dump **once per successful report** to its own
  `[FerriteLibUiKitDemo][ui-geometry]` entry - never repurposed onto `ui-audit`, never per frame, never
  auto-enabled. Package identity and per-slice evidence belong to the PM delivery record, not this file.

#### R4-B (integrated 2026-09-30)

The preset subtree composes through FL's shared `UiRowBand` with typed callbacks, and the native xenotype icon
arrives as consumer-supplied data from the Verse-side adapter (`VoicePacksPageModel.ResolveXenotypeIcon` is the
single resource lookup; `UI/Kernel` performs none). Native Def texture loading remains game-only. Detail:
`docs/archive/r4b-preset-subtree-row-composition.md`.

#### R4-A: a typed choice carries its value, and the row index is the bridge

- `UsScopeTreeWidget` commits the option's own typed value through `set-action-scope` / `set-tuning-domain`; no
  scope is bound as text and reverse-parsed, and no domain token is joined/split.
- `UsKernelDraw.Dropdown<T>` is the typed form over FL's `UiChoice<T>` (label + value): the trigger matches the
  current value by VALUE, never by label, and both overloads share one `DrawDropdownCore`, so the popup push,
  clamp/flip and owner-id hit rule exist once. The payload bridge is the **ROW INDEX** because FL's row list is
  string-payloaded; matching by label would collapse two options that share a label.
- `IUiTypedChoices` is deliberately unused in US (it exists for a non-generic widget that cannot name the
  consumer's `T`; `UsScopeTreeWidget` can name `SqueakActionScope?`). **Null-inherit stays a value**: the Auto
  entry is a real `null` and a row with no own scope commits `null`, never a default.

#### R3-B: layout diagnosis is an explicit per-host developer control

- **The geometry instrument is decoupled from logging.** `UsTextFitAudit.Open` no longer enables it; it is
  switched per host (`SetGeometryCapture` / `SetGeometryOverlay` / `RequestGeometryReport`), default OFF, wired
  to three real page commands. `!GeometryEnabled` right after `Open` is the decoupling's mutation proof.
- **`Open(host, auditFit)` separates the SCOPE from the POLICY.** Every US window opens its scope in every
  logging mode, because the per-host commands resolve a scope by host identity - a command with no open scope is
  dead. `auditFit` is `SqueakLog.ShouldEmitDev` at all three call sites and gates ONLY the text-fit audit, so the
  FIT/RECOVERY policy is unchanged. **A window (and a harness lane) must open a scope before its geometry
  command can do anything.**
- **Status watching is not status changing.** `GetDevGeometryStatus` is read-only; the capability probe asks the
  carrier once, caches the answer and restores `GeometryEnabled` to false, so only `SetGeometryCapture` leaves
  sampling on - and the cached answer is why a later explicit enable still succeeds.
- **Status vocabulary, so a release carrier is never a clean empty report:** `ScopeMissing` / `Off` / `Active` /
  `Overlay` / `Unavailable`, compiled in BOTH configurations. `geometryEnabled`, `reportPending`, the report
  payload and the scope registry are unconditional; only the carrier CALLS and `reportRequestPass` are `US_DEV`
  (both configurations compile with zero warnings - no pragma, no weakened refusal).
- **The report is one-shot, explicit, and holds BOTH renderings of ONE capture.** `Publish` emits no geometry;
  the Report command is the emission path. `PublishGeometryReport` returns the pass it described or -1, waits
  for a pass NEWER than the one that existed at the click, then clears. **Nothing dangles**: a request made while
  capture is off/unavailable is refused at request time, and `Dispose` removes the scope entry in both builds.
- **The instrument's human outlet is the existing `ltrace` channel** (`SqueakLog.LayoutTrace` under
  `ShouldEmitDev`, so no lane asserts it): one line per dump record as `ltrace: geometry <record>`, plus ONE
  refusal line per process, `ltrace: geometry unavailable: …` - on a Release payload the reason is "this payload
  has no layout instrument (a release library package)". That distinction is the whole of R3-B's B3. **The record
  CONTENT on those lines belongs to the carrier's own dump** - read the shapes from the carrier, do not restate
  them here.

### Diagnostics panel, attention role

- **Player diagnostics** follow `docs/openspec/specs/diagnostics/spec.md` (DIAG-01/04/06/07).
  The settings diagnostic page opens the ordinary non-pausing panel; the original Debug Action remains
  (`DebugAction_<MethodName>` must still be re-keyed in both languages if renamed). Opening only views;
  explicit one-subject capture keeps the latest64 settled results, marks overwrites and preserves one
  detached stopped capture within the current Game. Reload/exit clears it. Feedback is allowlisted and
  bounded; detailed response logging separately renews64 attempts per Comp per60 real seconds, never
  limiting audio. Native reads distinguish NoOwner/NotEvaluated/results/failed or stale data without
  health re-sampling, population maintenance or owner creation. The native factory does not provide the
  old16-line projection fixture's full gate chain. Existing source/Host/constructor entry points remain
  usable without capture adoption. The original compact navigation and shell-owned two-press Esc stay;
  callbacks follow normal consumption, not the obsolete never-consume note. Source/evidence limits are
  recorded in `docs/development/specification/open-issues.md#d06-玩家诊断状态录制与反馈`.
- **Narrow mode there is an owned widget, not a carrier capability**: the page declares `Breakpoint=592` and
  composes a US-owned narrow nav/body shape; the two shapes are mutually exclusive behind `VisibleKey`, and the
  host must move the content revision when the fed width crosses the threshold, because a read-only binding
  announces none.
- **`UsAttention` is US's attention role, NOT a theme token** (`Source/UniversalSqueaker/UsAttention.cs`). It
  owns the one hue `#86E7D8`, the dark ink `#0f1116` for text ON that fill, and the substrate draws. It is
  US-side because `UiTheme.Warning` is the carrier's redirect onto `Danger`: assigning cyan there would repaint
  every destructive control. `UsTheme` stays the surface table and deliberately gains no attention token.
  `RowRail.Attention` is a 2px cyan edge over a neutral fill (location rails stay 3px). The four checklist
  banners split by role - conflict and an unloaded target are attention, a dormant domain takes the
  unavailable/hatch treatment, and only the destructive "Forget dangling" BUTTON keeps the danger family; the
  footer save-status "Failed" keeps danger on purpose, because a save failure is not a gate failure.

#### R12-US: US owns its baseline; palette is colour-only; the switch is the carrier's

- **US owns the COMPLETE DarkGold baseline.** `UsTheme.SchemeXml` declares all 23 colour tokens, including
  **`AccentGold` `#d19a38`** (unchanged - the identity did not move with ownership), and the four per-surface
  edges are claimed at US's own shared-token values (`Border` `#575247` / `BorderStrong` `#6b6459`) - the colours
  US actually painted before the template was retired. The lane pins *claimed value == shared token*, not a hex.
  `SelectedBorder` stays **unclaimed on purpose** (its fallback IS the accent, and a flat scope aliases it away
  to spell "no box").
- **A palette may only move the colour clock.** `ColourRevision` moves on colour assignment;
  `LayoutRevision`'s writers stay `DefaultFont` and `Geometry`. `UiStyleResolver.ThemeFor` drops cached region
  clones when EITHER moved, so a re-tint repaints a scoped region while arrangement, node identity, focus, hover
  claim, scroll and open popups are untouched. Evidence splits in two - a recorded DRAW for "the palette reached
  the paint" and the session's own bookkeeping for "a colour is not a structural event" - and the lane explicitly
  does NOT claim all-state redraw proof. Contract page: `docs/archive/r12-us-theme-contract-zh.md`.
- **The nine ON/OFF controls are the carrier's `input/checkbox` with `Appearance="switch"`**; the US-only
  `us/square-toggle` is retired (its file, registration and lane subject - the lane was re-cut onto the shared
  kind, not deleted). Every band stays 36x30 and every control names the same bool in `Bind` and `SelectedKey`.
- **`UsFontMigration.cs` is DELETED**: the carrier's own legacy `<Font>` redirect now maps to a font metric and
  reports one issue naming the successor, so a consumer-side ledger was a second convention free to contradict
  it.

### Environment facts that are easy to get wrong

- **RimWorld's minimum supported resolution is 1024x768** (maintainer ruling). 800x600 is NOT testable in game:
  every "800x600 in-game re-check" item is closed as impossible-by-platform, not deferred. The harness keeps its
  800x600 rows only as clearly labelled UNREACHABLE stress probes, and the window keeps its 800x600 design floor
  as its normal initial window size; neither is a game screen.
- **The minimum screen is a constant, not an estimate**: `RimWorld.ResolutionUtility` carries
  `MinResolutionWidth = 1024` / `MinResolutionHeight = 768` (pinned reference `Krafs.Rimworld.Ref` 1.6.4871,
  whose extern-body constants prove the floor, not every runtime UI-scale clamp path). Do not infer supported
  sub-1024 screens from a guessed UI-scale ratio. The old "narrow-help trigger band [1024, 1131]" is retired:
  presentation now reads the actual page box, the normally sized open window at the minimum screen shares, and
  a smaller actual box can use the band.
- **The fit audit's join is two halves**: `Enabled` only opens the switch; a host must ALSO hold its own
  `UiHost.Diagnostics` subscription. A host with no subscription is measured with a **null ruler** and measures
  nothing - which is what removes cross-window misattribution by construction.
- **A nested `dotnet build` whose graph has ProjectReferences fails silently here** (exit 1, zero warnings, zero
  errors, nothing at `-v n`) while the identical command succeeds with `-m:1`. `KernelHostTests.csproj` therefore
  passes `-m:1` to its four nested stub builds. Harness-only; no shipped byte moves.

### Evidence lessons (measured cases, not standing acceptance gates)

- Earlier UI rounds produced misleading red and green results when the fixture, viewport, translator or
  observation channel differed from the intended input. Faithful product backouts proved specific fixes;
  guards and unexecuted cases retained their narrower status. A channel change changed which checks applied.
  These are reasons to select relevant verification, rather than a requirement to keep enlarging every suite.
- Counter-based checks once reused another lane's accumulated findings. Resetting the measurement and checking
  the increment distinguished the current operation.

- **Line numbers are not a stable coordinate.** A second edit to the same file must not read its region at the
  offsets the FIRST edit left behind. Re-read the file and guard the slice with its own first and last line.
  Measured 2026-09-22: a TODO re-cut clobbered a neighbouring section and was recovered by `git checkout` plus a
  guarded re-run.
- **The mutation flow's own BUILD can be the broken instrument.** Manifests and language tables are embedded
  resources; a `Copy-Item` restore preserves the old mtime, so an incremental build reused the previous
  mutation's assembly and the next mutation observed nothing (M5 reported M3's symptom). Touch the resource
  before every build.
- **Do not move a SHARED fixture's input to give one lane the case it needs.** S4-1's first cut changed the
  empty view's egg value for every file that constructs the fixture; the lane now drives its two states from the
  fixture's own shipped views, and the fixture stayed byte-identical.
- **Any lane that measures text must install the Keyed table per language**
  (`Program.SetTranslatorResolver(Program.ReadKeyedTable(language))`), or `Translate` passes keys through and the
  lane measures the literal key text - a measured red-for-the-wrong-reason.
- **A lane that counts DRAWN controls must draw the same frame its snapshot came from.** `DrawFrame` re-arranges
  at the viewport it is handed, so a census at another width counts a different layout (measured: one row read
  748px vs 524px, and a page with four bands reported "0 bands").
- **At the hit seam, a row's identity is DRAW ORDER, not geometry.** Every row control is handed its rect at its
  own group origin and drawn rects carry no window position, so a "first rect matching this shape" predicate let
  a press aimed at one row select another. Rely on manifest/draw order and prove the row by its PAYLOAD.
- **The engine does not hand the hit seam a control outside the drawn viewport** - a press aimed at a clipped
  row silently lands on a row above it, because the rect it does get is that other row's. Lanes that press every
  row must arrange a canvas tall enough.
- **Cross-space rect comparison is a trap**: an element inside a `Scroll` has its ARRANGED rect in the containing
  space while the rect handed to `UiNative` is in the scroll's local space. Translate both into one space first.
- **The recorder stores the PARAMETER THAT WAS WRITTEN, not the pixel that was seen.** `DrawBoxSolidColors` keeps
  RGBA, so a lane comparing RGB alone reads a raw token as if it were painted. Every colour lane therefore splits
  in two: the **written channel** asserts the token AND the alpha explicitly, and the **perceived channel** uses
  the composited value read from the widget's single source of truth, so no lane carries a second copy of the
  arithmetic. Real pixels are not directly observed here.
- **Two alpha guards are guards without their own red** (`a == 0.57`, the rail's opacity) because the minimal
  mutation also changes the product and needs its own byte-level restore; recorded as such, not dressed up.
- **Process rule earned the hard way: a commit requires an OBSERVED green, not an INVOKED check.** One red lane
  reached HEAD because the check and the commit were written into the same script. Coherent verified changes
  were committed separately; invoking a check without observing its completion did not establish a green result.

### Carrier and artifact discipline

- `pack-dev` builds the US payload `-c Dev --no-incremental` and produces a **folder, no archive** (a rehearsal
  is installed by dropping it in `Mods/`). **`build-dev` builds the US payload Dev and NEVER builds the
  carrier** - it resolves the carrier it was handed and forwards it as `FerriteLibArtifactPath`. Dev and
  Release output to `dist/build/<Configuration>`. `FerriteLibArtifactPath` selects the existing carrier
  input; the stager compares its hash with the compiler reference recorded in US. Commands and current
  behavior are authoritative in `docs/build-and-debug.md` and the scripts. Gate 6 asserts the SELECTED
  carrier is Release-CONFIGURED, not merely present, and the stager refuses a payload whose recorded
  compiler-reference hash differs from the selected DLL. The engine refuses a `dev` label over Release bytes.
- `scripts/read-assembly-stamp.ps1` reads `AssemblyConfigurationAttribute` in a CHILD process. An
  `Assembly.LoadFile` handle on a DLL copied or rebuilt moments later lives until process exit, which is
  fatal for a later rebuild in the same session; `MetadataReader` is absent from the Store PowerShell.
- **The carrier payload's configuration has ONE judge: `AssemblyConfigurationAttribute`**, never the version
  suffix - FL's `<VersionSuffix>dev</VersionSuffix>` is unconditional, so a correct Release carrier still reads
  `0.7.0-dev+<sha>` and a suffix-keyed gate would refuse a good payload.
- **Gate 6 reddens on any carrier commit, docs included**, since it compares the payload's identity against the
  carrier checkout HEAD. Never edit FL source to satisfy it: rebuild the payload and announce that HEAD moved.
  `verify-local`'s gate-6 retry hint is PROSE (task-7) precisely because a red gate is the frame that must not
  build - the 2026-09-22 incident rebuilt a frozen payload by pasting the old hint. A docs-only commit
  changes source HEAD without changing retained package bytes; a later build embeds the new source identity.
  An identity mismatch alone does not establish a gameplay regression or require rebuilding a retained test
  package. Read current US package identity from its own stamp and the PM paired manifest, never from HEAD.
- **A hash and an mtime answer different questions**: the hash says "same bytes", the mtime says "was the file
  written". A rebuild of identical content moves the second only, so a freeze notice quotes BOTH.
- **A live carrier identity is never pinned in a tracked file.** A SHA written here is stale the moment it lands.
  The current identity is what the latest FREEZE NOTICE states, as a hash + mtime pair; this file keeps history.
  The workflows pin the release TAG name (`v0.7.0-rc1`) and derive the commit, digest and DLL hash at run time
  (step outputs, step summary, release body) - the same rule, not an exception to it.

### Identity and enduring corrections (verified against source; do not re-derive)

- Repo `coahuilite/UniversalSqueaker`; packageId `coahuilite.universalsqueaker`; namespace / Def prefix / log
  prefix = `UniversalSqueaker` / `US_` / `usdiag`; licence **MPL-2.0** series-wide. **Public since 2026-09-07**
  with branch protection live (force-push off, deletion off, no required checks). Workshop display name and the
  licence action stay maintainer-gated.
- US is the local fork of Squeaky Ratkin (SR), created 2026-08-23 from SR branch `0.3.x` tip `b19d68a`. **SR
  owns Ratkin exclusively**: US ships no `SqueakyRatkin.*` types and no Ratkin audio/content/profiles. The 0.4
  co-existence policy is both mods enabled with no `incompatibleWith`.
- **Content-pack packageIds namespace under the AUDIO AUTHOR's lowercase id**
  (`saryaki.meowingkiiro.voices`), never `coahuilite.*`.
- Reflective HAR discovery is **not implemented**: `Catalog/SqueakXenotypeCatalog.cs` carries `TODO(HAR)`,
  its hint lists remain empty. Loaded canonical Xenotype facts are independent of audio-pack targets;
  the native resolver separately enforces Biotech, exact object identity/ambiguity and current-Race domain authorization.
- `CompProperties_Squeaker` carries only `actions` and `moodMods`. Older notes saying 17 kinds are wrong; the
  Registrar's `us/*` set is pinned by `UiSourceInvariantTests` and the script's own count is the authority.
- **`Vanilla` silence is unfinished content, not design**: no built-in fallback/baseline Def ships, so
  `BuildBuiltInSource()` is always empty. Never explain it away as a property of the mode.
- **uGUI / UIElements are NOT absent from the game** (`UnityEngine.UI.dll`, `UIModule`, `Unity.TextMeshPro`,
  `UIElementsModule` all ship in `Data/Managed`). The accurate constraint is that the game creates no Canvas and
  no EventSystem, and **IMGUI composites above every Canvas**, so uGUI is reachable but cannot go over the game's
  own UI except through a RenderTexture blit. The "no public access path" claims in
  `docs/archive/ui-componentization-evaluation-zh.md` and `docs/archive/ui-shared-library-design-zh.md` are wrong as written.
- The game's widget palette is `Verse.Widgets`' 18 Color fields with **no accent slot**, and vanilla chrome is
  `ButtonBGAtlas*` plus nine `AtlasUV_*` 9-slice rects, not flat fills. DarkGold matches the game's *content*
  palette, not its *widget* palette; never use "matches RimWorld's design language" to reject another consumer's
  theme. Related gap: `UiTheme` has one global `Border` and cannot express the game's per-surface pairing.
- `Verse.ModRequirement` = {packageId, alternativePackageIds, displayName} and `ModDependency` adds only download
  URLs, so **`modDependencies` cannot carry a version**: negotiation is mod code, reusing
  `RimWorld.VersionControl` and `ModMetaData.ModVersion`, **never `AssemblyInformationalVersion`** (it embeds the
  commit SHA). `Verse.ModAssemblyHandler` installs a global AssemblyResolve, so duplicate assembly names resolve
  by load order and the loser cannot tell without enumerating loaded assemblies.
- **Cross-mod assembly binding is proven in a running game**: `HintPath` + `<Private>False` is the settled
  design and the "second copy / `Private=true`" alternative is closed on evidence.
- **The library ships zero translation keys**; every player-visible fallback string comes from the consumer's own
  delegate.
- **Camera+ help mechanics** (from `Source/Settings.cs` at tag `v3.4.7.0`): the right panel is hover-driven with
  topic fallback (`hoveredHelpTitleKey ?? topic.LabelKey`), hover fields are cleared each `DoWindowContents`, so
  **no pin state exists**. Every row wires hover through `DrawControlHover`. Nav 160px, help column
  `min(220, max(190, w*0.25))`, panel non-scrolling. No `?` buttons and no tooltips.
- **Hash archaeology is CLOSED**: history was rewritten three times before the first push, so citations drift.
  Stop chasing hashes and never rewrite history for them. The 81 historical blobs carrying the unreleased sibling
  mod's name stay as-is.
- **`HANDOFF.md` is maintainer-local**, gitignored, never one of the three active memory files, and never gates a
  session.
- **Remix three-tier empty-layer rule.** `SelectRemixThree` folds the compressed `RollIndex(count)` over the
  NON-EMPTY members of `[xeno, race, builtin]` by decrementing — the rule `SelectRemixFour` already used. The
  superseded version re-mapped that index onto the FIXED three slots, so with an empty leading or middle slot the
  index named either an empty slot (silent result) or a playable but wrong layer, and with two playable layers and a
  leading or middle gap the built-in layer was unreachable. Zero/single-layer branches, one draw per selection, layer
  order, in-layer filtering and weighted draws, `HasPackFallback` and the three-/four-layer entry split are
  unchanged.
- **Corpus coverage boundary for that rule.** `Scenarios.cs` declares no `PackFallback`, so every Remix row of the
  golden corpus takes the three-tier path and the corpus does guard the leading-empty shape (`xeno` empty, exactly
  two playable layers). The middle-empty shape (`race` empty) and the four-tier path have no corpus rows and are
  guarded only by `tools/UniversalSqueakerKernelTests/RemixEmptyTierRegression.cs`, mounted in `UnitTests.RunAll`
  right after `SelectRemix` and driving the public `Select` alone. Equal-weight folding over the playable layers is
  the Remix contract, not an open product question.

### UI engineering rules (durable)

- **Cutover facts**: the legacy chain is deleted, `UiKitFonts` is the only `UiFont`->`GameFont` mapping, and the
  settings window and diagnostics panel draw through `UiTheme`/`UiThemeDraw` only. Whole-page fallback is the
  terminal `pageUnavailable` notice, and since FL 0.3.0 P2 that machine plus all window chrome are
  `UiWindowHost`'s. Do not "restore for parity" the caller-less deletions. The only surviving secondary surface
  is the ~20-line pure-Verse camera readout in the overlay patch.
- **Substring ban**: no type under `Source/UniversalSqueaker/UI/**` may contain `UiText`, `UiPanel`, `Palette`,
  `SurfaceFrame`, `UiValueStore` or `UiInteract`; the gate scans exactly these six, which is why `UsTheme.cs`
  lives at the namespace root. net472 has no runtime `string.Contains(string, StringComparison)` and no
  `[NotNullWhen]`; `"Key".Translate(args)` binds `Verse.TranslatorFormattedStringExtensions`, so stubs must carry
  that type.
- **Text fit**: "long Chinese clips" is measurement-false (6 of 152 keys were wider in Chinese, by half a unit; a
  CJK glyph costs one em, Latin averages half). The real causes were hardcoded prose and sub-line bands.
  `ITextMetrics` = `MeasureText` (wrapped height) + `MeasureWidth` (single line), and the audit hooks the single
  `UiThemeDraw.Label` outlet, dedupes per element+text and caps at 48 findings. **Its default axis is height;
  width is opt-in `singleLine` only**, because Verse wraps into the rect. Every band must measure or use a
  calibrated line height, and its string must resolve through ONE path shared by Measure and Draw.
- **Metrics harness**: layout and audit share ONE wrap-aware `ITextMetrics` instance. Stub one-line heights are
  calibrated from in-game `ui.text.overflow` need values (tiny 18.0, small 21.33333, medium 30.0); a constant
  stub turns every height assertion into theatre. Real glyph advance exists only in game.
- **Popup**: `UiPopup` is the single owner of popup geometry/input (below/flip/pin/clamp + `SetPopupRect`), and
  both the manifest widget and the US composite delegate to it. Inside a scroll container the event pointer is
  group-space while published rects are window-space - translate through the caller's own `ctx`. Stub input
  harnesses must pump real event passes with hot-control capture and group-origin-relative pointers; faked
  hit-testing cannot express click theft at all.
- **Cache clock**: any cache whose contents feed layout must expire on the session `ContentRevision`, never a
  wall/Unity frame clock - two clocks guarantee a one-bump staleness window.
- **Localization contract**: manifests carry `TitleKey` only; every player-visible string resolves through Keyed;
  machine tokens (binding names, persisted filter/tab tokens, `SqueakActionScope`, element ids) are never
  translated; Def dropdowns display the Def's own `LabelCap` while writes stay machine tokens. The gate asserts
  key-set parity, non-empty values, `{n}` placeholder multiset equality and referenced-key existence, **and its
  regex alphabet must cover multi-segment keys** (the original pattern left 72% of shipped keys unguarded).
  Derived/concatenated keys are prohibited. The fmt=2 registry has 10 events incl. DevOnly `ui.text.overflow`.
- **Chinese term** (ruling 2026-09-04): xenotype = **异种**, never 异型/异形.
- **UI boundary containment (gate 14)**: raw renderer calls (`GUI`, `Event.current`, `Mouse.IsOver`, `Widgets.*`,
  `GUIUtility`) are confined to a **1-file whitelist** (the frozen camera-indicator patch). Hover reads
  `UiNative.IsMouseOver`, close affordances read `UiNative.Button`, chrome is the library's, and a raw
  `Mouse.IsOver` anywhere fails it. An undeclared hit, a vanished exemption file or a nonzero hover count fails
  it, and the gate self-tests its scanner before trusting a green. It is the consumer half of FerriteLib's
  containment gate, so the two whitelists must agree entry by entry. The canary stays the settings window.
- **Packaging**: `AssemblyInformationalVersion` embeds the full commit SHA, so **every commit - docs included -
  changes `1.6/Assemblies/*.dll` bytes**: never claim "no shipped-byte change" for a rebuilt package and never
  swap a maintainer's in-flight test build. One staging engine serves both channels; the channel is **measured,
  not declared**. `US_STEAM` is a code axis with **no build axis** - do not debug the dead branch.
- **US -> FL request classification (binding policy)**: classify BEFORE asking and write it down. **(A) US misuse
  / US's own job** - US relied on incidental behaviour FL never contracted, or the need is satisfiable with US's
  own kinds: fix here, file NO request. **(B) a genuine FL gap** - and it must be a GENERAL capability (neutral,
  symmetric with an existing general property, useful to a non-US consumer), with that generality argument
  stated. The single findings ledger is the FL issues file under the workspace's team-mode directory - reference
  it, never copy it into this repo.
- **Responsive vocabulary is already in the carrier US builds against**: `Width="Auto"` resolves to a measured
  text-natural column, and a container may declare `Breakpoint` with `Narrow`/`Cols`/`NarrowCols`/`NarrowHidden`;
  a narrow-state attribute with no governing `Breakpoint` is refused at creation. **Row `Width="Auto"` semantics
  CHANGED at FL 0.7**: the 0.6-era "collapses to 1px" reading is SUPERSEDED - that child now takes a share of
  the leftover. The supported replacement for shape-changing is **two mutually exclusive presentations +
  `VisibleKey`**, one child per shape; a narrow-only *child* has no single-attribute form in 0.7. Two traps: an
  unresolvable `VisibleKey` stays **VISIBLE** (fail-soft), so key-name drift shows both presentations at once;
  and a read-only `VisibleKey` announces no revision, so whatever flips it must move the content revision itself.
- **The engine registers declared keys only** (`Bind`/`ActionBind`/`OptionsBind`/`Tab`/`VisibleKey`/`Items`); it
  does not track a composite widget's internal C# getters, so a notification must be mapped onto the owning
  element's Id.
- **Write keys are registered centrally since 2026-09-24.** `UI/Kernel/UsWriteBindings.cs` is the funnel every
  SETTINGS-PAGE write registration goes through; the kernel-host lane enumerates that registry instead of a
  hand-list, and `UiSourceInvariantTests.VerifyWriteBindingsGoThroughTheRegistry` reddens on a raw
  `.BindValue`/`.BindAction`/`.BindCommand` under `UI/` outside the funnel and its one named exemption. Recorded
  brittleness: the guard counts TEXT occurrences, so a comment carrying one of those names would count too.
- **Legacy flat scopes set a surface's BORDER token equal to its FILL to hide the box** (the
  vocabulary has no `Border=none`; `UiThemeDraw.Surface` paints a 1px frame in the border colour). Current V1
  Section scopes instead use an explicitly transparent `PanelBorder`, preserving inherited Panel re-tints. **Durable
  pitfall: the engine resolves an element's `Scheme` against the DOCUMENT the Host was built with - the
  manifest's own `<Styles>` section - while `UsTheme.SchemeXml` is the in-code palette applied to the theme
  INSTANCE.** A scheme declared only in `UsTheme` is never resolved and the scope silently keeps the page's
  bordered values; the resolver records "unknown scheme" and falls back, while an unknown TOKEN is refused. So a
  new scheme goes in `Layout.Schema2.xml`'s `<Styles>` and declares **only the tokens it overrides**.
- **When you want the accent, NAME the accent.** `UiTheme.SelectedSurface` is `(Selected, SelectedBorder ??
  AccentGold)` and `SelectedBorder` IS assignable from a style document, so the flat scope setting it EQUAL to
  `Selected` **aliases the `?? AccentGold` fallback away** - inside scoped cards `SelectedSurface.Border` reads
  the selection fill colour. `UiThemeDraw.AccentRail`'s own fallback is `color ?? theme.AccentGold`, never
  `SelectedSurface`, so calling it with no colour is safe; a consumer that wants the accent passes
  `theme.AccentGold` or omits the argument. **The trap is the CALL CONVENTION, not the helper.**
- **A control that must be VISIBLE on a flat plane cannot take its material from the role of the plane it sits
  on.** The first square-toggle cut resolved the track through the role table and the OFF track's fill AND edge
  both equalled the plane behind it (`#191612` on `#191612`), so the control vanished. The material belongs to
  the control.
- **A re-tint can resurrect outlines in legacy equal-fill scopes** if their border tokens do not follow the
  fill. Palette guards retain those pairs and the boxed page control; V1 Section edges have their own transparent
  border assertion. The colour lane also measures contrast for the four inks against their surfaces.
- **Invalidation/notification**: a structural change is not a notification - rebuild the filtered list, the item
  bindings and the adapter mapping BEFORE announcing, or the UI hears about the new list while the old set is
  still held.
- **Repeated-rework root cause**: "nothing enforces that narrow widths keep controls reachable" - which is why
  the same defect reappeared once before a geometry assertion existed. **Process cause**: completion repeatedly
  declared faster than review could match, and no gate covered real-resolution, Chinese-text or real-catalog
  behaviour.

### Settings page: window policy, frame and manifest shape

- `WindowChromeLayout.SettingsWindowWidth` owns the single window width; height is width * 3/4.
  The minimum supported 1024x768 screen gives an 800x600 window and a 760x524 page box. Help changes
  neither the window width nor its position. Larger examples: 1920x1080 -> 960x720; 2560x1440 -> 1280x960.
- The Schema=2 page stacks header, flexible body row, conditional `help-scroll` (Height 140), and footer.
  The body has a scrollable 200px navigation column and `content-scroll`; help and body scroll independently.
  The footer Row contains status/build identity and the single help switch. At the minimum page box,
  the content viewport stays 524px wide; opening help reduces its height from 404px to 256px.
- Help is ephemeral per-window state, gated by `VisibleKey="help-open"` with a revision bump per toggle.
  Hiding keeps the node, selected topic and scroll positions; removing a definition releases its node.
  Reopening a fresh window starts closed. There is no window resize or page-width feed for help.
- The move retains machine identifiers: `help-scroll`, `toggle-help-drawer`, `US.Help.Drawer.Toggle`
  (including `.Hint`), `US.Help.PageTitle.HelpDrawer.*`, and `us/page-title/help-drawer`.
  Side-column/narrow-band presentations and their derived visibility keys are retired.
- BH1 contract and scoped evidence: `../modding_documents/relay_mod/BH1-BOTTOM-HELP-CONTRACT-20261005.md`
  and `../modding_documents/relay_mod/evidence/bh1-bottom-help-20261005/pm-result.json`.
  Footer placement has a fresh faithful-revert proof; remaining BH1 measurements/input checks are guards.
  Text metrics and game facts are stubbed. Synthetic 800x600 screens and 480/320px page probes are stress
  inputs, not supported-screen acceptance. Real fonts, wheel routing and bottom-panel comfort need playtest.
- Packs' enable card starts 2.90 current viewports below the fold with help open; the original two-screen
  guard fails there. A Host guard scrolls near-tail pack row 29 through the session seam and clicks its
  visible switch, reading the target typed write. This covers neither the last row nor native wheel input.
- **US uses mixed declarative and composite rows**: the manifest owns containers, workspaces (`Tab`),
  breakpoints and many Overview/Timing controls; richer custom widgets still own some row compositions.
  Remaining row-level dissolution is US's backlog, not a general carrier limit; the genuine remaining FL gap
  is **hierarchy x inline composition**.
- **Packs tab (V2)**: the reading order is filter -> race browse -> xenotype browse -> current-domain pack
  enable, and all four bands share ONE card rhythm (Padding 12 / Gap 6 / header 26); the filter band is a
  `Section` + `us/section-header` wrapping the now-`TitleHidden` `us/filter-bar` composite. The two states are
  deliberately different channels: BROWSE selection is `us/selection-surface` (fill + 3px rail; since
  SA1.7 also an opt-in `Hover="true"` plate on the navigation's own ladder - draw-only, never a hit), the row's
  `select-domain` payload is its business key and reaches page state only), PACK ENABLE is the item-local
  `input/checkbox Appearance="switch" Bind/SelectedKey="enabled"` at the shipped 36x30 band (24px clamped the
  34x18 track and cut the knob throw), and the enable band names its scope through the read-only
  `checklist-scope` line. A browse write cannot reach an enable value or vice versa (asserted on increments
  through the real boundary). **Disclosed change**: the filter band lost its help-FOCUS border
  (`UsSectionWidgetBase.DrawHelpFocusBorder`) now that it is a Section + header (no other Packs band had one),
  so the tab is uniform - a PM/acceptance call, deliberately not reintroduced.
- **Tuning tab (V3)**: one `us/scope-tree` card whose areas read layer/domain -> action scope
  (SA1.2: `PlayerTriggered`/`SystemOrEvent` groups, SR's fixed semantic membership, NOT derived from
  `SupportedScopes`; `ActionScopeRules` owns the table + per-action scope captions) -> mood. The mood area is gated on the mood rows ALONE in both Measure and Draw
  (the pre-V3 `scopeRows.Count > 0` vs `anyScopeDrawn` split was two predicates for one decision). The
  inherited-scope hint is not width-gated: one pure row-layout function shared by Measure and Draw keeps it
  inline while the action name keeps a floor, own-line otherwise, never hidden. Mood provenance is PER-FACTOR
  from the authoritative fold (`bestPitchLayer`/`bestVolumeLayer`/`bestJitterLayer`, -1 = no supplier ->
  default), and `MoodTuningRecord.sourcePresetDefName` is a RESET-TARGET ANCHOR, never provenance (Clear
  deliberately keeps it) - it may be drawn ONLY as an explicitly labelled reset target and only while that
  target is Ready. Additive key `US.Tuning.Source.Default`; the action-side `Auto` word is not reused on the
  mood side.
- **Remaining pages (V4):** Presets uses the manifest's local Tiny font scheme so composed row paint and measure
  agree; its read-only baseline note distinguishes Def data from current Tuning values. Distance captions
  describe the existing camera-height scale, without invented physical units. Footer visibility is transient
  save status OR pending edits, and the full build identity stays readable in lower ink emphasis. The
  footer band carries `Padding="6"` (SA1.4): the help switch clears the band's right edge by the declared
  padding; the band rect itself is unchanged, only its children inset.

- **SA1 appearance adoption:** composite dropdowns use the shared `UiThemeDraw.SelectorField`
  without a help slot; `SwitchThumbOff=#8a857a` leaves important label ink independent; geometry
  outlines work without capture. Command buttons use a visible state scheme, and selection rows
  reserve a real gutter for the rail. Remix has one two-step flow per settings window, with equal-height
  gated body scrolls and swapped buttons; only the final deliberate choice writes the original typed
  mode closure. Navigation/footer inset is authored. Source checks cover the production dialog shell
  and resolved EN/ZH text with synthetic metrics; real fonts, appearance and native keyboard behavior
  remain human acceptance. DX1 diagnostics and Packs D4 later landed in the 2026-10-07 checkpoint;
  they are no longer undelivered. Open pack-page work is the later filter/card revision, not D4 delivery.
- **Report button feedback (RPT1, landed)**: the report outcome is a READ-ONLY sentence printed immediately below
  the Report button, in the existing Keyed mechanism (additive entries in both tables). It is derived from the
  carrier's own facts: refused-at-request-time names the real reason (capture off / no instrument / no scope),
  an accepted request says it is waiting, and only a pass the window actually consumed turns it into "written"
  with that pass number - success can never be produced by the click. The window advances the shared content
  revision on a produced report so the band re-measures; nothing else about report collection changed.
- **Empty xenotype tuning target (XG1, landed)**: a non-Global tuning layer must HAVE an identity before any
  tuning write - `MoodLayerHasIdentity` is shared by both mood writers and the preset reset, and layer 0
  (Global) stays valid. When the xenotype layer has no target, the card states the reason and its action/value/
  reset controls become INERT (static disabled bands; no dropdown, number, stepper or reset atom is even
  called), while the layer segment stays live as the way out. The target-catalog definition, the persisted
  domain and the valid-domain path are unchanged. The current checkpoint redesigns the tuning layout;
  this identity guard still applies, while unrelated composite splitting remains deferred.
- **Style is half-file-driven; US sits at the coarsest level it chose.** FL's machinery is real (one parser, the
  manifest's embedded `<Styles>` section, 26 colour tokens + 5 density metrics + font, nearest-first
  `Scheme`/`Density`, resolve-before-Measure riding `LayoutRevision`, fail-soft drops recorded to the fit
  audit). US uses declared density and local surface-token overrides while the complete baseline palette stays
  in the `UsTheme.cs` C# factory: deliberate and partial, not a carrier gap. A future "raise style granularity"
  ask must name which rung.

### Cross-repo state (US <-> FL)

- **Dispositions**: authority order is code > FL `MEMORY.md` > the team-mode disposition file. The single
  findings ledger is the FL issues file under the workspace's team-mode directory - reference it, never copy it.
  Per-item (A)/(B) buckets and the open Batch 2 surface live in `TODO.md`.
- **FL's delivery order**: commit everything -> gates -> forced Release rebuild -> delete the Dev-leftover PDB ->
  report identity; `-PackDev` is never the last step.
- **Provenance must be COMMITTED before FL may cite it** (the citation form is `owner/repo@sha:path:line`).
  Corollary: commit the doc that is the provenance of an FL ask before filing the ask.
- **WAVE-1's five gaps G1-G5 are ALL closed on the same carrier** (element-level `HelpKey`, `input/button`
  `PayloadKey`, `Chrome="none"` + `Height="Auto"`, `mode-row` `TitleKey1..8` + per-option hover help, banner
  roles). Durable consequence: "layers stay composite because G2 is a proven gap" no longer holds - the
  remaining blocker there is hierarchy x inline composition.
- **Runtime mode**: FL stays in its `0.7.x` **development** state (no line or minor move), and local testing uses
  **Dev packages only**, never `pack-release` / `pack-steam` locally. The 2026-09-24 "remote is off-site backup
  only - no tag and no release" reading is **SUPERSEDED by the 2026-10-09 publication decision**: the line's
  first publication is the `v0.7.0-rc1` **GitHub Pre-release** (never stable/latest), built and uploaded by FL's
  release workflow, and US CI consumes that release asset (next bullet). An acceptance claim still rests on the
  paired Dev folder, not on a published artifact by itself.
- **Carrier pin `[0.7.0, 0.8.0)`** (`Source/UniversalSqueaker/Mod.cs`). **The carrier is identified by COMMIT**
  (`AssemblyInformationalVersion`, which gate 6 compares against the carrier checkout HEAD), **never by `Api`**:
  during the coordination phase FL could add surface inside `0.7.x` with no minor bump; that temporary exemption
  ends with FL's first publication (`v0.7.0-rc1`, 2026-10-09 decision), after which an addition moves the minor
  again - commit identification stays the method either way. US compiles against the
  sibling payload by relative `HintPath` with `Private=false`, ships no copy, and declares the dependency in
  `About/About.xml`. The kernel-host lane reads the pin **out of `Mod.cs`** rather than repeating it.

### Release state and version scope

- **Current release: `v0.4.0-rc1` on both repositories, prerelease; `/releases/latest` 404ing is the CORRECT
  state in an rc-only window.** A bad rc is fixed by deleting the release AND the tag and re-cutting the SAME rc
  number from a fixed head. The asset name is exactly `<Mod>-<tag>.zip`, the zip roots at a top-level `<Mod>/`,
  and the identity axes freeze at the base during an rc window with `main` returning to a dev suffix only at a
  deliberate stable cut.
- **Release identity is set in the repo, never injected**: US's csproj pins `<Version>` explicitly, so
  `-p:VersionSuffix=` does NOT clear `-dev`. Three assertions lock the axes: check-pack-readiness
  `-RequireReleaseMetadata`, release.yml (tag shape + tag == csproj == modVersion + ancestry), and the harness
  gate reading the carrier `Api` **from the loaded DLL** - never by parsing the sibling source tree, whose commit
  is whatever the local session left there.
- **CI dependency chain = pinned-tag checkout + verified release-asset carrier (2026-10-09).**
  `actions/checkout` resolves `path` INSIDE `GITHUB_WORKSPACE`, so the workflows check the carrier SOURCE out to
  `ci-ferritelib/` at the release tag and stage the whole tree (minus `.git`) to the sibling path for the
  source-support reads (licence gate 10, stub-coverage scanner gate 15). The compile payload is NEVER built in
  CI: `scripts/acquire-ferritelib-carrier.ps1` acquires the exact `FerriteLib-<tag>.zip` release asset (explicit
  repo+tag; `latest` refused), checks the release flags, the asset API `digest` when present, the closed 5-file
  payload set, `version.txt` and the DLL's embedded commit/configuration, asserts the commit equals the pinned
  checkout HEAD, and stages that one DLL. Gate 6 then compares the same two independently produced facts. The
  Runner SDK is pinned so CI equals the evidence baseline; `verify-local`'s harness gates run `--no-restore`, so
  any workflow must restore EVERY csproj first.
- **Privacy review before an authorized push:** `privacy-audit.ps1 -FullHistory` covers all reachable
  refs. `-PrePush` adds release-oriented clean-tree/main/tag reporting and is not required for a normal
  version-branch push. First-upload durable decisions from 2026-09-06 (CI sibling staging, release-axis
  locks, push order) remain in this section and in `OBLIVIONIS.md` "First cloud upload: durable decisions".
- **Prior push lessons (moved from AGENTS on 2026-10-08).** A placeholder identity in early commits
  required pre-upload correction. The all-reachable scan includes local branches and tags, so a clean
  tip or an added backup tag did not remove old findings; external bundles preserved recovery without
  adding Git refs. Earlier cleanup rewrote unpublished commits with metadata/tree checks, and changed
  SHAs required renewed downstream artifact identities. A sibling round's stale completed
  branches/worktrees also kept history reachable. Those incidents explain checking actual refs and
  inputs; they do not ban authorized history repair or require deleting this repository's current
  branches automatically.
- **Product axis `0.5.x`; carrier pin `[0.7.0, 0.8.0)`.** `<Version>` moves only by maintainer ruling, and
  `main` moves only when an rc or stable is cut.
- **0.5.x scope**: item A = file-driven **invocation** + hot reload (editing a layout or style file and
  REOPENING the window shows the change; **adding/removing/changing widget KINDS is explicitly out of scope**
  because kinds are compiled C#). Item B = appearance file-driven + tier-2 granularity. Item C = structural
  migration. A proposal that touches source is a 0.5.x item unless the maintainer unlocks it in that same
  instruction.
- **Eat-granularity port (LANDED)**: two-level controls - parent "Eat only during real nutrition" and child
  "include drugs" - in Overview `us/basic-tuning`. Defaults `false/false` are a **compatibility policy**:
  parent-off = WholeJob is never re-litigated. Add-only Scribe at `settingsSchemaVersion` 5; pure rule in
  `Pure/SqueakEatOccurrence.cs`. The manual in-game matrix remains the maintainer's and is NOT claimed.
- **MeowingKiiro** is the first skill-conformant production pack (`dist/voicepacks/MeowingKiiro/`,
  `saryaki.meowingkiiro.voices`, scope Race -> `Kiiro_Race`, 15 actions / 53 clips; audio licence CONFIRMED).
  Static checks green; in-game verification open.

### Pointers (authoritative sources; read these, not this file)

- Mod structure: `docs/mod-structure-reference-zh.md`. Release flow: `docs/release-runbook-zh.md`.
- Scripts: `verify-local.ps1` (**16 [run] gates** - the harness-stub-coverage gate joined; `[setup]` lines are not gates; numbering is append-only and the script's own `Invoke-Check` count
  is the authority - gate 14 is the UI boundary audit, gate 15 is harness stub coverage with the exemption
  ledger; the library gates and the neutrality guard live in the sibling FL repo), `build-dev.ps1`,
  `pack-dev.ps1`, `stage-package.ps1`, `check-pack-readiness.ps1`, `privacy-audit.ps1`, `ui-boundary-audit.ps1`,
  `read-assembly-stamp.ps1`. CI: `.github/workflows/ci.yml` + `release.yml`.
- Harnesses: `tools/UniversalSqueakerKernelTests/` (links `Kernel/` + `Pure/`, replays the committed 0.1.0
  golden corpus), `tools/UniversalSqueakerKernelHostTests/`, `tools/UniversalSqueakerUiLogicTests/`,
  `tools/UniversalSqueakerConfigCopyTests/`, `tools/UniversalSqueakerLogTests/`.
- Kernel compile set (zero-Verse): `Source/UniversalSqueaker/Kernel/`; pure funnel logic (also zero-Verse):
  `Source/UniversalSqueaker/Pure/`.
- UI design and slice ladder: `docs/archive/ui-redesign-0.7-zh.md` (section 0 carrier re-verification, section 2 frame
  XML, section 5 migration pricing, section 6 slices). Migration plan: `docs/archive/us-ui-migration-plan-zh.md`.
  Historical conflict only: `OBLIVIONIS.md`.
- Consumer-side contract pages: `docs/archive/r12-us-theme-contract-zh.md`, `docs/archive/r4a-action-scope-typed-choice-prep.md`,
  `docs/archive/r4b-preset-subtree-row-composition.md`.

### Archived history (pointer)

- Earlier verbatim compactions and the latest substantive summaries live in `OBLIVIONIS.md`; exact removed
  prose remains in Git history. The archive covers the pre-distill text of MEMORY and TODO, the
  session checkpoints 2026-08-24 -> 2026-09-10, the FL 0.3.0 migration round, the diagnostics round-9 audit, the
  US -> FL 0.4 migration and its append-only evidence, the pre-cutover architecture audit, the finished S3/S4/S6
  slice narratives, the superseded "Handover - start here" and "Current state (2026-09-21)" blocks, the task-32
  selection narrative and the gate-count history - together with the
  fact that `Palette` / `UiText` / `UiPanel` /
  `SurfaceFrame` / `UiInteract` / `UiValueStore` / `UiGuard` / `VoicePacksLayout` / the Schema=1 `Layout.xml` and
  no longer exist. **The archive was extended on 2026-10-09**: the interaction round's commit chain,
  review-1 defect narratives, candidate-staging facts, the BH1 retained-package identity and the
  accepted-playtest enumeration moved into its `Memory compaction 2026-10-09` section; the HM1-removed
  prose (the pre-compaction V1/B3/DIAG-FIX/R4/R3/V2-V4/RPT1/XG1 narrative) remains in Git history only.
- **2026-10-02 product checkpoint identities**: FL `b31e2c3` / US `33a0aad` / Demo `d972dbc` - all three trees
  clean when packaged; a later docs-only commit moves HEAD without rebuilding it, so read a package's identity
  from its own stamp.
- **Superseded working authorization (pre-handoff)**: after B3 the user authorized continued UI development
  reusing the then-current DSH leader and independent runtime reviewer, adding an FL implementer only for a
  demonstrated shared-library gap; **superseded by the 2026-10-04 HM1 handoff** (development moves to a new
  Harness), so it assigns no roles now and binds no future round.
- The docs sweep still carries the OLD Gate-U constraint ("fallback must be retained / no clean cutover") in
  `docs/archive/uikit-rebuild/**`; the old-UI removal is executed and supersedes it.
- `dist/ui-evidence/**` and the per-revision matrices are cold artifacts; the reviews live in `docs/archive/review/**`.

