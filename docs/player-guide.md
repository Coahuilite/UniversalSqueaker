# Player guide

[Home](../README.md) · [中文](player-guide-zh.md) · [Creating packs and mods](author-guide.md)

## Install US for RimWorld 1.7

Enable the Workshop mod or extract the player download `UniversalSqueaker.zip` into `Mods/`. For a manual install, check that `Mods/UniversalSqueaker/` contains `About/`, `Common/` and `1.7/` directly. Use one copy of the mod. The GitHub source archive needs a build before it can run.

## Get your first response

**US includes no recordings or assignable voice packs.** By default, **Fallback** uses only assigned packs, including their backup sounds. For recorded voices, enable a compatible content mod and assign its pack.

1. For official management, load **[Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) → Universal Squeaker → a compatible voice pack**. Enable the pack’s dependencies, such as its race mod.
2. Open **US Voices** from the main menu or Options, or use Mod Settings. If you see **Packs to assign**, click it. **Installing a pack doesn't assign it.**
3. Browse by target or pack, or search for a name, Def, author or source. Check the target and click **Assign** or **Unassign** beside the pack. With **Assigned** on, a row you unassign stays visible until you change the search or filters.
4. To try a pawn's selection voice, click an awake, player-controlled pawn that isn't downed. The default 0.3-second cooldown applies to that pawn. You can select another one immediately.

## Choose where to manage voices

| What you enabled | Where to start |
| --- | --- |
| Official `UniversalSqueaker` Mod | Use **US Voices** to assign packs, adjust responses and diagnose silence. |
| A mod that embeds US | Use the host mod’s controls for its own packs. The embedded framework adds no US window. |
| Both together | Use **US Voices** when official management is active. The host keeps its own preferences and resumes them if you remove the official Mod and restart. |

For a manual upgrade, quit the game, back up your settings and replace the entire US folder. Keep its name. Mixing old root-level DLLs with this build can prevent startup.

`UniversalSqueaker.Framework` is for mod authors to include in a host. As a player, install the host mod as supplied. Both routes require Harmony.

**Want your Ratkin to respond without a pack?** Open **US Voices → Output → Fallback**, click **Fallback table off · Show** and turn on **Use fallback table**. The row shows the current setting even when collapsed. This option starts off on fresh installs and upgrades from versions before 0.8.2. Changes apply to the next response and preserve your assignments and muted entries.

When enabled, US tries the table only if no assigned pack can supply a sound for this response. For a pawn walking to work, a pack’s work sound still takes priority over the table’s movement sound. The official [Ratkin table](mod-structure-reference-zh.md#官方管理端与声音来源) uses animal sounds from the base game and requires a valid `Ratkin` race. The embedded framework alone has no such table. The switch affects only **Fallback**. **Vanilla** uses only the table and **Remix** can still draw from it.

## Manage your packs

**Missing assignments after 0.8.0?** Enable only one copy. If you used the Workshop copy, keep the same installations in place on your first 0.8.1 launch so US can identify old selections. If a copy is gone, the installation folder changed or a pack still appears missing, check the target and pack before assigning it again. Settings files for different folders stay separate.

**Replacing a missing pack?** In **By target**, search for the target or old pack key, or filter by **Pack missing**. The list shows other packs for that target without counting them as matches. Click **Remove…** and check the target and full key. Confirming removes just that assignment, not the pack's files. Click **Assign** on the replacement you want. **By voice pack** lists matching pairs separately.

**Uninstalled a race?** Choose **Target not loaded**. Check the saved target and pack keys. Keep the assignment for a reinstall, or use **Remove…** and confirm just that pair. Other assignments and tuning stay in place.

**Can't find a race?** In **By target**, search by name, Def or source, or turn on **Include packless** above the list. This also exposes **Actions** for supported races with fallback sounds and no pack. Use **+ Variants** to see the race’s xenotypes. With Biotech, **Human** and **Baseliner** share a heading but remain a race and a xenotype. Browsing never assigns a pack.

## Nothing playing?

- **Muted** means US volume is zero. Use **+** or the slider at the top, or enter a percentage such as `12.5`. New adjustments use tenths of a percent. The input shows extra digits for saved values near zero or full volume. Viewing them leaves them unchanged.
- **Off** means the playback mode is **Disabled**. In **Output**, choose **Fallback** to prefer assigned packs. Assigning a pack keeps your current mode. If you see **Off · Muted**, change both settings.
- Open **Why no sound?** Check current output, then refresh the records for this game. Search by name, full instance ID or action ID. Expand **Details** to see the tick, action, sound source and request result. When a later state is available, switch between **Last event** and **Last state**. Old records remain after you turn US off. A dispatch only means playback was requested at that time.
- Click **Find packs** and open **Actions** on the matching row. Check the switch. For actions such as Work, Attack and Equip, choose **Any** or **Command**. Command requires an active order for a player-controlled pawn. For **0× · Muted**, choose **1×** to set the action volume multiplier to 1. **Inherit** removes just that override. The inherited volume may also be zero.
- Removing a missing xenotype pack assignment leaves the xenotype’s tuning in place. If the race still has a pack or fallback table and the xenotype is loaded, search for the xenotype in **By target**. Check both names, open **Actions** and choose **Inherit** for the affected setting under **This target**.
- To restore a silenced fallback, open **Actions → Muted fallbacks** on the race row. Confirming saves the fallback table immediately, separately from other settings.

## Check versions and report an issue

In the native **US Voices** window, click the version next to the title to open **About Universal Squeaker**. The mod and the loaded kernel have separate versions. Another mod can supply the kernel. Click **Close** or press Esc to return to the same page.

Click **Copy diagnostics** to copy the build, kernel and game details plus the current playback mode and table preference. The `Fallback table` line refers only to the Fallback mode setting. Paste the English summary into your report if you choose to share it. US sends nothing automatically. If settings won’t open, check `version.txt` in the mod folder for build details.

## Fine-tune a response

- In **Output**, drag the response frequency slider or enter a positive multiplier such as `1.375`. Use **Fade start** and **Maximum distance** to set the range for spatial sounds.
- **Output** also lets you scale response chance by Talking ability and enable **Easter egg sounds**. If an action has only Easter eggs for the current age group, disabling them can silence that action.
- In **Voice packs**, open **Actions** beside your target. **This target** applies to all instances of that definition. **Type defaults** applies to the entire category. **Inherit** removes one override at the selected level. **Back** returns to your list.
- If a mod offers tuning, choose **Change** beside **Behaviour source for this target**. Check the target and source before confirming. Changing the source replaces its snapshot. Inheriting clears the binding and snapshot. Confirmation saves all current settings immediately, including pending edits. Pack choices and player overrides stay in place.
- The first 0.8 package leaves out preset import, full fallback table editing and numeric controls for per-action volume, pitch and intervals.

Click away or press Enter to save a valid number. Esc cancels the current entry. **If US rejects a value or recovers an interrupted edit**, check the field and click **Apply**, or cancel just that edit. Until you decide, Esc, switching pages and closing the window leave the field open.

If US couldn't write the file, resolve the problem and **Retry**. Discarding this window's unsaved changes won't undo a completed write.

US uses RimWorld’s `Config/Mod_<folder>_UniversalSqueakerMod.xml`. Keep the installation folder name when updating. If the settings window is missing and the log reports `ConfigDocumentFieldUnrecognized`, quit the game and back up that file. Move it out of Config to start fresh, or restore it with a matching build. Leave saves and other mods’ settings alone. Compatibility starts with [0.8 settings format v1](specification.md#玩家设置与升级).
