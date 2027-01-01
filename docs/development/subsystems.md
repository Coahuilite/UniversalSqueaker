# 子系统导航

先按发生故障的产品查入口，再按加载阶段查程序集。这里描述现行 0.8.x 瘦身基线（[现行规格](../specification.md)、[发版待办](../../TODO.md)与 [P1 作者调参记录](specification/p1-authoring.md)）。已发布的旧代基线保留在[标签 v0.8.2](https://github.com/Coahuilite/UniversalSqueaker/tree/v0.8.2)。历史设计审阅见 [P0 规格差异归档](specification/p0-delta.md)及[按版本归档的运行记录](../archive/README.md)。

## 目标交付

同一个官方 Mod 可包含三份 DLL。嵌入作者从框架包取前两份和 SDK 源码，使用自己的产品入口。玩家无需另装一个框架 Mod。

| 文件与装载时机 | 持有的职责 | 项目入口 |
| --- | --- | --- |
| `1.7/Assemblies/UniversalSqueaker.Bootstrap.dll`，原版发现（死层） | 稳定的原生类型和作者签名（原始 XML 交由 Framework 解析）、宿主身份、SHA-256 核对选举与 `Resolve` 绑定 | [Hosting 工程](../../Source/UniversalSqueaker.Hosting/UniversalSqueaker.Hosting.csproj)编入 [Authoring 源码](../../Source/UniversalSqueaker.Authoring/) |
| `1.7/UsFramework/UniversalSqueaker.Framework.dll`，仅装载选中的字节（唯一活层） | Kernel 处理游戏事件、资源、运行域、语法演进和能力。BCL Core 做判定、配置解析和音频选择 | [Kernel 工程](../../Source/UniversalSqueaker.Kernel/UniversalSqueaker.Kernel.csproj)编入可[独立构建的 Core](../../Source/UniversalSqueaker.Core/UniversalSqueaker.Core.csproj) |
| `1.7/Assemblies/UniversalSqueaker.dll`，原版发现 | 官方产品、原生 `ModSettings`（v2 基线）、管理逻辑、原版 UI、官方菜单和调试入口 | [Entry 工程](../../Source/UniversalSqueaker.RimWorld.Entry/UniversalSqueaker.RimWorld.Entry.csproj) |
| 各产品自己的入口 | 静态引用 Bootstrap，将薄 [SDK 源码](../../Source/UniversalSqueaker.SDK/)（~200 行）编进产品，用原版 `ModSettings` 自治或 `DelegateTo` 委托 | [Worker](../examples/EmbeddedHost.cs)及[Companion](../examples/Companion/README.md) |

**可选 UI。** Icespar 适配器在本轮保持离线。原版交付不需要其 DLL、主题和布局。切换视图不影响选举。纯 XML 包也不参与选举，由公共产品接收。

## 当前实现

| 从症状开始 | 首查 | 再查 |
| --- | --- | --- |
| 宿主不可用、换序后结果不同 | [实际挂载与选举](#接入与发现) | [兼容基线](#兼容基线) |
| 只想改节奏、选中条件或录音，却要复制动作 | [作者接入](#作者接入) | [P1 调参与管理设计](specification/p1-authoring.md) · [发版待办](../../TODO.md) |
| 内容不在列表、作者回调没有触发 | [作者接入](#作者接入) | [域与来源](#运行域隔离) |
| 能选包但没有声音、声音重复或关不掉 | [内核服务](#内核服务) | [逐步跟踪判定和回执](specification/implementation.md) |
| 改了设置却未生效、停用一个产品影响另一个 | [管理协议与运行时](#管理协议与运行时) | [官方管理端](#官方管理端)或[独立宿主](../framework-sdk-zh.md) |
| 设置保存、高版本保护或重启读回 | [配置读写边界](#配置读写边界) | [GameSettingsPersistence](../../Source/UniversalSqueaker/Game/GameSettingsPersistence.cs) |
| 旧版升级、备用音或旧设置 | [回退退役](#回退退役) | [迁移与恢复](specification/p0-2.md#迁移方案) |
| 两种交付包不一致、资源进入错误 DLL | [交付与验证](#交付与验证) | [机械门禁](#机械门禁提案) |

## 接入与发现

1. RimWorld 按 `LoadFolders.xml` 挂载目录，扫描 `Assemblies/`、构造 Mod，再读 Def。宿主从自己的构造函数调用 [UsHost.Attach](../../Source/UniversalSqueaker.Hosting/UsHost.cs)。引导器只认真实调用程序集及其唯一活动包。
2. [UsLocatorEntry](../../Source/UniversalSqueaker.Hosting/UsLocatorEntry.cs)接收首个有效调用，检查进程中已加载的公共类型和各活动目录的副本。首调者可以失去自己的接入资格，仍须为其他宿主完成选举。
3. [BootstrapContext](../../Source/UniversalSqueaker.Hosting/BootstrapContext.cs)按活动包核对入口和需求。[FrameworkManifest](../../Source/UniversalSqueaker.Hosting/FrameworkManifest.cs)分别读取需求和候选，校验目标、协议、SHA-256 摘要和 PE 镜像身份（不做离线 PKI 验签）。[FrameworkElection](../../Source/UniversalSqueaker.Hosting/FrameworkElection.cs)只在核验后的镜像内排序。
4. [FrameworkEntry.Bind](../../Source/UniversalSqueaker.Kernel/KernelComposition.cs)建立进程服务。[GameBootstrap](../../Source/UniversalSqueaker/Game/GameBootstrap.cs)安装共享补丁。后续宿主复用绑定，失败时查 `Failure`、拒绝提示及 `usdiag US Bootstrap` 事件。[AboutWindow](../../Source/UniversalSqueaker.RimWorld.Entry/AboutWindow.cs)透明展示实际加载的 Bootstrap、Framework 与管理入口的版本、提供者及 SHA-256。

排查时按阶段读日志。Bootstrap 的 `selected` 和 `admitted` 表示选中的镜像及版本兼容名单，`attached` 表示宿主实际接入，`bound` 表示服务绑定成功。首调者可在绑定前登记，其他宿主可在绑定后才登记。Framework 冻结路由时报告兼容但未接入的宿主，在首次发布和原生重绑后报告各域的 `ready`。查询当前宿主状态用 [UsHostBinding.IsReady](../../Source/UniversalSqueaker.Hosting/UsHost.cs)。

运行期代码通过 [KernelComposition](../../Source/UniversalSqueaker.Kernel/KernelComposition.cs)核对调用者、内容来源与服务阶段。Bootstrap 保留同代原生壳和旧镜像需要的转发入口，负责独立显示接入失败或停服提示。各产品自行处理配置重试和展示。

主菜单切换语言时，[KernelComposition](../../Source/UniversalSqueaker.Kernel/KernelComposition.cs)在原生程序集重载后暂停写权，等音频就绪，由原引导器核对同一安装。[原生资源重绑](../../Source/UniversalSqueaker.Kernel/RuntimeDomain.cs)沿用既有运行域、配置和声明，重新定位目标与声音。官方产品重建显示目录，嵌入宿主沿用各自原生 `ModSettings` 与绑定。查 [主菜单切换语言](../framework-sdk-zh.md#主菜单切换语言)。不要重新选举、重装补丁或重读默认设置。

#### 已分配的声音包没有声音

先看 `audio.binding.rejected` 的 `sound` 和 `detail`。一条拒绝只对应一个声音定义。包仍可分配，当前动作和年龄段却可能没有可播放的录音。排查首次拒绝时应同时检查更早的原生加载错误。

[UsAudioBindings](../../Source/UniversalSqueaker/Runtime/UsAudioBindings.cs) 在启动收尾、开局或读档就绪时复查已请求但未通过检查的原生对象。只有同一对象、同一提供方的完整音频池通过检查，才能恢复绑定。语言重载时允许从原提供方重新取得同名对象。[NativePackInputs](../../Source/UniversalSqueaker.Kernel/NativePackInputs.cs) 从已接纳的声明重建候选，保留既有分配。打开设置时，[OfficialProduct](../../Source/UniversalSqueaker.RimWorld.Entry/Management/OfficialProduct.cs) 读取当前可用状态。实机复核见 [LESSONS](../../LESSONS.md#rimworld-17-runtime-and-native-adapters)。

### 作者接入

先按作者想改的内容查示例。下表对应当前开发候选。

| 想改什么 | 从这里开始 | 查实现 |
| --- | --- | --- |
| 换录音、跨动作复用或调整单条权重 | [在已有动作上做变化](../voice-packs-zh.md#在已有动作上做变化) · [一声两用](../voice-packs-zh.md#同一条录音用于装备和闲置) | [选音与供给](specification/implementation.md#选不到声音先分清准入和供给) |
| 给不同目标设置选中资格、间隔或调制 | [用甲的录音和乙的调音](../voice-packs-zh.md#用甲的录音和乙的调音) · [行为来源示例](../examples/BehaviorSource.xml) | [可用字段](../../Source/UniversalSqueaker/Core/Configuration/BehaviorSourceXml.cs) · [生效值](../../Source/UniversalSqueaker/Core/Configuration/BehaviorConfiguration.cs) |
| 只改目标中某个动作的概率、检查或写入共享冷却 | [安静巡逻](../voice-packs-zh.md#只改动作的概率和共享冷却) · [0.8.6 实机读回](../archive/0.8/evidence.md#p1-目标动作调参) | [作者声明与快照](../../Source/UniversalSqueaker/Core/Configuration/BehaviorSourceXml.cs) · [兼容投影](../../Source/UniversalSqueaker.Kernel/SourceConfiguration.cs) · [机会与重试](../../Source/UniversalSqueaker/Core/Responses/ResponseSession.cs) · [历史判定](../../Source/UniversalSqueaker.Kernel/NativeDiagnostics.cs) |
| 声明独立条件或上报新事件 | [条件与继承](../voice-packs-zh.md#改条件继承和调制) · [完工通知](../voice-packs-zh.md#让工作者在完工时回应) | [动作声明](../../Source/UniversalSqueaker/Core/Definitions/DefinitionCatalog.cs) · [判定与结算](../../Source/UniversalSqueaker/Core/Responses/ResponseDecision.cs) |

再按声明进入游戏的方式定位程序集。

| 路径 | 实际入口与归属 |
| --- | --- |
| XML 包、动作、行为来源 | [NativeShells](../../Source/UniversalSqueaker.Authoring/NativeShells.cs)与[原生声明](../../Source/UniversalSqueaker.Authoring/NativeDeclarations.cs)保持类型身份。[ContractAdapter](../../Source/UniversalSqueaker.Kernel/ContractAdapter.cs)和[域内收集](../../Source/UniversalSqueaker.Kernel/DomainDeclarations.cs)解释声明、保留来源。语法升级由选中版本负责。 |
| 提供者、条件、通知 | [AuthorContracts](../../Source/UniversalSqueaker.Authoring/AuthorContracts.cs)固定跨界类型。作者带实现。获准后在定义收集前登记，运行时按声明者核对 ID、原对象或字符串入口及主体。查[接入示例](../voice-packs-zh.md#从自己的代码报告事件)。 |
| 后续能力 | [UsClient](../../Source/UniversalSqueaker.SDK/UsClient.cs)从本宿主的绑定获取委托。必需能力写进 `min`。示例 Worker 同时使用包级 `defaultVolume` 和只读 `us.audio.packVolume`。已有 Companion 可保留较低下界。 |

## 内核服务

| 责任 | 查源码 | 保持的界线 |
| --- | --- | --- |
| BCL Core | [声明与索引](../../Source/UniversalSqueaker/Core/Definitions/)、[配置与继承](../../Source/UniversalSqueaker/Core/Configuration/)、[判定](../../Source/UniversalSqueaker/Core/Responses/ResponseDecision.cs)、[音频](../../Source/UniversalSqueaker/Core/Audio/) | 算法接收显式输入，保留规范身份、优先级和权重。无原版对象、文件、UI、进程级可变状态。 |
| 原生主体与事件 | [DomainEvents](../../Source/UniversalSqueaker.Kernel/DomainEvents.cs)、[NativeSubjects](../../Source/UniversalSqueaker.Kernel/NativeSubjects.cs)、[WorldSelection](../../Source/UniversalSqueaker.Kernel/WorldSelection.cs)、[周期调度](../../Source/UniversalSqueaker/Runtime/SqueakPeriodicPopulation.cs) | 共用原生观察入口。按实际游戏、运行域、主体实例保存会话。显式通知只到声明所在域。 |
| 运行时与输出 | [SqueakerRuntime](../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs)、[ResponseSession](../../Source/UniversalSqueaker/Core/Responses/ResponseSession.cs)、[持续音](../../Source/UniversalSqueaker/Core/Responses/SustainedPlayback.cs)、[样本绑定](../../Source/UniversalSqueaker/Runtime/UsInstanceOutput.cs) | 同域一次机会最多请求一次。样本和持续音保留发起域。音量、频率、距离和冷却独立。 |
| 回收及观察 | [NativeSessionEnd](../../Source/UniversalSqueaker.Kernel/NativeSessionEnd.cs)、[NativeDiagnostics](../../Source/UniversalSqueaker.Kernel/NativeDiagnostics.cs)、[日志出口](../../Source/UniversalSqueaker/Logging/SqueakLog.cs) | 离局清本局会话，进程服务保留。先辨运行域，再看主体、机会与回执。观察不能再触发判定。 |

## 官方管理端

- [UniversalSqueakerMod](../../Source/UniversalSqueaker.RimWorld.Entry/UniversalSqueakerMod.cs)作为平等产品接入服务。[OfficialProduct](../../Source/UniversalSqueaker.RimWorld.Entry/Management/OfficialProduct.cs)通过原版 `LoadedModManager.ReadModSettings` 恢复 v2 `GameSettings`，由薄 [GameSettingsPersistence](../../Source/UniversalSqueaker/Game/GameSettingsPersistence.cs)封装 `LoadedModManager.WriteModSettings`（`SafeSaver.Save`），并保留 `Scribe.mode == Inactive` 避让与高版本只读拒绝保护。
- [SettingsWindowOwner](../../Source/UniversalSqueaker.RimWorld.Entry/SettingsWindowOwner.cs)协调原版 [SettingsWindow](../../Source/UniversalSqueaker.RimWorld.Entry/SettingsWindow.cs)与可选 [OptionalSettingsPage](../../Source/UniversalSqueaker.RimWorld.Entry/OptionalSettingsPage.cs)。修改即时生效，按短防抖或关窗落盘。[SettingsSurface](../../Source/UniversalSqueaker.RimWorld.Entry/SettingsSurface.cs)是官方内部编辑接口；第三方若需替代管理端，应作为独立平等宿主经 Bootstrap + SDK 接入，而非反射接管官方窗口。
- [Icespar 适配器](../../Source/UniversalSqueaker.UI.Icespar/)单独开发。它只能使用官方产品的会话，不拥有另一份文件或运行域。仅以原版 UI 作为当前候选入口。

## 开发约束

改哪一项，沿对应的入口核对下列约束。新增职责按[变更方法](specification/changes.md#正向升级路线)处理。

- **死活分层与发现**　Bootstrap 与源码分发 SDK 是**死层**（一旦发给外部宿主便不可热更），保持极薄、无文件 IO、无重状态机；胜选 Framework 是全进程唯一**活层**。分别核验镜像 SHA-256 与 PE 身份并接纳宿主，不做进程内离线 PKI 验签。每进程只有一份服务。产品未经委托各自自治。同一主体在不同域可以同时响应，每域每次机会最多派发一次。迟到样本、停用和销毁都要追到[发起域](#运行域隔离)。
- **Core 与适配器**　`Core/**/*.cs` 只依赖 BCL，不引入游戏或平台引用、替身、原生对象、进程级可变全局状态。规范 ID 由 Core 负责，游戏事实、资源和寿命由适配器负责。音频算法不写入产品声音键或种族种子。
- **跨层修改**　适配器、注册表和独立作者入口沿用已有的状态、资格判定、发布和寿命管理职责。调整结构或反复修补时，从实际调用者追到各自独立的决策点，查清从哪里开始偏离，再从受影响的消费者核对修复。
- **设置与存档**　以 v2 原生 `ModSettings` 为基线。嵌入宿主使用自身原版 `ModSettings` + 薄 `UsClient` 自治或 `DelegateTo` 交权；官方端使用 `LoadedModManager.ReadModSettings` / `WriteModSettings`（`SafeSaver.Save`），加 `Scribe.mode == Inactive` 避让与高版本格式只读拒写。选包只筛选配置，不重建音频。永久状态留在存档外，移除后存档仍须可用。
- **种族与可选依赖**　只有合格包声明能接入种族。其他情况保持静默，不自动添加 comp，保留作者的 comp。[普通条目](#回退退役)允许作者显式映射原版声音。可选依赖独立降级，HAR 反射提示在暂缓期间保持为空。规范异种收集独立于包目标，运行时解析仍须启用 Biotech、按身份或无歧义名称匹配并精确命中种族域。
- **管理界面**　玩家能直接找到分配、Enable / Disable、音量、频率、距离和静默诊断，看清状态、目标和恢复办法。编辑、继承、预设和追踪在当前上下文展开，无需切换模式或重新搜索。浏览时保留编辑目标。核对返回位置、筛选、选中项和草稿，交接时报告界面缺口。[原版设置](#官方管理端)独立可用。可选资源随适配器，各视图共用一个会话和写入者。离线预览使用生产绑定，隔离样例状态，区分浏览、录制和选中。
- **诊断与性能**　诊断只观察，确认需要明细后才准备明细。异常保护仅包围观察、格式化和输出，保留命令失败、记录、回执、反馈、修复与清理。原生 `Verse.Log` 只能通过受保护的[事件或取证门面](../../Source/UniversalSqueaker/Logging/SqueakLog.cs)进入 [`SqueakLogSink.Emit`](../../Source/UniversalSqueaker/Logging/SqueakLogProtocol.cs)，禁止直接写日志或笼统吞异常。受影响的热路径与渲染、工具延迟分别测量。

## 基线前的接口清单

### 引导契约

同代保持 [Attach、绑定结果、Resolve、内部交接](../../Source/UniversalSqueaker.Hosting/UsHost.cs)、原生类型、回调参数与枚举语义。见[冻结清单](specification/p0-2.md#冻结清单)。不在引导器增加产品文件、管理命令、语言资源和新业务解析。Bootstrap 不能靠同名新 DLL 为已经加载的旧副本补成员。

### 框架选举

核验每份镜像的 SHA-256 与 PE 身份再去重。按可服务宿主数、版本、构建时间降序选择。同版同刻不同摘要只排除歧义组。仅余一份跳过排名，仍逐宿主检查。无有效镜像、没有可兼容的宿主、公共身份冲突或绑定失败时，本轮不再绑定 Framework。详见[选举规则](specification/p0-2.md#选举规则)。

### 回退退役

仅保留 Enable / Disable。普通声明仍可显式使用原版声音。旧备用、VF1、v1 设置迁移和仅靠最终表的种族接入已退出。私有表不读不改。核对 [GameSettings.ExposeData](../../Source/UniversalSqueaker/Settings/GameSettings.ExposeData.cs)、[普通声音目录](../../Source/UniversalSqueaker/Core/Audio/AudioCatalog.cs)和[原版输出页](../../Source/UniversalSqueaker.RimWorld.Entry/NativeSettingsPage.Playback.cs)。

### 运行域隔离

[FreezeRoutes](../../Source/UniversalSqueaker.Kernel/KernelComposition.cs)在接入完成后确定产品归属。[RuntimeDomain](../../Source/UniversalSqueaker.Kernel/RuntimeDomain.cs)持有独立目录、快照和声音修订。[DomainConfiguration](../../Source/UniversalSqueaker.Kernel/DomainConfiguration.cs)复核配置作用域。停用时撤销旧输出绑定、结束本域持续音，保留分配和冷却。对比同一主体同次机会，按 `runtimeDomain` 分开看记录。

### 管理协议与运行时

两类公开入口按责任划分，无反射界面接管协议。

| 入口 | 由谁提供 | 谁可以用 |
| --- | --- | --- |
| Authoring | Bootstrap 保持公开类型与 raw `XmlNode` 捕获，Framework 解释和执行 | 普通 XML 内容、已接入作者及回调实现 |
| Configuration | Framework 提供目录、检查和发布。产品使用薄 [SDK](../framework-sdk-zh.md#能力与版本扩展) | 获权产品用原生 `ModSettings` 自治，或 `DelegateTo` 委托给其他宿主（如官方 US） |

**恢复。** 委托前仍登记自己的目录回调。受托方成功接入时，原产品不触发私有发布。接收方缺席或撤回委托后，原产品恢复自治。高版本或无法识别的配置文件保持只读并暂停本域。

### 配置读写边界

配置基线为 v2 原生 `ModSettings`（`responseConfigurationFormat=2`），来源快照格式 1、语义 1。行为来源中的 `chance`、`checkSharedCooldown`、`writeSharedCooldown` 只出现在点名动作，玩家覆盖与预设不接受这三个字段。

- **Bootstrap（死层）** 负责发现、SHA-256 完整性核对、选举和绑定。不接触设置，不另选配置或管理端。
- **胜选 Framework 与 Core（活层）** 统一解释行为来源和覆盖，校验目标及字段，计算继承与域内有效快照。通过[能力入口](../../Source/UniversalSqueaker.Kernel/KernelComposition.cs)提供目录、解释、校验和发布。无需了解产品文件、路径或界面。
- **薄 [SDK](../../Source/UniversalSqueaker.SDK/UsClient.cs)（死层）** 只包含 `UsClient.cs`、`Configuration.cs`、`Observations.cs` 三份纯协议胶水，不含磁盘 IO 或状态机。嵌入宿主用 RimWorld 原生 `ModSettings` 保存偏好并调用 `Publish(UsSnapshot)`。
- **官方管理端** 作为平等消费者使用原生 `LoadedModManager.ReadModSettings` / `WriteModSettings`（`SafeSaver.Save`），加 `Scribe.mode == Inactive` 避让与高版本只读拒绝保护，不再维护自定义 XML 词表扫描器或合并日志。

### 兼容基线

旧 Hosting、Authoring 和 Kernel 组合一次性升级。旧 C# 调用者须重编。旧加载器已运行时无法撤销其操作。混装限制见[迁移方案](specification/p0-2.md#作者与宿主)及[旧代成品对照](../archive/0.8/evidence.md#sr-与-worker-双宿主)。同代只承诺明确版本范围和已验证的能力。

## 交付与验证

优先核对[两包目录](../mod-structure-reference-zh.md)、[构建入口](../build-and-debug.md)、[实机记录](../archive/0.8/evidence.md#p0-开发候选)及[发行手册](../release-runbook-zh.md)。离线结果、游戏回执、实际听感和发行信任分别说明。

### 机械门禁提案

| 已有检查 | 能发现什么 | 剩余边界 |
| --- | --- | --- |
| [Core 独立构建](../../Source/UniversalSqueaker.Core/UniversalSqueaker.Core.csproj)及 [Gate 32](../../scripts/verify-local.mjs) | 算法直接依赖游戏或 UI | 同样能用 BCL 实现的产品策略需按责任审阅 |
| [打包器](../../scripts/pack-dev.mjs)检查真实 PE、交付副本和清单 | 越界引用、原生入口、资源、友元、补丁类型，旧 DLL 混入或两包字节不一致 | 不保证合法类型内部没有夹带策略。新类型要先说明持有者 |
| [Gate 37](../../tools/UniversalSqueakerExternalAuthorTests/UniversalSqueakerExternalAuthorTests.csproj) | 外部宿主无法用所发 Bootstrap 和 SDK 编译 | 重编会遮住旧宿主问题，跨版必须保留已编译的成品 |

后续只在出现真实漏检时评估编译输入清单或公开签名比较。优先复用现有命令，避免把运行结果和离线门禁混成同一个结论。
