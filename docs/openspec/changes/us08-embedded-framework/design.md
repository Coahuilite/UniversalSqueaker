# US 0.8 · 同一套声音框架，可选的官方管理端

> 0.8 的[首发边界](authoring-review.md#首发边界)已冻结。开发线的公开行为选择见 [P0 决议](p0.md)。[架构审阅](architecture-review.md)保留修改前的反例和后续取舍，[验收清单](../../../../TODO.md#08x-embedded-framework)列出未完事项。

**0.8.x 研发决议，起点为 0.7.x 的 `5da8c3f`。** 本文描述目标架构。[实现决策与回退](decisions.md)说明候选取舍。[现有实现](../../../development/specification/implementation.md)、[原生证据](../../../development/specification/kernel-evolution.md)和[待办](../../../../TODO.md)分开记录。首个接入目标是 RimWorld 1.7.5028 rev893 / net10.0。尚未发行嵌入包，也未将本决议归档为[稳定规格](../../../specification.md)。

US 是基于路由、数据驱动、原生可嵌入的音频响应框架。一个模组报告机器完工，另一个包提供铃声，玩家选择用哪个包。三者不必互相引用。机器是响应主体，事件来源、设置归属、声音资源提供者和承载内核的模组都可以不同。

**随宿主提供的是完整框架。US 主模组再提供官方管理、默认内容与玩家策略。** 按 [D7 首发边界](p0.md#交付边界)，官方端和各嵌入宿主使用同批框架和同一条接入路径。移除管理端后，宿主仍能独立启动、响应、保存自己的设置并结束本局。

## 创作入口和机制

作者写的是给谁、什么动作、哪个声音。入门时可只写 `subject` 和 `sounds`，需要权重、音量或年龄时展开某一条，再需要自定义事件时可在 `sounds` 下用 `li action="完整动作ID"`，也可使用完整的 `entries`。两种写法可以在一个包里共存。它们只生成一种 `VoiceEntry`，由原有的准入、两层权重、实例会话和输出回执处理，不引入第二轮抽取。省略覆盖保持继承，显式 `0` 和 `false` 仍然有效。详见[作者指南](../../../voice-packs-zh.md)。

机制是可以组合的能力，合同只约束输入、结果、所有权和失败语义。简单入口不要求作者理解窗口草稿、事务或核心类型。进阶作者仍能使用完整动作标识、条件、事实提供者和调制规则。C# 的种族覆盖简写显式排队替换整行，不把暂存报告成已写盘。

原版、本包和其他作者的声音都用 `SoundDef.defName`，例如 `Pawn_Boomrat_Call`。游戏完成解析后，按引用查找最终对象并检查能否播放。缺失或不适用的声音不妨碍其余合法变体参与。声音包仍有独立的归属、分配域和条目身份。动作和通知使用完整 ID，包的简写可用内置动作名。

`baseAction` 只传递可继承的通用配置。每个动作写出自己的条件、机会和声音。[D6 的回退决议](p0.md#回退与动作竞争)要求 `Fallback` 在所有独立成立的候选中优先使用玩家选包，其他模式沿用原行为。选出有供音的候选后才消耗派发机会，静音、冷却、概率和后端失败都不能通过改投另一个动作绕过。

## 官方端与中立框架

三种概念分别处理。包内 `fallbacks` 由创作者声明，使用本包分配和精确域。资源引用只负责绑定声音。玩家的最终回退表、内置表声明、存储和编辑属于官方端，不是嵌入服务的启动条件。

- 框架的[根音源接口](../../../../Source/UniversalSqueaker/Core/Audio/IRootAudioSource.cs)只按精确主体根和动作查找一个可选来源。没有提供者时为空，普通包与其包内备用仍走同一条选音路径。
- 官方获权后才[读取定义和玩家表](../../../../Source/UniversalSqueaker.RimWorld.Entry/OfficialProfiles.cs)。[回退编辑](../../../../Source/UniversalSqueaker.RimWorld.Entry/OfficialSettingsSession.cs)使用同一个窗口会话，文件提交后才尝试发布。一旦发布失败，保留原可用声音快照并报告已保存待采用。
- [声音服务](../../../../Source/UniversalSqueaker.Kernel/RootAudioHost.cs)负责验证实际音效、构造一次不可变索引和更新已准入对象的下一次机会。挂载新种族仍需重启。嵌入端不发现官方表定义，不接触其配置目录或编辑命令。

## 六个组件分别决定什么

| 组件 | 拥有的决定 | 边界 |
| --- | --- | --- |
| Core | 事实匹配、动作资格、配置继承、音频来源与权重、调制、冷却及结算 | 规则和会话内的领域状态；不接触游戏类型、原生资源、宿主名称或产品种子。 |
| Kernel | Application 组织响应、内容、设置、扩展和诊断用例；Runtime 管注册、实例会话的取得与释放、生效快照、持续音和证据 | 同一实例的一次机会只交给一个会话。应用层不复制领域状态；内核不要求存在官方 Mod 或窗口。 |
| Authoring | 让作者以 XML 配音、声明行为，以 C# 通知真实事件或提供事实与规则 | 普通声音包无需引用 DLL、注册宿主或理解内部事务。公开的是机制、输入和结果语义。 |
| Hosting | 宿主需求、接入、资格与管理范围；内部 Bootstrap 负责发现、校验、选举、装配 | 提供文件、使用服务、贡献内容和管理配置分别授权。唤起选举不等于赢得选举。 |
| RimWorld | 游戏入口、原生类型发现、事件与主体适配、时钟、资源、存储和音频输出 | 只有第一方入口和菜单属于管理端。平台给事实、执行请求，不代替 Core 选音。 |
| UI | 窗口、导航、草稿与呈现。首发只交付原版窗口，开发用 Icespar 适配器复用同一应用服务。 | [玩家优先，渐进披露](../../../../AGENTS.md#player-first-settings-and-progressive-disclosure)。从对象进入动作和来源设置，返回时保留原列表。 |

对外区分创作与承载，对内由职责所在组件定义严格契约。例如播放回执由 Core 定义，设置命令与提交结果归 Application，窗口草稿交接归 UI。不要把它们重新聚合成公共 Contracts。产品发行号不决定作者是否需要重编；公开签名、类型身份或结果语义破坏时，才讨论破坏性代际。

## 按加载条件装箱

源码按职责分组，程序集按加载条件划分。[当前打包器](../../../../scripts/pack-dev.mjs)为 1.7 原生目标同时生成两个交付目录。

| 谁加载 | 文件 | 放入的内容 |
| --- | --- | --- |
| 游戏发现 · 框架 | `Assemblies/UniversalSqueaker.Authoring.dll` | 作者声明、通知和扩展机制。 |
| 游戏发现 · 框架 | `Assemblies/UniversalSqueaker.Hosting.dll` | 宿主接入和引导。装配前不静态引用候选内核。 |
| 游戏发现 · 框架 | `Assemblies/UniversalSqueaker.RimWorld.dll` | 游戏必须发现的 Def 和 Comp 外壳。生命周期由获选内核监听原生回调，不增加随档保存的组件。 |
| 选举胜出后 · 框架 | `UsKernel/UniversalSqueaker.Core.dll` | 纯领域核心。 |
| 选举胜出后 · 框架 | `UsKernel/UniversalSqueaker.Kernel.dll` | 应用层与运行时，以及随胜者安装的原生事件补丁和输出适配实现。不让游戏先扫描多套实现。 |
| 游戏发现 · 仅官方管理端 | `Assemblies/UniversalSqueaker.dll` | `RimWorld/Entry` 中的 `UniversalSqueakerMod : Verse.Mod`、主菜单与 Options 入口、模组设置、共享及原版 UI。 |
| 按需加载 · 仅官方开发版 | `UsUI/UniversalSqueaker.UI.Icespar.dll` | 显式提供 `--icespar-root` 才带适配器及配套资源。可用时优先使用，前置不满足或挂载失败时回到原版。首发不带适配器，始终打开原版。 |

嵌入载体中不出现官方 Mod 类型、最终表定义及文件、管理补丁、窗口、样式、图标或布局。框架不能静态引用管理端或 Icespar。仅在构造函数里判断包名已经太晚：游戏会发现可实例化的 Mod。多个载体同时出现时，先核实作者及原生发现类型的实际身份；后续选举修复不了已分裂的类型。

### 从 0.7 迁出

- 旧版 SqueakerMod 与 Standalone 组件退役。[新入口](../../../../Source/UniversalSqueaker.RimWorld.Entry/UniversalSqueakerMod.cs)只登记第一方身份、申请管理权并接上 UI，不拥有全局服务。取消平级 Game、综合 Contracts、独立 Application 和 Bootstrap 顶层组件。
- [宿主登记与装配](../../../../Source/UniversalSqueaker.Hosting/UsLocatorEntry.cs)核对身份和管理资格。[KernelComposition.StartSettings](../../../../Source/UniversalSqueaker.Kernel/KernelComposition.cs)依据实际所有者的目录及其角色确定文件。获选载体不能指定玩家文件地址。官方管理端启用新文件，保留旧文件原样。
- 取消 [Contracts.V07 的命名和版本绑定](../../../../scripts/pack-dev.mjs)，同步改引用、清单、校验器、打包与真实作者编译入口。保留官方载体配对校验，不能把它变成外部依赖的精确构建锁。未发布的 US 可以断开旧入口，无需同名垫片；不得暗改旧字段、覆盖未知配置或借此改动已公开的第三方契约。

## 启动、接管与失效

1. 在游戏发现启用程序集后收齐每个合作包的需求与可选载体。首个调用者只唤起进程级决定；不能按 Mod 构造顺序决定谁有资格。沿用[选举与接管](../us06-unified-subject-and-embedded/election.md)中的需求与报价分离、单次绑定、逐贡献归属和写权原则；其中 V07、固定小版本区间与旧文件名只描述 0.7。
2. 只装配一组可信、兼容的 Core 与 Kernel。载体落选不取消该宿主的有效需求；不兼容者在注册、声明和调用处都不能生效。绑定后待定义、资源和配置就绪才服务。失败则撤回本次接线并明确不可用，不再启动第二套内核或写入假默认值。
3. 只有合作宿主时，各自管理授权范围。官方端健康并获权后统一管理，宿主继续提供包和事件，收起自己的分配入口。其私有文件保持原样，移走官方端后恢复原有偏好。授权变化后在物理写入前拒绝过期请求。排队、落盘、运行时采用分别回读；已落盘但发布失败只修复发布。拒绝或释放一方不撤销其他来源的合法贡献。

## 一次响应如何返回

以下是调用时序，不是静态引用。假设宿主提供了鼠族选中音，玩家选中了一只实际角色。Core 调用自己定义的 [IResponseOutput](../../../../Source/UniversalSqueaker/Core/Responses/ResponseDecision.cs)，运行时注入[游戏适配器](../../../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs)。Verse、Waylith、Unity、Harmony 及其原生句柄均留在 Core 之外。

```mermaid
sequenceDiagram
    participant R as RimWorld 事件适配
    participant K as Kernel 应用与运行时
    participant C as Core 实例会话
    participant O as IResponseOutput 实现
    participant G as 游戏音频
    R->>K: 实际选中对象与机会
    K->>C: Respond，带本次快照与输出接口
    C->>C: 匹配、供音预检、资格、冷却、选音与调制
    alt 未请求播放
        C-->>K: DecisionOutcome，保留停止原因
    else 请求播放
        C->>O: IResponseOutput.Dispatch(PlaybackRequest)
        O->>O: 核对对象、位置和资源
        opt 预检通过
            O->>G: 原生播放调用
            G-->>O: 返回或异常
        end
        O-->>C: PlaybackReceipt
        C->>C: 原会话 Settle
        C-->>K: DecisionOutcome，含回执
    end
    K->>K: 保存本次证据，不重新求值
    K-->>R: 处理结束
```

预检拒绝是 `Rejected`，不推进派发保护；`AlreadyActive` 不刷新；`Indeterminate` 只保护、不确认；`Dispatched` 才确认派发。已处理、已派发和玩家听见相互独立。设置页解释「为什么没响」，独立窗口追踪真实实例；两者[共用事实，不补播、不重抽](../us06-unified-subject-and-embedded/design.md#同一次响应两个诊断问题)。

## 结束本局不等于结束内核

| 时点 | 应发生的事 |
| --- | --- |
| 切换地图或世界视图、转交物品、离图被取消 | 复核输出资格，不能据此清空实例冷却或注销整个会话。确认离场才释放相应对象。 |
| **退回主菜单，哪怕一直停在菜单** | 在确认本局结束时停止旧局输入，解除 Pawn、普通 Thing 和 WorldObject 的会话、持续音、观察及录制引用，旧局排队回调不能重新挂回。不能等下一局构造、下一次选中或 Tick 才清理。 |
| 直接换档或新开游戏 | 同一条结束路径只执行一次。新局即使复用对象编号也不能继承旧对象、冷却、录制或延迟回调。保留进程级服务与合法设置，不再选举或重复打补丁。 |

## 第一个合作宿主：Squeaky Ratkin

SR 保留自身 Mod、品牌、内容、设置入口和已发布 XML 的转换责任。以 `SR_OfficialExample_Race` 的 `Select` 为例：SR 提供声明和声音，US 的唯一会话作出决定；迁移后的 SR 不再并行安装旧响应链。US 通用包不携带 SR 资源、类型或种族特判。两者同装时验证管理接管与单次派发；移除管理端后验证 SR 仍能启动并读回本地偏好。

这是目标接入场景，不是 SR 已迁移的证据。旧 SR 的[动作差异](../../../development/specification/sr-comparison.md)、双响共存范围及设置不自动导入的边界单独保留。SR 的现有 net472 载体不能替代本轮 1.7 原生配对。
