# Universal Squeaker

**English** | [中文](./README.zh-CN.md)

Universal Squeaker (US) gives RimWorld objects a sound when something happens to them. Assign greetings to pawns, a metallic tap to a stack of steel, or a bell to settlements on the world map. Objects can share a pack without sharing a cooldown.

## Status

**0.8.x development candidate for RimWorld 1.7 only (`net10.0`).** The first 0.8 package uses the native settings window only. Installing Icespar separately does not add a sidebar. See the [framework design](docs/openspec/changes/us08-embedded-framework/design.md) and [open checks](TODO.md) for the intended behavior and remaining native verification. The candidate is unpublished.

**US includes no recordings or assignable voice packs.** The official mod can play built-in sounds for supported races. For example, selecting an awake adult Ratkin with no assigned pack can play a guinea pig sound in the default mode. For recorded voices, enable a compatible content mod and assign its pack.

## For players

### Choose where to manage voices

| What you enabled | Where to start |
| --- | --- |
| Official `UniversalSqueaker` Mod | Use **US Voices** to assign packs, adjust responses and diagnose silence. |
| A mod that embeds US | Use the host mod’s controls for its own packs. The embedded framework adds no US window. |
| Both together | Use **US Voices** when official management is active. The host keeps its own preferences and resumes them if you remove the official Mod and restart. |

Replace the old US folder in full before starting the game. Keep `About/`, `Common/` and `1.7/` together. Mixing old root-level DLLs with this build can prevent startup.

`UniversalSqueaker.Framework` is for mod authors to include in a host. As a player, install the host mod as supplied. Both routes require Harmony.

