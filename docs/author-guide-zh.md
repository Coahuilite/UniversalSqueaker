# 创作与技术指南

[首页](../README.zh-CN.md) · [English](author-guide.md) · [玩家指南](player-guide-zh.md)

**本文适用于 RimWorld 1.7、Bootstrap 协议 1 和未发布的 Framework 0.8.7 开发候选。** 使用已发布版本时，请查看对应发行标签中的文档。

从[短鸣示例](examples/ResourcePack/)开始。它用游戏录音和包内声音定义，给人类角色的选中、移动和征召动作配音。复制示例后，请为自己的模组和定义换用唯一标识。

## 给语音包作者

- **给已有动作配音**可用 [XML 简写](voice-packs-zh.md#给人类角色加一声选中回应)，在声明中写 `<subject>Human</subject>` 和 `<sounds><Select>Pawn_Boomrat_Call</Select></sounds>`，不用带 DLL。启用播放后，在 **US 语音** 给人类分配这个包。多种声音的写法见 [XML 声音包示例](examples/ResourcePack/)。进阶规则和自定义动作仍可用 `entries`。旧包见 [迁移已有声音包](voice-packs-zh.md#迁移已有声音包)。
- **引用声音**时，直接写最终加载的 `SoundDef.defName`，例如 `Pawn_Boomrat_Call`。移除旧版 `core/`、`self/` 和模组标识前缀。依赖其他模组的声音时，在模组元数据里声明依赖。详见[声音引用](voice-packs-zh.md#引用哪一个声音)。
- **复用一条录音**可直接安装[一声两用](examples/SharedRecording/)。它给装备和闲置引用同一个 `SoundDef`，只在闲置时把这条录音的音量设为 `0.77`。详见[按动作调权和替换录音](voice-packs-zh.md#同一条录音用于装备和闲置)。
- **只改回应节奏**可参考[安静巡逻](examples/QuietPatrol/)。Framework 0.8.6 允许行为来源为点名的动作设置 `chance`、`checkSharedCooldown` 和 `writeSharedCooldown`。三个属性都可省略。若只想让选中不推迟受伤，在 `us.core/Select` 上写 `writeSharedCooldown="false"` 即可。玩家需选用该来源，同目标其他包也受影响。详见[概率和共享冷却](voice-packs-zh.md#只改动作的概率和共享冷却)。
- **推荐调参**可在声音包的 `declaration` 上填 `recommendedBehaviorSource="example.quietpatrol/QuietPatrol"`。US 0.8.6 与 Framework 0.8.7 为同产品、同目标的有效候选显示**查看推荐**。仍需玩家确认。省略此属性不影响声音包。
- **设置包默认音量**可参考 [Worker 声明](examples/Worker/Defs/WorkerVoice.xml)。Framework 0.8.4 支持与 `subject` 并列的 `<defaultVolume>0.65</defaultVolume>`，省略时为 `1`。单条 `volume` 直接覆盖默认值，显式零也有效。详见[整包与单条音量](voice-packs-zh.md#设置整包的默认音量)。需要兼容 0.8.3 时，省略新字段并逐条填写音量。
- **报告新事件**由声明通知的模组在游戏主线程[上报实际对象](examples/DeclaredNotification.cs)。引用 `UniversalSqueaker.Bootstrap.dll`。C# 登记、上报、提供者回调和能力调用都要求模组已通过接入。通知在 Mod 构造期间获准后、收集定义前登记，使用登记时的同一个 `NotificationContract` 实例上报。XML 通知传完整 ID。返回 `true` 表示已处理输入，实际派发和听感另行确认。
- **独立运行**可参考 [Worker 宿主示例](voice-packs-zh.md#把框架嵌入自己的模组)和[接入代码](examples/EmbeddedHost.cs)。各产品可共用 Framework，分别管理自己的配置。普通 XML 内容归官方产品。自定义动作和配音映射须归入同一产品。

详见[作者指南](voice-packs-zh.md)、[示例](examples/)、[音频选择](voice-packs-zh.md#启用与选音)和[十五个官方动作](examples/OfficialFifteen.xml)。

## 接入独立产品

1. 依照 [SDK 编译说明](framework-sdk-zh.md#从交付包编译)，将 `SDK/*.cs` 与自己的入口编入同一程序集。宿主在 Harmony 后加载。US 只需引用 `1.7/Assemblies/UniversalSqueaker.Bootstrap.dll`。签名镜像和清单保留在 `1.7/UsFramework/`。
2. 在 `Manifest.xml` 的 `UsFramework` 下添加宿主自己的 `Requirement`，与原样保留的 `Candidate` 并列。[Worker 示例](voice-packs-zh.md#组装-worker)的目标为 `RimWorld17`，协议为 `1`，支持范围为 `0.8.4 ≤ 版本 < 1.0.0`。其他启用包能供给兼容镜像时，纯消费者可省去候选和镜像。
3. 在自己的 Mod 构造函数中直接调用 `UsHost.Attach(content)`。若被拒绝，读取 `Failure` 并跳过 US 接入。获准后登记通知，创建本地 `UsClient`，在订阅目录前决定是否通过 `DelegateTo` 委托。请求委托后也要创建并保留 `EmbeddedSettings`。仅在本产品保留自治权时才会收到目录、打开本地文件并提交初始配置，接收方最终没有接入时也能继续自治。此时等待 `IsReady` 会阻止初始化。
4. 运行时核对 `IsReady`，编辑前检查 `EmbeddedSettings.Writable`。在主线程调用 `Tick()`，关窗调用 `Flush()`。分别显示待保存与待发布状态。Worker 可在自己的目录中[覆盖人类的工作音量](examples/CommittedOverride.cs)，其他产品的值保持独立。委托成功后仅接收方管理，撤回并重启可恢复本产品私有设置。

不同产品可以引用同一内置动作，例如 `us.core/Move`。新增动作与通知的完整 ID 必须全局唯一。即使产品各自自治，重复声明同一 ID 仍会让冲突项都不可用。

**只改一个字段。** [Worker](examples/EmbeddedHost.cs) 用 `CommitFields` 单独设置或清除 Human 的 Select 音量。省略的字段不变，`null` 表示恢复继承，`0` 和 `false` 均为显式值。`QueueFields` 接受待存编辑，`CommitFields` 先写盘。另查 `PublicationPending` 判断是否生效。[整行替换](examples/CommittedOverride.cs)仍使用 `QueueOverride` 或 `CommitOverride`，无法安全替换时会拒绝。跨服务保留可选扩展需要编入 0.8.5 SDK 并把 Framework 下界设为 0.8.5，详见[配置兼容基线](framework-sdk-zh.md#同代版本与扩展)。

**怎样选择下界？** [Worker](examples/EmbeddedHost.cs) 使用 0.8.4 新增的 XML 字段和 `UsClient.PackVolume`，因此须提高下界。[Companion](examples/Companion/README.md) 仍可用 `min="0.8.3"`。核对同代更新时可保留先前编译的 Companion，只更新 Worker 的入口、需求与签名镜像，确保双方信任同一组公钥，再比较两种加载顺序下的 `FrameworkVersion`。

在游戏主线程调用 `client.PackVolume("WorkerVoice")`，对应只读能力 `us.audio.packVolume` 主版本 `1`。即使委托管理，Worker 仍能读取自己声明的包默认值。返回值不含条目覆盖和玩家设置。缺少能力或包不可用时返回 `null`，显式零仍为 `0`。

**通知条件何时可用？** 通知的限制条件只能使用声明时已登记的事实。[Companion 的入口](examples/Companion/CompanionMod.cs)先声明 `example.companion/Arrived`。提供者登记后，[HomeArrival 动作](examples/Companion/Defs/CompanionSounds.xml)同时要求 `example.companion/Arrived/Notification` 和 `example.companion/ViewingHome`。事件发生时只上报一次原始通知，声音映射到后置动作。

首次有效接入会收集所有实际挂载的需求和候选，包括尚未执行构造函数的宿主。引导器逐份核验镜像，再合并等价副本，排除同版同签名时间却有不同摘要的歧义组。其余镜像先比兼容宿主数，再比版本，最后比已签构建时间。落选宿主仍可按自己的范围接入。无可信镜像或无兼容宿主时服务不启动。

**升级旧宿主。** 退出游戏并备份 Config。整套替换每个启用宿主中的旧 Hosting、Authoring、Kernel 和旧清单，重新编译入口。保留包 ID、目录名和设置路径。混装旧加载器可能使服务无法启动。同代更新沿用稳定的 Bootstrap，若依赖新版能力或 XML 语义，应提高 `min`。开发包仅用于信任同一组开发公钥的环境。

首次获权保存时，SDK 先备份原始 v1 文件，再写 v2。新装默认启用。旧设置中的 Fallback、Remix 或缺省模式迁为启用，Vanilla、Disabled 或无法识别的模式迁为禁用。升级后若静音，请核对开关与普通包分配。

## 它是怎么工作的

| 问题 | 由谁决定 |
| --- | --- |
| 哪个包可用？ | 声音包给出精确的定义名，US 查询游戏实际加载的定义。角色还可指定异种。 |
| 哪些声音会播放？ | 启用后只考虑已分配包的普通条目。角色的同一动作先查异种，再查种族。旧 `<fallbacks>` 只产生包级诊断，需要保留的映射改写到 `sounds` 或 `entries`。VF1 表与旧播放模式已退役。 |
| 谁在冷却？ | 每个产品分别为每个对象维护 `ResponseSession`。物品换了持有者，冷却仍属于物品。 |
| 什么动作能触发？ | 地图和世界选择器报告真实选中，专用适配器补充对象有的事实。自定义事件由声明它的模组报告。 |
| 声音从哪来？ | 地图声音使用对象或持有者的位置。世界地图用镜头提示音，不借用殖民地坐标。 |

Framework 内含 Core 和 Kernel。[Core](../Source/UniversalSqueaker/Core/) 决定资格、冷却、选音和调制。[Kernel](../Source/UniversalSqueaker.Kernel/) 提供游戏音频适配器，把播放回执交回原会话结算。[原版窗口](../Source/UniversalSqueaker.RimWorld.Entry/)通过官方设置会话读写。[Icespar 适配器](../Source/UniversalSqueaker.UI.Icespar/)与[切换机制](../Source/UniversalSqueaker.RimWorld.Entry/OptionalSettingsPage.cs)留在源码中，供单独构建开发版。

## 给贡献者

先读[贡献指南](../CONTRIBUTING.md)、[包结构](mod-structure-reference-zh.md)与[构建和检查](build-and-debug.md)。按[子系统](development/subsystems.md)查内核服务与官方管理端的职责。

| 文档 | 用途 |
| --- | --- |
| [规格索引](specification.md)和[候选决议](development/specification/p0-2.md) | 核对各项保证适用的版本和范围。 |
| [实现地图](development/specification/implementation.md)和[候选验收项](../TODO.md#p0-kernel-boundaries-and-host-compatibility) | 查实际调用路径和剩余缺口。 |
| [发布流程](release-runbook-zh.md)和[隐私门禁](push-privacy-gate.md) | 准备交付。 |
| [文档目录](README.md) | 按版本找历史指南与证据。 |
