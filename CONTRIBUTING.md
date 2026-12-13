# 贡献指南 · Contributing

**0.7 拆分版**：改声音包，先读[作者指南](docs/voice-packs-zh.md)。改内核，先找[实际调用方](docs/development/specification/implementation.md#kernel-与-core)，按[改动范围选检查](docs/build-and-debug.md#select-the-checks-affected-by-a-local-change)。[本版变更](docs/openspec/changes/us06-unified-subject-and-embedded/proposal.md)列出与 [0.6 规格](docs/specification.md)的差别。

**0.7 split build:** start with the [pack guide](docs/voice-packs-zh.md) or the [Kernel/Core caller](docs/development/specification/implementation.md#kernel-与-core). The [0.7 changes](docs/openspec/changes/us06-unified-subject-and-embedded/proposal.md) describe the differences from the [0.6 baseline](docs/specification.md).

## 代码与内容 / Code and content

- 完整 `Source/UniversalSqueaker/Core/**/*.cs` 无Verse／Unity／RimWorld、原生对象或mutable process-global state；游戏事实、音频和生命周期在adapter。单Subject owner同步预留、输出和四收据，不建第二状态机。
- The complete Core compiles without game/platform references or doubles. Keep native sampling/resources in adapters and settlement in the one synchronous subject owner.
- packageId `coahuilite.universalsqueaker`、namespace `UniversalSqueaker`、Def前缀 `US_`、诊断前缀 `usdiag`及MPL-2.0不变。不得混入SR类型、资源、品牌或程序集。
- US主仓不携带音频、Extras或第二份FL DLL。第三方声音包提供自己的SoundDef与素材；声音资源的真实owner与引用者身份不同。
- r2明确采用一次通知声明、新Config身份与格式，无旧reader。破坏性授权按US06-PREPUBLICATION-COMPAT-20261019 r4持续至用户明确确认面向玩家公开发布，GitHub可见／push／tag不终止；不扩展到FL稳定ABI或真实Config；US不写永久存档业务数据，旧真实Config不自动触碰。
- Player-facing copy uses symmetric English／ChineseSimplified Keyed entries. UI reads canonical configuration; it must not define another scope/default policy.

## 验证与提交 / Verification and delivery

按[变更指南](docs/development/specification/changes.md)区分修复与改变承诺。纯 Core 和拆分包不需要 FL。改作者接口时，拿[包内 V07 编译真实调用方](docs/build-and-debug.md#compile-against-the-dll-the-author-receives)。仅单体工程需要明确指定与游戏目标匹配的 FL 0.9.x。不要改 golden 或削弱期望来迎合实现，也不例行重跑未变矩阵。

Use the [affected checks](docs/build-and-debug.md#select-the-checks-affected-by-a-local-change). Neither Core nor the split package requires FL. For public APIs, [compile the caller against the staged V07 DLL](docs/build-and-debug.md#compile-against-the-dll-the-author-receives). Only the monolith requires an explicit, target-matched FL 0.9.x carrier. Distinguish native runs from platform doubles.

提交前审完整diff及隐私门禁；使用GitHub noreply身份。普通本地提交可以进行；远端配置、push、PR、merge、tag、release及分支／worktree清理均按维护者明确授权，不自动开展。最终推送前须检查完整待推历史范围，见[隐私门禁](docs/push-privacy-gate.md)。
