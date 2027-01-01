# EVERY THING IN THE WORLD ANSWERS

![Universal Squeaker Overview](https://raw.githubusercontent.com/Coahuilite/UniversalSqueaker/main/docs/workshop/images/en-01.png)

Click a colonist for a greeting. Select a stack of steel for a crisp *clink*. Pick a settlement on the world map for a distant bell.\
Yet US doesn’t stop at clicks—hands off the mouse, colonists can still respond when working, eating, chatting, wounded or breaking down.

**Universal Squeaker (US)** is a sound framework for RimWorld 1.7 built directly on **Thing** and **WorldObject**—anything defined on a map or the planet can answer through a voice pack.

- **Requirements** — RimWorld 1.7 only · Requires [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) · [Find related mods](https://steamcommunity.com/workshop/browse/?appid=294100&searchtext=Universal+Squeaker) · Preferences stay outside your saves.

## Get started in three steps

**Lost sound after enabling US?** US includes no recordings. When US takes over a pack that worked on its own, you still need to assign it in US.

1. Enable [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) → Universal Squeaker → a compatible voice pack. Enable any required race mods too.
1. Open **Universal Squeaker** on the main menu or **US Voices** in Options. In **Voice packs**, search for the target or pack name.
1. Check the target and pack name, then click **Assign** in that row. Try a supported action in game. For a selection sound, click an awake colonist of the matching race who is under your control and isn’t downed.

**Review is optional.** Assigning a pack selects its audio. If it offers tuning, click **Review** to see the target and affected actions. Changing the behaviour source also affects other packs on that target.

![Thing, WorldObject & Actions](https://raw.githubusercontent.com/Coahuilite/UniversalSqueaker/main/docs/workshop/images/en-02.png)

## Two core domains & action scope

- **Thing (everything on a map)** — Pawns (including xenotypes), animals, items, buildings and any modded ThingDef match directly by defName.
- **WorldObject (planet map)** — Settlements, caravans and sites use independent camera audio without borrowing colony coordinates.
- **Interactive & autonomous** — Selection cooldowns run per instance; Pawns get 15 interactive and autonomous built-in actions, while other Things and WorldObjects support selection and custom mod events.

![Get Started](https://raw.githubusercontent.com/Coahuilite/UniversalSqueaker/main/docs/workshop/images/en-03.png)

*Sample packs shown above are for UI reference; Ratkin and Kiiro require packs made for their races.*

![Mixing & Diagnostics](https://raw.githubusercontent.com/Coahuilite/UniversalSqueaker/main/docs/workshop/images/en-04.png)

## Mixing & diagnostics

- **Volume and frequency** — Set volume at the top. In **Output**, adjust **Response frequency** and how far sounds travel. Use **Actions → Relevant actions** to turn off specific sounds.
- **No sound?** — Confirm assignment, playback toggle and volume; then open **Why no sound?**, click **Refresh** and search by name to read the exact decision.
- **Upgrading** — Back up settings and replace older installs cleanly (including embedded hosts). Old modes, backup sounds and the built-in Ratkin table are retired. See the [upgrade guide](https://github.com/Coahuilite/UniversalSqueaker/blob/main/docs/player-guide.md#upgrade-or-restore-settings).
- **Autonomous hosts** — Mods embedding US independently keep their own controls in their own settings.

![For Mod Authors](https://raw.githubusercontent.com/Coahuilite/UniversalSqueaker/main/docs/workshop/images/en-05.png)

## For mod authors

A few lines of XML cover all 15 built-in actions—no C# needed. The repository ships an Ogg folder template and behavior-source examples; use C# for custom events or to embed the US framework directly.

[Player guide & upgrades](https://github.com/Coahuilite/UniversalSqueaker/blob/main/docs/player-guide.md) · [Author & tech guide](https://github.com/Coahuilite/UniversalSqueaker/blob/main/docs/author-guide.md) · [Voice packs & SDK (ZH)](https://github.com/Coahuilite/UniversalSqueaker/blob/main/docs/voice-packs-zh.md) · [Pocket Chirps · XML](https://github.com/Coahuilite/UniversalSqueaker/tree/main/docs/examples/ResourcePack) · [Recording template](https://github.com/Coahuilite/UniversalSqueaker/tree/main/docs/examples/RecordedVoice)\
[Coahuilite on GitHub](https://github.com/Coahuilite) · [Project source](https://github.com/Coahuilite/UniversalSqueaker/tree/main) · [Issues & suggestions](https://github.com/Coahuilite/UniversalSqueaker/issues)

---

Showcase pawns from [NewRatkinPlus](https://steamcommunity.com/sharedfiles/filedetails/?id=1578693166) and [Kiiro Race](https://steamcommunity.com/sharedfiles/filedetails/?id=2988200143). Your voice pack determines which race mods you need.
