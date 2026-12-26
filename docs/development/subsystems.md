# 子系统导航

先按现场选入口。独立宿主与官方管理端使用同一套声音服务。官方端可以缺席，Kernel 也可以由别的宿主提供。

| 现场 | 先查 | 再查 |
| --- | --- | --- |
| 启动失败、同装失效、管理入口消失 | [接入与发现](#接入与发现) | 区分内核报价、公共程序集、调用资格和管理资格 |
| 不装官方 US，宿主如何响应、各自保存 | [内核服务](#内核服务) | [宿主示例](../voice-packs-zh.md#把框架嵌入自己的模组)与[同装观察](../archive/0.8/evidence.md#sr-与-worker-双宿主) |
| 有窗口，改了设置却没生效 | [官方管理端](#官方管理端) | [提交与运行时读回](specification/implementation.md#改了设置下一次读什么) |
| 发行包与本地行为不同 | [交付与验证](#交付与验证) | 对照目标、实际加载文件和调用者 |

[规格](../specification.md)界定支持范围，[实现地图](specification/implementation.md)展开调用链，[待办](../../TODO.md)记录未验收项。下文按责任划分，同一个源码目录可能编入不同程序集。

## 接入与发现

这是两端共用的入口。无官方端时，从[宿主构造函数](../examples/EmbeddedHost.cs)进来。有官方端时，[官方入口](../../Source/UniversalSqueaker.RimWorld.Entry/UniversalSqueakerMod.cs)也调用 [UsHost.Attach](../../Source/UniversalSqueaker.Hosting/UsHost.cs)。

| 要查什么 | 责任与入口 | 如何判断 |
| --- | --- | --- |
| 哪些包参与 | Hosting 的 [UsModPackageProbe](../../Source/UniversalSqueaker.Hosting/UsModPackageProbe.cs) 和 [UsKernelDiscovery](../../Source/UniversalSqueaker.Hosting/UsKernelDiscovery.cs) 读取实际加载目录、需求和内核报价 | 报价被拒时，调用需求仍可能有效。先确认该包本次确实加载了宿主入口。 |
| 谁能提供内核 | [UsKernelOffer.Authenticate](../../Source/UniversalSqueaker.Hosting/UsKernelOffer.cs) 核验供给，[UsKernelCompatibility](../../Source/UniversalSqueaker.Hosting/UsKernelCompatibility.cs) 判定需求，[UsKernelSelector](../../Source/UniversalSqueaker.Hosting/UsKernelSelector.cs) 排序 | 生产选举只看通过预检的报价。版本范围不能替代[同批约定 D7](../specification.md#requirement-d7--交付与接入)。 |
| 候选为何没有启动 | [UsLocatorEntry.Bind](../../Source/UniversalSqueaker.Hosting/UsLocatorEntry.cs) 选出候选后调用 `OfficialPair.VerifyDiscovery`，再装入 Kernel | `OfficialPairRejected` 指报价预检，`DiscoveryBuildConflict` 指公共程序集冲突，落选载体也会参与核对。绑定失败不再启动另一套内核。 |
| 谁能使用、管理或写入 | [HostAuthority](../../Source/UniversalSqueaker.Hosting/UsHost.cs) 核对调用程序集归属、管理入口和写权 | `CarrierPackageId` 标识载体。分别读 `IsAccepted`、`IsReady`、`IsManaged`、`CanWriteSettings`。管理资格还受配置可用性影响。 |
| 作者调用在哪里落地 | [Authoring 工程](../../Source/UniversalSqueaker.Authoring/UniversalSqueaker.Authoring.csproj) 编入原生 Def、Comp 和[通知入口](../../Source/UniversalSqueaker.Authoring/NativeShells.cs) | 普通 XML 包无需 Attach。C# 通知在接入获准后、收集定义前登记。内部窗口协议与公开作者接口分开核对。 |

## 内核服务

宿主独立运行也会走服务启动、资源、响应、播放和私有设置路径。由 Hosting 接线，[Kernel 工程](../../Source/UniversalSqueaker.Kernel/UniversalSqueaker.Kernel.csproj)编入纯 Core 和游戏适配器。

| 子系统 | 生效入口 | 读回或失效边界 |
| --- | --- | --- |
| 服务启动与本局寿命 | [KernelComposition.Attach](../../Source/UniversalSqueaker.Kernel/KernelComposition.cs) → [GameBootstrap.Start](../../Source/UniversalSqueaker/Game/GameBootstrap.cs) | `ReadyToServe` 后服务就绪。[退局](../../Source/UniversalSqueaker.Kernel/NativeSessionEnd.cs)释放本局实例，进程内核保留。 |
| 声明与资源 | [ContributionAccess](../../Source/UniversalSqueaker.Kernel/ContributionAccess.cs)、[ContractAdapter](../../Source/UniversalSqueaker.Kernel/ContractAdapter.cs) → [目录和资源绑定](specification/implementation.md#从简单声明到真实资源) | 分开确认声明归属、目标准入、实际声音引用。选包只改筛选。 |
| 实例与响应 | [SqueakerRuntime.FindNativeSession](../../Source/UniversalSqueaker.Kernel/NativeSubjects.cs) → [NativeResponseAdapter](../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs) → [ResponseSession](../../Source/UniversalSqueaker/Core/Responses/ResponseSession.cs) | Core 在原实例上判定[动作、供音和冷却](specification/implementation.md#三种机会同一结算点)。原生对象和时钟由适配器提供。 |
| 播放与维护 | [WaylithAudio](../../Source/UniversalSqueaker.Kernel/WaylithAudio.cs)、[UsInstanceOutput](../../Source/UniversalSqueaker/Runtime/UsInstanceOutput.cs) | 回执返回原会话。[持续音](specification/implementation.md#持续音为什么还在或为什么停了)还要核对原来源、句柄和释放。 |
| 独立宿主设置 | [StartSettings](../../Source/UniversalSqueaker.Kernel/KernelComposition.cs) 分配文件。[UsHostPacks](../../Source/UniversalSqueaker.Authoring/UsHostPacks.cs) → [HostPackSelection](../../Source/UniversalSqueaker.Kernel/HostPackSelection.cs) → [MergeHostSettings](../../Source/UniversalSqueaker.Kernel/KernelComposition.cs) | 启动时各宿主分别读私有文件，修改时仅写本方。合成快照无写权。重启检查各自选择和下一次实际响应。 |
| 保存与编辑会话 | [GameSettingsPersistence](../../Source/UniversalSqueaker/Game/GameSettingsPersistence.cs)、[SettingsJournal](../../Source/UniversalSqueaker.Kernel/SettingsJournal.cs) | 核对写盘和运行时发布。只有官方窗口通过 `KernelComposition.OpenSettings` 创建 [SettingsSession](../../Source/UniversalSqueaker.Kernel/SettingsSession.cs)。 |
| 判定记录 | [NativeDiagnostics](../../Source/UniversalSqueaker.Kernel/NativeDiagnostics.cs) 的 `RecordOutcome` | 独立运行时也保留判定。查看历史不重新取样，日志开关不控制记录。 |

## 官方管理端

从[管理入口工程](../../Source/UniversalSqueaker.RimWorld.Entry/UniversalSqueaker.RimWorld.Entry.csproj)查。获得管理权后才安装入口补丁、挂接官方内容。移除管理端并重启，宿主恢复私有偏好。

| 子系统 | 管理端负责 | 与内核的交接 |
| --- | --- | --- |
| 接管与撤销 | [UniversalSqueakerMod](../../Source/UniversalSqueaker.RimWorld.Entry/UniversalSqueakerMod.cs) 注册管理入口与清理回调 | [D1](../specification.md#requirement-d1--管理权独立于内核归属) 下，Hosting 核定资格，Kernel 选文件，官方文件无法安全采用时放弃管理。 |
| 窗口与交互 | [SettingsWindowOwner](../../Source/UniversalSqueaker.RimWorld.Entry/SettingsWindowOwner.cs) 管理窗口寿命和草稿交接，[原版页面](../../Source/UniversalSqueaker.RimWorld.Entry/NativeSettingsPage.cs)处理导航 | 原版与[可选适配器](../../Source/UniversalSqueaker.RimWorld.Entry/OptionalSettingsPage.cs)共用会话。普通命令通过 [Authoring 内部接口](../../Source/UniversalSqueaker.Authoring/SettingsSurface.cs)交给 Kernel。 |
| 官方回退表 | [OfficialSettingsSession](../../Source/UniversalSqueaker.RimWorld.Entry/OfficialSettingsSession.cs) 截取表编辑命令，[VF1 存储](../../Source/UniversalSqueaker/Fallback/SqueakFallbackProfileStore.cs)持有文件 | [OfficialProfiles](../../Source/UniversalSqueaker.RimWorld.Entry/OfficialProfiles.cs) 向 [RootAudioHost](../../Source/UniversalSqueaker.Kernel/RootAudioHost.cs) 发布。是否使用表的开关走普通设置。 |
| 版本与判定展示 | [AboutWindow](../../Source/UniversalSqueaker.RimWorld.Entry/AboutWindow.cs) 显示产品、内核和载体，[最近判定](../../Source/UniversalSqueaker.RimWorld.Entry/NativeSettingsPage.Recent.cs)展示历史 | 浏览不重放。绑定失败时管理窗口可能根本打不开，先查 Hosting 启动诊断。 |

## 交付与验证

- [包结构](../mod-structure-reference-zh.md)与[打包器](../../scripts/pack-dev.mjs)说明哪些文件由游戏发现、哪些由 Hosting 加载。核对实际 ZIP 中的清单和对应 DLL。
- [现有离线检查](../build-and-debug.md#select-the-checks-affected-by-a-local-change)按调用方选用。Gate 1 验证声音选择，不覆盖宿主选举。Gate 37 [编译外部作者与 Worker](../build-and-debug.md#compile-against-the-dll-the-author-receives)，无法证明游戏内同装成功。
- 实机结果按[具体交付批次](../archive/README.md)读取。分别核对实载、接入、写入与重启、派发和实听。
