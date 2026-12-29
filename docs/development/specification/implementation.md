# 实现与采用映射

**本页追踪未发布的 P0 开发候选。** 官方 Mod 0.8.4、Framework 0.8.5、Bootstrap 协议 1。按[子系统](../subsystems.md)定位代码，再按[待办](../../../TODO.md)核对验收进度。下列调用路径不代表实机通过。

- [现行规格](../../specification.md)以 0.8.0 RC2 为界。历史决议见 [0.8 P0](../../archive/0.8/p0.md)，观察结果按[对应构建](../../archive/0.8/evidence.md)查证。
- [P0 rev2 决议](p0-2.md)和[规格差异审阅](p0-delta.md)记录改造目标。旧版实现地图可用 `git show 68dbd5c:docs/development/specification/implementation.md` 回查，更早记录见 `5377bc7`。

## 0.8.x 原生入口

先确认游戏实际挂载的目录。工程名仍保留 Hosting、Kernel 等历史称呼，交付身份看 [Bootstrap 工程](../../../Source/UniversalSqueaker.Hosting/UniversalSqueaker.Hosting.csproj)、[Framework 工程](../../../Source/UniversalSqueaker.Kernel/UniversalSqueaker.Kernel.csproj)和[官方入口工程](../../../Source/UniversalSqueaker.RimWorld.Entry/UniversalSqueaker.RimWorld.Entry.csproj)。

| 排查问题 | 调用路径 | 核对点 |
| --- | --- | --- |
| 谁触发接入 | [UsHost.Attach](../../../Source/UniversalSqueaker.Hosting/UsHost.cs) → [UsLocatorEntry](../../../Source/UniversalSqueaker.Hosting/UsLocatorEntry.cs) | 宿主在 `Mod` 构造时直接调用，入口与[客户端 SDK](../../../Source/UniversalSqueaker.SDK/UsClient.cs)编入同一程序集。检查实际调用者、包归属、引导器身份和信任渠道。 |
| 谁参与选举 | [BootstrapContext](../../../Source/UniversalSqueaker.Hosting/BootstrapContext.cs) → [FrameworkManifest](../../../Source/UniversalSqueaker.Hosting/FrameworkManifest.cs) → [FrameworkElection](../../../Source/UniversalSqueaker.Hosting/FrameworkElection.cs) | `UsFramework/Manifest.xml` 的需求和候选各自核验。查有效宿主覆盖数、版本、已签构建时间和歧义排除记录。载体可以只供给镜像。 |
| 为什么接入后还不能播放 | [FrameworkEntry.Bind](../../../Source/UniversalSqueaker.Kernel/KernelComposition.cs) → [GameBootstrap](../../../Source/UniversalSqueaker/Game/GameBootstrap.cs) | 分开看胜出镜像、宿主 `IsAccepted` 与产品 `IsReady`。先登记声明和目录回调，再由产品提交初始配置。 |
| 哪个产品能改选择 | [FreezeRoutes](../../../Source/UniversalSqueaker.Kernel/KernelComposition.cs) → [RuntimeDomain](../../../Source/UniversalSqueaker.Kernel/RuntimeDomain.cs) → [DomainConfiguration](../../../Source/UniversalSqueaker.Kernel/DomainConfiguration.cs) | 按包找接收域，再查该域的目标、包键与写权。普通 XML 归公共 US，自治宿主通过 `DelegateTo` 主动委托。接收方未接入时，冻结路由阶段恢复自治。 |

[嵌入指南](../../framework-sdk-zh.md)列出交付目录和版本范围。查同代升级可对照 [Companion](../../examples/Companion/CompanionMod.cs) 与 [Worker 声明](../../examples/Worker/Defs/WorkerVoice.xml)。Worker 的 `defaultVolume` 由 Framework 解析，`UsClient.PackVolume` 经 `Resolve` 获取，旧版不提供该能力时返回空值。

## 从简单声明到真实资源

