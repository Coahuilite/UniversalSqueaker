# Companion Chirps

Companion is an autonomous RimWorld 1.7 Mod. It uses the game's chick call for human selection, movement and completed go-to orders on a viewed home map and a metal drop clip for steel selection. The only required Mod is Harmony.

## Build from an embedded delivery

Use the .NET 10 SDK. Set `$payload` to the absolute path of the extracted `UniversalSqueaker.Framework` directory containing `SDK/` and `1.7/`. Keep it outside the Companion project. Set `$rw17` to the directory containing the RimWorld 1.7 compiler references and `$harmony` to the path of Harmony's `0Harmony.dll`. From the repository root, run

```powershell
dotnet build docs/examples/Companion/Companion.csproj -c Release "-p:UsPayload=$payload" "-p:RimWorld17Dir=$rw17" "-p:Harmony17ArtifactPath=$harmony"
```

Omit the Harmony property to restore Lib.Harmony 2.4.2 from NuGet. Install the entire `docs/examples/Companion/bin/Release/Companion/` directory as a Mod. The project compiles the SDK into `Example.Companion.dll`, copies Bootstrap and the Framework image from the same archive, and adds the following requirement to the output manifest alongside the original candidate.

```xml
<Requirement packageId="example.companion" target="RimWorld17" protocol="1" min="0.8.3" maxExclusive="1.0.0"/>
```

To keep an older precompiled host, build once with the earlier protocol 1 delivery and retain that complete Mod directory outside the build output. Install it unchanged alongside a [Worker](../../framework-sdk-zh.md) built from a newer compatible delivery with the same trusted keys. Both hosts can use the elected Framework even when their own bundled candidate did not win.

## Choose sounds

Open **Mod options → Companion Chirps**. Playback starts enabled with neither pack assigned. Turn on **Chirp on human selection and move orders** for `CompanionHuman` or **Tap on steel selection** for `CompanionSteel`. The playback switch mutes Companion while keeping both choices. With the installation folder named `Companion`, the SDK stores them in `Config/Mod_Companion_UniversalSqueaker.xml`.

For both voices on one colonist, keep Worker autonomous and enable its human voice in **Worker Voices**. Select a human or give a drafted colonist a move order. Each product independently decides whether to respond to the same action. Selecting a stack of steel on the map uses Companion's separate steel pack. Neither product needs the official Universal Squeaker Mod.