**Why might a Ratkin respond without an assigned pack?** The official Mod includes the [Ratkin fallback table](docs/mod-structure-reference-zh.md#官方管理端与声音来源) and sound definitions that reuse RimWorld audio. The table applies only when the game loads `Ratkin` as a valid pawn race. In **Fallback** mode, US checks whether an assigned pack can supply any eligible action, including through a matching backup. It uses the race’s final table only if none can. When a pawn qualifies for both movement and work, a pack’s work sound takes priority over the table’s movement sound. The embedded framework alone has no such table.

### Assign a voice pack

1. For official management, load **[Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) → Universal Squeaker → a compatible voice pack**. Enable the pack’s dependencies, such as its race mod.
2. Open **US Voices** from the main menu or Options, or use Mod Settings. If you see **Packs to assign**, click it. **Installing a pack doesn't assign it.**
3. Browse by target or pack, or search for a name, Def, author or source. Check the target and click **Assign** or **Unassign** beside the pack. With **Assigned** on, a row you unassign stays visible until you change the search or filters.
4. To try a pawn's selection voice, click an awake, player-controlled pawn that isn't downed. The default 0.3-second cooldown applies to that pawn. You can select another one immediately.

**Replacing a missing pack?** In **By target**, search for the target or old pack key, or filter by **Pack missing**. The list shows other packs for that target without counting them as matches. Click **Remove…** and check the target and full key. Confirming removes just that assignment, not the pack's files. Click **Assign** on the replacement you want. **By voice pack** lists matching pairs separately.

**Uninstalled a race?** Choose **Target not loaded**. Check the saved target and pack keys. Keep the assignment for a reinstall, or use **Remove…** and confirm just that pair. Other assignments and tuning stay in place.

**Can't find a race?** In **By target**, search by name, Def or source, or turn on **Include packless** above the list. This also exposes **Actions** for supported races with fallback sounds and no pack. Use **+ Variants** to see the race’s xenotypes. With Biotech, **Human** and **Baseliner** share a heading but remain a race and a xenotype. Browsing never assigns a pack.

### Nothing playing?

- **Muted** means US volume is zero. Use **+** or the slider at the top, or enter a percentage such as `12.5`. New adjustments use tenths of a percent. The input shows extra digits for saved values near zero or full volume. Viewing them leaves them unchanged.
- **Off** means the playback mode is **Disabled**. In **Output**, choose **Fallback** to prefer assigned packs. Assigning a pack keeps your current mode. If you see **Off · Muted**, change both settings.
- Open **Why no sound?** Check current output, then refresh the records for this game. Search by name, full instance ID or action ID. Expand **Details** to see the tick, action, sound source and request result. When a later state is available, switch between **Last event** and **Last state**. Old records remain after you turn US off. A dispatch only means playback was requested at that time.
- Click **Find packs** and open **Actions** on the matching row. Check the switch. For actions such as Work, Attack and Equip, choose **Any** or **Command**. Command requires an active order for a player-controlled pawn. For **0× · Muted**, choose **1×** to set the action volume multiplier to 1. **Inherit** removes just that override. The inherited volume may also be zero.
- Removing a missing xenotype pack assignment leaves the xenotype’s tuning in place. If the race still has a pack or fallback table and the xenotype is loaded, search for the xenotype in **By target**. Check both names, open **Actions** and choose **Inherit** for the affected setting under **This target**.
- To restore a silenced fallback, open **Actions → Muted fallbacks** on the race row. Confirming saves the fallback table immediately, separately from other settings.

### Fine-tune a response

- In **Output**, drag the response frequency slider or enter a positive multiplier such as `1.375`. Use **Fade start** and **Maximum distance** to set the range for spatial sounds.
- **Output** also lets you scale response chance by Talking ability and enable **Easter egg sounds**. If an action has only Easter eggs for the current age group, disabling them can silence that action.
- In **Voice packs**, open **Actions** beside your target. **This target** applies to all instances of that definition. **Type defaults** applies to the entire category. **Inherit** removes one override at the selected level. **Back** returns to your list.
- If a mod offers tuning, choose **Change** beside **Behaviour source for this target**. Check the target and source before confirming. Changing the source replaces its snapshot. Inheriting clears the binding and snapshot. Confirmation saves all current settings immediately, including pending edits. Pack choices and player overrides stay in place.
- The first 0.8 package leaves out preset import, full fallback table editing and numeric controls for per-action volume, pitch and intervals.

Click away or press Enter to save a valid number. Esc cancels the current entry. **If US rejects a value or recovers an interrupted edit**, check the field and click **Apply**, or cancel just that edit. Until you decide, Esc, switching pages and closing the window leave the field open.

If US couldn't write the file, resolve the problem and **Retry**. Discarding this window's unsaved changes won't undo a completed write.

US uses RimWorld’s `Config/Mod_<folder>_UniversalSqueakerMod.xml`. Keep the installation folder name when updating. If the settings window is missing and the log reports `ConfigDocumentFieldUnrecognized`, quit the game and back up that file. Move it out of Config to start fresh, or restore it with a matching build. Leave saves and other mods’ settings alone. Compatibility starts with [0.8 settings format v1](docs/specification.md#玩家设置与升级).

### Development only · Session voices and current tuning

These controls are outside the first 0.8 package. To try a different voice, select the pawn in game. Open **Why no sound?**, refresh and search by short name or instance ID. For pawns with the same name, use the full ID (for example `Pawn/123`) and expand the matching record. Choose an available pack under **This pawn** or **Same name**. The latter matches the exact current short name within the displayed race and, where shown, xenotype. A personal choice takes priority.

**Inherit** removes that choice. **No packs** still allows fallback sounds. If a pawn changes names, you can remove the old rule under **Names in this game**. These choices last until you reload or leave the game. They leave ordinary assignments, tuning and playback mode intact.

**Check current tuning.** Under a recorded action, expand **Current action settings** to see the effective values, sources and who shares them. A xenotype can use a race pack with its own tuning. This view leaves your editing target and game selection alone.

## How it works

| Question | What decides it? |
| --- | --- |
| Which pack applies? | A pack names a Def. US resolves it against the actual loaded definitions. Pawns can also have a xenotype. |
| Who is cooling down? | Each object has a `ResponseSession`. A carried item keeps its own cooldown. |
| What triggers a response? | Map and world selectors report actual selections. Specialized adapters supply available facts. A mod that knows about a new event can report it. |
| Where does the sound originate? | Map objects use their position or their holder's. A world selection uses camera feedback, never a borrowed colony map cell. |

[Core](Source/UniversalSqueaker/Core/) decides eligibility, cooldowns, selection and modulation. [Kernel](Source/UniversalSqueaker.Kernel/) provides the game audio adapter and returns the playback receipt to the same session for settlement. The [native window](Source/UniversalSqueaker.RimWorld.Entry/) uses the official settings session. The [Icespar adapter](Source/UniversalSqueaker.UI.Icespar/) and [switching mechanism](Source/UniversalSqueaker.RimWorld.Entry/OptionalSettingsPage.cs) remain available for separate development builds.

## For voice-pack authors

Start with the [XML sample pack](docs/examples/ResourcePack/). Its [About.xml](docs/examples/ResourcePack/About/About.xml) declares the official US dependency and load order. For a [single human greeting](docs/voice-packs-zh.md#给人类角色加一声选中回应), replace the contents of the pack’s `declaration` with the lines below, then assign the pack in **US Voices**. XML alone is enough for existing actions.

```xml
<subject>Human</subject>
<sounds><Select>Pawn_Boomrat_Call</Select></sounds>
```

- **Choose a sound.** Write the exact `SoundDef.defName` for a base-game sound, [your own recording](docs/examples/RecordedVoice/) or another mod’s sound. Remove old `core/`, `self/` and package prefixes. Declare required providers in your mod’s metadata. US looks up the game’s final definition when a pack or table references it, then checks where it can play. For a pawn, use an in-map `MapOnly` sound.
- **Choose an action.** Use a built-in name such as `Select` or `<li action="example.worker/Finished">MySound</li>` under `sounds`. Actions without a usable sound yield to other candidates. If the winning action is muted, on cooldown or rejected, that opportunity ends.
- **Add an event.** Declare it once and [report the actual subject](docs/examples/DeclaredNotification.cs) through `UniversalSqueaker.Authoring.dll`. A successful notification means the input was processed. See the [author guide](docs/voice-packs-zh.md) for action IDs, inheritance and timing.
- **Embed US.** Follow the [Worker setup](docs/voice-packs-zh.md#把框架嵌入自己的模组) and [host code](docs/examples/EmbeddedHost.cs). Merge the complete `1.7/` folder into your host and reference Hosting as well as Authoring. Worker can enable its own Human pack. Providing the pack gives Worker no authority to change Human action settings.

[More examples](docs/examples/) · [Migrating earlier packs](docs/voice-packs-zh.md#迁移已有声音包) · [Audio selection rules](docs/openspec/changes/us08-embedded-framework/p0.md#回退与动作竞争) · [Fifteen official actions](docs/examples/OfficialFifteen.xml)

## For contributors

Start with [contribution guidance](CONTRIBUTING.md), the [package layout](docs/mod-structure-reference-zh.md) and [build and verification guide](docs/build-and-debug.md). Use matching packages from one build.

| Document | Purpose |
| --- | --- |
| [Specification index](docs/specification.md) and [decisions](docs/openspec/changes/us08-embedded-framework/p0.md) | Check the version and scope of each guarantee. |
| [Implementation map](docs/development/specification/implementation.md) and [open issues](docs/development/specification/open-issues.md) | Follow a caller and check remaining gaps. |
| [Release process](docs/release-runbook-zh.md) and [privacy gate](docs/push-privacy-gate.md) | Prepare a delivery. |
| [Documentation index](docs/README.md) | Find current guides and evidence by revision. |

## Identity

- packageId: `coahuilite.universalsqueaker`
- Namespace / Def prefix / diagnostic prefix: `UniversalSqueaker` / `US_` / `usdiag`
- Derived from Squeaky Ratkin. US ships independently, without Icespar or `0Harmony.dll`.
- License: [MPL-2.0](LICENSE)
