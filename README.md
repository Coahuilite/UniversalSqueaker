<a href="About/Preview.png"><img src="About/ModIcon.png" align="right" width="84" alt="Universal Squeaker artwork"></a>

# Universal Squeaker

**English** · [简体中文](README.zh-CN.md) · **0.8.1** · RimWorld **1.7** only

Give a colonist a greeting, a stack of steel a metallic tap, or a settlement a bell. Universal Squeaker (US) lets you assign sounds to pawns, items, buildings and world objects in RimWorld.

**[Play](#hear-your-first-response)** · **[Make a voice pack](#for-voice-pack-authors)** · **[Explore the code](#how-it-works)** · [Report an issue](https://github.com/Coahuilite/UniversalSqueaker/issues)

## Hear your first response

**Voice packs come separately.** To try US without recording anything, copy the [Pocket Chirps example](docs/examples/ResourcePack/) into RimWorld’s `Mods/` folder as `ResourcePack/`. It gives human pawns two selection sounds.

1. Enable [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) → Universal Squeaker → Pocket Chirps or another compatible voice pack.
2. Open **US Voices** from the main menu or Options. Search for the pack and click **Assign** beside the target. Installing a pack leaves it unassigned.
3. With Pocket Chirps assigned to **Human**, select an awake human colonist who isn’t downed. Try another right away. Each has a separate cooldown.

**No sound?** Open **US Voices → Why no sound?** and refresh the records. [Installation, tuning and troubleshooting](docs/player-guide.md)

If you only use a mod with US built in, use that mod’s controls. The separate framework download is for authors.

## For voice-pack authors

For existing actions, XML is enough. In your copy of [PocketChirps.xml](docs/examples/ResourcePack/Defs/PocketChirps.xml), replace the contents of `<declaration>` with these lines. Restart the game, assign the pack and select a human to hear the vanilla boomrat call.

```xml
<subject>Human</subject>
<sounds><Select>Pawn_Boomrat_Call</Select></sounds>
```

[Use your own recording](docs/examples/RecordedVoice/) · [Browse built-in actions](docs/examples/OfficialFifteen.xml) · [Report a new event](docs/examples/DeclaredNotification.cs) · [Embed US](docs/examples/EmbeddedHost.cs) · [Author guide](docs/author-guide.md)

## How it works

A pack names a target definition such as `Human`. When you select a pawn, [Core](Source/UniversalSqueaker/Core/) checks that pawn’s cooldown and chooses an eligible sound. [Kernel](Source/UniversalSqueaker.Kernel/) requests playback and returns the result to the same pawn’s `ResponseSession`. That’s why selecting one colonist leaves the next free to answer.

[Specification](docs/specification.md) · [Implementation map](docs/development/specification/implementation.md) · [Build and verify](docs/build-and-debug.md) · [Contribute](CONTRIBUTING.md) · [All docs](docs/README.md)

---

By [Coahuilite](https://github.com/Coahuilite) · Derived from Squeaky Ratkin and distributed independently · [MPL-2.0](LICENSE) · [Release history](https://github.com/Coahuilite/UniversalSqueaker/releases)

Package ID `coahuilite.universalsqueaker` · Namespace `UniversalSqueaker` · Def prefix `US_` · Diagnostic prefix `usdiag`
