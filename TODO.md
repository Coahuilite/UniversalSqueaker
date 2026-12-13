# TODO

[0.7 development](docs/openspec/changes/us06-unified-subject-and-embedded/proposal.md) uses the split Kernel and Contracts.V07. Start with the [affected checks](docs/build-and-debug.md#select-the-checks-affected-by-a-local-change). The [0.6 baseline](docs/specification.md) and its FL release evidence stay on their original line.

## Next: service objects and embedded US

See [two Pawns and two copies of US](docs/openspec/changes/us06-unified-subject-and-embedded/design.md) and the [implementation map](docs/development/specification/kernel-evolution.md).

- [ ] **Simplify the response inputs.** Trace the same selection through a sampled frame and a direct `DecisionInput`. Identify which values can have one owner without losing explicit caller overrides or changing the snapshot seen by callbacks. Check the [combined Core and Kernel size](docs/development/specification/kernel-evolution.md#为什么每次响应少做了事代码却多了) separately from work per response. Keep [audio-only packs](docs/voice-packs-zh.md#给人类角色加一声选中回应) independent of native registration.
- [ ] **One session per object.** Carry the same instance through notification, selection, playback review and release. Take the next Thing or WorldObject adapter from a real consumer. Abilities come from what the object can report and do; a Pawn is already a Thing. Keep legacy settings scoped to their original targets.
- [ ] **Start without standalone US.** [Compile the author against the intended DLL](docs/build-and-debug.md#compile-against-the-dll-the-author-receives). The Kernel owner needs a cooperating mod to start the service without constructing the standalone Mod or borrowing its settings file. Follow a notification through to the selected service.
- [ ] **Elect once and enforce the result.** With two cooperating hosts, reverse their load order and follow the [winner](docs/openspec/changes/us06-unified-subject-and-embedded/election.md) through registration, actual output and settings ownership. Keep compatible clients even when their own copy loses. Establish the result separately on each supported game target before freezing author binaries.

## Open work and acceptance

- [ ] **0.7 subject admission.** On each authorized game target, verify the final loaded Def, cross-database ambiguity, unsupported host, partially usable audio vs a completely unbound pack, and an already installed author comp. Check the player warning and the surviving pack's actual selection separately.
- [ ] **Choose the split CI and release path.** Reuse the [split package and external caller](docs/build-and-debug.md#compile-against-the-dll-the-author-receives). The [script review](docs/development/specification/kernel-evolution.md#为什么全量验证不能替代拆分包检查) identifies which checks belong to the FL monolith and which restores run unnecessarily.
- [ ] **Check despawn in each game target.** The split candidate now defers cleanup until departure is confirmed. With a later patch vetoing despawn, check the same session, deadlines, membership and sustained sound. Then allow departure and check that the sound ends once. See the [source finding and native acceptance conditions](docs/development/specification/open-issues.md#despawn-被取消时的会话寿命).
- [ ] **Native acceptance** — the runtime owner verifies RW1.7 audio, rendering, UI interaction (including physical input, focus and IME), lifecycle and any performance claim on the exact 1.7 pair. Keep the outstanding RW1.6 native configuration, rendering/input, audio and diagnostic checks at their [retained scope](docs/development/ui-attack-20261110.md). Build, stub and prior native results retain their original scopes.
- [ ] **Neutral model coverage** — the neutral model and independent author entry points remain supported. High-level `Respond` and `Review` still have an [evidence gap](docs/development/specification/open-issues.md#内核检查覆盖). A complete native host belongs to the next change above.

## Retained monolith and release evidence

- [ ] **Hosted RW1.6 CI.** The [workflow](.github/workflows/ci.yml) pins FL `83e8b7a`. Earlier CI and privacy runs `47192211547` and `47192211479` covered the integration at `bb2b9f0`. Check the actual input, verification and staging for the pair being accepted.
- [ ] **PackCards Host.** The [retained red case](docs/build-and-debug.md#current-local-engineering-evidence-2026-11-14) targets the absent `pack-card-row-expand#us.sang` control. Resolve that UI interaction separately; do not skip the case.
- [ ] **Formal `v0.6.0-rc1` release.** Maintainers select the exact pair and authorize [publication](docs/release-runbook-zh.md). Keep the prior overall RC acceptance on its original pair and the [fifteen individual evidence gaps](docs/development/specification/evidence.md) open.

Earlier reviews and October/November 2026 checkpoints remain at `git show 537e930:TODO.md`. Current review and active lessons are in [LESSONS.md](LESSONS.md).
