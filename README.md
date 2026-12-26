<a href="About/Preview.png"><img src="About/ModIcon.png" align="right" width="84" alt="Universal Squeaker mod icon"></a>

# Universal Squeaker

**English** · [简体中文](README.zh-CN.md) · [**Download 0.8.2**](https://github.com/Coahuilite/UniversalSqueaker/releases/tag/v0.8.2) · RimWorld **1.7** only

Picture this… click a colonist and hear a greeting; click a stack of steel and hear a crisp clink; click a settlement and hear a bell ring out. Paired with a voice pack, Universal Squeaker (US) lets every pawn, item, building, and world object in RimWorld answer back.

**[Try it now](#hear-your-first-response)** · **[Make a voice pack](#make-a-voice-pack)** · **[How it works](#how-it-works)** · [Report an issue](https://github.com/Coahuilite/UniversalSqueaker/issues)

## Hear your first response

**US ships with no audio files; voice packs come separately.** To try it out without recording anything, copy the entire `ResourcePack/` folder from the [Pocket Chirps example](docs/examples/ResourcePack/) in this repository into RimWorld’s `Mods/` folder. It gives human pawns two selection sounds.

1. Enable [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) → Universal Squeaker → **Pocket Chirps** (or another compatible voice pack), in that order.
2. Open **US Voices** from the main menu or Options, search for the pack, check the target, and click **Assign** (installing a pack does not assign it automatically).
3. With **Pocket Chirps** assigned to **Human**, select an awake, non-downed human colonist to hear them respond. Select another right away—each pawn keeps its own independent cooldown.

**No sound?** Open **US Voices → Why no sound?** and refresh the records for this game. [Installation, tuning, and troubleshooting](docs/player-guide.md)

If you only use a third-party mod with US built in, manage its voices from that mod’s own controls. The separate framework package on the Releases page is for mod authors embedding US.

## Make a voice pack

For existing actions, XML is all you need. In your copy of **Pocket Chirps**, open [PocketChirps.xml](docs/examples/ResourcePack/Defs/PocketChirps.xml) and replace the contents of `<declaration>` with the two lines below. Restart the game, assign the pack, and select a human pawn to hear the vanilla boomrat call.

```xml
<subject>Human</subject>
<sounds><Select>Pawn_Boomrat_Call</Select></sounds>
```

[Use your own recording](docs/examples/RecordedVoice/) · [Browse built-in actions](docs/examples/OfficialFifteen.xml) · [Report a custom event](docs/examples/DeclaredNotification.cs) · [Embed US](docs/voice-packs-zh.md#把框架嵌入自己的模组) · [Author & tech guide](docs/author-guide.md)

## How it works

A voice pack targets a definition such as `Human`, and each object keeps its own `ResponseSession`. When you select a pawn, [Core](Source/UniversalSqueaker/Core/) checks that pawn’s cooldown and chooses an eligible sound; [Kernel](Source/UniversalSqueaker.Kernel/) requests playback from the game and returns the result to the same session. That’s why one colonist answering leaves the next free to respond right away.

[Specification](docs/specification.md) · [Subsystems](docs/development/subsystems.md) · [Implementation map](docs/development/specification/implementation.md) · [Build and verify](docs/build-and-debug.md) · [Contribute](CONTRIBUTING.md) · [All docs](docs/README.md)

---

By [Coahuilite](https://github.com/Coahuilite) · Derived from Squeaky Ratkin and distributed independently · [MPL-2.0](LICENSE) · [Release history](https://github.com/Coahuilite/UniversalSqueaker/releases)

Package ID `coahuilite.universalsqueaker` · Namespace `UniversalSqueaker` · Def prefix `US_` · Diagnostic prefix `usdiag`
