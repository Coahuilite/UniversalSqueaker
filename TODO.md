# TODO

[0.7 development](docs/openspec/changes/us06-unified-subject-and-embedded/proposal.md) uses the split Kernel and Contracts.V07. Start with the [affected checks](docs/build-and-debug.md#select-the-checks-affected-by-a-local-change). The [0.6 baseline](docs/specification.md) and its FL release evidence stay on their original line.

## Now: native objects and pack assignment

Target native **RimWorld 1.7.5028 rev893 / net10.0**. RW1.6 is no longer an acceptance target for this 0.7 delivery.

### Settings work on 0.7.x

The [current local candidate](docs/development/specification/kernel-evolution.md#新配对的读数和连续拖动) is US `97890e9` with Icespar `0.3.0+fa0ecee2`. The [two windows](docs/development/specification/implementation.md#设置从哪打开由谁保存) share the settings owner. Load `coahuilite.icespar` before US or omit it from the same player setup. Rebuild the optional adapter when the provider build changes.

- [ ] **Keep [adoption on hold](docs/development/specification/changes.md#什么时候走规格合入).** All three attempts are spent. The [independent source review](docs/development/specification/kernel-evolution.md#独立观察覆盖了什么) covered `94c7dcd`, not the repairs. Do not repeat the same review. A fresh observation needs authorization, a single frozen pair and verified isolation. Include actual gestures, what changed on screen and what reached disk. Cover assignment, removal, filtering, mute, interrupted edits, consecutive drags and resize. Leave merge and post-merge privacy review pending.

- [x] **Separate mute from off.** On the [paired menu](docs/development/specification/kernel-evolution.md#新配对的读数和连续拖动), a muted Steel action kept its assignment. Restoring inheritance in the native window returned the Icespar mixer to 1×. Setting a very low global volume to zero now writes zero; disabling US remains a separate switch.
- [x] **Keep a drag through save banner expiry.** At the same 36-frame interval, [releasing at zero](docs/development/specification/kernel-evolution.md#为什么拖到零却没静音) left 50% on `f1b3b63` and saved zero on `18de8fd`.
- [x] **Check the slider thumb at both ends and the midpoint.** On `fa0ecee2` the [round thumb](docs/development/specification/kernel-evolution.md#新配对的读数和连续拖动) lines up with all three long ticks. Reopening through Options kept 100% and the Steel assignment.

- [x] **Recover a missing assignment.** [Ratkin](docs/development/specification/kernel-evolution.md#缺失分配和最后一次输入) kept its usable alternative in object view. Pack view showed only the hit. Confirming one removal left the other saved choices intact. Assigning the replacement required a separate click. Missing definitions alone did not authorize removal.
- [x] **Keep context through tuning.** [Both windows](docs/development/specification/kernel-evolution.md#主种族和跨包异种) grouped the 11 OA entries, the NewRatkinPlus entry, both Kiiro extensions, the Nivarian group and Human with Baseliner and Starjack. Search by child or source preserved the mixer. Clearing text kept the explicit filters and restored manual disclosure. On `f784ef1` the left list returned to Steel at the previous offset. Existing fallback tables and creation choices have separate lists.
- [x] **Check the last edit and the full writer.** [In isolation](docs/development/specification/kernel-evolution.md#icespar-03-的关窗和列表), `a50f77f` refused the same v1 file that `a6059ea` saved and read after restart. Both windows retained an unknown attribute on explicit discard. On [`50eb75c`](docs/development/specification/kernel-evolution.md#esc-取消的是哪一步), closing saved a fresh valid entry. A rejected field stayed open even after correction until Apply or Cancel. Escape cancelled a new edit without losing the earlier failed write. Retry saved 3.125×.
- [x] **Use the new window controls.** Verified movement, resize, reopen, bounds reset, presets, variable row heights and continuous scrolling. The [Steel round trip](docs/development/specification/kernel-evolution.md#紧凑行和选中回执) tied dispatch to assignment. In the [repair checks](docs/development/specification/kernel-evolution.md#连续拖动和窄窗编辑), narrowing the window kept the exact volume field visible. Both the named logging scale and the continuous volume rail committed consecutive drags without a separate move on `50eb75c`. In earlier failures the first move passed through and no new request reached US.
- [x] **Return from an event and restore one fallback.** [Find packs](docs/development/specification/kernel-evolution.md#连续拖动和窄窗编辑) on a recorded Ratkin selection returned its assigned pack and 12 xenotypes. Removing the packless filter restored all 13 results. A separate confirmation restored an explicitly silenced Ratkin Call without changing assignments or volume.

### Earlier candidate evidence

- [x] **Use the same instance session for all targets.** Pawn specializes Thing. [Other Things and WorldObjects](docs/development/specification/implementation.md#从选中到声音位置) accept selection and declared notifications. The real instance owns the cooldown, even when a holder supplies the map location. Two separate local packs target Steel and Settlement.
- [x] **Put assignments first.** One player package contains the [native and Icespar pages](docs/development/specification/implementation.md#设置从哪打开由谁保存). Both use the same session. The optional adapter stays outside Assemblies; the library is a separate install.
- [x] **Use the complete page in game.** On [`06a3d08`](docs/development/specification/kernel-evolution.md#首屏分配和真实选中), both the main menu and in-game options reached the Icespar page. Verified assignment, the assigned-only filter, grouping, close and reopen, action inheritance, isolated file readback and diagnostic details.
- [x] **Follow the assigned packs to the selector.** In that Quick Test the same Steel stack dispatched, made no request when unassigned, and dispatched again after reassignment. Two selected Settlements dispatched their own WorldObject pack. The run was muted.
- [x] **Manage packs without the provider.** [Native Watch](docs/development/specification/kernel-evolution.md#不装-icespar-的原版窗口) on `73dbfea` covered English and Simplified Chinese, the empty catalog, assignment and cancellation, reopen, output controls, action inheritance and finding a pack from a failed selection. The same Steel stack then dispatched. The two-shortcut recovery via Mod Settings remains at `b33b102`.
- [x] **Read assignments and tuning at a glance.** The [Icespar console](docs/development/specification/kernel-evolution.md#icespar-工作台) on `909d149` showed distinct assignment states, inline pack details and effective values. Changing assignment changed dispatch for the same Steel stack. On `e8fd2dd`, checked the localized numeric editors and reopened the assigned pack from the main menu.
- [x] **Compare without switching targets.** On `991f9d7` with [Icespar UI 0.2.0](docs/development/specification/kernel-evolution.md#icespar-双栏调音), inspecting Settlement and filtering out Steel kept the mixer on Steel. Cancelling the reset kept both assignments and the 0.8× override. The muted run also matched Steel and Settlement dispatch, then removal and reassignment on the same Steel stack.
- [x] **Distinguish races from xenotypes.** On [`33798d9` with all five DLCs and six HAR races](docs/development/specification/kernel-evolution.md#六族与原版异种), all six race definitions and Core Human loaded. Icespar showed Human and Baseliner separately. Browsing did not assign a pack or move the mixer. The game exited normally, but the run failed on seven health and rendering errors.
- [x] **Show definitions without packs immediately.** At 1280 × 800 both windows put newly revealed definitions above the four pack rows. [Directory checks](docs/development/specification/kernel-evolution.md#图标和实际搜索) on `4bc9977` and `a19dff5` covered the six races, Human, Baseliner, Starjack, searches by name, Def and source, and distinct race and xenotype icons from the same mod. Typing, clearing and filtering kept the mixer target. Shift-click opened the native window with the same assignment. Steel dispatched in Quick Test.

### In-game checks still open

- [ ] **Separate missed input from save feedback.** The [expiry repair](docs/development/specification/kernel-evolution.md#为什么拖到零却没静音) covers continuous presentation. If a first move passes through after a gap in presentation on one fixed pair, compare the last receipt, input, request and file. A long pause alone did not produce that condition.

- [ ] **Check interrupted editing.** A Shift reopen is not a transfer from a live modal. On the next authorized run with a real second entry, check the [draft](docs/development/specification/implementation.md#关窗前还有哪些修改) and its exact target across transfer. Check discard alongside a different caller's pending edit. Distinguish a reported provider content failure from an unavailable host on the world map.
- [ ] **Check deep search return and translated choices.** The isolated keyboard and wheel modes cannot run together. Clearing a query after scrolling deep in the same list remains unobserved. The logging labels now bind per window; reopening after a live language switch remains unverified.
- [ ] **Check other object lifetimes.** Follow a held item across carrier changes, then confirm departure and sustained release. Keep this separate from the selection and dispatch checks.

## Pawn baseline before the host change

- [x] **Prepare the native candidate and two independent packs.** The [RW1.7 package](docs/development/specification/kernel-evolution.md#07-的声音包) parsed both [declarations](docs/voice-packs-zh.md#给人类角色加一声选中回应), targeting `Ratkin` and `Kiiro_Race`. Each covers the [fifteen official actions](docs/examples/OfficialFifteen.xml) with its own SoundDefs and clips. Keep both packs outside Git and the US distribution.
- [x] **Use the 1.7 engine.** The split [Waylith adapter](docs/development/specification/implementation.md#17-的时钟和发声由谁负责) reads the engine clock, loaded sounds and live voices. Keep the game's OneShot and Sustainer owners.
- [x] **Start the native Kernel.** RwHarness loaded Harmony, Core and US `6734440` on the target above with Dev mode off. The loaded Core and Kernel matched the packaged modules. This run had no race or voice mods.
- [x] **Load both packs in RwHarness.** The [nine-mod run](docs/development/specification/kernel-evolution.md#07-的声音包) reached the main menu with both races, their US components, both voice packs and both Select SoundDefs. Treat third-party version and folder warnings as advisory. Keep the original inputs and report external errors separately unless they prevent the action under test. US itself must load the 1.7 payload.
- [x] **Trace real selections to the right pack.** On `6734440`, the [Quick Test run](docs/development/specification/kernel-evolution.md#07-的声音包) used the ordinary US policy with RimWorld Dev mode on. Both map and portrait clicks reached the expected Select SoundDefs. Switching each pack off and back on changed the route for that race, including the Ratkin fallback.
- [x] **Keep each Pawn independent.** RwHarness used the native Selector on two controlled Ratkin in a paused Quick Test. A → B → A took 0.1987763 seconds. The [default 0.3-second deadline](docs/openspec/specs/ordinary-policy/spec.md) blocked only the return to A. Selecting A after expiry dispatched again.
- [x] **Distinguish the Ratkin voice from the selection click.** [Isolated Waylith output](docs/development/specification/kernel-evolution.md#07-的声音包) yielded three nonzero Select samples and one local replay. The blocked step still had the game's selection sound. Kiiro dispatch was verified separately; no additional capture run is required for Kiiro.
- [ ] **Check the final game mix.** A muted voice tap does not establish in-game audibility or the spatial mix at the listener. Keep sustained playback and [confirmed departure](#open-work-and-acceptance) separate from this OneShot check.

## Separate delivery: embedded US

The [cooperating-host design](docs/openspec/changes/us06-unified-subject-and-embedded/design.md) is a separate delivery from the standalone settings surface.
- [ ] **Start without standalone US.** [Compile the author against the intended DLL](docs/build-and-debug.md#compile-against-the-dll-the-author-receives). The Kernel owner needs a cooperating mod to start the service without constructing the standalone Mod or borrowing its settings file. Follow a notification through to the selected service.
- [ ] **Elect once and enforce the result.** With two cooperating hosts, reverse their load order and follow the [winner](docs/openspec/changes/us06-unified-subject-and-embedded/election.md) through registration, actual output and settings ownership. Keep compatible clients even when their own copy loses. Verify the 1.7 runtime pair before freezing author binaries.

## Open work and acceptance

- [ ] **0.7 subject admission.** On each authorized game target, verify the final loaded Def, cross-database ambiguity, unsupported host, partially usable audio vs a completely unbound pack, and an already installed author comp. Check the player warning and the surviving pack's actual selection separately.
- [ ] **Check despawn in each game target.** The split candidate now defers cleanup until departure is confirmed. With a later patch vetoing despawn, check the same session, deadlines, membership and sustained sound. Then allow departure and check that the sound ends once. See the [source finding and native acceptance conditions](docs/development/specification/open-issues.md#despawn-被取消时的会话寿命).
- [ ] **Native acceptance** — the runtime owner verifies RW1.7 audio, rendering, UI interaction (including physical input, focus and IME), lifecycle and any performance claim on the exact 1.7 pair. Keep the outstanding RW1.6 native configuration, rendering/input, audio and diagnostic checks at their [retained scope](docs/development/ui-attack-20261110.md). Build, stub and prior native results retain their original scopes.
- [ ] **Neutral model coverage** — the neutral model and independent author entry points remain supported. High-level `Respond` and `Review` for non-Pawn subjects still have an [evidence gap](docs/development/specification/open-issues.md#内核检查覆盖).

## Paused: optimization and tooling

- [ ] **Simplify the response inputs.** Trace the same selection through a sampled frame and a direct `DecisionInput`. Identify which values can have one owner without losing explicit caller overrides or changing the snapshot seen by callbacks. Check the [combined Core and Kernel size](docs/development/specification/kernel-evolution.md#为什么每次响应少做了事代码却多了) separately from work per response.
- [ ] **Choose the split CI and release path.** Reuse the [split package and external caller](docs/build-and-debug.md#compile-against-the-dll-the-author-receives). The [script review](docs/development/specification/kernel-evolution.md#为什么全量验证不能替代拆分包检查) identifies which checks belong to the FL monolith and which restores run unnecessarily.

## Retained monolith and release evidence

- [ ] **Hosted RW1.6 CI.** The [workflow](.github/workflows/ci.yml) pins FL `83e8b7a`. Earlier CI and privacy runs `47192211547` and `47192211479` covered the integration at `bb2b9f0`. Check the actual input, verification and staging for the pair being accepted.
- [ ] **PackCards Host.** The [retained red case](docs/build-and-debug.md#current-local-engineering-evidence-2026-11-14) targets the absent `pack-card-row-expand#us.sang` control. Resolve that UI interaction separately; do not skip the case.
- [ ] **Formal `v0.6.0-rc1` release.** Maintainers select the exact pair and authorize [publication](docs/release-runbook-zh.md). Keep the prior overall RC acceptance on its original pair and the [fifteen individual evidence gaps](docs/development/specification/evidence.md) open.

Earlier reviews and October/November 2026 checkpoints remain at `git show 537e930:TODO.md`. Current review and active lessons are in [LESSONS.md](LESSONS.md).
