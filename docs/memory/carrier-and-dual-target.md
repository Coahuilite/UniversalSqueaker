# Carrier and dual-target builds

- **Owner:** US build and packaging maintainer.
- **Applicability:** Universal Squeaker `0.6.x` production builds and packages. Legacy offline preview and earlier candidates retain their own profiles.
- **Authoritative sources:** [Build and debug](../build-and-debug.md), [adopted dual-target change](../openspec/changes/us06-fl09-dual-target/proposal.md), [Directory.Build.props](../../Directory.Build.props), [product project](../../Source/UniversalSqueaker/UniversalSqueaker.csproj).
- **Review triggers:** A carrier/API range, target-framework or game-reference change; a change in compiler receipts, package routing, acquisition or discovery; new hosted or native evidence.

## Match the carrier to the target

- Production consumes an explicit FerriteLib 0.9.x carrier within API `[0.9.0, 0.10.0)`. Do not fall back to 0.7/0.8, another checkout, a moving ref or the other target's DLL. Select the fixed ordinary Release carrier for the chosen target. Local US consumers do not rebuild FL or copy its DLL into the US package.
- RW1.6 uses the unchanged net472 entry and the 1.6 reference input; RW1.7 selects `UsRimWorldTarget=RimWorld17`, net10 and the matching native game and FL references. Package each target under its own LoadFolders route. Existing one-carrier callers remain 1.6-only.
- `Harmony17ArtifactPath` optionally selects the 1.7 compile-time Harmony reference. An explicit missing file fails. Omitting it retains the original Lib.Harmony graph; RW1.6 does not change. The fixed native candidate's Harmony selection, the compiler reference and installed Harmony are separate facts. Neither Harmony nor game assemblies ship with US.

## Identify what was consumed

Read the evaluated compiler receipt and inspect the staged payload. API/assembly versions and folder names do not identify the DLL the compiler used. Keep the US source, immutable FL producer, target/framework/configuration, package and actual runtime pair separate. The development CI may build the pinned public FL source for 1.6; formal release still requires the published-carrier pairing. Neither substitutes for native acceptance. See [paired-artifact and discovery lessons](../../LESSONS.md); the older FL 0.8 routes in the build guide are historical evidence.

- The Node and PowerShell 7 release acquirers both accept the historical five-line and target-stamped ten-line RW1.6 carrier receipts. Neither selects 1.7 or Dual, and offline rehearsal does not prove GitHub release flags. See the [script workflow](../build-and-debug.md#node-script-workflow) for the explicit inputs and recovery routes.
