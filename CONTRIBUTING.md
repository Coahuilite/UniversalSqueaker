# 贡献指南 · Contributing

**未发布的开发候选，仅限 RimWorld 1.7 / net10.0。** 官方产品 0.8.4，Framework 0.8.5，Bootstrap 程序集 `1.0.0.0`（协议 1）。从[声音包指南](docs/voice-packs-zh.md)、[宿主 SDK](docs/framework-sdk-zh.md)、[仓库与包结构](docs/mod-structure-reference-zh.md)或[实际调用方](docs/development/specification/implementation.md)开始。按[规格索引](docs/specification.md)核对适用范围，区分[架构目标](docs/archive/0.8/design.md)与[未完成事项](TODO.md)。

**Unreleased development candidate for RimWorld 1.7 / net10.0.** The official Mod is 0.8.4, Framework is 0.8.5 and Bootstrap uses assembly version `1.0.0.0` with protocol 1. Start with the [author guide](docs/author-guide.md), [host SDK](docs/framework-sdk-zh.md), [package layout](docs/mod-structure-reference-zh.md) or [implementation map](docs/development/specification/implementation.md). Check the [scope of each specification](docs/specification.md) and the [open work](TODO.md) before relying on a design goal.

## 代码与内容 / Code and content

- `Source/UniversalSqueaker/Core/**/*.cs` 保持独立，不引用游戏、平台替身、原生对象或可变的进程全局状态。适配器负责游戏事实、资源和输出。原实例会话同步预留，按四种播放回执结算。
- Keep Core free of native references, platform doubles and mutable process globals. Adapters supply facts and perform output. Return the receipt to the same subject session for settlement.
- 宿主在自己的 Mod 构造函数中直接调用 `UsHost.Attach(content)`。服务不依赖官方 Mod、窗口或其设置文件。宿主默认自治，主动委托后才由受托产品管理相应内容。替换同一产品的管理端时沿用该产品的设置和写入权限。区分包归属、Framework 来源与管理权。
- Call `UsHost.Attach(content)` directly from the owning Mod constructor. Keep the service usable without the official Mod, window or settings file. Hosts control their own preferences unless they explicitly delegate content. An alternative editor uses the same product's settings and authorization. Keep pack ownership, Framework selection and write authority separate.
- 开发按职责分层，发行按加载边界合并。Core 保持独立编译，随 Framework 交付。原生 Def、Comp 和公开接入契约随 Bootstrap 交付。宿主将交付的 SDK 源码编入自身程序集。新增 DLL 请说明独立加载、依赖、兼容或校验的理由。
- Develop by responsibility and ship by loading boundary. Compile Core independently and ship it inside Framework. Bootstrap carries native Def and Comp types and the public host contracts. Compile the delivered SDK sources into the host assembly. Explain the separate loading, dependency, compatibility or verification need for each additional DLL.
- [声音包](docs/voice-packs-zh.md#给人类角色加一声选中回应)自行提供 `SoundDef` 或声明资源依赖。资源引用不会自动分配声音包。只有已分配包的常规音参与选音。迁移旧包时参照[旧声明处理](docs/voice-packs-zh.md#迁移已有声音包)。不要捆绑录音、Extras 或 Squeaky Ratkin 的类型、资源、品牌与程序集。中英文 Keyed 文案成对更新，界面沿用统一的设置范围和默认值。
- [Voice packs](docs/voice-packs-zh.md#给人类角色加一声选中回应) provide their own sound definitions or declare dependencies. A sound reference never assigns a pack. Only regular sounds from assigned packs participate. Follow the [migration guide](docs/voice-packs-zh.md#迁移已有声音包) for legacy declarations. Do not bundle recordings, Extras or Squeaky Ratkin types, assets, branding or assemblies. Pair English and ChineseSimplified Keyed entries. Both views use the same settings scope and defaults.
- 保留以下标识和许可 / Preserve `coahuilite.universalsqueaker`, `UniversalSqueaker`, `US_`, `usdiag` and [MPL-2.0](LICENSE).
- 不向存档写入永久业务数据。旧配置和第三方契约按原版本范围处理。变更承诺请先读[变更指南](docs/development/specification/changes.md)，不要从旧版预发布兼容决议推导新授权。
- Keep persistent preferences out of saves. Follow the [change guide](docs/development/specification/changes.md) for changes to public behavior and respect existing file formats.

## 验证与提交 / Verification and delivery

按[构建指南](docs/build-and-debug.md)选择受影响的检查。修改作者接口时，用嵌入包交付的 Bootstrap 和整组 SDK 源码编译[外部调用方](tools/UniversalSqueakerExternalAuthorTests/UniversalSqueakerExternalAuthorTests.csproj)。改打包时分别检查官方模组和嵌入包的文件及清单，保留签名候选和对应镜像。上一代引导方式的宿主需重编并[整包升级](docs/framework-sdk-zh.md#升级与故障定位)。区分离线历史检查、当前编译与原生游戏观察。不要削弱期望或修改 golden 迁就实现。

Use the [affected checks](docs/build-and-debug.md). Compile external callers against the delivered Bootstrap and complete SDK sources. Review both package layouts and manifests, preserving each signed candidate and its matching image. Rebuild and replace the whole host package when [migrating from the previous loader generation](docs/framework-sdk-zh.md#升级与故障定位). Report historical offline checks, current builds and native observations separately. Keep expectations and golden files independent of the implementation.

提交前审完整差异并执行[隐私检查](docs/push-privacy-gate.md)，使用 GitHub noreply 身份。推送前检查完整待推历史范围。远端配置、推送、PR、合并、标签、发布及分支或工作树清理均需维护者明确授权。

Review the full diff and run the [privacy audit](docs/push-privacy-gate.md) before committing. Use a GitHub noreply identity. Audit the outgoing history before a push. Obtain explicit maintainer authorization for remote changes, pushes, pull requests, merges, tags, releases and branch or worktree cleanup.
