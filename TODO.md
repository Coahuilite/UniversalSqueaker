# TODO

US maintains its own work list. The [current line](docs/specification.md) uses FL API `[0.9.0, 0.10.0)`. The [build guide](docs/build-and-debug.md) covers RW1.6/net472 and RW1.7/net10 separately.

## Next: service objects and embedded US

Start with [two Pawns and two copies of US](docs/openspec/changes/us06-unified-subject-and-embedded/design.md). The [implementation map](docs/development/specification/kernel-evolution.md) separates the merged line from the split candidate. This direction does not change what the current package requires.

- [ ] **One session per object.** The native adapter owner should first close the cancelled-despawn gap below. Keep the instance distinct from its settings, audio pool and location. The design covers Thing and WorldObject; take the first non-Pawn adapter from a real consumer, without imposing Pawn rules on it.
- [ ] **Start without standalone US.** The packaging owner should align the split author's Gate 37 inputs with the real package. The Kernel owner then needs a cooperating mod to start the service without constructing the standalone Mod or borrowing its settings file.
- [ ] **Elect once and enforce the result.** With two cooperating hosts, reverse their load order and follow the [winner](docs/openspec/changes/us06-unified-subject-and-embedded/election.md) through registration, actual output and settings ownership. Keep compatible clients even when their own copy loses. Establish the result separately on each supported game target before freezing author binaries.

## Open work and acceptance

- [ ] **Kernel lifetime on cancelled despawn** — the native adapter owner should keep the same session, deadlines and active sound when a later patch vetoes despawn. Confirm actual departure before cleanup; distinguish restored population membership from retained session state. See the [source finding and native acceptance conditions](docs/development/specification/open-issues.md#despawn-被取消时的会话寿命).
- [x] **Hosted RW1.6 CI carrier pin** — `.github/workflows/ci.yml:29` (`FL_CARRIER_COMMIT`) updated to immutable public FL `0.9.x` commit `83e8b7a08570a93c4594d6909fa8f26faebe1caa` (carrying Wave 1 `UiFontCapabilitySnapshot` / `UiImmutableChoices` and `IUiTextMetricsSource`).
- [ ] **Hosted RW1.6 CI evidence** — the merge record for `bb2b9f0` reports CI run `47192211547` and privacy run `47192211479` succeeded. For the pair being accepted, confirm the actual compiler input and completed verification and artifact steps from its own run. A green status on the earlier merge cannot establish that for another pair.
- [ ] **Retained PackCards Host fixture** — keep the [known red preservation case](docs/build-and-debug.md#current-local-engineering-evidence-2026-11-14) visible. Its `pack-card-row-expand#us.sang` control is absent from the accepted page. Resolve the fixture's original interaction contract in a separately authorized slice; do not skip the lane or reinterpret it as passing.
- [ ] **Native acceptance** — the runtime owner verifies RW1.7 audio, rendering, UI interaction (including physical input, focus and IME), lifecycle and any performance claim on the exact 1.7 pair. Keep the outstanding RW1.6 native configuration, rendering/input, audio and diagnostic checks at their [retained scope](docs/development/ui-attack-20261110.md). Build, stub and prior native results retain their original scopes.
- [ ] **NonPawn coverage on the current line** — the neutral model and independent author entry points remain supported. High-level `Respond` and `Review` still have an [evidence gap](docs/development/specification/open-issues.md#内核检查覆盖). A complete native host belongs to the next change above.
- [ ] **Formal `v0.6.0-rc1` release** — maintainers select the exact publishable pair and authorize publication via the [release runbook](docs/release-runbook-zh.md). Keep the [fifteen package-by-package human contract/result gates](docs/development/specification/evidence.md) and their actual evidence gaps visible. Preserve the earlier overall RC acceptance for its fixed pair; do not turn it into individual native PASS results or infer failures from missing per-package entries.

Earlier reviews and October/November 2026 checkpoints remain at `git show 537e930:TODO.md`. Current review and active lessons are in [LESSONS.md](LESSONS.md).
