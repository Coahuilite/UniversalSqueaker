# 子系统导航

独立宿主与官方管理端使用同一套声音服务。官方端可以缺席，也可以管理其他宿主提供的 Kernel。先按调用者找责任方，再查交付包中实际加载的程序集。

| 边界 | 谁负责什么 | 判断依据 |
| --- | --- | --- |
| 共享接入 | Hosting 发现、认证、选举和授权。Authoring 提供作者契约与游戏必须提前识别的原生类型 | 供给内核、调用服务、贡献内容、管理设置分别判定。普通 XML 包无需成为宿主。 |
| 内核服务 | Core 判定动作和声音。Kernel 负责游戏适配、实例寿命、资源、配置生效、写权复核和回执 | 移除官方 Mod 后，获准宿主仍能独立完成这些操作。 |
| 官方管理端 | Entry 负责统一管理入口、窗口和呈现。Icespar 是可选视图 | 移除可选视图后原版窗口可用。移除官方端并重启后恢复宿主私有设置。 |
| 构建与交付 | 从各工程实际编译输入追到 DLL、清单和交付包 | 同一源码可能按条件编入不同程序集。目录名和源码中的 `public` 都不足以判断作者实际拿到什么。 |

以下导航描述**当前实现**。[基线前的接口清单](#基线前的接口清单)列出偏离上述分工的位置。[P0 待办](../../TODO.md#p0-kernel-boundaries-and-host-compatibility)负责顺序和验收，[现行规格](../specification.md)负责支持范围。

| 现场 | 先查 | 再查 |
| --- | --- | --- |
| 启动失败、同装失效、管理入口消失 | [接入与发现](#接入与发现) | 区分内核报价、公共程序集、调用资格和管理资格 |
| 不装官方 US，宿主如何响应、各自保存 | [内核服务](#内核服务) | [宿主示例](../voice-packs-zh.md#把框架嵌入自己的模组)与[同装观察](../archive/0.8/evidence.md#sr-与-worker-双宿主) |
| 旧 XML、已编译的作者 DLL 会受什么影响 | [作者接入](#作者接入) | 分开查输入语法、二进制成员、运行时取音与宿主加载器 |
| 有窗口，改了设置却没生效 | [官方管理端](#官方管理端) | [提交与运行时读回](specification/implementation.md#改了设置下一次读什么) |
| 关闭回退表后仍有声音 | [回退退役](#回退退役) | 分辨普通映射、包内备用与官方表，核对实际派发来源 |
| 打包通过，宿主仍受 UI 变化影响 | [交付与验证](#交付与验证) | 对照目标、实际加载文件与[门禁覆盖](#机械门禁提案) |

## 接入与发现

这是两端共用的入口。无官方端时，从[宿主构造函数](../examples/EmbeddedHost.cs)进来。有官方端时，[官方入口](../../Source/UniversalSqueaker.RimWorld.Entry/UniversalSqueakerMod.cs)也调用 [UsHost.Attach](../../Source/UniversalSqueaker.Hosting/UsHost.cs)。

| 要查什么 | 责任与入口 | 如何判断 |
| --- | --- | --- |
| 哪些包参与 | Hosting 的 [UsModPackageProbe](../../Source/UniversalSqueaker.Hosting/UsModPackageProbe.cs) 和 [UsKernelDiscovery](../../Source/UniversalSqueaker.Hosting/UsKernelDiscovery.cs) 读取实际加载目录、需求和内核报价 | 报价被拒时，调用需求仍可能有效。先确认该包本次确实加载了宿主入口。 |
| 谁能提供内核 | [UsKernelOffer.Authenticate](../../Source/UniversalSqueaker.Hosting/UsKernelOffer.cs) 核验供给，[UsKernelCompatibility](../../Source/UniversalSqueaker.Hosting/UsKernelCompatibility.cs) 判定需求，[UsKernelSelector](../../Source/UniversalSqueaker.Hosting/UsKernelSelector.cs) 排序 | 生产选举只看通过预检的报价。版本范围不能替代[同批约定 D7](../specification.md#requirement-d7--交付与接入)。 |
| 候选为何没有启动 | [UsLocatorEntry.Bind](../../Source/UniversalSqueaker.Hosting/UsLocatorEntry.cs) 选出候选后调用 `OfficialPair.VerifyDiscovery`，再装入 Kernel | `OfficialPairRejected` 指报价预检，`DiscoveryBuildConflict` 指公共程序集冲突，落选载体也会参与核对。绑定失败不再启动另一套内核。 |
| 谁能使用、管理或写入 | [HostAuthority](../../Source/UniversalSqueaker.Hosting/UsHost.cs) 核对调用程序集归属、管理入口和写权 | `CarrierPackageId` 标识载体。分别读 `IsAccepted`、`IsReady`、`IsManaged`、`CanWriteSettings`。管理资格还受配置可用性影响。 |

### 作者接入

先查 [Authoring 工程](../../Source/UniversalSqueaker.Authoring/UniversalSqueaker.Authoring.csproj)在 `US_DISCOVERY_CONTRACT` 下交付的类型。再查 [Kernel 工程](../../Source/UniversalSqueaker.Kernel/UniversalSqueaker.Kernel.csproj)在 `US_SPLIT_KERNEL` 下如何使用它们。

| 调用者 | 契约与交接 | 保留边界 |
| --- | --- | --- |
| XML 包、编译过的定义提供者 | [VoicePackDeclaration](../../Source/UniversalSqueaker/Core/Definitions/DefinitionCatalog.cs) → [ContractAdapter](../../Source/UniversalSqueaker.Kernel/ContractAdapter.cs) | XML 字段白名单和 C# 字段签名分别影响加载。旧输入可读、常规条目可用、备用条目能否供音是三项独立判据。 |
| 原生组件、通知与声明 | [NativeShells](../../Source/UniversalSqueaker.Authoring/NativeShells.cs) → `INativeKernel` → [KernelComposition](../../Source/UniversalSqueaker.Kernel/KernelComposition.cs) | 保留 Def、Comp 的类型身份和声明、通知、实例寿命转发。C# 通知在获准后、收集定义前登记。通知被处理、声音派发、实际听见分别取证。 |
| 私有设置调用者 | [UsHostPacks](../../Source/UniversalSqueaker.Authoring/UsHostPacks.cs)、[SqueakerBehaviorOverrides](../../Source/UniversalSqueaker.Authoring/SqueakerBehaviorOverrides.cs) | 仅操作有权的包和目标。区分排队、提交、发布与失败。单包开关不能代替全局播放开关。 |

## 内核服务

宿主独立运行也会走服务启动、资源、响应、播放和私有设置路径。由 Hosting 接线，[Kernel 工程](../../Source/UniversalSqueaker.Kernel/UniversalSqueaker.Kernel.csproj)编入纯 Core 和游戏适配器。

| 子系统 | 生效入口 | 读回或失效边界 |
| --- | --- | --- |
| 服务启动与本局寿命 | [KernelComposition.Attach](../../Source/UniversalSqueaker.Kernel/KernelComposition.cs) → [GameBootstrap.Start](../../Source/UniversalSqueaker/Game/GameBootstrap.cs) | `ReadyToServe` 后服务就绪。[退局](../../Source/UniversalSqueaker.Kernel/NativeSessionEnd.cs)释放本局实例，进程内核保留。 |
| 声明与资源 | [ContributionAccess](../../Source/UniversalSqueaker.Kernel/ContributionAccess.cs)、[ContractAdapter](../../Source/UniversalSqueaker.Kernel/ContractAdapter.cs) → [目录和资源绑定](specification/implementation.md#从简单声明到真实资源) | 分开确认声明归属、目标准入、实际声音引用。选包只改筛选。 |
| 实例与响应 | [SqueakerRuntime.FindNativeSession](../../Source/UniversalSqueaker.Kernel/NativeSubjects.cs) → [NativeResponseAdapter](../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs) → [ResponseSession](../../Source/UniversalSqueaker/Core/Responses/ResponseSession.cs) | Core 在原实例上判定[动作、供音和冷却](specification/implementation.md#三种机会同一结算点)。原生对象和时钟由适配器提供。 |
| 播放与维护 | [WaylithAudio](../../Source/UniversalSqueaker.Kernel/WaylithAudio.cs)、[UsInstanceOutput](../../Source/UniversalSqueaker/Runtime/UsInstanceOutput.cs) | 回执返回原会话。[持续音](specification/implementation.md#持续音为什么还在或为什么停了)还要核对原来源、句柄和释放。 |
| 独立宿主设置 | [StartSettings](../../Source/UniversalSqueaker.Kernel/KernelComposition.cs) 分配文件。[UsHostPacks](../../Source/UniversalSqueaker.Authoring/UsHostPacks.cs) → [HostPackSelection](../../Source/UniversalSqueaker.Kernel/HostPackSelection.cs) → [MergeHostSettings](../../Source/UniversalSqueaker.Kernel/KernelComposition.cs) | 启动时各宿主分别读私有文件，修改时仅写本方。合成快照无写权。重启检查各自选择和下一次实际响应。 |
| 设置读写与发布 | [UsConfigFormat](../../Source/UniversalSqueaker/Settings/UsConfigFormat.cs) → [GameSettings.ExposeData](../../Source/UniversalSqueaker/Settings/GameSettings.ExposeData.cs) → [GameSettingsPersistence](../../Source/UniversalSqueaker/Game/GameSettingsPersistence.cs) | 核对文件归属、原件保护、物理提交和运行时发布。发布修复不能重复写盘。官方窗口关闭后仍要处理未完成的重试。 |
| 判定记录 | [NativeDiagnostics](../../Source/UniversalSqueaker.Kernel/NativeDiagnostics.cs) 的 `RecordOutcome` | 独立运行时也保留判定。查看历史不重新取样，日志开关不控制记录。 |

## 官方管理端

从[管理入口工程](../../Source/UniversalSqueaker.RimWorld.Entry/UniversalSqueaker.RimWorld.Entry.csproj)查。获得管理权后才安装入口补丁、挂接官方内容。移除管理端并重启，宿主恢复私有偏好。

| 子系统 | 管理端负责 | 与内核的交接 |
| --- | --- | --- |
| 接管与撤销 | [UniversalSqueakerMod](../../Source/UniversalSqueaker.RimWorld.Entry/UniversalSqueakerMod.cs) 注册管理入口与清理回调 | [D1](../specification.md#requirement-d1--管理权独立于内核归属) 下，Hosting 核定资格，Kernel 选文件，官方文件无法安全采用时放弃管理。 |
| 窗口与交互 | [SettingsWindowOwner](../../Source/UniversalSqueaker.RimWorld.Entry/SettingsWindowOwner.cs) 管理窗口寿命和草稿交接，[原版页面](../../Source/UniversalSqueaker.RimWorld.Entry/NativeSettingsPage.cs)处理导航 | 原版与[可选适配器](../../Source/UniversalSqueaker.RimWorld.Entry/OptionalSettingsPage.cs)共用会话。普通命令通过 [Authoring 内部接口](../../Source/UniversalSqueaker.Authoring/SettingsSurface.cs)交给 Kernel。 |
| 编辑、提交与放弃 | 官方端调用 `KernelComposition.OpenSettings`，由内核中的 [SettingsSession](../../Source/UniversalSqueaker.Kernel/SettingsSession.cs) 和 [SettingsJournal](../../Source/UniversalSqueaker.Kernel/SettingsJournal.cs)处理窗口编辑 | 窗口可申请修改。服务复核目标、写权和原件，保存回执与关窗结果分别读回。放弃草稿须保留其他调用者的有效改动。 |
| 官方回退表 | [OfficialSettingsSession](../../Source/UniversalSqueaker.RimWorld.Entry/OfficialSettingsSession.cs) 截取表编辑命令，[VF1 存储](../../Source/UniversalSqueaker/Fallback/SqueakFallbackProfileStore.cs)持有文件 | [OfficialProfiles](../../Source/UniversalSqueaker.RimWorld.Entry/OfficialProfiles.cs) 向 [RootAudioHost](../../Source/UniversalSqueaker.Kernel/RootAudioHost.cs) 发布。是否使用表的开关走普通设置。 |
| 版本与判定展示 | [AboutWindow](../../Source/UniversalSqueaker.RimWorld.Entry/AboutWindow.cs) 显示产品、内核和载体，[最近判定](../../Source/UniversalSqueaker.RimWorld.Entry/NativeSettingsPage.Recent.cs)展示历史 | 浏览不重放。绑定失败时管理窗口可能根本打不开，先查 Hosting 启动诊断。 |

## 基线前的接口清单

以下是本周期的清理目标。旧输入能否沿用、哪些调用方需要重编，先在 [P0-2](../../TODO.md#p0-2-decide-the-transition-before-removal)逐项确定。兼容读取只在输入边界发生，不给旧策略保留运行时入口。

### 回退退役

当前 `Fallback` 关闭官方表时，`LimitToPacks` 只跳过最终表。`PacksOnly` 仍能选中 `PackFallback`。因此新 Enable 不能复用这个组合。按下列调用链一起核对。

| 位置 | 退出范围 | 必须留下的能力 |
| --- | --- | --- |
| 作者输入 | XML `fallbacks` 和公开字段 `VoicePackDeclaration.Fallbacks` 不再贡献声音。先确认旧语法、已编译字段引用和升级诊断，再改白名单及适配器 | 同一旧包的常规映射、显式游戏音引用、权重和动作资格。分别说明仅含备用与仍有常规映射的旧包如何处理。 |
| 官方内容和桥接 | 移除 VF1 Def、默认表、文件读写、编辑命令 `SetFallback` / `ChangeFallback`、`OfficialProfiles`、`DiscoveryRuntime.InitializeRootSource`、[IRootAudioHost](../../Source/UniversalSqueaker.Authoring/IRootAudioHost.cs) 与 [RootAudioHost](../../Source/UniversalSqueaker.Kernel/RootAudioHost.cs) | 不删除、转换或覆盖旧副本。旧映射与静音留在原件中。普通设置会话和写入回执继续可用。 |
| 目标准入和资源发布 | 从 [GameBootstrap](../../Source/UniversalSqueaker/Game/GameBootstrap.cs) 和 `SettingsSession.Domains` 去掉仅靠 `RootAudioHost.Races` 获得的挂载与编辑资格 | 保留 `DeclaredRaces`、作者已有 Comp、异种身份及非 Pawn 目标准入。[RefreshAudio](../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs) 目前借 `PublishRootAudio` 发布普通目录，须先保留这条发布路径。 |
| 选择和复核 | 清除 [SqueakPoolRegistry](../../Source/UniversalSqueaker/Core/Audio/SqueakPoolRegistry.cs) 的 `PackFallback`、`BuiltInFallback` 和 Remix 抽取，清理 [AudioPass](../../Source/UniversalSqueaker/Core/Audio/AudioCatalog.cs)、`LimitToPacks`、[动作二次遍历](../../Source/UniversalSqueaker/Core/Responses/ResponseDecision.cs)及持续音中的对应分支 | 区分异种和种族常规音。缺声可以继续看下一个合格动作，结算失败不能重抽。持续音复核原目标、包和条目，Disable 后仍要维护并释放句柄。`NonSustainOneShotFallback` 使用同一声音，不涉及换源。 |
| 开关、诊断和旧档 | 退役 `SettingsMode` / `SetMode`、`UseFallbackTable`、旧运行模式与专用日志。覆盖两种窗口的输出页、[包页快捷操作](../../Source/UniversalSqueaker.RimWorld.Entry/NativeSettingsPage.Packs.cs)、重置、撤销、文案和诊断复制 | Enable / Disable 与音量独立。[旧映射](../../Source/UniversalSqueaker/Runtime/SqueakKernelAdapter.cs)中 `Off` 指 Vanilla，`Disabled` 才是关闭。按旧值显式读取，禁止按枚举序号迁移。 |

### 管理协议与运行时

先分开**作者能依赖的接口**与**获准管理后才使用的私有协议**。是否需要新的 DLL 取决于实际加载和类型身份。仅把类型搬到另一个文件不能切断依赖。

| 现有交叉点 | 目标分工 | 验收反例 |
| --- | --- | --- |
| `INativeKernel` 中的 `MainMenuEntry`、`OptionsEntry`、`EntryStatus`、`SuggestPackAssignment`、`OpenSettings`，以及官方 `WriteSettings` 调用的 `Flush` | 分出管理调用。核对 [SettingsSurface](../../Source/UniversalSqueaker.Authoring/SettingsSurface.cs) 的 `IUsRuntimeQueries`、`IUsRuntimeSettings`、命令、快照和关窗类型，以及 Icespar 的友元访问。保留宿主声明、通知、`OwnPack`、覆盖和实例转发 | 仅改拖窗偏好或窗口投影，不应改变作者接口、原生类型或要求独立宿主重编。保存请求仍由服务核权。 |
| [NativeDiagnostics](../../Source/UniversalSqueaker.Kernel/NativeDiagnostics.cs) 在关日志时仍缓存 `SettingsDecision`。[设置投影](../../Source/UniversalSqueaker.Kernel/SettingsSession.Behavior.cs)使用展示表和翻译 | Kernel 保留原始结算、来源、上次事件、可编辑域与有效值。管理端按需生成显示文本、筛选和控件状态 | 未开窗仍能记录，打开历史不重算、不抽签。撤掉标签或更换语言不会改变动作资格。 |
| [GameBootstrap](../../Source/UniversalSqueaker/Game/GameBootstrap.cs) 无条件收集 `RaceDefinitionCatalog` 并安装[调试菜单补丁](../../Source/UniversalSqueaker/Patches/Patch_DebugTabMenu_Actions.cs)。安装补丁与开启翻译是两件事 | 浏览目录、菜单、主题和 `MoveWholeWindow` 归管理端。清出 Kernel 的 `UsSwatchIds`、`SqueakLabels` 和演示夹具。拆开 `ActionPresentations` 的标签和内置动作判断 | 无管理端时不装菜单补丁、不构建纯浏览目录。游戏需要的 `SqueakXenotypeCatalog`、音频与退局补丁仍运行。 |
| 宿主写入失败时 [GameSettingsPersistence](../../Source/UniversalSqueaker/Game/GameSettingsPersistence.cs) 直接调用官方翻译和 `Messages.Message` | 服务给出稳定原因、保存和发布状态及重试结果。由实际调用端显示。v1 中的显示偏好继续安全读写 | 没有官方语言包也能判断失败并恢复。不可把 Scribe 的 `InstallKnownExposableResolution` 随 VF1 删除，普通分配与动作行也需要深读。 |

### 兼容基线

在 [P0-5](../../TODO.md#p0-5-establish-the-compatibility-candidate) 逐项记录可兼容的输入、拒绝范围、诊断与恢复办法。先确定已安装的旧加载器能执行哪套规则。

1. **交付身份。** [pack-dev](../../scripts/pack-dev.mjs) 将版本、Kernel 和 Authoring 的摘要与 MVID 写入 Hosting。同一版本的重建也可能改变这三件 DLL 的摘要。摘要能区分产物，判断接口兼容还要核对实际成员，例如 0.8.1 的 Authoring 缺少 0.8.2 所用的 `SettingsOutput.UseFallbackTable`。
2. **选举前。** `UsKernelOffer.Authenticate` 调用 `OfficialPair.Accepts`。分开验证可信来源与镜像完整性、目标、协议、API epoch 和调用版本区间。当前排序先比较兼容调用者数量，再比较内核版本、官方身份和包 ID。只改排序无法选中已被拒绝的报价。
3. **选举后。** `VerifyDiscovery` 还核对落选宿主的公共 DLL。核对首个生效的 Hosting、Authoring 类型、`KernelComposition.Attach` 签名和实际加载的 Kernel。共享身份无法安全统一时停止绑定并说明冲突包、原因和恢复路径。不得靠重选或取消完整性检查放行。
4. **管理接管。** `HostAuthority` 还核对官方入口版本和归属。[OptionalSettingsPage](../../Source/UniversalSqueaker.RimWorld.Entry/OptionalSettingsPage.cs) 当前依赖 Authoring 的 MVID，拆出私有协议时要一并审查。分别判断宿主能否使用、官方能否管理、可选视图能否加载。管理资格失效时保护原件，独立写权仍须逐宿主核验。

## 交付与验证

- [包结构](../mod-structure-reference-zh.md)与[打包器](../../scripts/pack-dev.mjs)说明哪些文件由游戏发现、哪些由 Hosting 加载。核对实际 ZIP 中的清单和对应 DLL。
- [现有离线检查](../build-and-debug.md#select-the-checks-affected-by-a-local-change)按调用方选用。Gate 1 验证声音选择，不覆盖宿主选举。Gate 37 [编译外部作者与 Worker](../build-and-debug.md#compile-against-the-dll-the-author-receives)，无法证明游戏内同装成功。
- 实机结果按[具体交付批次](../archive/README.md)读取。分别核对实载、接入、写入与重启、派发和实听。

### 机械门禁提案

以下是设计建议，尚未接入本地命令或 CI。现有 [Gate 32](../../scripts/verify-local.mjs) 检查 Core 脱离平台编译。[打包器的 readShape](../../scripts/pack-dev.mjs) 检查程序集引用、入口、部分发现类型、`Attach` 签名和信任元数据。UI 类型可能复用已允许的游戏程序集，资源和补丁也可能完全不增加程序集引用。

| 建议顺序与检查位置 | 应拦截的变化 | 必须放行的相邻变化 | 成本与盲区 |
| --- | --- | --- | --- |
| **回退退役核对**。P0-3 检查交付包和生产 DLL | 官方包仍含 VF1 定义，运行时仍引用备用层或根表发布接口，窗口仍能发送旧模式命令 | 获准保留的旧 XML 或 v1 读取、同一声音的单次播放、显式游戏音引用 | 适合一次清退后保留精确的禁止项。全文搜索 `Fallback` 会误伤。静态检查证明不了缺声时的实际派发结果。 |
| **编译输入**。P0-4 对照 [Kernel 工程](../../Source/UniversalSqueaker.Kernel/UniversalSqueaker.Kernel.csproj) 和 Authoring 工程的实际 `Compile`、`EmbeddedResource`、`ProjectReference` 及条件符号 | 跨目录通配默认纳入新文件、未归属的共享源码、主题或示例进入服务。显式列出允许的来源与共享文件，覆盖 SDK 默认项和导入项 | 同一 `SqueakerRuntime.cs` 在两个工程按不同符号提供声明与实现。允许维护已核准的 Core 算法 | 反馈早，维护归属表有成本。只看路径会漏掉写进合法文件的新业务。离线环境无法求值的原生项须留给本地构建。 |
| **实际 DLL**。P0-4 扩展 [PE 读取器](../../scripts/engine/identity-bridge.mjs) 与 `readShape`，核对资源、类型、成员引用、补丁目标和手工注册点 | Kernel 内的 `Palettes.xml`、`ControlledExampleProvider`、调试菜单补丁、直接调用官方窗口或向玩家发送管理提示。新增补丁须说明服务用途 | 持续音、退局和设置深读需要的补丁。官方包自己的 UI 资源与入口补丁 | 本地打包期检查。静态元数据难以还原动态注册和反射，需用无官方端启动记录补证。 |
| **共享协议**。P0-4 清理后建立候选清单，P0-5 对照获准基线检查 Authoring、Hosting 的公开成员、原生类型、内部转发签名与友元 | 删除或改变已承诺字段，内部转发重新引用窗口命令，新增 UI 友元。公开 API 未变也要检查内部管理依赖 | 管理端私有布局与文案修改。经审阅的旧字段可以留在读取边界，不能恢复备用取音 | 需要维护版本化接口清单。签名一致不能证明 XML 语义、默认值、写权或二进制共存。 |
| **交付组合**。P0-5 至 P0-6 在本地打包和[发行核对](../../scripts/release.mjs)时对照官方与嵌入 ZIP 及上一获准批次 | 本批缺件、镜像受损、共同文件不配对，或兼容范围内的宿主无法满足清单、公开成员及管理协议要求。分别报告冲突位置 | 经认可的独立更新即使字节不同也可有兼容资格，仍须验证各自完整性。被拒报价不自动取消合法调用资格 | 需要历史原件。没有旧产物时标明未验证。实机双顺序、旧调用者和真实写回仍由 [P0-6](../../TODO.md#p0-6-verify-delivered-hosts) 判定。 |

**例外和启用。** 先列出当前越界项，按程序集、目标、成员或资源精确记录原因、责任方与删除阶段。清理期拦新增，完成对应阶段后撤销例外。禁止从本次候选自动刷新允许清单。失败应指出具体文件或成员、实际归属与预期归属，最外层命令返回非零。

**验证范围。** [托管 CI](../../.github/workflows/ci.yml) 目前只跑离线检查。可先评估无需游戏的输入规则。原生 DLL 规则应覆盖直接打包及 `verify-local --pack-dev` 共用的路径，最终 ZIP 需另行回读。接线前用既有合法产物、已知越界产物、隔离绕过和修复后回读确认检查确实生效。接入必经命令或 CI 需单独授权。
