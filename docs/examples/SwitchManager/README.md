# US playback switch

This example replaces the US editor with a single playback switch. Install the official Universal Squeaker Mod and load the example after it. Only US owns the settings file. The example has no US assembly reference, Framework image, Bootstrap, manifest or private settings.

Build with the RimWorld 1.7 compiler references described in [Build and debug](../../build-and-debug.md). From the repository root, run the following command with `$rimWorld17Dir` set to that reference directory.

```powershell
dotnet build docs/examples/SwitchManager/SwitchManager.csproj -c Release "-p:RimWorld17Dir=$rimWorld17Dir"
```

Install the resulting `docs/examples/SwitchManager/bin/Release/SwitchManager` folder as a separate Mod. Open US from its usual menu or Mod Settings. A click queues the change and requests a save. Close the window and hold Shift while opening US to reach the native editor. After removing the example and restarting, US reads the same committed choice.

## Presentation API

[SwitchManager.cs](SwitchManager.cs) discovers the official Mod's public `Instance` and uses `CreateDelegate` to call `AcquirePresentation("us.playback", 1, Show)`. The product checks the actual calling assembly and the launcher it supplies. Call from the Mod's own assembly on the game thread. A missing method, incompatible signature or null grant leaves the current editor in place.

A grant contains `Open` and `Release`. The registered `Show` callback opens the manager's own Verse window. A manager can also call it from its own launcher. After adding that window to the current stack, call `Open(window)` from the same assembly. A null result means no session was granted. Preserve the current editor and its drafts. Call `Release()` between sessions to return control to US.

Each window receives its own delegate returning `(Status, Enabled, Detail)`. Pass null as the second argument except for `set`.

| Command | Result |
| --- | --- |
| `read` | Read the current switch and save state. A null switch means the value is unavailable. |
| `set` | Supply a Boolean. `Queued` means the product accepted an edit. |
| `save` | Commit pending window edits. `Unchanged` means there were no outstanding edits. |
| `retry` | Retry the failed operation. A committed file awaiting publication needs only publication repair. |
| `discard` | Withdraw this session's pending edits. Committed changes remain in place. |
| `close` | Request a save and close. A failed save keeps the session open. A successful close invalidates its delegate. |

Check `Detail` for `PublicationPending` even after a successful save. A `Rejected` result includes the reason. A stale window receives `PresentationExpired` and must stop issuing commands.

After a successful `close`, let Verse remove the window before calling `Release()` or opening another editor. If your launcher fails after acquiring the editor, US revokes its delegate and requests closure. The native editor can then recover pending edits. File errors returned to a replacement editor omit private paths.
