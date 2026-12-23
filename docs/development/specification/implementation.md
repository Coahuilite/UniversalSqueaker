# 实现与采用映射

排查 0.8.x / RimWorld 1.7 时，先看输入进了哪个实例，再看谁做决定、谁保存、下一次机会读到了什么。规则见[规格](../../specification.md)和 [P0 决议](../../archive/0.8/p0.md)，实机结论按[证据对应的构建](../../archive/0.8/evidence.md)使用。早期记录可用 `git show 5377bc7:docs/development/specification/implementation.md` 回查。

## 0.8.x 原生入口

| 要回答的问题 | 从哪里查 | 如何判读 |
| --- | --- | --- |
| 本次使用谁的内核 | [UsHost.Attach](../../../Source/UniversalSqueaker.Hosting/UsHost.cs) → [UsLocatorEntry.Bind](../../../Source/UniversalSqueaker.Hosting/UsLocatorEntry.cs) → [KernelComposition.Attach](../../../Source/UniversalSqueaker.Kernel/KernelComposition.cs) | `CarrierPackageId` 标识载体，`IsAccepted` 表示宿主获准，`IsReady` 表示服务就绪，`IsManaged` 表示存在管理方。 |
| 谁能改选包 | [UsHostPacks](../../../Source/UniversalSqueaker.Authoring/UsHostPacks.cs) → [HostPackSelection](../../../Source/UniversalSqueaker.Kernel/HostPackSelection.cs) | 核调用程序集的唯一归属、包来源和定义名，再用声明域查选择。普通种族用 `RaceOnly`，真实异种保留完整键。官方管理生效后读取官方选择。 |
| 设置由谁保存 | [HostAuthority.OwnsSettings](../../../Source/UniversalSqueaker.Hosting/UsHost.cs) → [StartSettings](../../../Source/UniversalSqueaker.Kernel/KernelComposition.cs) | [文件身份](../../specification.md#玩家设置与升级)跟随管理端或各个独立宿主。运行快照没有写权。 |
| 谁能结束本局 | [NativeSessionEnd](../../../Source/UniversalSqueaker.Kernel/NativeSessionEnd.cs) → [SqueakerRuntime](../../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs) | 按实际 `Game` 身份处理销毁、清空世界和新局接入。取消离开、切换视图与实际离场要分别看。 |

**选出内核和授予管理权分开核对。** Verse 从版本目录加载 Authoring、Hosting 和可选的官方入口。Hosting 根据各包实际加载目录发现声明，核对同批程序集身份和摘要，只装入胜出的 Kernel。游戏发现的 Def 和 [Comp](../../../Source/UniversalSqueaker.RimWorld/NativeShells.cs) 在 Authoring 中，响应、Harmony 补丁和原生输出在 Kernel 中。已预载的冲突实现不能靠再次选举修复。

官方 `UsKernelRequirement.xml` 独立声明需求。即使内核来自嵌入宿主，兼容的官方包仍可凭实际加载的管理入口、版本、类型和唯一归属获准。某个报价失败与调用者被拒分开处理。官方配置不可安全采用时，服务放弃管理并检查各宿主自己的资格，不覆盖官方文件。写入前还要确认对应宿主仍在运行。

## 从简单声明到真实资源

[通知声明](../../../Source/UniversalSqueaker/Core/Definitions/NotificationContract.cs) 在 Authoring 和 Kernel 共享值定义。[ContractAdapter](../../../Source/UniversalSqueaker.Kernel/ContractAdapter.cs) 按名称复制间隔和优先级，递归复制作者限制。`DefinitionCatalog.DeclareNotification` 注册通知事实时才把它和作者限制合成条件，保留事实在前的求值顺序。两程序集独立加载，提供者回调仍使用同一次判定对应的作者上下文。

[原生声明入口](../../../Source/UniversalSqueaker.Authoring/NativeShells.cs)先校验每份 C# 声明。复用 ID 时，`ValidateCompetingNotification` 在副本中移除同名临时事实与动作，按相同规则重验。校验失败不记录声明。其余声明在 `SqueakerRuntime.Initialize` 与 XML 通知和动作按完整 ID 一起查重。对象重载还检查原引用，字符串重载查正式目录。仅检查离线外壳无法证明跨宿主冲突处理。

1. [DefinitionCatalog](../../../Source/UniversalSqueaker/Core/Definitions/DefinitionCatalog.cs) 将 `sounds` 展开成 `VoiceEntry`。[ResolvePackSubject](../../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs) 按游戏最终定义确认目标。[AudioInputBuilder](../../../Source/UniversalSqueaker/Core/Definitions/AudioInputBuilder.cs) 分开产出包和声音条目，空包仍可见。
2. [GameBootstrap](../../../Source/UniversalSqueaker/Game/GameBootstrap.cs) 启动时由 [UsAudioBindings](../../../Source/UniversalSqueaker/Runtime/UsAudioBindings.cs) 按 `SoundDef.defName` 绑定实际引用。更新回退表时，已绑定名称不能悄悄换到另一个对象。普通选包只改变配置筛选，不重建音频目录。
3. [官方管理端](../../../Source/UniversalSqueaker.RimWorld.Entry/OfficialProfiles.cs) 持有 VF1 类型、版本和文件。内核通过 [RootAudioHost](../../../Source/UniversalSqueaker.Kernel/RootAudioHost.cs) 接收供音快照。新增仅靠最终表准入的种族要完整重启，已准入者可刷新目录。作者挂上的组件保留。

## Kernel 与 Core

[Core](../../../Source/UniversalSqueaker/Core/) 的声明、配置、决策和音频规则独立编译时只需 .NET 基础库。发行时同一源码编入 Kernel。游戏侧提供事实、时钟、原生对象与句柄。[ContractAdapter](../../../Source/UniversalSqueaker.Kernel/ContractAdapter.cs) 复制作者声明中的值，避免在不同程序集间强转同名类型。

### 从选中到声音位置

[地图选择器](../../../Source/UniversalSqueaker/Patches/Patch_Selector_Select.cs)和[世界选择器](../../../Source/UniversalSqueaker.Kernel/WorldSelection.cs)都确认反馈与最终成员。世界选择先反馈后更新列表，不能在反馈回调提前派发。

- Pawn 用 `Pawn/<thingIDNumber>`。默认 Select 要求可控、清醒且未倒地。
- 物品和建筑用 `Thing/<thingIDNumber>`。地图音跟随实际对象或持有者所在位置，冷却仍归原对象。
- 世界对象用 `WorldObject/<ID>`，世界视图下接受纯镜头的 `WorldOnly` 或 `Any`，不把世界格转换成地图坐标。

[FindNativeSession](../../../Source/UniversalSqueaker.Kernel/NativeSubjects.cs) 核对编号空间、编号和对象引用。Pawn 与普通 Thing 共用编号空间。每个实例独占冷却和持续槽，换异种或持有者不会另开实例。

### 三种机会，同一结算点

| 机会 | 调用路径 | 没有派发时先查 |
| --- | --- | --- |
| 交互 | `Notify_Select` 或 `SqueakerRuntime.Selected` | 同一事实通道每次操作只消费一次，暂停时也按单调秒检查间隔。 |
| 模拟事件 | [作者通知](../../../Source/UniversalSqueaker.Authoring/NativeShells.cs) → `NotifyObject`，或游戏事实 → `TryObservedEvent` | 看声明、对象身份和显式消费者。摄入结果只触发消费 `EatPolicy.Result` 的动作，普通 Eat 等状态机会。 |
| 到期状态 | `CompTick` → `TryTick` → `Maintain` → `Tick` | 维护可单独发生。未到 `NextStateTick` 不做新决定，事件与状态共用同主体的模拟尝试预算。 |

[NativeResponseAdapter.Tick](../../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs) 固定本次定义、配置和音频引用。[ResponseSession](../../../Source/UniversalSqueaker/Core/Responses/ResponseSession.cs) 合并默认值、作者配置和玩家覆盖。[ResponseDecision.Run](../../../Source/UniversalSqueaker/Core/Responses/ResponseDecision.cs) 按优先级和完整动作键比较。供音资格检查不抽签。动作胜出后的静音、冷却、概率未中、正式选音落空或输出失败均不改投。

回读原会话的 `LastOutcome.Action / Reason / Receipt`。没有可用声音时 `NoBoundAudio` 没有派发回执。`Rejected` 不写派发保护，`AlreadyActive` 不刷新，`Indeterminate` 只保护不确认，`Dispatched` 才确认。玩家能否听见还需核对实际输出。

### 1.7 的时钟和发声由谁负责

[交互观察](../../../Source/UniversalSqueaker/Game/UsInteractionObservation.cs)和维护使用 `Waylith.Time.RealtimeSinceStartupAsDouble`。同一实例再次选中时比较本次 `monotonic_seconds` 与上次交互截止，模拟事件和状态看游戏 tick。帧号只用于避免重复维护。

[WaylithAudio](../../../Source/UniversalSqueaker.Kernel/WaylithAudio.cs) 核对已解析的片段、设备和空间参数。设备未就绪时报告 `WaylithAudioUnavailable`，不永久删去声音。Verse 负责选片、混音、防重和回收。[UsInstanceOutput](../../../Source/UniversalSqueaker/Runtime/UsInstanceOutput.cs) 只标记本次请求，音量从原值乘算，不额外调用播放器。

### 选不到声音，先分清准入和供给

先看主体能否接收机会，再看 [AudioCatalog](../../../Source/UniversalSqueaker/Core/Audio/AudioCatalog.cs) 中的请求域、实际供音域、层和包键。异种可用所属种族的常规音，包内备用音只取精确目标。

- 0.8.2 候选的 `Fallback` 先比较所有合格动作能否用已分配包的常规音或备用音。仅在开启**使用回退表**且全部落空时，才按原顺序查最终表，动作条件只评一次。关闭时，持续音复核也排除 `BuiltInFallback`，已分配包的来源资格不变。
- [输出页](../../../Source/UniversalSqueaker.RimWorld.Entry/NativeSettingsPage.Playback.cs)只在窗口内记住展开状态。开关通过 `SetSwitch` 写入 v1 的 `useFallbackTable`，缺省为关闭，旧配置同样适用。恢复播放参数会关闭它。[配置快照](../../../Source/UniversalSqueaker/Settings/GameSettings.BehaviorSources.cs)按模式决定是否只允许声音包。这个开关不改动 VF1 文件或种族接入。见 [VF1 退役待办](../../../TODO.md#after-08)。
- `Remix` 只在胜出动作的非空层间抽取。玩家的原版模式对应 `Off`，仍读最终表。`Disabled` 关闭派发。

### 持续音为什么还在，或为什么停了

`Maintain` 先检查主体和服务。[Thing 和 WorldObject](../../../Source/UniversalSqueaker.Kernel/NativeSubjects.cs) 仍在场且持有句柄时也进入维护，即使原生声音已失活。适配器用 `NativeInactiveObserved` 记录观察时刻。[持续音槽位](../../../Source/UniversalSqueaker/Core/Responses/SustainedPlayback.cs) 在维护、复核或下一次持续请求中解除失活句柄和相关引用，不再调用 `End()`。只读查询不改变槽位。

配置、音频引用改变或复核到期时，`ResponseSession.Review` 只检查原供给是否仍获授权。失效时 `Stop` 先解除持有再结束，不补播。`LastEndReason` 和 `EndRevision` 保留主动停止的含义。普通单发直接走 `OneShotDispatch`，持续动作使用单发素材降级时仍按原优先级竞争。

实际离图或销毁走 `ReleasePawn`，地图卸载走 [ReleaseMap](../../../Source/UniversalSqueaker/Patches/Patch_Map_Deinit_PeriodicPopulation.cs)。工作线程提交请求，主线程在 `ApplyPendingMainThreadLifecycle` 消费。只读观察不创建会话或代办释放。

### 设置从哪打开，由谁保存

**0.8 首发只交付原版窗口。** [官方入口](../../../Source/UniversalSqueaker.RimWorld.Entry/UniversalSqueakerMod.cs)把主菜单、选项和模组设置交给同一个[窗口所有者](../../../Source/UniversalSqueaker.RimWorld.Entry/SettingsWindowOwner.cs)。界面读取 [SettingsSession](../../../Source/UniversalSqueaker.Kernel/SettingsSession.cs) 投影并提交命令。总音量为零显示静音，`Disabled` 显示关闭，动作自身的零倍率单独标注。入口只提示可用且尚未分配的对象，不代选。

- [分配页](../../../Source/UniversalSqueaker.RimWorld.Entry/NativeSettingsPage.Packs.cs)按对象或包筛选。搜索和「显示无包对象」可以找到没有声音包的定义。`PawnDefinitions` 用于浏览，`Domains` 判断操作资格。已有异种调音仍可随种族包生效。目标未加载、异种休眠和声音缺失要分开，清理保留的选择须由玩家确认。
- [动作页](../../../Source/UniversalSqueaker.RimWorld.Entry/NativeSettingsPage.Actions.cs)区分具体目标与同类默认值。开关、音量和范围分别继承。恢复单个回退静音只改对应显式空值。更换行为来源须确认目标、新旧来源，`SetSource` 同时提交当前普通设置。更换替换快照，恢复继承清除该目标的绑定和快照，保留包分配和玩家覆盖。来源移除后仍可能使用已存快照。
- **可选开发版**只有打包时带入 [Icespar 适配器](../../../Source/UniversalSqueaker.UI.Icespar/)才有完整 VF1 编辑、预设导入和精细字段。[OptionalSettingsPage](../../../Source/UniversalSqueaker.RimWorld.Entry/OptionalSettingsPage.cs)在开窗时核对适配器、依赖来源和唯一性。前置缺失、适配失败或按 Shift 时使用原版，沿用同一会话与待核对输入。仅启用外部 Icespar 不会改变原版包。

### 关窗前还有哪些修改

[NumberEditor](../../../Source/UniversalSqueaker.UI/NumberEditor.cs) 的输入与 [SettingsJournal](../../../Source/UniversalSqueaker.Kernel/SettingsJournal.cs) 的未存修改分开。保存队列为空时也可能仍有数字草稿。

1. 正常换字段、切页或关窗会先提交合法输入。Esc 先退出确认框或取消普通字段，不放弃此前写盘失败的修改。
2. 被拒、冲突或中断恢复的输入须明确应用或取消。改回原文、切页、Esc 和关窗都不能代为确认。托管窗口中断时先交还输入，`NumberEditor.Recover` 保留待核对状态。
3. 字段处理完再看待存代次与发布结果。关闭、重试和放弃由同一会话处理，保留对外部修改的区分。

### 改了设置，下一次读什么

刷新作者来源时，在同一次解析上比较刷新前后的规范 XML。准备采用的内容仍须往返一致，调用者接受后才采用。音量和分配的局部保存从已验证的临时文档取值，合并后重新读回。原文件在替换前另行打开，比对完整内容并复核写权。

改持久字段时，从 [ExposeData](../../../Source/UniversalSqueaker/Settings/GameSettings.ExposeData.cs) 的标签、枚举和缺省值开始。同步检查 [V1Fields](../../../Source/UniversalSqueaker/Settings/UsConfigFormat.cs) 是否仍认得旧标签。窗口可改的字段还要核对 [SettingsJournal](../../../Source/UniversalSqueaker.Kernel/SettingsJournal.cs) 的快照、撤销和重放。旧文件会省略当时的默认值。若新版想改初始值，应区分首次创建和读旧文件。

| 路径 | 提交与回读 |
| --- | --- |
| 普通分配和音量 | [GameSettingsPersistence](../../../Source/UniversalSqueaker/Game/GameSettingsPersistence.cs) 可局部合并并保留原文件外层。整份替换先用 [UsConfigFormat](../../../Source/UniversalSqueaker/Settings/UsConfigFormat.cs) 核对原文档。v1 的 `SettingsBlock/ModSettings` 可省略类型或声明 `UniversalSqueaker.GameSettings`，未知类型和额外属性会阻止整份替换。 |
| 来源和整行覆盖 | [SqueakerBehaviorOverrides](../../../Source/UniversalSqueaker.Authoring/SqueakerBehaviorOverrides.cs) 区分排队与立即提交。[SettingsSaveOwner.CommitAtomic](../../../Source/UniversalSqueaker/Core/Configuration/SettingsSaveOwner.cs) 让 Scribe 读取暂存行，不覆盖写入期间发生的新编辑。 |
| VF1 独立文件 | [Store](../../../Source/UniversalSqueaker/Fallback/SqueakFallbackProfileStore.cs) 完成保存、恢复或删除后发布。若返回 `WrittenRuntimeNotAdopted`，旧音频引用仍在使用，只修复发布，不重写已成功保存的文件。 |

`Queued` 只表示排队。结合 `PhysicalSaveCount`、`SavePending`、`PublicationPending` 和 `SaveFailure` 区分写盘与采用。最终查 [GameRuntime](../../../Source/UniversalSqueaker/Game/GameRuntime.cs) 发布的配置和原会话下一次实际决定。设置页的勾选可能先于运行快照变化。

### 当前状态与历史判定

[最近判定](../../../Source/UniversalSqueaker.RimWorld.Entry/NativeSettingsPage.Recent.cs)将当前静音、关闭、只读和待应用状态与过去的一次决定分开显示。按名称、完整编号、动作或声音筛选后，最多显示 100 个实例，精确编号优先。分配搜索独立保留。最近事件和后续状态可以切换，同一刻也可能有多次交互。

[NativeDiagnostics](../../../Source/UniversalSqueaker.Kernel/NativeDiagnostics.cs) 从当时请求读取实际供音域、层、包键、条目键和声音，从当时的合并结果读取间隔和音量来源。没有请求就不补猜。浏览不重采事实、不抽样、不修改冷却。

### 本局角色配音

**P2 开发功能，超出首发范围。** 从已有记录为 Pawn 选择种族包、当前异种包或明确不用包。开发提交 `ec6c711` 的 `SessionVoices` 优先使用个人选择，其次是同一目标域且当前称呼完全相同的选择，再用普通分配。个人记录按 Pawn 弱引用持有，同一实例重返仍可用，编号复用不会继承。退局释放，不写入存档或设置。回退与混音模式才使用这项筛选。变更影响持续音时复核原来源，不补播。

### 从判定回查当前动作

**P3 开发功能，超出首发范围。** 开发提交 `ec6c711` 的 `InspectAction` 按记录的目标与动作查询当前合并结果。沿有效 `baseAction` 路径逐字段显示实际来源，显式关闭、零和与父级相同的值都保留来源。Eat 的咀嚼阶段限制只约束自身。设置待采用、对象或动作不可用时保留历史，不自动改查父级。回查不改目标、历史和待存内容。

### 拆分版诊断接入检查

记录只覆盖进入会话的决定。对象未准入、没有显式消费者或选择反馈未成立时，入口可能提前返回。查不到记录时先核对入口、实例身份和机会，再看最近事件、当前槽和最近维护。不要用过去的派发证明当前仍在播放。

## 当前日志协议与读取方

[日志门面](../../../Source/UniversalSqueaker/Logging/SqueakLog.cs)保护取数、格式化和输出，[协议](../../../Source/UniversalSqueaker/Logging/SqueakLogProtocol.cs)通过 Hosting 注入的 `SqueakLogSink.Emit` 写入原生日志。详细记录 `usdiag fmt=3 evt=kernel.response` 保留主体、动作、机会和时钟。`reason` 解释决定，`receipt` 和 `receipt_reason` 解释输出，未申请为 `NotRequested`。每实例每 60 真实秒最多尝试 64 条详细记录。诊断失败不得吞掉业务异常。

## 玩家诊断的真实采用链

原会话结算后，`RecordOutcome` 先保留事件，再判断是否记录详细日志。设置页直接读取 `Instances(query)` 投影并用[判定文案](../../../Source/UniversalSqueaker.UI/DecisionText.cs)呈现。日志关闭不影响这条路径。要确认变更是否已实测，查[现有证据](../../archive/0.8/evidence.md)与[待办](../../../TODO.md)。