1. Bootstrap 提供 [Def 与 XML 入口](../../../Source/UniversalSqueaker.Authoring/NativeDeclarations.cs)、[作者回调类型](../../../Source/UniversalSqueaker.Authoring/AuthorContracts.cs)和 [Comp 转发](../../../Source/UniversalSqueaker.RimWorld/NativeShells.cs)。[ContractAdapter](../../../Source/UniversalSqueaker.Kernel/ContractAdapter.cs) 在 Framework 解析声明，按实际包 ID 和 `defName` 补全省略键的动作。同一次判断中的作者回调共用上下文。
2. [通知入口](../../../Source/UniversalSqueaker.Authoring/NativeShells.cs)捕获调用程序集。[DomainDeclarations](../../../Source/UniversalSqueaker.Kernel/DomainDeclarations.cs) 复核来源，按完整动作 ID 合并检查 C# 通知、XML 通知和动作的冲突。对象重载还核对原引用。提供者要同时查 Def 来源与实现程序集的归属。
3. [DefinitionCatalog](../../../Source/UniversalSqueaker/Core/Definitions/DefinitionCatalog.cs) 展开 `sounds`。[ResolvePackSubject](../../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs) 查游戏最终定义，[AudioInputBuilder](../../../Source/UniversalSqueaker/Core/Definitions/AudioInputBuilder.cs) 分别收集包和声音条目。[UsAudioBindings](../../../Source/UniversalSqueaker/Runtime/UsAudioBindings.cs) 按 `SoundDef.defName` 绑定实际引用。包可见、目标已分配和声音可用要分别确认。

## Kernel 与 Core

[Core](../../../Source/UniversalSqueaker/Core/) 的声明、配置、决策和音频代码编入 Framework。排查带条件编译的共享文件时沿 `US_SPLIT_KERNEL` 和 `US_FRAMEWORK` 分支查找。游戏侧提供事实、时钟、原生对象与输出句柄。

### 从选中到声音位置

[地图选择器](../../../Source/UniversalSqueaker/Patches/Patch_Selector_Select.cs)和[世界选择器](../../../Source/UniversalSqueaker.Kernel/WorldSelection.cs)都确认反馈与最终成员。世界选择先反馈后更新列表，不能在反馈回调提前派发。

- Pawn 用 `Pawn/<thingIDNumber>`。默认 Select 要求可控、清醒且未倒地。
- 物品和建筑用 `Thing/<thingIDNumber>`。地图音跟随实际对象或持有者所在位置，冷却仍归原对象。
- 世界对象用 `WorldObject/<ID>`，世界视图下接受纯镜头的 `WorldOnly` 或 `Any`，不把世界格转换成地图坐标。

[FindNativeSession](../../../Source/UniversalSqueaker.Kernel/NativeSubjects.cs) 核对运行域、编号空间、编号和对象引用。Pawn 与普通 Thing 共用编号空间。同一实例在不同运行域各有冷却和持续槽。

### 三种机会，同一结算点

| 机会 | 调用路径 | 没有派发时先查 |
| --- | --- | --- |
| 交互 | [SqueakerRuntime.Selected](../../../Source/UniversalSqueaker.Kernel/NativeSubjects.cs) | 先确认各域资格和本次操作编号，暂停时也按单调秒检查间隔。 |
| 模拟事件 | [作者通知](../../../Source/UniversalSqueaker.Authoring/NativeShells.cs) → `NotifyObject`，或游戏事实 → [TryObservedEvent](../../../Source/UniversalSqueaker.Kernel/DomainEvents.cs) | 原生机会逐域检查。显式通知只进声明包所属域，并查动作归属和消费者。 |
| 到期状态 | `CompTick` → `TryTick` → `Maintain` → `Tick` | 维护可单独发生。未到 `NextStateTick` 不做新决定，事件与状态共用同域同主体的模拟尝试预算。 |

[NativeResponseAdapter.Tick](../../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs) 固定本次定义、配置和音频引用。[ResponseSession](../../../Source/UniversalSqueaker/Core/Responses/ResponseSession.cs) 合并默认值、作者配置和玩家覆盖。[ResponseDecision.Run](../../../Source/UniversalSqueaker/Core/Responses/ResponseDecision.cs) 按优先级和完整动作键比较。供音资格检查不抽签。动作胜出后的静音、冷却、概率未中、正式选音落空或输出失败均不改投。

