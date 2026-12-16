# Universal Squeaker

> **0.7 development build:** voice packs now use `<subject>Human</subject>`. [Migrate the pack](docs/voice-packs-zh.md#从-06-换过来) before loading it. C# authors targeting the split build need the matching **Contracts.V07**.

**English** | [中文](./README.zh-CN.md)

Universal Squeaker (US) gives RimWorld objects a sound when something happens to them. Assign greetings to pawns, a metallic tap to a stack of steel, or a bell to settlements on the world map. Objects can share a pack without sharing a cooldown.

## Status

[0.8.x development](docs/openspec/changes/us08-embedded-framework/design.md) targets one embeddable framework with optional management. The setup and author instructions below still describe 0.7.

**0.7.0 is an unpublished development candidate for RimWorld 1.7 (net10.0).** It keeps the 0.6 response algorithms in separate assemblies and introduces a new [target declaration](docs/openspec/changes/us06-unified-subject-and-embedded/proposal.md). See [in-game results by build](docs/development/specification/kernel-evolution.md) and [open work](TODO.md).

## For players

### Assign a voice pack

1. Load **[Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) → US → a 0.7 voice pack**. Enable the pack's dependencies, such as its race mod. US ships no recordings. The included Ratkin fallback table uses sounds from the base game.
2. Open **US Voices** from the main menu or Options, or use Mod Settings. If you see **Packs to assign**, click it. **Installing a pack doesn't assign it.**
3. Browse by target or pack, or search for a name, Def, author or source. Check the target and click **Assign** or **Unassign** beside the pack. With **Assigned** on, a row you unassign stays visible until you change the search or filters.
4. To try a pawn's selection voice, click an awake, player-controlled pawn that isn't downed. The default 0.3-second cooldown applies to that pawn. You can select another one immediately.

**Replacing a missing pack?** In **By target**, search for the target or old pack key, or filter by **Pack missing**. The list shows other packs for that target without counting them as matches. Click **Remove…** and check the target and full key. Confirming removes just that assignment, not the pack's files. Click **Assign** on the replacement you want. **By voice pack** lists matching pairs separately.

**Uninstalled a race?** Choose **Target not loaded**. Check the saved target and pack keys. Keep the assignment for a reinstall, or use **Remove…** and confirm just that pair. Other assignments and tuning stay in place.

**Can't find a race?** Search by name, Def or source, or turn on **Include packless** under **Filters** (directly above the native list). Use **+ Variants** to see a race's xenotypes. With Biotech, **Human** and **Baseliner** share a heading but remain a race and a xenotype. Browsing doesn't assign a pack.

### Nothing playing?

- **Muted** means US volume is zero. Raise it at the top of the native window or in the Icespar sidebar. Click the percentage to enter a value like `12.5`. New adjustments use tenths of a percent. An older value shown as `<0.1%` is still above zero.
- **Off** means the output mode is **Disabled**. In **Sound** (**Output** in the native window), choose **Fallback** to prefer assigned packs. Check response frequency there, too. Assigning a pack doesn't switch modes. If you see **Off · Muted**, change both settings.
- **0× · Muted** beside an action means its volume multiplier is zero. Set a positive value. **Inherit** restores the parent value, which can also be zero. The action switch is separate.
- **Check the last response.** Open **Why no sound?** to review recent events. In the native window, click **Find packs** and open **Actions** on the matching row. A pack may not cover every action. A dispatch means playback was requested.
- **Restore one field.** Choose **Inherit** to clear just one override. To restore a silenced fallback in the native window, open **Actions → Muted fallbacks** on the race row. Confirming saves the fallback table immediately, separately from other settings.

### Fine-tune a response

**Icespar is optional.** For the sidebar and advanced tools, enable one compatible copy of Icespar (`coahuilite.icespar`) before US. You can update Icespar on its own. Replace its entire folder and restart the game. Both windows share your settings.

- Open **Info** for the source and author or **Show IDs** for the exact target and pack. Use **Filters** to narrow the list by type or assignment.
- For example, after assigning a pack to Steel, click **Tuning** on that row to adjust the selection response for all steel. **Inherit** follows the parent setting. **Off** or **On** overrides only the switch. Click a number to enter an exact value or clear it to inherit.
- To compare another target, open **Info** on its row. The mixer stays on Steel, even if you regroup or filter the list. Click **Tune this** to switch targets.
- For other actions, open **All actions and advanced settings** and choose **Edit** beside an action. Targets without quick controls open the action list directly. Pawn conditions such as drafting and eating don't apply to items.
- In **Sound**, drag the response frequency slider or click the value to enter a positive multiplier such as `1.375`. **Fade start** and **Maximum distance** set the range over which spatial sounds fade.
- Use **Creator tools** to edit fallback tables or import action presets. Filter both existing and new tables by source and assignment. Fallback tables save separately.
- **Settings → Diagnostics** shows the last event for a name or instance ID, separately from any later state check. A selection click is distinct from a US voice dispatch.
- **Reset window** at the bottom left restores only window size and position. If the window is out of reach, hold **Ctrl** while opening US. To drag the whole window instead of an outline, turn on **Settings → Window & menus → Show the window while dragging** and reopen US.

Without Icespar, US opens the native window. If US reports a problem opening the sidebar, you can keep editing there. Check that your Icespar supports saving on focus loss, dragging beyond the slider, moving the whole window and reporting window command results. Some early `0.3.0` builds lack these features. To use the native window just this time, close US and **hold Shift while opening it**.

Click away or press Enter to save a valid number. Esc cancels the current entry. **If US rejects a value or recovers an interrupted edit**, check the field and click **Apply**, or cancel just that edit. Until you decide, Esc, switching pages and closing the window leave the field open.

If US couldn't write the file, resolve the problem and **Retry**. Discarding this window's unsaved changes won't undo a completed write.

To update, quit the game, move the old US directory out of Mods, then put the complete new directory in its place. **Keep the same folder name** to keep your settings. There is no need to clear Config or saves.

## How it works

| Question | What decides it? |
| --- | --- |
| Which pack applies? | A pack names a Def. US resolves it against the actual loaded definitions. Pawns can also have a xenotype. |
| Who is cooling down? | Each object has a `ResponseSession`. A carried item keeps its own cooldown. |
| What triggers a response? | Map and world selectors report actual selections. Specialized adapters supply available facts. A mod that knows about a new event can report it. |
| Where does the sound originate? | Map objects use their position or their holder's. A world selection uses camera feedback, never a borrowed colony map cell. |

[Core](Source/UniversalSqueaker/Core/) decides eligibility, cooldowns, selection and modulation. [Kernel](Source/UniversalSqueaker.Kernel/) owns sessions, settings and game output. The [native](Source/UniversalSqueaker.Standalone/) and [Icespar](Source/UniversalSqueaker.UI.Icespar/) views share one settings session. See the [implementation map](docs/development/specification/implementation.md).

## For voice-pack authors

- [Author guide](docs/voice-packs-zh.md) and [loadable examples](docs/examples/)
- Specification: [audio selection](docs/openspec/specs/audio-selection/spec.md) and
  [the fifteen official actions](docs/openspec/specs/official-actions/spec.md)
- Migrating from older versions: [0.6 upgrade notes](docs/upgrade-0.6-zh.md)

## For contributors

Start with the [affected checks](docs/build-and-debug.md#select-the-checks-affected-by-a-local-change) or [build the split package](docs/build-and-debug.md). The full FL verifier builds the monolith, not the split Kernel. Packaging uses Node.js 20+ and PowerShell 7.

| Document | Purpose |
| --- | --- |
| [docs/specification.md](docs/specification.md) | adopted 0.6 baseline; see the [0.7 delta](docs/openspec/changes/us06-unified-subject-and-embedded/proposal.md) |
| [docs/openspec/specs/](docs/openspec/specs/) | specification text, one folder per capability |
| [docs/development/specification/open-issues.md](docs/development/specification/open-issues.md) | implementation deviations and evidence status |
| [docs/build-and-debug.md](docs/build-and-debug.md) | building, gates and diagnostics |
| [docs/fl08-consumer-migration-zh.md](docs/fl08-consumer-migration-zh.md) | historical reference: consuming the fixed FerriteLib 0.8 package |
| [docs/release-runbook-zh.md](docs/release-runbook-zh.md), [docs/push-privacy-gate.md](docs/push-privacy-gate.md) | release flow and privacy gate |
| [docs/README.md](docs/README.md) | full documentation index and history |
| `AGENTS.md`, `MEMORY.md`, `TODO.md` | working rules, durable facts and open actions for development agents, not user documentation |

## Identity

- packageId: `coahuilite.universalsqueaker`
- Namespace / Def prefix / diagnostic prefix: `UniversalSqueaker` / `US_` / `usdiag`
- Derived from Squeaky Ratkin. US ships independently, without Icespar, FerriteLib or `0Harmony.dll`.
- License: [MPL-2.0](LICENSE)
