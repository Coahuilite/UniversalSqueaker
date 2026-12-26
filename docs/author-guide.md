# Creating voice packs and mods

[Home](../README.md) · [中文](author-guide-zh.md) · [Player guide](player-guide.md)

The [Pocket Chirps example](examples/ResourcePack/) gives human pawns sounds for selection and drafting. It uses sounds from RimWorld and US. Give your mod and its definitions unique IDs before distributing your own version.

## For voice-pack authors

Start with the [XML sample pack](examples/ResourcePack/). Its [About.xml](examples/ResourcePack/About/About.xml) declares the official US dependency and load order. For a [single human greeting](voice-packs-zh.md#给人类角色加一声选中回应), replace the contents of the pack’s `declaration` with the lines below, then assign the pack in **US Voices**. XML alone is enough for existing actions.

```xml
<subject>Human</subject>
<sounds><Select>Pawn_Boomrat_Call</Select></sounds>
```

- **Choose a sound.** Write the exact `SoundDef.defName` for a base-game sound, [your own recording](examples/RecordedVoice/) or another mod’s sound. Remove old `core/`, `self/` and package prefixes. Declare required providers in your mod’s metadata. US looks up the game’s final definition when a pack or table references it, then checks where it can play. For a pawn, use an in-map `MapOnly` sound.
- **Choose an action.** Use a built-in name such as `Select` or `<li action="example.worker/Finished">MySound</li>` under `sounds`. Actions without a usable sound yield to other candidates. If the winning action is muted, on cooldown or rejected, that opportunity ends.
- **Add an event.** Declare it once and [report the actual subject](examples/DeclaredNotification.cs) through `UniversalSqueaker.Authoring.dll`. A successful notification means the input was processed. See the [author guide](voice-packs-zh.md) for action IDs, inheritance and timing.
- **Embed US.** Follow the [Worker setup](voice-packs-zh.md#把框架嵌入自己的模组) and [host code](examples/EmbeddedHost.cs). Merge the complete `1.7/` folder into your host and reference Hosting as well as Authoring. Worker can enable its own Human pack. Providing the pack gives Worker no authority to change Human action settings. All active framework providers, including the official Mod, must use the same build. Updating one in isolation can prevent every host from connecting.

[More examples](examples/) · [Migrating earlier packs](voice-packs-zh.md#迁移已有声音包) · [Audio selection rules](voice-packs-zh.md#可选的最终回退表) · [Fifteen official actions](examples/OfficialFifteen.xml)

## How it works

| Question | What decides it? |
| --- | --- |
| Which pack applies? | A pack names a Def. US resolves it against the actual loaded definitions. Pawns can also have a xenotype. |
| Does Fallback still use pack backups? | Yes. In 0.8.2, **Use fallback table** is off by default. It controls only the final table in Fallback mode. When enabled, the table is considered after all eligible pack sounds and matching backups. |
| Who is cooling down? | Each object has a `ResponseSession`. A carried item keeps its own cooldown. |
| What triggers a response? | Map and world selectors report actual selections. Specialized adapters supply available facts. A mod that knows about a new event can report it. |
| Where does the sound originate? | Map objects use their position or their holder's. A world selection uses camera feedback, never a borrowed colony map cell. |

[Core](../Source/UniversalSqueaker/Core/) decides eligibility, cooldowns, selection and modulation. [Kernel](../Source/UniversalSqueaker.Kernel/) provides the game audio adapter and returns the playback receipt to the same session for settlement. The [native window](../Source/UniversalSqueaker.RimWorld.Entry/) uses the official settings session. The [Icespar adapter](../Source/UniversalSqueaker.UI.Icespar/) and [switching mechanism](../Source/UniversalSqueaker.RimWorld.Entry/OptionalSettingsPage.cs) remain available for separate development builds.

## For contributors

Start with [contribution guidance](../CONTRIBUTING.md), the [package layout](mod-structure-reference-zh.md) and [build and verification guide](build-and-debug.md). Use the [subsystem index](development/subsystems.md) to distinguish service and management responsibilities.

| Document | Purpose |
| --- | --- |
| [Specification index](specification.md) and [decisions](archive/0.8/p0.md) | Check the version and scope of each guarantee. |
| [Implementation map](development/specification/implementation.md) and [remaining acceptance](../TODO.md#remaining-acceptance) | Follow a caller and check remaining gaps. |
| [Release process](release-runbook-zh.md) and [privacy gate](push-privacy-gate.md) | Prepare a delivery. |
| [Documentation index](README.md) | Find current guides and evidence by revision. |