回读原会话的 `LastOutcome.Action / Reason / Receipt`。没有可用声音时 `NoBoundAudio` 没有派发回执。`Rejected` 不写派发保护，`AlreadyActive` 不刷新，`Indeterminate` 只保护不确认，`Dispatched` 才确认。玩家能否听见还需核对实际输出。

### 1.7 的时钟和发声由谁负责

[交互观察](../../../Source/UniversalSqueaker/Game/UsInteractionObservation.cs)和维护使用 `Waylith.Time.RealtimeSinceStartupAsDouble`。同一实例再次选中时比较本次 `monotonic_seconds` 与上次交互截止，模拟事件和状态看游戏 tick。帧号只用于避免重复维护。

[WaylithAudio](../../../Source/UniversalSqueaker.Kernel/WaylithAudio.cs) 核对已解析的片段、设备和空间参数。设备未就绪时报告 `WaylithAudioUnavailable`，不永久删去声音。Verse 负责选片、混音、防重和回收。[UsInstanceOutput](../../../Source/UniversalSqueaker/Runtime/UsInstanceOutput.cs) 按请求追踪运行域、父持续音和迟到的样本。排查串音时核对该域音量、距离和释放时机。

### 选不到声音，先分清准入和供给

先查 [RuntimeDomain.Accepts](../../../Source/UniversalSqueaker.Kernel/RuntimeDomain.cs) 和本域 `enabled`，再按[分配快照](../../../Source/UniversalSqueaker/Settings/GameSettings.BehaviorSources.cs)核对目标和包键。[AudioCatalog](../../../Source/UniversalSqueaker/Core/Audio/AudioCatalog.cs) 调用 [SqueakPoolRegistry](../../../Source/UniversalSqueaker/Core/Audio/SqueakPoolRegistry.cs)，先查精确异种，再查所属种族。核对实际供音目标、动作、年龄、上下文和可用的 `SoundDef`。普通包可以显式引用游戏声音。

候选仅使用合格的常规分配。旧 `fallbacks` 节点只产生提示，VF1 不再供音。查 0.8.2 开发版的 `useFallbackTable` 与 `BuiltInFallback` 时，用本页开头的历史地图区分包内备用音和最终表。

### 持续音为什么还在，或为什么停了

`Maintain` 先检查主体和服务。[Thing 和 WorldObject](../../../Source/UniversalSqueaker.Kernel/NativeSubjects.cs) 仍在场且持有句柄时也进入维护，即使原生声音已失活。适配器用 `NativeInactiveObserved` 记录观察时刻。[持续音槽位](../../../Source/UniversalSqueaker/Core/Responses/SustainedPlayback.cs) 在维护、复核或下一次持续请求中解除失活句柄和相关引用，不再调用 `End()`。只读查询不改变槽位。

配置、音频引用改变或复核到期时，`ResponseSession.Review` 只检查原供给是否仍获授权。失效时 `Stop` 先解除持有再结束，不补播。`LastEndReason` 和 `EndRevision` 保留主动停止的含义。普通单发直接走 `OneShotDispatch`，持续动作使用单发素材降级时仍按原优先级竞争。

Pawn 离场查 [ReleasePawn](../../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs)，其他主体查 [Departed](../../../Source/UniversalSqueaker.Kernel/NativeSubjects.cs)。[地图卸载补丁](../../../Source/UniversalSqueaker/Patches/Patch_Map_Deinit_PeriodicPopulation.cs)在原操作完成后确认地图已移除。退局和切换存档查 [NativeSessionEnd](../../../Source/UniversalSqueaker.Kernel/NativeSessionEnd.cs) 中的 `Game` 身份和主线程清理。

### 设置从哪打开，由谁保存

