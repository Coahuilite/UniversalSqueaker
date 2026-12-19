# Universal Squeaker

**English** | [中文](./README.zh-CN.md)

Universal Squeaker (US) gives RimWorld objects a sound when something happens to them. Assign greetings to pawns, a metallic tap to a stack of steel, or a bell to settlements on the world map. Objects can share a pack without sharing a cooldown.

## Status

**0.8.x development candidate for RimWorld 1.7 only (`net10.0`).** This guide follows the working source. See the [framework design](docs/openspec/changes/us08-embedded-framework/design.md) and [open checks](TODO.md) for the intended behavior and remaining native verification. The candidate is unpublished.

**US includes no recordings or assignable voice packs.** The official Mod can still play built-in sounds for supported races. For recorded voices, enable a compatible content mod and assign its pack.

## For players

### Choose where to manage voices

| What you enabled | Where to start |
| --- | --- |
| Official `UniversalSqueaker` Mod | Use **US Voices** to assign packs, adjust responses and diagnose silence. |
| A mod that embeds US | Use the host mod’s controls for its own packs. The embedded framework adds no US window. |
| Both together | Use **US Voices** when official management is active. The host keeps its own preferences and resumes them if you remove the official Mod and restart. |

`UniversalSqueaker.Framework` is for mod authors to include in a host. As a player, install the host mod as supplied. Both routes require Harmony.

