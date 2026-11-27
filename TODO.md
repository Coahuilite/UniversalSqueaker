# TODO

This is the action list for `0.6.x` with FL API `[0.9.0, 0.10.0)`. Use the assigned scope to choose work. The [build guide](docs/build-and-debug.md) owns the separate RW1.6/net472 and RW1.7/net10 routes and their existing evidence.

## Open work and acceptance

- [ ] **Hosted RW1.6 CI carrier pin** — `.github/workflows/ci.yml:29` (`FL_CARRIER_COMMIT`) currently pins an older FL commit lacking `IUiTextMetricsSource`. Keep it unchanged until the updated FL `0.9.x` commit is explicitly authorized and pushed, then update `FL_CARRIER_COMMIT` to that immutable public commit before running hosted 1.6 CI.
- [ ] **Hosted RW1.6 CI** — obtain the actual GitHub run for the current pair under maintainer authorization. Check that its compiler receipt names the immutable FL0.9 input and that the existing complete verification and artifact steps ran. A local build or package cannot close this gate.
- [ ] **Retained PackCards Host fixture** — keep the [known red preservation case](docs/build-and-debug.md#current-local-engineering-evidence-2026-11-14) visible. Its `pack-card-row-expand#us.sang` control is absent from the accepted page. Resolve the fixture's original interaction contract in a separately authorized slice; do not skip the lane or reinterpret it as passing.
- [ ] **Native acceptance** — the runtime owner verifies RW1.7 audio, rendering, UI interaction (including physical input, focus and IME), lifecycle and any performance claim on the exact 1.7 pair. Keep the outstanding RW1.6 native configuration, rendering/input, audio and diagnostic checks at their [retained scope](docs/development/ui-attack-20261110.md). Build, stub and prior native results retain their original scopes.
- [ ] **NonPawn native host boundary** — the maintainer decides whether and how to adopt a native host. Preserve the neutral model and independent author contracts; the [current specification](docs/specification.md) does not promise a complete native host. The [known high-level evidence gap](docs/development/specification/open-issues.md) remains open.
- [ ] **Formal `v0.6.0-rc1` release** — maintainers select the exact publishable pair and authorize publication via the [release runbook](docs/release-runbook-zh.md). Keep the [fifteen package-by-package human contract/result gates](docs/development/specification/evidence.md) and their actual evidence gaps visible. Preserve the earlier overall RC acceptance for its fixed pair; do not turn it into individual native PASS results or infer failures from missing per-package entries.

Earlier reviews and October/November 2026 checkpoints remain at `git show 537e930:TODO.md`. Current review and active lessons are in [LESSONS.md](LESSONS.md).
