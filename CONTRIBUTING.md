# 贡献指南 · Contributing

**0.8.x 研发候选，仅限 RimWorld 1.7 / net10.0。** 从[声音包与宿主指南](docs/voice-packs-zh.md)、[仓库与包结构](docs/mod-structure-reference-zh.md)或[实际调用方](docs/development/specification/implementation.md)开始。按[规格索引](docs/specification.md)核对适用范围，区分[架构目标](docs/openspec/changes/us08-embedded-framework/design.md)与[未完成事项](TODO.md)。

**0.8.x targets RimWorld 1.7 / net10.0 only.** Start with the [author guide](docs/voice-packs-zh.md), [package layout](docs/mod-structure-reference-zh.md) or [implementation map](docs/development/specification/implementation.md). Check the [scope of each specification](docs/specification.md) and the [open work](TODO.md) before relying on a design goal.

## 代码与内容 / Code and content

- `Source/UniversalSqueaker/Core/**/*.cs` 保持独立，不引用游戏、平台替身、原生对象或可变的进程全局状态。适配器负责游戏事实、资源和输出。原实例会话同步预留，按四种播放回执结算。
- Keep Core free of native references, platform doubles and mutable process globals. Adapters supply facts and perform output. Return the receipt to the same subject session for settlement.
- 宿主通过 `UsHost.Attach` 接入。服务不依赖官方 Mod、窗口或其设置文件。官方管理端健康并获权时宿主让出设置写入，保留各自偏好。不要把声明包、提供内核与取得管理权混为一谈。
- Keep the service usable without the official Mod, window or settings file. Hosts attach through Hosting and yield settings control to an active official manager. Keep pack ownership, kernel selection and write authority separate.
- 保留 `coahuilite.universalsqueaker`、`UniversalSqueaker`、`US_`、`usdiag` 和 [MPL-2.0](LICENSE)。声音包自己提供 `SoundDef` 和音频或明确声明资源依赖。默认包不带录音、Extras、鼠族回退表或 SR 的类型、资源、品牌与程序集。
- Content mods declare their own sounds and dependencies. Keep Squeaky Ratkin content separate. Pair English and ChineseSimplified Keyed entries. UI reads canonical settings without defining a second policy for scope or defaults.
- 不向存档写入永久业务数据。旧配置和第三方契约按原版本范围处理。变更承诺请先读[变更指南](docs/development/specification/changes.md)，不要从旧版预发布兼容决议推导新授权。
- Keep persistent preferences out of saves. Follow the [change guide](docs/development/specification/changes.md) for changes to public behavior and respect existing file formats.

## 验证与提交 / Verification and delivery

按[构建指南](docs/build-and-debug.md)选择受影响的检查。修改作者接口时，用交付包的 Authoring 和 Hosting 编译[外部调用方](tools/UniversalSqueakerExternalAuthorTests/UniversalSqueakerExternalAuthorTests.csproj)。改打包时分别检查官方模组和嵌入包的文件及清单。生产构建不依赖 FerriteLib。区分离线历史检查、当前编译与原生游戏观察。不要削弱期望或修改 golden 迁就实现。

Use the [affected checks](docs/build-and-debug.md). Compile external callers against the delivered Authoring and Hosting assemblies. For packaging changes, review both outputs and their distinct manifests. Production has no FerriteLib dependency. Report historical offline checks, current builds and native observations separately.

提交前审完整差异并执行[隐私检查](docs/push-privacy-gate.md)，使用 GitHub noreply 身份。推送前检查完整待推历史范围。远端配置、推送、PR、合并、标签、发布及分支或工作树清理均需维护者明确授权。

Review the full diff and run the [privacy audit](docs/push-privacy-gate.md) before committing. Use a GitHub noreply identity. Audit the outgoing history before a push. Obtain explicit maintainer authorization for remote changes, pushes, pull requests, merges, tags, releases and branch or worktree cleanup.