**Why might a Ratkin respond without an assigned pack?** The official Mod includes the [Ratkin fallback table](docs/mod-structure-reference-zh.md#官方管理端与声音来源) and sound definitions that reuse RimWorld audio. The table applies only when the game loads `Ratkin` as a valid pawn race. In **Fallback** mode, US checks whether an assigned pack can supply any eligible action, including through a matching backup. It uses the race’s final table only if none can. When a pawn qualifies for both movement and work, a pack’s work sound takes priority over the table’s movement sound. The embedded framework alone has no such table.

### Assign a voice pack

1. For official management, load **[Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) → Universal Squeaker → a compatible voice pack**. Enable the pack’s dependencies, such as its race mod.
2. Open **US Voices** from the main menu or Options, or use Mod Settings. If you see **Packs to assign**, click it. **Installing a pack doesn't assign it.**
3. Browse by target or pack, or search for a name, Def, author or source. Check the target and click **Assign** or **Unassign** beside the pack. With **Assigned** on, a row you unassign stays visible until you change the search or filters.
4. To try a pawn's selection voice, click an awake, player-controlled pawn that isn't downed. The default 0.3-second cooldown applies to that pawn. You can select another one immediately.

**Replacing a missing pack?** In **By target**, search for the target or old pack key, or filter by **Pack missing**. The list shows other packs for that target without counting them as matches. Click **Remove…** and check the target and full key. Confirming removes just that assignment, not the pack's files. Click **Assign** on the replacement you want. **By voice pack** lists matching pairs separately.

**Uninstalled a race?** Choose **Target not loaded**. Check the saved target and pack keys. Keep the assignment for a reinstall, or use **Remove…** and confirm just that pair. Other assignments and tuning stay in place.

**Can't find a race?** Search by name, Def or source, or turn on **Include packless** under **Filters** (directly above the native list). Use **+ Variants** to see a race's xenotypes. With Biotech, **Human** and **Baseliner** share a heading but remain a race and a xenotype. Browsing doesn't assign a pack.

### Try a different voice for one pawn

In the development build, select the pawn in game. Open **Why no sound?**, refresh and search by short name or instance ID. For pawns with the same name, use the full ID (for example `Pawn/123`) and expand the matching record. Choose an available pack under **This pawn** or **Same name**. The latter matches the exact current short name within the displayed race and, where shown, xenotype. A personal choice takes priority.

**Inherit** removes that choice. **No packs** still allows fallback sounds. If a pawn changes names, you can remove the old rule under **Names in this game**. These choices last until you reload or leave the game. They leave ordinary assignments, tuning and playback mode intact.

### Nothing playing?

- **Muted** means US volume is zero. Raise it at the top of the native window or in the Icespar sidebar. Click the percentage to enter a value like `12.5`. New adjustments use tenths of a percent. An older value shown as `<0.1%` is still above zero.
- **Off** means the output mode is **Disabled**. In **Sound** (**Output** in the native window), choose **Fallback** to prefer assigned packs. Check response frequency there, too. Assigning a pack doesn't switch modes. If you see **Off · Muted**, change both settings.
- **0× · Muted** beside an action means its volume multiplier is zero. Set a positive value. **Inherit** restores the parent value, which can also be zero. The action switch is separate.
- **Check the last response.** Open **Why no sound?** to see the current output state. Expand a record for its game tick, sound source and playback request. A past dispatch can remain visible while US is off.
- **Check current tuning.** Under a recorded action, expand **Current action settings** to see the effective values, sources and who shares them. A xenotype can use a race pack with its own tuning. This view leaves your editing target and game selection alone.
- **Restore one field.** Choose **Inherit** to clear just one override. To restore a silenced fallback in the native window, open **Actions → Muted fallbacks** on the race row. Confirming saves the fallback table immediately, separately from other settings.

### Fine-tune a response

**Icespar is optional.** The sidebar and the tools below require an official build with the `UsUI` adapter and one compatible copy of Icespar (`coahuilite.icespar`) loaded before US. Both views share your settings. To update Icespar separately, replace its entire folder with a compatible version and restart the game.

- Open **Info** for the source and author or **Show IDs** for the exact target and pack. Use **Filters** to narrow the list by type or assignment.
- For example, after assigning a pack to Steel, click **Tuning** on that row to adjust the selection response for all steel. **Inherit** follows the parent setting. **Off** or **On** overrides only the switch. Click a number to enter an exact value or clear it to inherit.
- To compare another target, open **Info** on its row. The mixer stays on Steel, even if you regroup or filter the list. Click **Tune this** to switch targets.
- For other actions, open **All actions and advanced settings** and choose **Edit** beside an action. Targets without quick controls open the action list directly. Pawn conditions such as drafting and eating don't apply to items.
- In **Sound**, drag the response frequency slider or click the value to enter a positive multiplier such as `1.375`. **Fade start** and **Maximum distance** set the range over which spatial sounds fade.
- Use **Creator tools** to edit fallback tables or import action presets. The fallback picker lists eligible base-game one-shot map sounds. Fallback tables save separately.
- **Settings → Diagnostics** shows the last event for a name or instance ID, separately from any later state check. A selection click is distinct from a US voice dispatch.
- **Reset window** at the bottom left restores only window size and position. If the window is out of reach, hold **Ctrl** while opening US. To drag the whole window instead of an outline, turn on **Settings → Window & menus → Show the window while dragging** and reopen US.

Without Icespar, US opens the native window. If US reports a problem opening the sidebar, you can keep editing there. Check that your Icespar supports saving on focus loss, dragging beyond the slider, moving the whole window and reporting window command results. Some early `0.3.0` builds lack these features. To use the native window just this time, close US and **hold Shift while opening it**.

Click away or press Enter to save a valid number. Esc cancels the current entry. **If US rejects a value or recovers an interrupted edit**, check the field and click **Apply**, or cancel just that edit. Until you decide, Esc, switching pages and closing the window leave the field open.

If US couldn't write the file, resolve the problem and **Retry**. Discarding this window's unsaved changes won't undo a completed write.

To update the official Mod, quit the game and move its old directory out of Mods. Install the complete new directory under the same folder name so US can locate its settings. Keep Config and saves. This candidate uses `Mod_<folder>_UniversalSqueakerMod.xml` and leaves the old `Mod_<folder>_SqueakerMod.xml` untouched. If your settings are in that old file, reapply them in game. For 0.8, use the same US framework build across the official Mod and all embedded hosts. Update embedded copies through their host mods.

## How it works

| Question | What decides it? |
| --- | --- |
| Which pack applies? | A pack names a Def. US resolves it against the actual loaded definitions. Pawns can also have a xenotype. |
| Who is cooling down? | Each object has a `ResponseSession`. A carried item keeps its own cooldown. |
| What triggers a response? | Map and world selectors report actual selections. Specialized adapters supply available facts. A mod that knows about a new event can report it. |
| Where does the sound originate? | Map objects use their position or their holder's. A world selection uses camera feedback, never a borrowed colony map cell. |

[Core](Source/UniversalSqueaker/Core/) decides eligibility, cooldowns, selection and modulation. [Kernel](Source/UniversalSqueaker.Kernel/) provides the game audio adapter and returns the playback receipt to the same session for settlement. The [native](Source/UniversalSqueaker.RimWorld.Entry/) and [Icespar](Source/UniversalSqueaker.UI.Icespar/) views share one settings session.

## For voice-pack authors

Start with the [XML sample pack](docs/examples/ResourcePack/). Its [About.xml](docs/examples/ResourcePack/About/About.xml) declares the official US dependency and load order. For a [single human greeting](docs/voice-packs-zh.md#给人类角色加一声选中回应), replace the contents of the pack’s `declaration` with the lines below, then assign the pack in **US Voices**. XML alone is enough for existing actions.

```xml
<subject>Human</subject>
<sounds><Select>Pawn_Boomrat_Call</Select></sounds>
```

- **Choose a sound.** Write the exact `SoundDef.defName` for a base-game sound, [your own recording](docs/examples/RecordedVoice/) or another mod’s sound. Remove old `core/`, `self/` and package prefixes. Declare required providers in your mod’s metadata. US looks up the game’s final definition when a pack or table references it, then checks where it can play. For a pawn, use an in-map `MapOnly` sound.
- **Choose an action.** Use a built-in name such as `Select` or `<li action="example.worker/Finished">MySound</li>` under `sounds`. Actions without a usable sound yield to other candidates. If the winning action is muted, on cooldown or rejected, that opportunity ends.
- **Add an event.** Declare it once and [report the actual subject](docs/examples/DeclaredNotification.cs) through `UniversalSqueaker.Authoring.dll`. A successful notification means the input was processed. See the [author guide](docs/voice-packs-zh.md) for action IDs, inheritance and timing.
- **Embed US.** Follow the [Worker setup](docs/voice-packs-zh.md#把框架嵌入自己的模组) and [host code](docs/examples/EmbeddedHost.cs). Ship the complete framework payload and reference Hosting as well as Authoring. Worker can enable its own Human pack. Providing the pack gives Worker no authority to change Human action settings.

[More examples](docs/examples/) · [Migrating earlier packs](docs/voice-packs-zh.md#从-06-换过来) · [Audio selection rules](docs/openspec/specs/audio-selection/spec.md) · [Fifteen official actions](docs/openspec/specs/official-actions/spec.md)

## For contributors

Start with [contribution guidance](CONTRIBUTING.md), the [package layout](docs/mod-structure-reference-zh.md) and [build and verification guide](docs/build-and-debug.md). The current production build has no FerriteLib dependency. Offline historical checks still cover older configurations.

| Document | Purpose |
| --- | --- |
| [Specification index](docs/specification.md) and [capability specs](docs/openspec/specs/) | Check the version and scope of each guarantee. |
| [Implementation map](docs/development/specification/implementation.md) and [open issues](docs/development/specification/open-issues.md) | Follow a caller and check remaining gaps. |
| [Release process](docs/release-runbook-zh.md) and [privacy gate](docs/push-privacy-gate.md) | Prepare a delivery. |
| [Documentation index](docs/README.md) | Find historical guides and evidence by version. |

## Identity

- packageId: `coahuilite.universalsqueaker`
- Namespace / Def prefix / diagnostic prefix: `UniversalSqueaker` / `US_` / `usdiag`
- Derived from Squeaky Ratkin. US ships independently, without Icespar, FerriteLib or `0Harmony.dll`.
- License: [MPL-2.0](LICENSE)
