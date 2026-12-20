# 实现与采用映射

## 0.8.x 原生入口

本页先列 1.7 / net10.0 候选的调用入口。历史结果按[原生证据](kernel-evolution.md)的修订号理解。0.7 源树见 `8509779`，旧单体小节只供查证。

| 问题 | 入口与所有者 | 如何核对 |
| --- | --- | --- |
| 哪个宿主在运行 | [宿主登记](../../../Source/UniversalSqueaker.Hosting/UsHost.cs) → [进程装配](../../../Source/UniversalSqueaker.Hosting/UsLocatorEntry.cs) → [内核组合](../../../Source/UniversalSqueaker.Kernel/KernelComposition.cs) | 分别读 `CarrierPackageId`、`IsAccepted`、`IsReady` 和 `IsManaged`。管理者、载体和事件来源可能不同。 |
| 谁可以选包 | [调用方入口](../../../Source/UniversalSqueaker.Authoring/UsHostPacks.cs) → [已准入包的所有者索引](../../../Source/UniversalSqueaker.Kernel/HostPackSelection.cs) | 只认调用程序集所在的启用包。按来源和定义名找包，按实际声明域并入快照。普通种族使用 `RaceOnly`，与[保存行解析](../../../Source/UniversalSqueaker/Models/SqueakVoicePackModels.cs)一样不附加空异种键；真实异种仍保留完整身份。官方接管后从官方选择读取。 |
| 如何证明采用 | [写入事务](../../../Source/UniversalSqueaker/Game/GameSettingsPersistence.cs) → [发布](../../../Source/UniversalSqueaker/Game/GameRuntime.cs) → [下一次响应](../../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs) | `Queued` 表示已排队。另查 `PhysicalSaveCount`、`SavePending`、`PublicationPending`、`SaveFailure` 和原会话的实际选音。 |
| 在哪里结束本局 | [原生完成点和会话所有者](../../../Source/UniversalSqueaker.Kernel/NativeSessionEnd.cs) → [释放实例](../../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs) | `Game.Dispose` 及清空世界完成后标记旧局。加载与新局回调按实际 `Game` 身份接入。原生执行结果见[未结项](open-issues.md#退回主菜单时结束本局)。 |


## 从简单声明到真实资源

[创作简写](../../../Source/UniversalSqueaker/Core/Definitions/DefinitionCatalog.cs)将 `sounds` 展开为 `VoiceEntry`，与完整条目一同交给 [AudioInputBuilder](../../../Source/UniversalSqueaker/Core/Definitions/AudioInputBuilder.cs)。游戏完成声音解析后，[绑定器](../../../Source/UniversalSqueaker/Runtime/UsAudioBindings.cs)按 `SoundDef.defName` 查找实际引用的对象，核对可用性，缓存成功的绑定。已绑定名称不能在更新表时悄悄换到别的对象。0.8 不收集原始 XML 归属证据。

[官方表](../../../Source/UniversalSqueaker.RimWorld.Entry/OfficialProfiles.cs)与[编辑器](../../../Source/UniversalSqueaker.RimWorld.Entry/OfficialSettingsSession.cs)独占 VF1 定义、版本和玩家文件。服务只接受[根音源快照](../../../Source/UniversalSqueaker.Kernel/RootAudioHost.cs)，不把播放器、配置目录或表对象传进选择器。挂载与实际播放是两个观察点。查看[设计约束](../../openspec/changes/us08-embedded-framework/design.md#官方端与中立框架)。

## Kernel 与 Core

定位“这次选中为什么没响”，先查**有没有进入原会话**，再查**选中了什么、后端回了什么**。看到 `TryProcess=true`、配置已保存或存在声音包，都还不知道派发结果。

先看作者引用的 DLL，再跟进同一条响应链。下文描述 0.8 原生候选和沿用的 0.7 响应路径，单体对照点为 `bb2b9f0`。路径相对 [Source/UniversalSqueaker](../../../Source/UniversalSqueaker/)。[现行规格](../../specification.md)说明应有行为，[检查覆盖](open-issues.md#内核检查覆盖)说明哪些结果已实际观察到。

- **历史单体**：主项目（`8509779:Source/UniversalSqueaker/UniversalSqueaker.csproj`）把业务规则和适配层编入 `UniversalSqueaker.dll`。作者通知从 SqueakerNotifications（`8509779:Source/UniversalSqueaker/Runtime/SqueakerNotifications.cs`） 进入。
- **原生框架**：[Authoring](../../../Source/UniversalSqueaker.Authoring/NativeShells.cs) 确认服务已就绪，经 [KernelComposition.Notify](../../../Source/UniversalSqueaker.Kernel/KernelComposition.cs) 进入 [NotifyObject](../../../Source/UniversalSqueaker.Kernel/NativeSubjects.cs)。Pawn 沿用 `TryProcessDeclaredNotification`，普通 Thing 和 WorldObject 查同一个声明目录。离线验证脚本用哪一种，见[作者编译入口](../../build-and-debug.md#compile-against-the-dll-the-author-receives)。
- **共同部分**：[Core](../../../Source/UniversalSqueaker/Core/) 决定是否响应和如何结算，游戏适配层提供事实并持有原生对象。别只看命名空间：`UniversalSqueaker.Kernel.AudioCatalog` 在 Core 里，`PawnResponseAdapter` 在游戏侧。

| 要改变什么 | 从哪里改 | 哪些状态不应跟着变 |
| --- | --- | --- |
| 声音包给谁配音 | [声明](../../../Source/UniversalSqueaker/Core/Definitions/DefinitionCatalog.cs)读取 `subject` → [ResolvePackSubject](../../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs) 查游戏最终定义 → [AddPack](../../../Source/UniversalSqueaker/Core/Definitions/AudioInputBuilder.cs) 接收准确域 → `RefreshWithAdmissions` 发布目录 | 查询只在装包时发生。选择包不重查定义；名字相同不共享冷却。已有组件保留，局部资源缺失不使整包失效。 |
| 原生事实、主体、时钟或资源 | `Patches/`、`Game/`、`Runtime/` 采集并适配；[启动顺序](../../../Source/UniversalSqueaker/Game/GameBootstrap.cs)在定义、音频、准入及配置就绪后安装 `UsResponsePolicy.CreateOrdinary()` | 普通响应不依赖 Dev。不要在 patch 内另做选音、冷却或补播。 |
| 声明、配置合并、决策或调制 | `Core/` 下的 `Definitions`、`Configuration`、`Responses`、`Audio`；[CORE-01 至 07](../../openspec/specs/core-contracts/spec.md) | Core 不读游戏时钟，不引用平台类型、替身或可变进程全局状态。原生对象和句柄留在适配层。 |
| 哪个实例承担一次决定 | [FindNativeSession](../../../Source/UniversalSqueaker.Kernel/NativeSubjects.cs) 在本局按 Thing 或 WorldObject 的编号定位，再核对原生对象引用。Pawn 使用 Thing 的编号空间。每个实例持有自己的 [ResponseSession](../../../Source/UniversalSqueaker/Core/Responses/ResponseSession.cs)。 | 同一个定义可以共用设置和声音池，不能共用冷却或持续槽。Pawn 换异种、物品换持有者都不更换实例。 |

### 从选中到声音位置

[地图选择器](../../../Source/UniversalSqueaker/Patches/Patch_Selector_Select.cs)和[世界选择器](../../../Source/UniversalSqueaker.Kernel/WorldSelection.cs)分别核对本次原生反馈和最终选中成员。世界选择器先反馈再写入选中列表，所以不在反馈回调里直接派发。

- **Pawn** 由原组件报告选中、征召、进食等事实，保留 `Pawn/<thingIDNumber>`。可控、清醒、未倒地是 Pawn 的 Select 默认条件。
- **普通 Thing** 用 `Thing/<thingIDNumber>`，`MapOnly` 地图音以真实物品或建筑为声源。`TargetInfo` 解析持有者所在地图和格子；持有者不接管它的冷却。
- **WorldObject** 用 `WorldObject/<ID>`，在世界视图中接受纯镜头的 `WorldOnly` 或 `Any` 声音，不把世界格号转成地图坐标。

后两类由声明已准入的对象接收选中和已声明的通知。游戏组件只维护收过事件的实例，不改定义的更新频率。物品转交可能暂时离图，维护时再看它是否仍落地或随持有者在图中；世界对象移除后也要核对实际状态。离开当前视图影响声音资格，不能用它代替实例离场。

### 三种机会，同一结算点

| 从真实动作进入 | 分流条件与调用 | 查不到响应时先看 |
| --- | --- | --- |
| 交互 · 玩家选择 | [Select 补丁](../../../Source/UniversalSqueaker/Patches/Patch_Selector_Select.cs)确认反馈对象和最终选中成员 → Pawn 的 `Notify_Select` 或普通对象的 `SqueakerRuntime.Selected` | 同一事实通道的操作 root 只消费一次；看单调秒截止。暂停时新 root 可以成立，不能改用同 tick 去重。 |
| 模拟事件 · 作者通知 | [C# 一次声明](../../examples/DeclaredNotification.cs)或 [XML 声明](../../examples/DeclaredNotification.xml) → `SqueakerNotifications.TryProcess` 或 `TryProcessWorldObject` → `NotifyObject` | 对象重载认原注册对象，字符串重载查完整 ActionId → FactId。先看 `DefinitionCatalog.Candidates` 的显式消费者，再看会话。 |
| 模拟事件 · 原生事实 | [受伤等通知](../../../Source/UniversalSqueaker/Runtime/CompSqueaker.Notifications.cs)走 `TryObservedEvent`；[摄入结果](../../../Source/UniversalSqueaker/Game/UsIngestionObservation.cs)另走 `IngestionResult` | 结果只找显式消费 `EatPolicy.Result` 的合同。若没有，连会话都不创建，普通 Eat 仍等状态机会。 |
| 到期状态 | [CompTick](../../../Source/UniversalSqueaker/Runtime/CompSqueaker.EntryPoints.cs) → `TryTick` → `Maintain` → 允许服务时进入 `Tick` | 维护不等于新机会。未到 `NextStateTick` 不做新的状态决定；模拟事件和状态共用同主体的 tick 尝试预算。 |

1. **采集。** [NativeResponseAdapter.Tick](../../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs) 捕获定义、配置、音频三个引用组成 `RuntimeView`；`Capture` 把主体、域、事实和机会放入 `ResponseFrame`。作者经 [Collect](../../../Source/UniversalSqueaker/Core/Definitions/DefinitionCatalog.cs) 提供事实与规则；`Capture(string subject)` 与 [Evaluate](../../../Source/UniversalSqueaker/Core/Responses/ResponseModulation.cs) 的 `context.Subject` 都指本次实例，不是配置行键。
2. **决定。** `ResponseSession.Respond` 为每个候选[合并默认值、作者配置和玩家覆盖](../../../Source/UniversalSqueaker/Core/Configuration/BehaviorConfiguration.cs)。[ResponseDecision.Run](../../../Source/UniversalSqueaker/Core/Responses/ResponseDecision.cs) 按优先级和完整动作键比较。来源不符、无适用供音都可以继续找。`Supply` 只查供音资格，不抽签。`Fallback` 先比较已分配包，连包内备用音也没有的候选暂存。只有玩家包全部落空，才按原顺序查最终表，动作条件只求值一次。选定后静音、冷却、概率未中、胜出来源内正式[选音](../../../Source/UniversalSqueaker/Core/Audio/AudioCatalog.cs)落空或输出失败都不改投。没有候选能赢时，保留拒绝对象用于解释，调度仍按未选定动作计算。
3. **输出。** [NativeResponseAdapter.Dispatch](../../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs) 核主体和供给，按已绑定的 `defName` 取得原生对象。包键、`EntryKey` 和声音名各自独立。OneShot 与持续路径都把 `UsInstanceOutput.Mark` 放在调用前，并释放请求标记；后端不重选。
4. **回读。** 从原会话的 `LastOutcome.Action / Reason / Receipt` 和 [Settle](../../../Source/UniversalSqueaker/Core/Responses/ResponseDecision.cs) 看决定与截止，再查 [RecordOutcome](../../../Source/UniversalSqueaker.Kernel/NativeDiagnostics.cs)。拆分构建不调用旧的 `SqueakDiagnosticsOverlay.RecordSettled`。`NoBoundAudio` 时无回执；`Rejected` 不写派发保护，`AlreadyActive` 不刷新，`Indeterminate` 只保护不确认，`Dispatched` 才确认。听感另看真实游戏。见[机会与时钟](../../openspec/specs/response-opportunities/spec.md)、[输出与释放](../../openspec/specs/audio-output/spec.md)。

### 1.7 的时钟和发声由谁负责

**同一次操作只看一条时间线。** 拆分 Kernel 在[接受交互](../../../Source/UniversalSqueaker/Game/UsInteractionObservation.cs)、维护和观察结束时都读 `Waylith.Time.RealtimeSinceStartupAsDouble`。所以暂停时切换选择也能跨过 0.3 秒；是否已到期仍由每个实例的原会话判断。模拟事件和状态仍按游戏 tick。设置合并保存用同一个双精度时钟，`FrameCount` 只防止一帧重复维护。

**核对 A → B → A。** 在游戏主线程，每次选中反馈完成后就读 [SqueakerRuntime.DiagnosticEvidence(pawn)](../../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs)。它只看已有会话的最新决定，下一次状态评估会覆盖它。用 `subject` 区分两只 Pawn，拿第三次的 `monotonic_seconds` 和第一次 A 的 `decision_interaction_until_seconds` 比较。用 `reason`、`receipt` 区分冷却和派发失败；用 `tier`、`pack`、`audio` 区分选中包与回退。录屏帧时间和鼠标命令耗时都不能替代交互时刻。

**区分资源、设备和发声实例。** [1.7 适配层](../../../Source/UniversalSqueaker.Kernel/WaylithAudio.cs)从 Verse 最终解析的候选池借用 `IAudioSound`，检查帧数、声道和采样率，不重开文件。[派发前](../../../Source/UniversalSqueaker/Runtime/UsInstanceOutput.cs)再看 `AudioBackend.Current.IsInitialized`。设备不可用返回 `WaylithAudioUnavailable`，不把暂时没有设备写进声音目录。

Verse 的 `PlayOneShot`／`TrySpawnSustainer` 负责选片、防重复、混音和回收。US 只改带请求标记的实例：第一次 `Sample.Update` 早于播放，先给该实例写入距离；播放中直接调用当前 `IAudioVoice.SetSpatial`。音量从本次原生值乘算，不从上次结果叠乘。不要再调用一遍 `AudioBackend.Play`，也不要保存池化的声源或句柄。

**换游戏构建时核对的边界。** 1.7.5028 rev893 的 Verse 仍以 `UnityStubs` 中的类型传递片段、声源、坐标和窗口参数。Kernel 不调用旧时钟、`loadState` 或距离设置器。要核对的是 `SubSoundDef` 的已解析池、片段和声源内部的 Waylith 句柄、空间参数以及 [CameraDriver 的实坐标](../../../Source/UniversalSqueaker/Runtime/SqueakPeriodicPopulation.cs)。声源字段无法绑定时先查 `WaylithSampleLayoutUnavailable`，不要改走另一套播放器。

### 选不到声音，先分清准入和供给

拆分版从[实际启动](../../../Source/UniversalSqueaker.Hosting/UsLocatorEntry.cs)跟到 [GameBootstrap](../../../Source/UniversalSqueaker/Game/GameBootstrap.cs) 的 `ReadyToServe`。启动时先由 [UsAudioBindings.Publish](../../../Source/UniversalSqueaker/Runtime/UsAudioBindings.cs) 打开按需绑定，再由 [SqueakerRuntime.Initialize](../../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs) 解析包的目标并绑定实际引用的声音。设置里能看见包，只能确认声明进了目录。若听到的是原版动物声，先查 `us.core/Select` 用的是勾选包的声音还是最终回退表。

有 comp 只代表可接收机会。先看请求的 Race／Xenotype，再看候选的 `SourceDomain`、`SourceTier` 和包键。例如异种可以用本 Race 的常规音，但不能借这个 Race 包的包内回退。[Select](../../../Source/UniversalSqueaker/Core/Audio/SqueakPoolRegistry.cs) 和持续音的 [Authorizes](../../../Source/UniversalSqueaker/Core/Audio/SqueakPoolRegistry.cs) 共用供音判断。前者从胜出的来源范围内选，后者只问原供给还是否合法。`NoBoundAudio(AssignedPacks)` 表示该动作在已分配的包中没有可用声音，最终表未查。

遇到 `Off`，先核[模式转换](../../../Source/UniversalSqueaker/Runtime/SqueakKernelAdapter.cs)：它对应玩家的 Vanilla，仍读最终表；`Disabled` 才不派发。`Fallback` 在胜出动作内先取异种常规音，再取种族常规音，再取精确目标的包内备用音。`Remix` 只在胜出动作的非空层间抽取。不要借调整遍历顺序改变随机数消耗，见 [AUDIO-02](../../openspec/specs/audio-selection/spec.md)。

### 设置从哪打开，由谁保存

**0.8 首发只交付原版窗口。** [打包器](../../../scripts/pack-dev.mjs)只为显式选择 Icespar 的开发构建写入适配器标识。主菜单和选项的[入口提示](../../../Source/UniversalSqueaker.RimWorld.Entry/UniversalSqueakerMod.cs)仅在标识存在且前置启用时显示 Shift 和 Ctrl 操作。首发包即使同装 Icespar 也用原版。下文侧栏、预设导入、精细字段与完整回退表编辑只描述保留的开发实现。

**设计与交接先看[玩家优先与渐进式披露](../../../AGENTS.md#player-first-settings-and-progressive-disclosure)。** 例如，玩家给某个种族分配声音包、选择回退模式，不必进入回退表编辑器。主动打开调音时要能认出对象和生效范围；回到分配列表时，原来的查找位置应当还在。交接时分开说明玩家路径、创作入口和实际验证范围。下文记录现有实现，不规定下一版的窗口数量。

[官方原生入口](../../../Source/UniversalSqueaker.RimWorld.Entry/SettingsWindowOwner.cs)只持有一个窗口会话。主菜单、选项和模组设置都走同一个入口。[未分配判定](../../../Source/UniversalSqueaker/Runtime/SqueakAudioPoolNotificationService.cs)查有声音可用、尚未选择或仅有失效引用的对象。主动清空留下空行，避免重新提醒。配置不可写、总音量为零或当前模式不用包时不提醒。入口只改提示，不开会话、不代选；成功关闭设置后本次进程不再提醒。

**静音和关闭分开读。** 入口从 Kernel 读取 `EntryStatus`，两套设置页从会话快照读[同样的两个标志](../../../Source/UniversalSqueaker.Authoring/SettingsSurface.cs)。总音量为零才标静音，模式为 `Disabled` 才标已关闭，两者可同时成立。原版模式只走回退表。动作旁的 `0× · 静音` 看该项生效倍率，包括继承值；不改动作开关，不据此给整个模组标静音。标识说的是当前设置，保存和等待应用仍看各自回执。

[原版页](../../../Source/UniversalSqueaker.RimWorld.Entry/NativeSettingsPage.cs)和 [Icespar 页](../../../Source/UniversalSqueaker.UI.Icespar/SettingsModel.cs)都从分配开始，共用[列表投影](../../../Source/UniversalSqueaker.UI/Assignments.cs)，各自维护搜索、分组和滚动位置。已分配和未分配互斥。分配状态筛选固定当时的配对，勾选仍读最新值。清空搜索词保留其他条件。“声音包缺失”和“对象未加载”分别统计当前类型和搜索词命中的已存配对。两者可切换，选择其中一个会解除“未分配”。

[设置会话](../../../Source/UniversalSqueaker.Kernel/SettingsSession.cs)分开提供两张表。声音包、保留的选择、已有回退表、保留的异种调音和实际子域的父种族构成 `Domains`，用来核对操作资格。`PawnDefinitions` 来自游戏启动时[采集的定义](../../../Source/UniversalSqueaker/Catalog/VerseDefinitionCollector.cs)，列出已加载的类人种族和启用 Biotech 时的异种。它不增加可编辑目标，不挂组件。原版人类按 `ThingDefOf.Human` 的对象身份识别，即便 HAR 替换了定义类型也不变。异种按自己的定义和来源展示；没有配对时不补一个人类父域。

**移除最后一个异种包后。** 种族包发声时仍可采用异种的开关与来源。启用 Biotech 后，从[同一份调音配置](../../../Source/UniversalSqueaker/Core/Configuration/BehaviorConfiguration.cs)取得已有的种族和异种配对。种族仍有包声明或最终表、异种有唯一加载定义时，原层的动作入口仍在。运行时按 `HasDomain` 识别已配置的目标。显式选择继承，或撤销全部字段后仍保留有效记录，都会保留这个编辑入口。这里不会创建分配、挂载组件或改变发声资格。

[原版分配行](../../../Source/UniversalSqueaker.RimWorld.Entry/NativeSettingsPage.Packs.cs)和 [Icespar 分配行](../../../Source/UniversalSqueaker.UI.Icespar/SettingsModel.Library.cs)按对象把包排在一起。搜中某个包时，同一对象的其他可用包和保留的分配留在原组，不计入命中数。按包则只列命中的配对。种族有多个包时，展开按钮接在该组最后一个包上，下一行就是子项。声波和连线表示配对关系，不代表试听或派发。

按对象搜索时，名称、定义名、来源名称和包 ID 都能匹配加载的定义，默认先列有包的结果。主动开启“显示无包对象”时，两种界面先列无包对象。也可以只展开一个已有声音包的种族。定义行只读；已有回退表的种族仍按原资格打开动作。保留的选包记录即使缺包也不按无包行隐藏。

**什么可以移除？** 普通分配与取消分配走 `SetPack`。只有目标已加载、已选键在该目标的声明目录里确实不存在，才标为缺失。目标未加载、异种休眠、没有绑定声音都不等于缺包。确认移除时，[设置会话](../../../Source/UniversalSqueaker.Kernel/SettingsSession.cs)的 `RemoveMissing` 再查一次对象和完整包键。只从这个域的选择中删去该键，不清理整行或删除包文件。最后一条匹配消失后仍可找到备选，另点分配才启用。

**卸载种族后怎样清理？** [选包记录](../../../Source/UniversalSqueaker/Models/SqueakVoicePackModels.cs)中的对象和包键都是字符串。即使没有对应的定义，仍可按原键搜索和查看详情。不操作就保留原选择。两种界面都必须先展示完整目标和包键，再由玩家确认。独立命令 `ForgetUnloadedAssignment` 复查原生定义确实未加载且该域仍选中了这个键，走原来的选包写入、保存与恢复路径。没有启用 Biotech 的异种不走这条路径。调音、回退表和包文件不变。

[回退表列表](../../../Source/UniversalSqueaker.UI.Icespar/SettingsModel.Fallback.cs)和新建列表只从[已加载的种族目录](../../../Source/UniversalSqueaker.RimWorld.Entry/OfficialSettingsSession.cs)取候选，分别记住搜索词、筛选和位置。来源是种族定义所属模组；已分配指种族本身选中了可用包，异种单独的选择不算。浏览列表、切换来源都不会写回退表。

[异种分组](../../../Source/UniversalSqueaker.Kernel/VerseDefinitionCollector.Groups.cs)只决定浏览位置。启用 Biotech 时，原版与官方 DLC 异种归入 Human。模组异种先查补丁生效后的角色类型生成表，以及基本成员采用的派系生成表。只看显式正权重；多个种族都声明时保留独立条目，不按包名、共同基因或默认剩余概率猜测。

只有生成表里找不到关联的模组异种才查 HAR。采集器只读已加载种族的公开限制字段：要求 `onlyUseRaceRestrictedXenotypes` 为真，合并 `xenotypeList` 与 `whiteXenotypeList`，排除 `blackXenotypeList`。只归入唯一声明它的种族。没有 HAR、证据不足或声明冲突时仍能独立搜索。结果只随定义快照交给设置目录，不写入声音目录的 HAR 提示表，也不改变任何种族和异种配对的操作资格。

未启用 Biotech 时，原版人类只显示 Human。启用后，`Baseliner` 和 `Human` 共用一个标题，两套名称、定义名和来源都能搜到。如果存在真正的 `Human / Baseliner` 子域，仍给它单独一行，避免把种族通用设置错当成子域设置。按包视图继续平列真实配对。

两种界面共用[角色图标](../../../Source/UniversalSqueaker.UI/PawnIcons.cs)。启用 Biotech 的 Human 优先用智人种图标。其余种族只借用同一模组内、基本成员属于该种族的派系图像。先找派系徽记，同类优先玩家派系；没有徽记再找种族包自己提供的聚落图，最后看种族明示的界面图。异种读取自己的 `XenotypeDef.iconPath`。图像按窗口缓存，找不到用通用角色图标；缺图不影响发现和分配。

搜索命中子项时自动展开所属组，清空查询恢复原来的展开状态。仅作上下文的父行不计入命中数。[分配页](../../../Layouts/US_Settings.xml)在原行展开详情，[列表绑定](../../../Source/UniversalSqueaker.UI.Icespar/SettingsModel.Bindings.cs)提交每行高度，切换列表前从窗口取得可见行键和偏移。返回时按列表和查询条件恢复锚点。[快速调音](../../../Source/UniversalSqueaker.UI.Icespar/SettingsModel.Mixer.cs)另记对象 `SettingsTarget`（类别、定义名、子项），每次从最新目录核对它是否仍可编辑。展开、搜索和滚动只改变左栏。查看另一行时，另读该对象的选中设置作对照，不触发分配、选中事件或播放。

拆分版在一个模态窗内使用固定侧栏。声音包和全局声音供日常使用；调音和回退表放在创作工具中，也能从当前对象进入。窄窗一次只显示列表或当前对象的调音面板。进入全部动作后，对象和生效范围固定在滚动区外，返回时回到原来的分配或创作列表。两种窗口都通过原窗的 × 或 Esc 关闭。

[调音控件](../../../Source/UniversalSqueaker.UI.Icespar/SettingsModel.Bindings.cs)按目标、动作和字段寻址。开关的三项表示玩家选择，旁边另列当前生效值。数字步进与[原位输入](../../../Source/UniversalSqueaker.UI.Icespar/SettingsModel.Editor.cs)都只改一项。覆盖用 `SetAction<T>` 提交，`null` 才表示继承。总音量按百分比连续调节，动作音量用倍数。新调节按各自单位保留一位小数，[标签](../../../Source/UniversalSqueaker.UI/FieldText.cs)用不等号区分接近端点的旧值。只读或原样关闭编辑框不改写旧值。总音量在磁盘仍存 0 到 1 的因子。

[全局声音](../../../Source/UniversalSqueaker.UI.Icespar/SettingsModel.Output.cs)的四档用于播放模式（回退、混音、原版、禁用）。回应频率的连续滑条覆盖 0.1× 至 3×，也能直接输入范围外的正值。听音距离提供预设，衰减起点和听音上限分别编辑，按同一对距离提交。日志按名称选模式。清除整行动作覆盖、重置设置、删除或还原回退表时突出“取消”。执行键写明要改什么。

[图像资源](../../../Source/UniversalSqueaker.UI.Icespar/RadioArt.cs)按窗口注册、释放。标志读内嵌的 [SVG](../../../Source/UniversalSqueaker.UI.Icespar/UniversalSqueaker.svg)，物品与世界对象的缩略图借用游戏资源，缺图不改变可用性。[远景](../../../Source/UniversalSqueaker.UI.Icespar/Horizon.cs)跟随窗口位置和尺寸对齐，仍有绘制引用时延后释放。音量与参数条显示设置读数，不代表播放进度。

总音量用 `WithoutReadout()` 收回右侧数字和占位。尺子和滑轨共用内容区原点，刻度按 `TrackInset` 和同一尺度的 `PositionOf` 定位。更换前置或调整栏宽时，依次对照 0%、50%、100% 的实心滑块和长刻度。总音量和频率通过 `WithCapturedDrag()` 和 `WithPreviewText()` 让滑块和原处读数一起预览。上下移出仍跟手，横向越界钳到端点。松手才提交；预览不改草稿和声音设置。四档播放模式不使用数值捕获。

**原版动作入口。** 在[分配列表](../../../Source/UniversalSqueaker.RimWorld.Entry/NativeSettingsPage.Packs.cs)搜索或显示无包对象。有可编辑的无包种族时，空列表也给出显示入口。[动作页](../../../Source/UniversalSqueaker.RimWorld.Entry/NativeSettingsPage.Actions.cs)区分目标定义与同类默认值。开关、音量和范围分别继承。支持多个可用范围时，未改过的动作也显示范围。单一范围只在需要恢复继承或解除禁用时展开。只有主动查看种族的回退静音时才查询 VF1，确认后用 `SetFallback` 把单个显式空值改回继承，不重置整表。精细参数、预设和完整回退表编辑留在可选适配器中。两种呈现都不决定准入、选音、写入或何时生效。

**更换行为来源。** 只有具体目标有候选来源或原绑定时才显示。展开、取消或切换查看范围不会改变绑定。[确认页](../../../Source/UniversalSqueaker.RimWorld.Entry/NativeSettingsPage.Playback.cs)列出目标、原来源和新来源，长文滚动，操作按钮保留在下方。确认后由 `SetSource` 走[原有提交路径](../../../Source/UniversalSqueaker.Kernel/SettingsSession.Behavior.cs)，一并保存当前普通设置。更换时替换快照，继承时清除该目标的绑定和快照，保留包分配和玩家覆盖。来源移除后，仍显示原标识并提示已保存的有效调音可能继续生效。[原版页脚](../../../Source/UniversalSqueaker.RimWorld.Entry/SettingsWindow.cs)按当前 `PublicationPending` 清除已恢复的待应用提示。VF1 有独立写入结果。

**原版输出。** 两个全局开关沿用 `SetSwitch`，分别控制参与语言能力判定的回应和标有彩蛋的声音。总音量的可写输入框在接近两端时保留额外有效位，避免把旧的非零音量显示成零。只读标注仍用不等号，主动调整仍按百分比保留一位小数。

[可选适配器](../../../Source/UniversalSqueaker.RimWorld.Entry/OptionalSettingsPage.cs)只在开窗时加载。US 对自带的 `UsUI` 适配器核对文件摘要、版本、模块标识和 Authoring 引用。对外部 Icespar 只核对来源和唯一性：活动的 `coahuilite.icespar` 必须持有当前进程中唯一的 Core 和 RimWorld 程序集。公开 API 由运行时绑定，US 不再用编译时的前置模块标识或精确版本号拒绝兼容更新。编译时两份引用仍取自同一套 SDK。

**怎样判断前置能力不足？** 先用公开合同判断能否组合出所需交互。自定义包装能实现的功能不算自由度受限。若必须重做整套窗口管理，再单列重复实现的代价。模态设置阻止点击穿透到选项是游戏边界，不是 US 要绕过的限制。

在带适配器的开发版中，未启用前置或按住 Shift 时直接使用原版页。前置来源冲突、缺少所需 API 或宿主不可用时，[窗口所有者](../../../Source/UniversalSqueaker.RimWorld.Entry/SettingsWindowOwner.cs)记录固定原因，在原版页提示检查 Icespar。挂载失败或 US 捕获页面故障时也由原版页接续同一会话，不重放命令。

[开窗参数](../../../Source/UniversalSqueaker.UI.Icespar/SettingsPage.cs)按包名和 `settings` 窗口键启用 `Persist`。标题栏、移动、缩放和位置恢复归 Icespar。底栏左端的“重置窗口”和按住 Ctrl 开窗都通过同一 `ResetBounds` 复位，不修改声音设置。按住 Shift 仍走原版入口。

“拖动时显示整个窗口”是独立的玩家偏好。下次开窗按它设置 `LiveMove`。`moveWholeWindow` 缺省为关，使用外框预览。与入口开关相同，它经过保存队列与放弃恢复，不发布声音策略。重置所有玩家设置会还原它，单独重置窗口不会。

Icespar 页用 `mode="blur"` 接收切焦或确认键提交的原文。先核对源、行、写口与版本，按操作号读回原文，再由原对象的数字编辑器校验。只有被拒或需要核对时才在原位保留“应用”。搜索仍用 `live`。[原版页的数字编辑](../../../Source/UniversalSqueaker.RimWorld.Entry/NativeSettingsPage.Playback.cs)使用游戏输入框。普通数字在点别处或确认时按原地址提交，组合输入不作为确认；Esc 取消。衰减起点和最大距离分框显示，草稿保留整对数值以便校验和接续。[恢复界面](../../../Source/UniversalSqueaker.RimWorld.Entry/SettingsWindow.cs)要求显式决定，不能因再次失焦重试已拒绝的写入。

### 当前状态与历史判定

[原生页](../../../Source/UniversalSqueaker.RimWorld.Entry/NativeSettingsPage.Recent.cs)和 [Icespar 页](../../../Source/UniversalSqueaker.UI.Icespar/SettingsModel.Output.cs)共用[判定文案](../../../Source/UniversalSqueaker.UI/DecisionText.cs)。先看当前设置是否待应用、只读、已关闭或总音量为零，再看事件或状态发生时的游戏刻。暂停时多次点击可以在同一刻。最近一次派发只说明当时请求了播放。无可分配包时，支持的种族仍可用官方回退表。搜索无结果单独提示。

原版页独立保存记录查询和分配筛选。按名称、定义、完整实例编号或动作标识查找，先按条件筛选，再显示至多 100 个实例。展开详情可在最近事件和后续状态之间切换。主动查找声音包才跳回分配列表，使用对象的定义名，不实际分配。

[历史详情](../../../Source/UniversalSqueaker.Kernel/NativeDiagnostics.cs)保留请求对象，从实际播放请求读取供音域、层、包键、条目键和声音。具体异种可以用种族层的常规音，最终表可以没有包键。间隔和音量来源取自该次动作结算使用的有效配置。没有请求时不补猜声音，浏览不会重选、抽样或修改冷却。

两套界面的最近判定共用[实例查询](../../../Source/UniversalSqueaker.Kernel/NativeDiagnostics.cs)。先按显示名、当前称呼、实例编号或判定中的动作、声音等内容筛选，完整编号精确命中时排在首位，其余按最近判定顺序返回，最多显示 100 个实例。名字规则另列。搜索忽略大小写，同名分配仍要求称呼完全一致。原版窗口的记录搜索和声音包搜索各自保留，清除记录搜索不改声音包筛选。

### 本局角色配音

`6e14d1c` 保留 [P1 和首发范围](../../openspec/changes/us08-embedded-framework/authoring-review.md#首发边界)。后续开发版从角色的最近记录展开[本局分配](../../../Source/UniversalSqueaker.UI/SessionChoices.cs)，仅供已观察到的 Pawn 使用。按当前有效种族和异种选择一个已有的种族包或该异种包，范围内所有动作共用。两套界面都在角色行标出当前选择，历史详情仍显示当时的分配和实际供音。

- [当前称呼](../../../Source/UniversalSqueaker.Kernel/SessionVoices.cs)取有效的 `Pawn.Name.ToStringShort`，按序数精确匹配。目标 1.7 程序集中 `NameTriple` 读取 `Nick`，`NameSingle` 读取其名字。无称呼时只给本人选择。名字变化后，旧规则仍适用于其他同名者，可以单独移除。
- 个人选择按 Pawn 对象弱引用持有。同一对象离图重返仍有效，重召、复制或编号复用不会继承。换人、改名或分配发生变化后，旧的编辑请求须刷新。退局随 [Game 寿命](../../../Source/UniversalSqueaker.Kernel/NativeSessionEnd.cs)释放。本局操作不进保存队列、存档或宿主偏好。
- 个人选择优先于同名选择，未选择才沿用普通分配。明确不用包时没有包供音，键不可用时保留该选择。两者都按原模式处理缺声。原版模式和关闭模式仍然不取包音。
- 每次机会只捕获一次选择。[响应和复核](../../../Source/UniversalSqueaker/Core/Responses/ResponseSession.cs)把同一筛选条件交给原选择器。只在回退或混音模式下为受影响的持续音提前安排复核。同名规则只涉及当前种族和有效异种都相同、称呼匹配且没有个人选择的角色。切换个人选择和同名选择后仍用同一包时，无需提前复核。改名在后续机会或正常复核时读取。复核只检查原来源，不补播。动作资格、音量来源和冷却仍归原有路径。

### 从判定回查当前动作

这项回查仅在开发版提供。在最近判定里展开「查看当前动作设置」。[回查](../../../Source/UniversalSqueaker.Kernel/SettingsSession.Behavior.cs)使用记录中的对象类型、定义、异种和动作 ID。供音包可以来自较宽的种族层。只有调音的异种也能按[运行时使用的域](../../../Source/UniversalSqueaker/Game/GameRuntime.cs)读取，回查自身不增加可编辑目标。原有调音的恢复入口仍由分配列表提供。设置待采用、原对象或动作不可用时保留历史，不自动改查父级。

[当前生效值](../../../Source/UniversalSqueaker.UI/DecisionText.cs)来自设置页与响应共用的[配置合并](../../../Source/UniversalSqueaker/Core/Configuration/BehaviorConfiguration.cs)。管理页在合并时按字段记录实际采用的作者或玩家动作，从该动作沿已验证的 `baseAction` 路径显示到当前动作。后续覆盖会替换先前的来源。相同数值、显式关闭和零倍率都保留实际来源。历史判定保留当时的证据，当前值不能证明过去使用了同一套设置。

未被覆盖的间隔和说话开关也能沿[声明时实际继承的字段](../../../Source/UniversalSqueaker/Core/Responses/ResponseDecision.cs)查到来源。例如[受伤选中动作](../../examples/IdentitySelect.xml)未绑定行为来源且没有玩家覆盖时，秒间隔来自 `us.core/Select`。子动作明写值就停止查找该项默认值，哪怕与父项相等。间隔不跨不兼容的时钟。作者来源和玩家覆盖仍按各自可继承的字段合并。

年龄和心情开关既可写成属性，也可用 `response` 指定。输入和快照保留原写法。[实际合并](../../../Source/UniversalSqueaker/Core/Configuration/BehaviorSources.cs)把 `us.core/Age` 和 `us.core/Mood` 分别写入 `ageEnabled` 和 `moodEnabled`，来源跟随最后写入该字段的层。没有设置时，[调制](../../../Source/UniversalSqueaker/Core/Responses/ResponseModulation.cs)默认不启用这两项，[选中附加条件](../../../Source/UniversalSqueaker/Core/Responses/SelectConditions.cs)也不追加未指定的要求。动作自身声明的条件仍然有效。

回查就地展开，显示角色种族、异种或其他定义的适用范围。若上次选中之后还有状态判定，两个界面都可在「最近事件」和「最近状态」之间切换。回查跟随当前展开的判定。原有搜索、游戏选择、编辑目标和待保存内容保持原样，不抽签、不试播、不写设置。调音仍走原有动作编辑器。

### 拆分版诊断接入检查

**两个设置界面已有共用的判定摘要。完整追踪还缺单实例录制和读取通路。** 按 [0.7 诊断分工](../../openspec/changes/us06-unified-subject-and-embedded/design.md#同一次响应两个诊断问题)核对了 RW 1.7 拆分版基线 `a8b038a` 和设置候选 `ac0a09e` 的源码。既有[选中与派发记录](kernel-evolution.md)不覆盖新追踪。[下一阶段任务](../../../TODO.md#player-troubleshooting-and-instance-tracing)另列。

#### 设置页现在能解释什么

- **现在的配置。** [设置查询](../../../Source/UniversalSqueaker.Authoring/SettingsSurface.cs)的 `Read()` 给出输出、分配和发布状态，[Behavior(target)](../../../Source/UniversalSqueaker.Kernel/SettingsSession.Behavior.cs)解释动作与字段来源。它们按配置域查询，不需要这个实例先响一次。配置待发布、包存在、包里有可绑定声音，都不能证明刚才的动作实际用了它。
- **最近的结果。** [Tick](../../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs) 调用原会话的 `Respond`，返回后由 [RecordOutcome](../../../Source/UniversalSqueaker.Kernel/NativeDiagnostics.cs) 在日志判断前保留最近事件。`Instances(query)` 只列本局已有评估的会话，按最近评估排序，最多返回 100 个匹配实例。用 `LastEvent` 区别于可能已被状态检查更新的 `Latest`。剩余冷却是判定后的值，声音字段是当次请求，不是混音结果。
- **谁在读。** [原版页](../../../Source/UniversalSqueaker.RimWorld.Entry/NativeSettingsPage.Recent.cs)优先显示最近事件，能切换到后续状态、展开详情、按定义名找包。异种记录保留种族和异种标识，搜索用种族定义名，以便同时找到两级的包；不替玩家选择。[Icespar 页](../../../Source/UniversalSqueaker.UI.Icespar/SettingsModel.Output.cs)可分别打开事件和后续状态。两页共用[原因与详情](../../../Source/UniversalSqueaker.UI/DecisionText.cs)。浏览不选中对象、不创建响应会话、不抽音、不占用机会。

#### 下一阶段需要补什么

| 断点 | 源码观察 | 接入要求 |
| --- | --- | --- |
| 进入决定之前 | [Selected / NotifyObject](../../../Source/UniversalSqueaker.Kernel/NativeSubjects.cs) 和 [TryObservedEvent](../../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs) 可能在 `Tick` 前返回，例如对象未准入、没有消费者或选中物品时 US 已关闭。此时旧事件可能仍在。 | 在实际拒绝处保留有界的入口摘要，标明实例、动作、时点和已知原因。与已结算事件分列，不创建会话凑记录。没有收到事实时不能推断被拒，也不能把上一次成功当成本次结果。 |
| 追踪哪个实例 | [FindNativeSession](../../../Source/UniversalSqueaker.Kernel/NativeSubjects.cs) 在本局按编号空间和编号查找并核对象引用。设置行只有显示身份和配置目标，`Instances` 也不覆盖尚未评估的对象。 | 由 Kernel 在主线程核对原生实例和本局身份，允许查看或开始录制合法但尚未评估的对象。跨窗只传可复核的目标，不持有设置会话，不按名称、行号或旧编号接管新对象。 |
| 过程证据 | [CaptureDiagnosticEvidence](../../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs) 已区分决定、当前槽和最近维护，但 `DiagnosticEvidence(Pawn)` 不是通用实例读口。字段来源、抽取和缺失事实的详细投影受 [WantsDetails](../../../Source/UniversalSqueaker.Kernel/NativeDiagnostics.cs) 的日志模式和额度限制。[DecisionOutcome](../../../Source/UniversalSqueaker/Core/Responses/ResponseDecision.cs) 的最终原因不能还原每个候选的取舍。 | 单目标录制需求与日志输出资格分开。沿原分支采集实际检查、短路和用过的值，按本次机会关联，保留交互操作与单调秒或模拟 tick，不仅按 tick 合并。结算时冻结，不解析日志、不重跑作者回调或随机数。 |
| 历史和维护 | [拆分 Kernel](../../../Source/UniversalSqueaker.Kernel/UniversalSqueaker.Kernel.csproj) 编入 `SqueakResponseEvidence`，未带入旧 Overlay；持续音复核和停止的 `RecordMaintenance` 回调在拆分构建中被排除。日志限流的 64 次尝试不是 64 条录制历史。 | 由 Kernel 持有独立录制会话，分别保存已结算历史与最近维护。维护不改历史。补齐停止、对象失效、上下文退出和游戏重建时的释放，以及按同一修订读取和复制的通路。 |

**结果判读。** `NoBoundAudio` 表示未选到可用声音，没有派发回执；`NotRequested` 不是后端拒绝。收到回执才分已派发、已在播放、已拒绝、结果不确定。先查[输出和结算](#三种机会同一结算点)，不要把原版选中音当成 US 已发声的证据。

**下一阶段先接同一实例的两次操作。** 例如第一次选中物品成功派发，第二次在交互冷却内被拦下。两种界面应指向同一次被拦的操作；设置页能解释原因，追踪页还能对照前一次选择的供音。之后改变配置不能改写任一次决定。先核对这条链，再接复杂的持续音与报告展示。

**录制与反馈的边界。** 沿用[既有诊断约束](../../openspec/specs/diagnostics/spec.md)中适用的观察和隐私规则。保留单目标最近 64 条已结算记录，明确标出覆盖、缺失、读取失败和截断。停止或关闭追踪主窗释放录制持有的原生引用，同局只保留脱离游戏对象的记录；目标失效或离开适用场景时说明停止原因。切换视角不等于对象销毁。换局或回主菜单清空，不写存档。仅在用户要求时按白名单复制，限制为 64 KiB UTF-8，不含自定义姓名、私有路径、原始日志或整份配置。复制失败保留记录，不影响声音和业务状态。

### 关窗前还有哪些修改

**先看输入，再看保存队列。** 即使 `HasPendingEdits` 为假，[数字编辑器](../../../Source/UniversalSqueaker.UI/NumberEditor.cs)仍可能持有未提交的字段。Esc 先退出确认框。关窗不能代替移除、重置或放弃的确认。搜索词只影响浏览。

- **普通编辑**：换字段、切页或关窗时先提交合法输入。Esc 只取消当前字段，不校验、不保存，也不放弃之前写盘失败的设置。
- **字段被拒、发生冲突或输入待核对**：修改文本可以消除错误提示，但不会退出核对。即使改回原值，Esc、切页和关窗也不能提交或丢弃这一项。玩家须点“应用”或明确取消本次输入。[草稿](../../../Source/UniversalSqueaker.RimWorld.Entry/SettingsSurface.Page.cs)连同原命令地址和这个状态一起交接。[实机对照](kernel-evolution.md#esc-取消的是哪一步)按版本区分关窗结果。
- **窗口中断**：托管页交出未提交的改动、原版窗口意外退出或原窗口栈已被替换时，`NumberEditor.Recover` 让有改动或已待核对的字段进入同一核对状态，保留文本、原地址和错误。未改动且不待核对的字段不进入恢复页。原版恢复页、Esc 和关窗都看草稿上的 `RequiresDecision`。

Icespar 0.3 的[关窗回调](../../../Source/UniversalSqueaker.UI.Icespar/SettingsPage.cs)可以否决或延后请求。延后时停止接收命令，下一帧[核对句柄里的编辑](../../../Source/UniversalSqueaker.UI.Icespar/SettingsModel.Editor.cs)与业务草稿。不能确认的文本先留给玩家核对。字段提交后，`SettingsSession.PrepareClose` 只处理本窗口的未提交决定。写入失败留窗，允许重试或明确放弃。后台重试已经写完时不再提供放弃。`CloseCancelled` 恢复操作，收到同一窗口的 `Closed` 才退出。

按住 Shift 打开时跳过可选适配器。若已有托管窗，[窗口所有者](../../../Source/UniversalSqueaker.RimWorld.Entry/SettingsWindowOwner.cs)等它退出，在原窗口栈上把会话和尚待纠正的草稿交给原版页。句柄明确报告 `ContentFailure.Update` 或 `Draw` 时也先关原窗再恢复。排队不等于退出，缺少呈现回执也不等于故障。转场或失主时不在新场景弹窗。

**失效后谁回收？** 正常关窗时，[远景资源](../../../Source/UniversalSqueaker.UI.Icespar/Horizon.cs)可能仍在使用，保留帧回调，最后一个引用释放后再回收图像。宿主忙碌时仍可能先收到 `Closed`。若原因为 `OwnerLost` 或 `ClientDisposed`，不能再等已失效客户端的下一帧；解除订阅和客户端引用，保留资源原有的安全释放条件。`ContextChanged` 本身不表示客户端失效。选项入口借用的麦克风贴图若已卸载，下次绘制时重新取用。

[麦克风原稿](../../../Source/UniversalSqueaker.RimWorld.Entry/USMicrophone.svg)按原版选项的 20 × 20 格绘制。入口直接使用同尺寸的 `USMicrophone`，标题与空状态取 `USMicrophoneLarge`，避免缩放把细黑线冲淡。

[界面契约](../../../Source/UniversalSqueaker.Authoring/SettingsSurface.cs)是内部接口。两套界面向 [SettingsSession](../../../Source/UniversalSqueaker.Kernel/SettingsSession.cs)发命令、读不可变投影。设置代次决定勾选状态。已准入的条目可以没有声音；两页都根据实际绑定的声音列表标注空包，启动时不提示玩家去分配只有空包的对象。实际响应使用已发布的配置。两者不一致时标明等待应用。[SettingsJournal](../../../Source/UniversalSqueaker.Kernel/SettingsJournal.cs)保留窗口与外部命令各自的未提交修改。普通音量和选包可窄写；带过外部修改的文件不能再用旧内存整份覆盖。行为来源先提交后采用；VF1 是独立事务。

### 改了设置，下一次读什么

**从原生设置升级。** Verse 用基类写入时，可能在 `SettingsBlock/ModSettings` 上标明 `Class="UniversalSqueaker.GameSettings"`。拆分版也能读取不带该属性的 v1 文档。[整份保存](../../../Source/UniversalSqueaker/Game/GameSettingsPersistence.cs)在暂存前[核对原文档](../../../Source/UniversalSqueaker/Settings/UsConfigFormat.cs)，只认可这个位置和类型，写后再核对标记有无及其值。未知类型或额外属性仍会阻止整份替换。只改音量或分配时，局部合并保留原外层，不能用这条路径证明整份保存成功。

**区分保存与开窗失败。** [保存诊断](../../../Source/UniversalSqueaker/Logging/SqueakLogProtocol.cs)先分开已知的异常类型和消息，再对消息做路径脱敏。开窗诊断区分适配器解析、宿主不可用和其他打开失败；宿主不可用本身不能说明当时处于哪张地图。

| 入口与条款 | 实际写入或发布 | 最后查哪一跳 |
| --- | --- | --- |
| [GAME-02](../../openspec/specs/game-facts/spec.md) 准入与准确域 | [AudioInputBuilder.AddPack](../../../Source/UniversalSqueaker/Core/Definitions/AudioInputBuilder.cs) 分开产出有效声明 `Packs` 和声音 `Entries`。目录启动用 `RefreshWithAdmissions`，保留按名反射（`8509779:tools/UniversalSqueakerDefinitionDirectoryTests/Program.cs`）的单参数 `Refresh`。条目全关的有效声明仍可使 Race 准入。 | `VoicePackCompAttach.Apply` 取声明与最终表种族并集，保留作者 comp。浏览不授资格。[GameRuntimeView.ResolveContext](../../../Source/UniversalSqueaker/Game/GameRuntime.cs) 还要 Biotech、无歧义的同一 Xenotype 对象、本 Race 的准确配置／音频／来源域。 |
| [PUB-01／05](../../openspec/specs/configuration-publication/spec.md) 普通选包 | 拆分版从 [SettingsSession.Assign](../../../Source/UniversalSqueaker.Kernel/SettingsSession.cs) 进入 [SetVoicePackSelection 或 SetObjectSelection](../../../Source/UniversalSqueaker/Settings/GameSettings.cs)，先 `QueuePersistence`，再由 [PublishQueuedSettings](../../../Source/UniversalSqueaker/Game/GameSettingsPersistence.cs) 发布配置。单体先经 `NotifyDiscreteResolverRuntimeChanged` 发布，再排队。 | 两条路径都由 `GameRuntime.PublishConfiguration` 更新快照。下次选择按新配置过滤，不重建音频目录。[Root.Update 维护](../../../Source/UniversalSqueaker/Game/GameSettingsMaintenance.cs)处理发布修复和写盘，按 0.35 真实秒合并，关闭可重试一次。 |
| [PUB-02／03](../../openspec/specs/configuration-publication/spec.md) 来源或整行原子提交 | 单体从 SqueakerMod.TryCommit…（`8509779:Source/UniversalSqueaker/UniversalSqueaker.cs`） 进入。拆分版作者用 [SqueakerBehaviorOverrides](../../../Source/UniversalSqueaker.Authoring/SqueakerBehaviorOverrides.cs) 改整行：`QueueOverride` 排队，`CommitOverride` 要求当场写入。 | [GameSettingsPersistence](../../../Source/UniversalSqueaker/Game/GameSettingsPersistence.cs) 交给 `SettingsSaveOwner.CommitAtomic` 提交。Scribe 读暂存行，成功后保留写入期间的新编辑。发布失败只修发布；`TryReplaceBehaviorOverride` 的回调接受也不等于已经落盘。 |
| [FA1–5](../../openspec/specs/fallback-adoption/spec.md) 改最终回退 | [Store](../../../Source/UniversalSqueaker/Fallback/SqueakFallbackProfileStore.cs) 保存／恢复／删除独立文件成功 → `PublishCommitted` → 启动时绑定的 [PublishFallbackAudio](../../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs)。 | 已准入者看原会话下次合法选音用的新 `AudioCatalog`。发布抛错可见 `WrittenRuntimeNotAdopted`，保留旧音频引用，不重写文件。新增仅靠表准入的 Race 要完整重启。 |

### 持续音为什么还在，或为什么停了

[Maintain](../../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs) 先排除主体或服务不可用的情况。有活跃槽时，配置或音频引用改变、强制复核或复核到期才进入 [ResponseSession.Review](../../../Source/UniversalSqueaker/Core/Responses/ResponseSession.cs)。失去授权时由 [SustainedPlayback.Stop](../../../Source/UniversalSqueaker/Core/Responses/SustainedPlayback.cs) 先解除持有再结束。诊断要分开读最近决定、当前槽及最近维护，不能用旧派发记录断定还在播放。

**谁结束会话？** [实际离图](open-issues.md#despawn-被取消时的会话寿命)或销毁走 `ReleasePawn`，卸载地图走 [ReleaseMap](../../../Source/UniversalSqueaker/Patches/Patch_Map_Deinit_PeriodicPopulation.cs)。切换游戏看 `ResetSession`／`WorldReady`。工作线程提交请求，主线程的 [ApplyPendingMainThreadLifecycle](../../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs) 取走并处理。只读观察不创建会话，也不代替主线程处理请求。

### 拆分时别丢掉的内核修复

`bbce3ad` 随 #1 合入。这些修复保护的是原调用者能看到的结果。对照[拆分候选](kernel-evolution.md)时，从可能退回旧行为的地方查起：

| 原问题 | 接手时看什么 |
| --- | --- |
| F-01 保存期间又有人改了设置 | [整行替换](../../../Source/UniversalSqueaker/Settings/GameSettings.BehaviorSources.cs)只让序列化器读暂存行。失败不回滚玩家在回调期间的新编辑；成功按实际写出的行合并，不再读调用者手里的可变参数。 |
| F-02 诊断出错，业务也跟着中断 | [通知入口](../../../Source/UniversalSqueaker/Runtime/CompSqueaker.Notifications.cs)隔离诊断开关和文本准备。只保护观察代码，不吞掉真实业务错误。 |
| F-03 所有声音条目都关闭，合法声音包从目录消失 | 按上表分别看声明和声音条目。保留旧的单参数 `Refresh`，否则按方法名查找的调用者会遇到同名歧义。 |
| F-04 还没调用播放就记成可能已播 | [输出准备](../../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs)失败应释放标记，返回 `Rejected`，不消耗一次派发的冷却。 |
| F-05、F-07 发布失败，重试却不生效 | 原子写入后只修发布；[彩蛋开关](../../../Source/UniversalSqueaker/Settings/GameSettings.cs)先发布再排队，失败恢复原值，允许玩家用同一值重试。 |
| F-06 在不合适的线程或时机释放 | 取消离图时，摄食关系、成员资格和响应会话都应保留；真的离图时，喂食者和受喂者都要处理。 |

### 关联入口

| 能力／连接 | 调用路径 | 寿命／证据边 |
| --- | --- | --- |
| 旧配置默认值 CORE-05／CFG-02 | `ResponseSession.Respond` 和 `Review` 均经 `ResolveAction` 读取同一域的配置 | 旧 Pawn 默认值不扩到其他 Thing。旧 NonPawn 不启用 Pawn 专属的 Talking 门，显式非法字段仍被拒绝。未指定 family 的旧公开重载保留原 Pawn 语义。 |
| 旧绑定恢复 CFG-06 | UsKernelSettingsSource.Voices安全读 → 选定域继承／同ID重绑 → 原子owner | 159f651修复已技术关闭P1；精确旧快照／同ID重绑／另拒绝域／原生点击仍有原证据缺口 |
| 界面 UI | SettingsWindowOwner → UsKernelSettingsHost的真实manifest／binding → UsKernelSettingsSource → 上述业务入口 | 每窗一host；颜色、帮助、页面state不成为设置权威 |
| 诊断 DIAG | owner已保存结果 → 内存RecordOutcome／详细出口 → UI与原生日志 | 具名事件／取证→安全门面→唯一sink；先内存记录，日志普通失败不改业务，见下文 |
| 普通稳定相位（已采用） | 原生世界就绪回调 → adapter供seed／稳定ID／独立目标倍率 → StatePhaseInput／ResponseFrame → 原ResponseSession／DecisionState | 普通CreateOrdinary实际安装us.state-phase/1；Kernel按POL-03算归一化窗口并保存H抬期输入。零seed有效，未ready为null，跨Game清理；无seed旧CLR入口保持 |

具体原版方法／参数／事实与Unknown见[facts](facts.md)；Core完整原版工作清单在[GAMEWORK附录](../../openspec/specs/game-work/spec.md)。逐源码删除／替代映射继续保留[refactor-removals.csv](../../refactor-removals.csv)，它不是现行规则清单。

## 单体对照：持续授权与设置发布恢复

以下是 0.6 维护线的实现与验证范围。拆分版的[配置采用](#改了设置下一次读什么)和[持续音复核](#持续音为什么还在或为什么停了)按各自的调用入口核对。

RESP-08的Audio身份变化现经`PublishFallbackAudio → PawnResponseAdapter.Maintain → ResponseSession.Review → AudioCatalog／SqueakPoolRegistry.Authorizes`到达原持续槽。adapter比较配置和Audio对象引用，不比局部revision；目录定义由该adapter的只读catalog持有。有效Sustainer建立时，槽仅增加保存原中性AudioCandidate，结束或自然失活后释放该引用。

复核的是原请求域、供音域／层、包、entry及AudioId的当前供给，不重新执行selector。删除／改写该最终表映射、撤回原entry／包、当前域／年龄／彩蛋／选包／模式或playability使原供给不再合法时，以`CurrentAudioAuthorizationUnavailable`走原Stop。其他域或映射变化、权重／局部调制变化、出现另一候选或更早来源层，不单独切断仍合法的原供给；局部请求参数保持，当前G继续沿自有Sample更新。这采用AUDIO-01／04的准确来源、OUT-07的同槽不重选和OUT-08的“未中选不是依据失效”；FA2仍只在后续合法机会选新音。OneShot无槽、不裁尾，owner／W／root／冷却与截止均不重置。

K2的`GameSettingsPersistence.Tick`与显式`Flush`各只进入一次`RepairPublication`，随后共用不递归修发布的`FlushPhysical`。后续维护、显式Retry或关闭仍可修复pending；保存owner的requested／persisted／failed generation、关闭一次物理重试及写中较新编辑不变。物理已提交但发布失败仍可为Saved且PublicationPending；修发布不重写已成功文件。

D1现由`GameBootstrap`在主线程启动完成后把原persistence交给`GameSettingsMaintenance.Start`。唯一Harmony接缝为1.6 `Verse.Root.Update` postfix；Entry／Play的base.Update使暂停和无地图仍有服务机会。仅就绪、主线程、非destroyed root、长事件／Scribe空闲时运行；同Unity frame重复回调合并一次，真实秒仍由原owner判断，不以帧号计防抖。Start同owner幂等，不订阅窗口／地图事件；scene／窗口退出不注销Mod服务，进程退出自然释放。设置主窗和备用壳不再Tick，显式WriteSettings／Retry／关闭Flush及旧内部显式维护入口保留。准确1.6.4871引用元数据确认Root.Update和protected destroyed字段；1.6.4850方法体核Entry／Play的base调用，目标编译与真实1.6现场验证分列。

现有 Core、OneShot 和 AudioBinding through 入口能检查保存与持续配置复核，不覆盖单独更换 Audio 引用、撤回供给或同一 tick 的发布次数。原 FL 0.8 单体的[工作台、诊断标记和实机缺口](../monolith-ui-zh.md)与后续 FL 0.9 单体及 0.7 可选适配器分别判断。

## 保留名称的不同含义
ActionPlan是不可变动作输入，不是会话／请求／成立证明。BehaviorValues是稀疏贡献，EffectiveBehavior是fold结果与归因，BehaviorConfiguration是配置修订，RuntimeView是三个引用。PlaybackRequest与Receipt分别是输出申请与四结果。XML sound／sounds是SoundDef引用，EntryKey保条目身份，AudioId保真实资源身份。UsBehaviorPresetDef是玩家显式复制模板，不是绑定作者来源。

通知原Notify已为TryProcess；Mod Change／Override现为TryCommit…，GameSettings普通行现为TryReplace…。Help目录使用Ref／TitleKey／OverviewKey／LabelKey／TextKey；HelpPanelDisplay才含TitleText／LabelText／BodyText。旧 FL 0.8 界面用 HelpRef／CurrentHelpRef／CurrentHelpSource／PublishHelp／HelpGracePasses／BeginHelpPass／ActiveTabBind与*Bind，详见[固定消费者指南](../../fl08-consumer-migration-zh.md)。

2026-10-31对象与动作修复保原CLR入口：DefinitionCatalog在XML／C#成功声明时登记通知ActionId→FactId，并跨定义修订保留；原字符串TryProcess仅消费真实声明，不拿HasAction或C#私有字典代替。已声明通知不再根key过滤，独立根、子合同和嵌套混合显式事实消费者参与同owner择一。状态Stop在已有选约时与四回执结算使用同一CheckShared；选约前失败保既有共享下界。

普通相位仅由Kernel计算并排程：首次、成功、未请求／资格／概率／无音重试、四回执及真正提高H且超过旧机会后的抬期均只向后对齐。每个新排程保存其窗口与主体pattern，后到H不采新速度、不追加W；首次H抬期用初次采样倍率的短重试预算，不能复用600。adapter另供独立TargetSpeedFactor，原StateRhythmFactor→StateWaitFactor→W计算仍只乘一次速度。已采用预算与单位以POL-02/03为准，固定uint32混合和精确归一化映射以RESP-07为准；新输入晚就绪只影响后续排程，Stop只管资源。原四窗口显式构造和旧无seed入口均保留。

AudioBinding 的 RuntimeDoubles 默认没有世界种子。原通过结果覆盖旧的未就绪路径，不证明真实 seed 输入、归一化窗口或最终听感。按[构建指南](../../build-and-debug.md)区分旧版编译依赖和当前目标；配对原件索引见 `git show 29a06fc:docs/development/specification/implementation.md`。

## 当前日志协议与读取方

- 生产原生出口只有`Logging/SqueakLogProtocol.cs`的`SqueakLogSink.Emit`。`SqueakLog`保护各具名入口的模式判断、详细取数／格式化和sink；普通managed异常在此止步，不递归报告同一失败sink，不宽catch业务函数。
- 当前响应唯一行：`usdiag fmt=3 evt=kernel.response`，在原owner结算后从已捕获事实输出。固定身份字段为`build/build_id/subject/requested_action/action`；机会字段为`opportunity/event_fact/operation/tick/monotonic_seconds`。模拟机会不伪造交互root／秒。
- 四结果字段`receipt/receipt_reason/reason`分别是实际输出回执／输出原因／决策原因；没有输出申请时`receipt=NotRequested`。`confirmed_tick/shared_until_tick/action_until_tick/interaction_until_seconds/next_state_tick/simulation_attempt_tick`保原时钟单位，未设置的可选值省略，交互无截止时原`-Infinity`哨兵不改为零。
- `role/domain/child/source_domain/tier/pack/entry/audio/configuration/active/end_reason`保本次主体域、真实供给与owner槽事实。`details`为百分号编码的原诊断文本，含有效参数／字段来源、门、观测证据、随机记录和缺事实；关闭详细时不读取或构造。回应 trace 现每 Comp 每 60 真实秒最多尝试 64 条，末条标 `rate_limited_until_window_renewal`，携 `rate_window_until_seconds`；新窗首个真实结果带 `previous_window_suppressed`，不回放略过行。详细无效期间发生回应仍重开该 Comp 的下次预算。内存 RecordOutcome／目标 ring 在可选日志之前执行。
- 诊断 UI 读同一 owner 的 typed `CaptureDiagnosticEvidence`／Observation 与 Comp 内存 snapshot，不解析日志或全文 DiagnosticText、不重采健康事实或维护 population。旧 DiagnosticText 入口保留，首次 Respond 前准确报 NotEvaluated，不把 null 送入业务字典。仓库没有旧裸 `usdiag response`／OneShot 机器 parser，不建双解析器。fmt=1／2 保未改义字段；`fallback.profile.store_failed` 为 Daily warning，带 target、六具名 store stage、异常类型和清洗原因；未知 payload 只给文件名，不输出 Config 目录，旧两参数入口仍合法。

## 玩家诊断的真实采用链

> 以下为 0.6 单体与 FL 的路径。0.7 拆分版的查询、录制和反馈能力见[拆分版诊断接入检查](#拆分版诊断接入检查)。

设置诊断 Section 的 `open-response-diagnostics` → native source facade → 原 Overlay.BeginSession／主窗；普通 Release／Dev 均可，不开详细日志。设置窗仍按原合同暂停／持有草稿，玩家正常关闭后留诊断条。旧 Debug Action、IUsDiagnosticsSource、Create/CreateMain/CreateDetail 和旧 row/detail 构造入口保留；新控制是可选 IUsDiagnosticsCaptureSource，不强加给旧 source。

原 PawnResponseAdapter.Respond 正常完成 → 保存 HasEvaluation／ObservationSequence → Comp.RecordOutcome → Overlay.RecordSettled 单目标最近 64 条 ring → 可选安全日志；Snapshot 只读已保存字段，读失败保 last-good／时间／类型／次数并标 stale。没有 owner 时不创建，尚未首次评估与空动作的真实 NoRequest 分开。当前 native factory 报已保存结果／历史截止，不把 ActiveAction 或旧 16 行纯投影 fixture 当作当前全部发声资格。

Overlay 独占一个录制 slot；选中／镜头不改录制目标，满额覆盖并计数。停止／主窗关闭释放 native 目标，保当前 Game 的 detached 数据；换图标原 map，新 Game／载入／退出清除。复制只格式化该修订白名单 `usdiag-feedback/1`，上限 64 KiB，保实际载入 US／FL version／MVID 与缺失／限流，不导出 DiagnosticText 原文、姓名、配置或日志。原几何报告与 32 Host-pass 成本样本独立。

Game 构造／加载只向诊断标记 pending，由原 Root 主线程 guard 关闭窗口并清数据；不从可能的加载边直接调用 native 窗口栈。实际 despawn／destroy 同步通知目标失效，关闭还清 scratch／lastChangedEntry 的 native 引用。

显式 clipboard 平台输出集中于 `SqueakDiagnosticsClipboard.Write` 唯一 setter。PM／CO 在本轮 DIAG-07 采用中裁定其不是页面 renderer；边界审计仍计 `GUIUtility`，单列并核该完整单成员接缝，不加文件／目录白名单、不许 getter 或其他 GUI/input/paint。后续采用公共 clipboard 接缝或复制功能退休时回收此分类；不是旧门禁原已允许或用户逐行批准。

US06维护后的技术字段以`observation_scope=LatestDecision;CurrentSlot;LatestMaintenance`分层。`SqueakResponseEvidence.Observation → CompSqueaker.GetDiagnosticSnapshot.Response`保持原读取时owner.Observe的当前槽／截止，用于ReadyFor、ToneFor、屏幕标记／行／摘要及当前冷却；交互InteractionUntil也保持当前秒截止。RowFingerprint纳入同一ReadyFor位，使维护导致的槽有／无变化即使Sequence不变也能更新collapsed monitor选择。旧无Evidence的快照caller仍可使用，不要求新增扩展。

冻结决定另存`DecisionObservation`，历史事件与“最近决定”门优先消费它；旧调用未供应可选冻结扩展时，门仍可读原Response中已保存的决定Action／tick／receipt，历史行可读其record在结算回调已detached的Observation，不从当前owner回填旧record。`sequence/tick/configuration/decision_audio_snapshot/decision_active/decision_end_reason/decision_*until*/decision_confirmed_tick/decision_next_state_tick`归决定边。原未加decision_前缀的截止仍是当前值，不为冻结历史重定义。`current_active`（无槽为None）、`slot_start_*`归当前槽；`maintenance_*`为最近维护输入／结果，`review_*`才表示实际授权复核采用。AudioSnapshot是原SqueakerRuntime发布者随Audio引用替换递增的进程内编号，不是AudioId或跨进程身份。维护Capture不再改写上次决定的摄入／结果详情。两份typed观察均在证据构造时复制；新读取不回写既有ring对象。

`end_observed_*`记录adapter检测到的最近槽终止，时点是观察边界；`NativeInactiveObserved`不伪造原生结束时间。Core的Stop仅增加观察用EndRevision，原detach-before-End、错误与结算不变。`schedule_*`从原Align保存实际下界、W、相位窗口／pattern及H抬期窗口；basis配置／决定序列在真正新排程时保存，SharedRaise沿旧basis。初始相位可有排程而尚无决定；未采用相位的初始spread尚无W，不能据其next_state_tick虚构一次成功排程。`phase_*`仍表示当前输入／policy可用性，不替代保留的schedule事实。

有adapter时`window_w_details=AdoptedSchedule`或`NotScheduledByDecision`、`sustained_slot_details=CurrentSlotAndLatestMaintenance`；NoOwner公共投影继续两项NotCaptured。原单目标ring仍仅64个同步已结算detached结果。录制中主线程真实复核／槽变化／停止另更新同capture owner的一份`LatestMaintenance;NotDecisionHistory`，包含正常离图释放前的最终维护；不改Sequence或ring计数，不追补历史。未录制或非主线程立即返回，Game构造worker的旧adapter释放不碰UI模型，其capture仍由原pending Game-change主线程路径清除。普通无槽／未到期维护不构造该对象；Text缓存、256字符／16项／4096字符细节和64KiB反馈限制保持。固定FL rc2维护交付及运行层限制见[构建入口](../../build-and-debug.md#us06-kernel-maintenance-candidate)。
- 现行Daily warning/error在人读句中保必要的已捕获action／target／pack／race／sound／reason／count及异常类型／清洗原因；包括SettingsOpenFailed、CatalogRefreshFailed、ResolverRebuildFailed、CompAttachFailed、PackRejected、TargetRejected、DiagnosticsMarkDrawFailed等。已有具名能力／API不可用且没有额外事实的事件保准确阶段，不编造原因。普通Daily info和详细trace不扩大；`HumanSentence`始终在安全Emit内先执行，只有机器详细suffix受有效详细模式控制。稳定ID只去控制字符，保合法packageId:DefName／斜线；自由原因和异常消息用原路径清洗。
- fmt=3必要故障为Daily，含具名`evt`、准确`target/source/race/sound/count/reason`及已清洗异常元数据（存在才输出）。覆盖kernel诊断、Sustained End、作者声明、音频观测／绑定／volume、capability、前置依赖、行为刷新、保存／repair／candidate／format、preset、诊断UI、native entry、overlay、save status、theme、VF1音频发布和canonical采集。原始异常不被日志异常替换。原生观察者的固定缺失目标原因（含冒号和完整方法签名）由内部具名入口保全，once 键与输出使用同一精确原因；公开能力日志入口的自由原因及异常文本仍按原隐私规则清洗。
- `ptrace`保FL原始click-routing字段及忽略pointer坐标的去重；`ltrace`保原布局／geometry／UI.cost字段与Host-pass单位，不称FPS。各session最多512行，末行标exhausted；fmt=3故障once域最多1024不同键，满额行标`once_budget=exhausted_until_reset`。游戏session释放或有效日志模式切换经`SqueakLog.ResetSession`统一重开；无每tick队列或异步bus。
