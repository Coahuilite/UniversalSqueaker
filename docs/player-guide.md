# Player guide

[Home](../README.md) · [中文](player-guide-zh.md) · [Creating packs and mods](author-guide.md)

## Install US for RimWorld 1.7

This guide covers the **development candidate**. For the published 0.8.2 package, see the [0.8.2 player guide](https://github.com/Coahuilite/UniversalSqueaker/blob/v0.8.2/docs/player-guide.md).

**Upgrading?** Quit RimWorld, back up your settings and replace the entire Mod folder, keeping its name. Update any mods that embed the previous generation of US at the same time. Old DLLs left in place can prevent startup. [Check how your settings carry over](#upgrade-or-restore-settings).

For a manual install, extract the player package `UniversalSqueaker.zip` into `Mods/`. You should see `About/`, `Common/` and `1.7/` directly under `Mods/UniversalSqueaker/`. Enable one copy. The GitHub source archive requires a build. If you use a mod with US built in, install that mod as supplied. The separate `UniversalSqueaker.Framework` package is for authors.

## Get your first response

**A fresh install is silent.** Playback starts enabled, with no packs assigned. Official US includes no recordings or assignable packs. It plays regular sounds from assigned packs only. If none match, US stays silent. The old playback modes, pack backup sounds and fallback tables have been retired, including the built-in Ratkin sounds.

1. For official management, load **[Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) → Universal Squeaker → a compatible voice pack**. Enable the pack’s dependencies, such as its race mod. Embedded mods also need Harmony.
2. Open **US Voices** from the main menu or Options, or select **Universal Squeaker** in Mod Settings. If you see **Packs to assign**, click it.
3. In **Voice packs**, browse by target or pack, or search by name, Def, author or source. Check the target and click **Assign** beside the pack. **Unassign** removes the choice. With **Assigned** on, the row stays visible until you change the search or filters.
4. Choose a pack with a selection sound. Click an awake, player-controlled pawn that isn't downed. The default 0.3-second cooldown applies to that pawn. You can select another one immediately. RimWorld's own selection click is separate.

## Choose where to manage voices

| What you enabled | Where to start |
| --- | --- |
| Official US with a compatible content pack | Use **US Voices** to assign packs, adjust responses and diagnose silence. |
| An independent mod with US built in | Use that mod’s controls, even with official US installed. Each mod keeps its own preferences. Both can respond to the same pawn. Disabling US playback leaves independent mods running. |
| A mod that delegates voices to US | Once delegation is active, manage the delegated packs in **US Voices**. They follow the US switch and play only through US. When the mod resumes independent operation it uses its previous private preferences. Settings are never copied between the two. |
| An alternative editor for official US | It edits the same US settings and may offer only a playback switch. Close it, then hold **Shift** while opening **US Voices** to reach the native window. Removing the editor and restarting keeps saved choices. |

The embedded framework adds no US window by itself. If your build includes the optional Icespar interface, it shares the official settings. Finish pending edits and close the current editor before opening another. The steps below describe the native window.

## Manage your packs

**Replacing a missing pack?** In **By target**, search for the target or old pack key, or filter by **Pack missing**. The list shows other packs for that target without counting them as matches. Click **Remove…** and check the target and full key. Confirming removes just that assignment, not the pack's files. Click **Assign** on the replacement you want. **By voice pack** lists matching pairs separately.

**Uninstalled a race?** Choose **Target not loaded**. Check the saved target and pack keys. Keep the assignment for a reinstall, or use **Remove…** and confirm just that pair. Other assignments and tuning stay in place.

**Can't find a race?** In **By target**, search by name, Def or source, or turn on **Include packless** above the list. A race listed only for browsing shows **No voice pack**. Only editable targets have an **Actions** button. Use **+ Variants** to see the race’s xenotypes. With Biotech, **Human** and **Baseliner** share a heading but remain a race and a xenotype. Browsing never assigns a pack.

## Nothing playing?

- **Muted** means US volume is zero. Use **+** or the slider at the top, or enter a percentage such as `12.5`. New adjustments use tenths of a percent. The input shows extra digits for saved values near zero or full volume. Viewing them leaves them unchanged.
- **Off** means US playback is disabled. Choose **Output → Enable** or click **Enable US playback** in **Voice packs**. Assigning a pack does not switch playback on. **Disable** keeps volume and assignments. For **Off · Muted**, enable playback and raise the volume.
- Open **Why no sound?** Check current output, then refresh the records for this game. Search by name, full instance ID or action ID. Expand **Details** to see the tick, action, sound source and request result. When a later state is available, switch between **Last event** and **Last state**. Old records remain after you turn US off. A dispatch only means playback was requested at that time.
- Click **Find packs** and open **Actions** on the matching row. Check the switch. For actions such as Work, Attack and Equip, choose **Any** or **Command**. Command requires an active order for a player-controlled pawn. For **0× · Muted**, choose **1×** to set the action volume multiplier to 1. **Inherit** removes just that override. The inherited volume may also be zero.
- For a custom action triggered only by selection, choose **Any**. Selecting a pawn gives it no active order. **Command** can silence that action, and its parent may not take over.
- Removing a missing xenotype pack assignment leaves the xenotype’s tuning in place. If the race still has a pack and the xenotype is loaded, search for the xenotype in **By target**. Check both names, open **Actions** and choose **Inherit** for the affected setting under **This target**.
- If only some sounds from an older pack have disappeared, update the pack. Its regular sounds can still work. A pack that supplied only backup sounds needs an update or a replacement.

## Check versions and report an issue

After changing languages in the main menu, reopen **US Voices**. If you see `HostInactive` or another mod cannot save its voice settings, keep the new language, exit the game completely and restart. Keep your settings. If the problem persists, check the versions of all mods providing the sound service.

A startup notice saying **active for compatible mods** lists the mods that cannot use US. Other compatible mods can still work. If you see **US did not start**, the shared service is unavailable. Update the affected mods as complete packages and restart. Check for old copies if the warning persists. Changing load order or moving individual DLLs between mods won't fix incompatible versions.

If only the optional interface is missing, use the native window. For Icespar, check that a single compatible copy is enabled. If the menu shortcut is missing, try **Mod Settings → Universal Squeaker**.

In the native **US Voices** window, click the version beside the title to open **About Universal Squeaker**. Another mod may provide the loaded Framework. Its version can differ from the official Mod version. Click **Close** or press Esc to return to the same page.

**Copy diagnostics** copies an English summary of the build, Framework version, provider and status, Bootstrap protocol, game version and US playback switch. Share it if you choose. US sends nothing automatically. If settings won’t open, check the Mod's `version.txt` and look for `usdiag US Bootstrap` in the game log. Include the affected mod names and startup message.

## Fine-tune a response

- In **Output**, drag the response frequency slider or enter a positive multiplier such as `1.375`. Use **Fade start** and **Maximum distance** to set the range for spatial sounds.
- **Output** also lets you scale response chance by Talking ability and enable **Easter egg sounds**. If an action has only Easter eggs for the current age group, disabling them can silence that action.
- In **Voice packs**, open **Actions** beside your target. **This target** applies to all instances of that definition. **Type defaults** applies to the entire category. **Inherit** removes one override at the selected level. **Back** returns to your list.
- **Relevant actions** includes mappings from assigned packs, inherited race audio, tuning and settings that need attention. Expand a group with **+**. Overrides and problems stay visible. **All actions**, type defaults and searches by name or full ID include independent child actions. A mapping alone cannot guarantee playback.
- **Assign** chooses audio. **Review** previews an author's suggested tuning separately. Check the target, source IDs and listed actions before choosing **Change**. Each pack can suggest a different source. Only one can be selected for a target, and it can affect the other packs on that target in the same product. Unassigning keeps that choice.
- To inspect an existing choice or choose another source, open **Actions → This target** and choose **Change** beside **Behaviour source for this target**.
- **Not configured** means this target has no recorded choice. Confirm **Inherit / no explicit source** to record that choice. Neither state applies a recommendation automatically. The confirmation lists actions named directly by the sources. Child actions can inherit settings such as compatible intervals. Base chance and shared cooldown rules apply only to the named actions.
- Confirmation replaces this target's snapshot and saves all current settings immediately, including pending edits. Pack choices and player overrides stay in place. If the source is missing, a valid snapshot can still supply tuning. Cancel to keep it. **Inherit / no explicit source** clears this target's binding and snapshot. Broader settings can still apply.

**Why does another pack play less often?** Starting with Framework 0.8.6, a source can change an action’s base chance or how it shares a cooldown with other actions on the same pawn or object. Checking that cooldown decides whether this action must wait for it to end. Extending it on dispatch can delay other actions. The action still has its own interval. Leave the source unselected to keep the usual rules.

Open **Why no sound? → Details** to review a decision. If a source changed the base chance or shared cooldown, the details show those settings and their origin at the time. Changing sources leaves earlier decisions intact. An older Framework may ignore the new settings and play an action even when its base chance was zero. To keep it silent, set it to **Off** in **Actions**.

If the window reports `HostInactive` just after changing the game language, quit and restart RimWorld in the new language. Keep your settings file.

Click away or press Enter to save a valid number. Esc cancels the current entry. **If US rejects a value or recovers an interrupted edit**, check the field and click **Apply**, or cancel just that edit. Until you decide, Esc, switching pages and closing the window leave the field open.

If US couldn't write the file, check that the settings folder is writable, then click **Retry**. Discarding this window's unsaved changes won't undo a completed write. **Saved but not yet applied** means the file was written. Playback can still reflect earlier settings while US retries. If the message persists, restart the game to reload the saved choices.

## Upgrade or restore settings

Official US keeps `Config/Mod_<folder>_UniversalSqueakerMod.xml`. The folder name matters. Embedded mods keep their own files. If a pack appears missing after switching between local and Workshop installations, check the folder, target and pack before reassigning it.

| Previous settings | Playback after upgrade |
| --- | --- |
| Fresh install or explicit reset | Enabled, with no assigned packs |
| Valid v1 with `Fallback`, `Remix` or no mode field | Enabled, using regular sounds from assigned packs |
| v1 with `Vanilla`, `Disabled` or a readable but unknown mode | Disabled. Choose **Output → Enable** to use assigned packs. |

The old `useFallbackTable` switch has no effect. Private fallback tables are left untouched. Existing assignments, including missing packs, volume, action overrides and saved behaviour snapshots carry over.

Opening settings leaves the v1 file in place. On the first save US preserves the original beside it as `.v1.bak` or `.v1-….bak` before writing v2. If the original cannot be read safely or backed up, US refuses to overwrite it.

- **Sound service unavailable** or read-only settings can indicate a locked or unsupported file. Note the reason, such as `ConfigDocumentFieldUnrecognized`. Close other programs using the file and try **Retry** if available.
- If necessary, quit RimWorld and back up the affected file. Restore a copy for that same mod and folder with a matching build, or move just that file out of `Config` to start fresh. Leave saves and other mods' files in place.
- Before downgrading, quit RimWorld and keep a copy of the v2 file. Restore that mod's v1 backup under its original XML filename before launching the older build.
