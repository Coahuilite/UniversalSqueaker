# 作者回调：保留实例，域只回答配置归属

如果你只想给已有动作配音，直接看[声音包示例](../../../voice-packs-zh.md)。这里讨论的是提供事实、编写调制规则或调用设置接口的 C# 模组。

从 `bbce3ad` 的单体迁移到 0.7 拆分版，下面三个 C# 入口保留命名空间、成员和参数含义。按游戏目标引用 `Contracts.V07` 重新编译；这份作者程序集还没有冻结。单独的声音包不需要引用 DLL。

| 作者接口 | 保留的调用方式 |
|---|---|
| `UniversalSqueaker.Authoring.IUsDefinitionProvider` | `void Collect(ProviderBatch batch)`。类型名是 `ProviderBatch`。批次公开 `Facts`、`Responses`、`AddFactSource(IUsFactSource)`、`AddResponse(IUsResponseRule)`。收集或验证失败不发布半个提供器。 |
| `UniversalSqueaker.Authoring.IUsFactSource` | `string Key { get; }`、`UniversalSqueaker.Responses.Truth Capture(string subject)`。参数是本次采样的**实例**；原生 Pawn 继续给出 `Pawn/<thingIDNumber>`（不受系统区域设置影响）。 |
| `UniversalSqueaker.Responses.IUsResponseRule` | `string Key { get; }`、`ResponseStage Stage { get; }`、`ResponseContribution Evaluate(ResponseContext context)`。同一次调制向规则传同一上下文；`context.Subject` 仍是实例键，不是宿主、种族或配置行键。 |

两只同种族、同异种的 Pawn 可以共用设置和声音候选，但 `Capture` 与 `Evaluate` 必须能分清是哪一只。宿主注册和释放所用的句柄只涉及接入方，旧通知、声音包 XML 和既有纯 Core 调用不需要申请句柄。

普通 Thing 的键为 `Thing/<thingIDNumber>`，世界对象为 `WorldObject/<ID>`。传入声明过的动作和真实实例，用 `TryProcess(thing, actionId)` 或 `TryProcessWorldObject(worldObject, actionId)`。静态类型为 Thing 的 Pawn 仍走原有资格条件，实例键仍以 `Pawn/` 开头。键只在当前游戏内标识实例，不用于跨局持久化。

旧式音频桥 `subject.TryToAudioDomain(out var audio)` 返回 false 时跳过这条桥接路径。它不能表示通用配置层或新的原生对象域。0.7 的会话按 `BehaviorDomain.Identity` 形成独立的 Thing 或 WorldObject 池键，不把对象名塞给 Race，也不把已有 NonPawn 的 namespace 当作游戏的定义库。Pawn 以 race、可选 xenotype 路由；要展示来源，从目录分别读取 race Def 和 xenotype Def 的包元数据，不把任一包 ID 拼进回退链。

## 公开程序集迁移放在 Kernel 边界

`Truth`、`ResponseStage`、`ResponseContribution`、`ResponseContext`（含 `UniversalSqueaker.IngestionResultFact`）和 `ProviderBatch` 的具体类型身份会随作者侧公开程序集一起迁移。独立版今天的三个实际消费点是 `DefinitionCatalog.AddProvider`、同一目录的事实采集和 `ResponseModulation.Compose`。迁移当次由 Kernel 接收正式 Contracts 类型、适配到纯算法的值并从实例回调取回结果；Core 和 Contracts 不相互引用。不要仅因两个类型同名、来自同一个源文件就跨程序集强转。拟议的私用 Headless SDK 也不跨此边界传递对象。本分支没有该 SDK 的可交付程序集；独立的作者门面须以真实查询调用方验收。

游戏启动时还要能发现七个原生 Def、组件、声明类型和通知入口。0.7 要在 1.7 原生发现和作者实际调用完成后，再冻结引导与契约程序集。通知沿用[原示例](../../../examples/DeclaredNotification.cs)：注册声明，触发时传实际 Pawn，而非配置域。

## 设置调用要看引用的程序集

上面的三个回调保留源级签名，不表示所有作者只要换 DLL 就能重编。旧配置调用（`8509779:docs/examples/monolith/CommittedOverride.cs`）接收独立版的 Mod 和 GameSettings。[拆分示例](../../../examples/CommittedOverride.cs)则请求内核排队或提交一行动作设置。两者的[编译入口](../../../build-and-debug.md#compile-against-the-dll-the-author-receives)按实际程序集选示例。

单体还能通过 `TryCommitBehaviorSource` 切换行为来源。拆分版有内部保存实现，还缺对等的作者入口。覆盖一行动作设置不能替代切换来源。

原始实现：[提供器与事实采集](../../../../Source/UniversalSqueaker/Core/Definitions/DefinitionCatalog.cs) · [响应上下文与调用](../../../../Source/UniversalSqueaker/Core/Responses/ResponseModulation.cs) · [游戏实例键](../../../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs)。