[官方入口](../../../Source/UniversalSqueaker.RimWorld.Entry/UniversalSqueakerMod.cs)把主菜单、选项和模组设置交给同一[窗口所有者](../../../Source/UniversalSqueaker.RimWorld.Entry/SettingsWindowOwner.cs)。[OfficialProduct](../../../Source/UniversalSqueaker.RimWorld.Entry/Management/OfficialProduct.cs) 接收目录、打开自己的设置文件并发布初始配置。[SettingsSession.Execute](../../../Source/UniversalSqueaker.RimWorld.Entry/Management/SettingsSession.cs) 接受窗口命令。

- [分配页](../../../Source/UniversalSqueaker.RimWorld.Entry/NativeSettingsPage.Packs.cs)区分可浏览定义与可分配目标。查具体写入时看 `SetPack` 和[包选择](../../../Source/UniversalSqueaker.RimWorld.Entry/Management/HostPackSelection.cs)。
- [动作页](../../../Source/UniversalSqueaker.RimWorld.Entry/NativeSettingsPage.Actions.cs)按目标查看继承与覆盖。[ChangeSource](../../../Source/UniversalSqueaker.RimWorld.Entry/Management/SettingsSession.Behavior.cs) 确认来源后连同待存编辑提交。恢复继承清除该目标的绑定和快照，保留分配与玩家覆盖。
- [输出页](../../../Source/UniversalSqueaker.RimWorld.Entry/NativeSettingsPage.Playback.cs)用 `SettingsSwitch.Enabled` 控制本域开关。音量为零与关闭分开显示。[OptionalSettingsPage](../../../Source/UniversalSqueaker.RimWorld.Entry/OptionalSettingsPage.cs) 检查可选视图，原版和替换视图使用同一产品会话。

### 关窗前还有哪些修改

[NumberEditor](../../../Source/UniversalSqueaker.UI/NumberEditor.cs) 的输入与 [SettingsJournal](../../../Source/UniversalSqueaker.RimWorld.Entry/Management/SettingsJournal.cs) 的未存修改分开。保存队列为空时也可能仍有数字草稿。

1. 正常换字段、切页或关窗会先提交合法输入。Esc 先退出确认框或取消普通字段，不放弃此前写盘失败的修改。
2. 被拒、冲突或中断恢复的输入须明确应用或取消。改回原文、切页、Esc 和关窗都不能代为确认。托管窗口中断时先交还输入，`NumberEditor.Recover` 保留待核对状态。
3. 字段处理完再看待存代次与发布结果。关闭、重试和放弃由同一会话处理，保留对外部修改的区分。

### 改了设置，下一次读什么

