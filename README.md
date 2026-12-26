<a href="About/Preview.png"><img src="About/ModIcon.png" align="right" width="84" alt="Universal Squeaker mod icon"></a>

# Universal Squeaker

**English** · [简体中文](README.zh-CN.md) · [**Download 0.8.2**](https://github.com/Coahuilite/UniversalSqueaker/releases/tag/v0.8.2) · [0.8.2 player guide](https://github.com/Coahuilite/UniversalSqueaker/blob/v0.8.2/docs/player-guide.md) · RimWorld **1.7** only

With a matching voice pack, Universal Squeaker (US) lets pawns, items, buildings and world objects respond to you. Click a colonist to hear a greeting, a stack of steel for a clink or a settlement for a bell.

**This branch covers the unreleased US 0.8.3 development candidate with Framework 0.8.4.** Before switching from 0.8.2, [back up your settings and check the upgrade steps](docs/player-guide.md#install-us-for-rimworld-17).

**[Try it now](#hear-your-first-response)** · **[Make a voice pack](#make-a-voice-pack)** · **[How it works](#how-it-works)** · [Report an issue](https://github.com/Coahuilite/UniversalSqueaker/issues)

## Hear your first response

**US includes no recordings or assignable voice packs.** Playback starts enabled, but a fresh install is silent until you assign a pack.

1. Copy the entire [Pocket Chirps example](docs/examples/ResourcePack/) folder into RimWorld’s `Mods/` as `ResourcePack/`. It uses sounds from the base game.
2. Enable [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) → Universal Squeaker → **Pocket Chirps**, in that order.
3. Open **US Voices** from the main menu or Options. Search for **Pocket Chirps**, check that the target is **Human** and click **Assign**.
4. Select an awake, player-controlled human colonist who isn’t downed. Try another right away. Each pawn has its own selection cooldown.

**No sound?** Check **US Voices → Output → Enable** and the volume. Then open **Why no sound?** and refresh the records for this game. [Player guide](docs/player-guide.md)

## Make a voice pack

For existing actions, XML is enough. Start with [PocketChirps.xml](docs/examples/ResourcePack/Defs/PocketChirps.xml) to see how selection, movement and drafting map to sounds. The [author guide](docs/author-guide.md#for-voice-pack-authors) covers recordings, pack volume and migrating older packs.

[Use your own recording](docs/examples/RecordedVoice/) · [Browse built-in actions](docs/examples/OfficialFifteen.xml) · [Report a custom event](docs/examples/DeclaredNotification.cs)

## How it works

A pack targets a definition such as `Human`. Only regular sounds from assigned packs can play. The old playback modes, backup sounds and fallback tables have been retired.

Independent mods can share one Framework while keeping their own settings and cooldowns. Use each mod’s controls for its voices. The official US switch also covers voices explicitly delegated to US. An [alternative editor](docs/examples/SwitchManager/) changes those same US settings.

**Embedding US in a mod?** Compile the SDK sources from `UniversalSqueaker.Framework.zip` into your mod. Reference only Bootstrap `1.0.0.0` (protocol 1) among the US assemblies. See the [host guide](docs/author-guide.md#hosting-a-product), [SDK instructions in Chinese](docs/framework-sdk-zh.md) and [Companion example](docs/examples/Companion/).

[Specification](docs/specification.md) · [Subsystems](docs/development/subsystems.md) · [Implementation map](docs/development/specification/implementation.md) · [Build and verify](docs/build-and-debug.md) · [Contribute](CONTRIBUTING.md) · [All docs](docs/README.md)

---

By [Coahuilite](https://github.com/Coahuilite) · Derived from Squeaky Ratkin and distributed independently · [MPL-2.0](LICENSE) · [Release history](https://github.com/Coahuilite/UniversalSqueaker/releases)

Package ID `coahuilite.universalsqueaker` · Namespace `UniversalSqueaker` · Def prefix `US_` · Diagnostic prefix `usdiag`
