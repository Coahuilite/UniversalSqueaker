# Creating voice packs and mods

[Home](../README.md) · [中文](author-guide-zh.md) · [Player guide](player-guide.md)

**Unreleased Framework 0.8.7 development candidate for RimWorld 1.7.** This guide covers Bootstrap protocol 1. For a published build, use the documentation from its release tag.

The [Pocket Chirps example](examples/ResourcePack/) gives human pawns sounds for selection, movement and drafting. It uses RimWorld recordings and a local sound definition. Give your mod and its definitions unique IDs before distributing your own version.

## For voice-pack authors

Start with the [XML sample pack](examples/ResourcePack/). Its [About.xml](examples/ResourcePack/About/About.xml) declares the official US dependency and load order. For a [single human greeting](voice-packs-zh.md#给人类角色加一声选中回应), replace the contents of the pack’s `declaration` with the lines below, then enable playback and assign the pack in **US Voices**. XML alone is enough for existing actions.

```xml
<subject>Human</subject>
<sounds><Select>Pawn_Boomrat_Call</Select></sounds>
```

- **Choose a sound.** Write the exact `SoundDef.defName` for a base-game sound, [your own recording](examples/RecordedVoice/) or another mod’s sound. Remove old `core/`, `self/` and package prefixes. Declare required providers in your mod’s metadata. US looks up the game’s final definition when a pack references it, then checks where it can play. For a pawn, use an in-map `MapOnly` sound.
- **Reuse a recording.** Install [Shared Recording](examples/SharedRecording/) and assign it to humans. The [XML](examples/SharedRecording/Defs/SharedRecording.xml) references one boomrat clip for both `Equip` and idle `Call`. With this pack selected and both variants available, the clip competes with a chick call at 3 to 1 for equipment and 3 to 7 for idle. Only the idle reference sets `volume` to `0.77`. Check **Why no sound? → Details** for the action, sound entry and clip's `SoundDef`.
- **Choose individual clips or a folder.** To use your own `Sounds/ExampleStudio/Clips/chirp.ogg` for both actions, set the single `clipPath` to `ExampleStudio/Clips/chirp`. Give each recording its own `SoundDef` with one `AudioGrain_Clip` for separate weights. Use the [folder template](examples/RecordedVoice/) when the game can pick any clip in a group. Pack weights choose among eligible packs, then variant weights choose within the selected pack. Neither changes the action's chance to respond.
- **Set a pack volume.** Framework 0.8.4 adds `<defaultVolume>0.65</defaultVolume>` beside `subject` in [Worker's declaration](examples/Worker/Defs/WorkerVoice.xml). The default is `1` when omitted. A variant or full entry with its own `volume` replaces the pack value, including when set to zero. Use finite, nonnegative values. For compatibility with 0.8.3, omit the new field and set individual volumes.
- **Choose an action.** Use a built-in name such as `Select` or `<li action="example.worker/Finished">MySound</li>` under `sounds`. Actions without a usable sound yield to other candidates. If the winning action is muted, on cooldown or rejected, that opportunity ends.
- **Add an event.** Declare it once and [report the actual subject](examples/DeclaredNotification.cs) from the declaring mod, on the game thread. Reference `UniversalSqueaker.Bootstrap.dll`. C# declarations, provider callbacks, notifications and capability calls require an accepted host. Register contracts in the Mod constructor after admission, before definition collection begins. Keep the same contract instance for object calls. Use the full ID for an XML notification. A successful call means the input was processed. Check dispatch and audible output separately.
- **Embed US.** Follow the [Worker setup](voice-packs-zh.md#把框架嵌入自己的模组) and [host code](examples/EmbeddedHost.cs). Independent products can share a Framework while retaining their own settings. Plain XML packs belong to the official product's catalog. A custom action and the pack mapping it must reach the same product.

[More examples](examples/) · [Migrating earlier packs](voice-packs-zh.md#迁移已有声音包) · [Audio selection rules](voice-packs-zh.md#启用与选音) · [Fifteen official actions](examples/OfficialFifteen.xml)

## Tune an action without copying it

**All three attributes are optional.** With Framework 0.8.6 or later, add the ones you need to an action in a `UsBehaviorSourceDef`. [Quiet Patrol](examples/QuietPatrol/) includes [a complete pack and source](examples/QuietPatrol/Defs/QuietPatrol.xml).

```xml
<action key="us.core/Select" chance="0.45" interactionIntervalSeconds="3" writeSharedCooldown="false" />
<action key="us.core/Wounded" checkSharedCooldown="false" />
```

Assign the pack to humans. Under **Actions → This target → Behaviour source for this target → Change**, choose `example.quietpatrol/QuietPatrol`. Assignment alone leaves the timing unchanged. The chosen source affects all packs for this target in this product. Unassigning a pack keeps the choice. Choose **Inherit** to clear it and its snapshot.

To offer a shortcut, use `<declaration recommendedBehaviorSource="example.quietpatrol/QuietPatrol">` on the **voice pack**. US 0.8.6 with Framework 0.8.7 shows **Review** for an available source at the exact target in the same product. Supply the full source ID. The hint is optional. Missing or conflicting source definitions leave the audio usable. Older services ignore this attribute. Choosing a source still requires player confirmation.

- `chance` replaces the action’s base probability with a finite number from 0 to 1. Events still apply their probability factor and activity, capped at 1. States use the base probability and apply activity to the wait after success. Talking remains a separate check. A failed roll ends the opportunity, even at zero.
- `checkSharedCooldown` controls whether a simulation attempt must wait for the cooldown shared by this subject’s actions. Wounded above can respond during that cooldown, but must still wait for its own interval. Selection, drafting and undrafting use real seconds. The ordinary policy also exempts Death and MentalBreak. Explicitly setting this attribute where checking is impossible rejects that target’s source. Mixed-clock actions can use it for simulation attempts.
- `writeSharedCooldown` controls whether dispatch or an indeterminate result extends that cooldown. Selection above can respond after three real seconds without delaying the next simulation response. Neither flag clears an existing deadline or brings a scheduled state check forward.

Omitted fields retain broader target or action defaults. An exact xenotype can change one field without replacing the rest. Explicit zero and false survive. These source attributes apply only to the named ID. In `UsActionDef`, the element names remain `chance`, `checkShared` and `writeShared`, and declaration probability can still follow `baseAction`. Existing player overrides retain priority. Check **Why no sound? → Details** for the original decision and source.

An older Framework rejects new declaration attributes independently of valid audio mappings. Framework 0.8.5 can retain optional saved fields while ignoring their effects. On downgrade even `chance="0"` can allow sound again. Use the player’s action switch to keep an action off. Hosts relying on the new behaviour should require Framework 0.8.6.

## Hosting a product

1. Use the [SDK build instructions](framework-sdk-zh.md#从交付包编译) for RimWorld 1.7 and .NET 10. Compile the delivered `SDK/*.cs` into your Mod assembly. Load Harmony before the host. The only US assembly to reference is `1.7/Assemblies/UniversalSqueaker.Bootstrap.dll`. Keep the signed Framework DLL and its manifest together under `1.7/UsFramework/`, outside the game's assembly scan.
2. In `Manifest.xml`, add a `Requirement` next to the unchanged signed `Candidate` inside `UsFramework`. Use your own package ID. The [Worker example](voice-packs-zh.md#组装-worker) specifies `target="RimWorld17"`, `protocol="1"`, `min="0.8.4"` and `maxExclusive="1.0.0"`. Choose a range covering the versions you support. A consumer can omit the candidate and image if another active package supplies a compatible one.
3. Call `UsHost.Attach(content)` directly in your Mod constructor. On rejection, read `Failure` and skip US integration. After acceptance, register notifications and create a local `UsClient`. Before registering for the catalog, decide whether to call `DelegateTo`. Keep an `EmbeddedSettings` instance even when requesting delegation. The catalog callback opens the file only if your product retains control, including when the intended recipient fails to attach. Waiting for `IsReady` here would prevent initialization.
4. Check `IsReady` before runtime use and `EmbeddedSettings.Writable` before editing. Call `Tick()` on the game thread and `Flush()` on close. Track pending saves and pending publication separately. Worker can [replace a Work override](examples/CommittedOverride.cs) for Human within its own catalog. Other products keep independent values. With successful delegation, only the recipient manages playback. Worker keeps its private file for use after withdrawal and restart.

Reference built-in actions such as `us.core/Move` from as many products as needed. Give every new action or notification a globally unique ID. Duplicate declarations conflict even across autonomous products.

**Editing one field.** [Worker](examples/EmbeddedHost.cs) uses `CommitFields` to set or clear the volume of Human Select. Omitted fields keep their values, `null` restores inheritance, and `0` and `false` are explicit. `QueueFields` accepts a pending edit. `CommitFields` writes the file first. Check `PublicationPending` separately. [QueueOverride and CommitOverride](examples/CommittedOverride.cs) still replace a complete row. An unsafe replacement is rejected.

For optional settings to survive a service change, compile the 0.8.5 SDK into the product and require Framework 0.8.5 or later within the compatible range. Bootstrap protocol 1 and settings format v2 stay the same. Loading a newer service does not update the reader compiled into an older host.

**Choosing a minimum version.** [Worker](examples/EmbeddedHost.cs) requires 0.8.4 for its new XML field and `UsClient.PackVolume`. [Companion](examples/Companion/README.md) uses the earlier features and can keep `min="0.8.3"`. To check an upgrade, retain the earlier compiled Companion, update Worker with a compatible signed image and SDK, then check `FrameworkVersion` in both load orders. Both hosts must trust the same signing keys.

On the game thread, `client.PackVolume("WorkerVoice")` reads the declared default of your own pack, even after delegation. This read-only capability is `us.audio.packVolume` major version `1`. It excludes entry overrides and player settings. Handle a missing capability or unavailable pack as `null`. A zero result is an explicit volume.

**When a condition depends on a provider.** Notification restrictions can use only facts already registered when you declare the contract. [Companion's constructor](examples/Companion/CompanionMod.cs) declares `example.companion/Arrived` first. After provider registration, the [HomeArrival action](examples/Companion/Defs/CompanionSounds.xml) requires both `example.companion/Arrived/Notification` and `example.companion/ViewingHome`. The event handler reports the original arrival contract once. Map the voice to the conditional action.

The first valid call considers all mounted packages, including hosts whose constructors have yet to run. Each image is verified before identical copies are combined. After excluding conflicting digests with the same version and signed time, the highest compatible host count wins, then the highest version, then the newest signed build time. A host whose image loses can still connect if the selected version satisfies its range. The service needs both a trusted image and a compatible host.

**Upgrading from Hosting and Authoring.** Exit the game and back up Config. Replace the old Hosting, Authoring, Kernel and manifests together for every active legacy host. Recompile the clients while retaining package IDs, folder names and settings paths. Mixing old loaders with Bootstrap can prevent the US service from starting. Within protocol 1, keep the shared Bootstrap contract stable and raise `min` when requiring a newer API or XML feature. Use a development package only with matching development trust keys.

On first authorized save, the SDK backs up the original v1 file before writing v2. New installs start enabled. Legacy Fallback, Remix and an omitted mode migrate to enabled. Vanilla, Disabled and unknown modes migrate to disabled. Check the switch and ordinary pack assignments if an upgrade starts silent.

## How it works

| Question | What decides it? |
| --- | --- |
| Which pack applies? | A pack names a Def. US resolves it against the actual loaded definitions. Pawns can also have a xenotype. |
| What can play? | With playback enabled, only assigned ordinary mappings qualify. For each pawn action, the xenotype is checked first, then the race. Legacy `<fallbacks>` is ignored with a pack diagnostic. Move desired sounds into `sounds` or `entries`. VF1 tables and the old playback modes are retired. |
| Who is cooling down? | Each product tracks each object in a separate `ResponseSession`. A carried item keeps its own cooldown. |
| What triggers a response? | Map and world selectors report actual selections. Specialized adapters supply available facts. The declaring mod reports its own custom events. |
| Where does the sound originate? | Map objects use their position or their holder's. A world selection uses camera feedback, never a borrowed colony map cell. |

Framework contains both Core and Kernel. [Core](../Source/UniversalSqueaker/Core/) decides eligibility, cooldowns, selection and modulation. [Kernel](../Source/UniversalSqueaker.Kernel/) provides the game audio adapter and returns the playback receipt to the same session for settlement. The [native window](../Source/UniversalSqueaker.RimWorld.Entry/) uses the official settings session. The [Icespar adapter](../Source/UniversalSqueaker.UI.Icespar/) and [switching mechanism](../Source/UniversalSqueaker.RimWorld.Entry/OptionalSettingsPage.cs) remain available for separate development builds.

## For contributors

Start with [contribution guidance](../CONTRIBUTING.md), the [package layout](mod-structure-reference-zh.md) and [build and verification guide](build-and-debug.md). Use the [subsystem index](development/subsystems.md) to distinguish service and management responsibilities.

| Document | Purpose |
| --- | --- |
| [Specification index](specification.md) and [candidate decisions](development/specification/p0-2.md) | Check the version and scope of each guarantee. |
| [Implementation map](development/specification/implementation.md) and [candidate acceptance](../TODO.md#p0-kernel-boundaries-and-host-compatibility) | Follow a caller and check remaining gaps. |
| [Release process](release-runbook-zh.md) and [privacy gate](push-privacy-gate.md) | Prepare a delivery. |
| [Documentation index](README.md) | Find current guides and evidence by revision. |