| 环节 | 查证位置 |
| --- | --- |
| 格式与迁移 | [UsConfigFormat](../../../Source/UniversalSqueaker/Settings/UsConfigFormat.cs) 识别可安全读取的文件。[官方 ExposeData](../../../Source/UniversalSqueaker/Settings/GameSettings.ExposeData.cs) 和[嵌入文档](../../../Source/UniversalSqueaker.SDK/EmbeddedDocument.cs)分别读取旧设置。v1 先在内存转换，首次获权保存时保留原件备份并写 v2。 |
| 启动与来源 | [OfficialProduct.Initialize](../../../Source/UniversalSqueaker.RimWorld.Entry/Management/OfficialProduct.cs) 先按目录恢复、校验和发布，再初始化展示。胜选端的 [PrepareSources](../../../Source/UniversalSqueaker.Kernel/SourceConfiguration.cs) 解释快照、筛选本域和准备变更。只有产品写入原件。 |
| 局部编辑 | [官方字段合并](../../../Source/UniversalSqueaker.RimWorld.Entry/Management/SettingsJournal.Actions.cs)按完整地址与存在标记修改原行。[宿主字段编辑](../../../Source/UniversalSqueaker.SDK/EmbeddedDocument.cs)在副本上改动指定标量。对照[整行替换与重试](../../framework-sdk-zh.md#只改一项玩家覆盖)。 |
| 文件提交 | 官方查 [GameSettingsPersistence](../../../Source/UniversalSqueaker/Game/GameSettingsPersistence.cs) 和 [SettingsSaveOwner](../../../Source/UniversalSqueaker/Settings/SettingsSaveOwner.cs)，独立宿主查 [EmbeddedSettings](../../../Source/UniversalSqueaker.SDK/EmbeddedSettings.cs)。两条路径都在[原子替换](../../../Source/UniversalSqueaker/Settings/UsAtomicConfigFile.cs)前复核写权与原件。 |
| 运行采用 | [UsClient.Validate / Publish](../../../Source/UniversalSqueaker.SDK/UsClient.cs) 把产品快照交给 [RuntimeDomain.Submit](../../../Source/UniversalSqueaker.Kernel/DomainConfiguration.cs)。核对目标、分配、行为来源与覆盖，再看原会话下一次实际决定。 |

`Queued` 只表示排队。区分 `SavePending` 和 `PublicationPending`。写盘成功但采用失败时，查发布重试和当前生效快照，不能凭窗口勾选判断磁盘内容。

### 当前状态与历史判定

[最近判定](../../../Source/UniversalSqueaker.RimWorld.Entry/NativeSettingsPage.Recent.cs)分开显示当前关闭、静音、只读或待采用状态与历史决定。按名称、完整编号、动作或声音筛选后，最多显示 100 个实例，精确编号优先。最近事件和后续状态可切换，同一刻的操作按判定顺序区分。

[NativeDiagnostics](../../../Source/UniversalSqueaker.Kernel/NativeDiagnostics.cs) 从当时请求读取供音目标、层、包键、条目键和声音，从合并结果读取间隔与音量来源。剩余秒数或 tick 对应结算时刻。没有请求就不补猜，浏览不重采事实或抽样。

### 本局角色配音

P2 历史实现见 `git show ec6c711:Source/UniversalSqueaker.Kernel/SessionVoices.cs`。查个人、同名与普通分配的先后顺序时使用该版本。当前候选的 [HostPackSelection](../../../Source/UniversalSqueaker.RimWorld.Entry/Management/HostPackSelection.cs) 处理产品分配。本局选择另见[待办](../../../TODO.md)。

### 从判定回查当前动作

P3 历史实现见 `git show ec6c711:Source/UniversalSqueaker.Kernel/SettingsSession.Behavior.cs` 中的 `InspectAction`。当前候选用[历史投影](../../../Source/UniversalSqueaker.RimWorld.Entry/Management/RecentDecisions.cs)看当时结果，用 [Explain](../../../Source/UniversalSqueaker.Kernel/DomainConfiguration.cs) 查当前目标的合并结果。两者可能因配置或来源变化而不同。

### 拆分版诊断接入检查

记录只覆盖进入会话的决定。对象未准入、没有显式消费者或选择反馈未成立时，入口可能提前返回。查不到记录时先核对入口、实例身份和机会，再看最近事件、当前槽和最近维护。不要用过去的派发证明当前仍在播放。

## 当前日志协议与读取方

[日志门面](../../../Source/UniversalSqueaker/Logging/SqueakLog.cs)保护取数、格式化和输出，[协议](../../../Source/UniversalSqueaker/Logging/SqueakLogProtocol.cs)通过 Bootstrap 注入的 [SqueakLogSink.Emit](../../../Source/UniversalSqueaker.Hosting/UsLocatorEntry.cs) 写入原生日志。详细记录 `usdiag fmt=3 evt=kernel.response` 保留主体、动作、机会和时钟。先按 `runtimeDomain` 区分同一主体的不同产品记录。`reason` 解释决定，`receipt` 和 `receipt_reason` 解释输出，未申请为 `NotRequested`。每域每实例每 60 真实秒最多尝试 64 条详细记录。诊断失败不得吞掉业务异常。

## 玩家诊断的真实采用链

`RecordOutcome` 在详细日志开关检查前保留最近事件。[SettingsSession.Instances](../../../Source/UniversalSqueaker.RimWorld.Entry/Management/RecentDecisions.cs) 通过 `UsClient.Observe` 调用 `us.diagnostics.history`，由 Framework 按调用者所属域筛选，返回[观察数据](../../../Source/UniversalSqueaker.SDK/Observations.cs)。产品端投影并用[判定文案](../../../Source/UniversalSqueaker.UI/DecisionText.cs)呈现。关闭详细日志仍可查会话记录。
