# 贡献指南 · Contributing

当前开发线为 0.6.x，分别面向 RimWorld 1.6（net472）与 1.7（net10.0）。制作扩展先读[当前作者指南](docs/us-kernel-0.6-authoring-zh.md)；维护业务内核先从[现行规格](docs/specification.md)进入 [Kernel 与 Core 调用链](docs/development/specification/implementation.md#kernel-与-core)。保留的 0.5 XML/API 仅用于旧版。

US 0.6.x has separate RimWorld 1.6/net472 and 1.7/net10.0 targets. Start with the [author guide](docs/us-kernel-0.6-authoring-zh.md) or trace the [Kernel/Core caller](docs/development/specification/implementation.md#kernel-与-core) against the [current specification](docs/specification.md), not the retained 0.5 format.

## 代码与内容 / Code and content

- 完整 `Source/UniversalSqueaker/Core/**/*.cs` 无Verse／Unity／RimWorld、原生对象或mutable process-global state；游戏事实、音频和生命周期在adapter。单Subject owner同步预留、输出和四收据，不建第二状态机。
- The complete Core compiles without game/platform references or doubles. Keep native sampling/resources in adapters and settlement in the one synchronous subject owner.
- packageId `coahuilite.universalsqueaker`、namespace `UniversalSqueaker`、Def前缀 `US_`、诊断前缀 `usdiag`及MPL-2.0不变。不得混入SR类型、资源、品牌或程序集。
- US主仓不携带音频、Extras或第二份FL DLL。第三方声音包提供自己的SoundDef与素材；声音资源的真实owner与引用者身份不同。
- r2明确采用一次通知声明、新Config身份与格式，无旧reader。破坏性授权按US06-PREPUBLICATION-COMPAT-20261019 r4持续至用户明确确认面向玩家公开发布，GitHub可见／push／tag不终止；不扩展到FL稳定ABI或真实Config；US不写永久存档业务数据，旧真实Config不自动触碰。
- Player-facing copy uses symmetric English／ChineseSimplified Keyed entries. UI reads canonical configuration; it must not define another scope/default policy.

## 验证与提交 / Verification and delivery

按[变更指南](docs/development/specification/changes.md)区分修复与改变承诺。按[验证入口](docs/build-and-debug.md#select-the-checks-affected-by-a-local-change)选择受影响的检查。纯 Core 不需要 FL；构建主产品时显式选择与游戏目标匹配的固定 FL 0.9.x Release 载体。不要改 golden 或削弱行为期望来迎合实现，也不例行重跑未变矩阵。

Use the [affected checks](docs/build-and-debug.md#select-the-checks-affected-by-a-local-change) and counterexamples. Pure Core needs no FL; production builds require an explicit target-matched FL 0.9.x Release carrier. Distinguish native game checks from production code exercised with platform/Scribe doubles. A drawn Host or exit 0 alone does not prove the intended mode executed.

提交前审完整diff及隐私门禁；使用GitHub noreply身份。普通本地提交可以进行；远端配置、push、PR、merge、tag、release及分支／worktree清理均按维护者明确授权，不自动开展。最终推送前须检查完整待推历史范围，见[隐私门禁](docs/push-privacy-gate.md)。
