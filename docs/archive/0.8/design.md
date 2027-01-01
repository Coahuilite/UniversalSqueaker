# US 0.8 的框架与官方管理端

机器完工时，宿主报告事件，声音包提供铃声，玩家选择用哪个包。三者可以来自不同模组。**提供内核、接入服务、贡献声音和管理设置分别授权。**

## 首发边界

目标为 RimWorld 1.7 / .NET 10。0.8 是破坏性更新，RC2 已预发布。本文保留设计依据，已采用的行为见[规格](../../specification.md)。[P0 决议](p0.md)约定行为，[运行记录](evidence.md)标明验证过的版本，[待办](../../../TODO.md)跟踪缺口。

- **玩家。** 官方包为支持的 Ratkin 提供默认音。原版窗口支持选包、播放模式、全局调节、动作开关、行为来源、恢复单项回退音和查看历史判定。修改能保存，重启后能读回。首发不含完整 VF1 编辑器、预设导入和逐字段数值编辑。
- **作者。** [XML 声音包](../../voice-packs-zh.md)可以直接引用游戏加载后的 `SoundDef.defName`。普通作者无需注册宿主。C# 通知、事实与调制扩展沿用公开接口。嵌入宿主可独立运行，移走管理端后恢复自己的偏好。
- **交付。** 官方包与嵌入包共享同批框架。官方首发只带原版窗口，其他模组启用 Icespar 不改变这一点。开发版保留可选适配器与自动回退。[本局分配和当前调音回查](p0.md#暂不开放)单独验收。
- **存档。** 框架不增加随档保存的组件。停用 US 后仍能读取存档。旧设置保留原样，不导入其他产品的配置。Worker 是本仓的[示例宿主](../../examples/EmbeddedHost.cs)，不能代替第三方集成验收。

## 按加载条件装箱

**开发按职责分层，发行按加载边界合并。** 独立模块可以单独编译、验证依赖，只有需要独立发现、装载、选装或维持二进制契约时才另发程序集。产品版本、作者 API 代际和引导协议各自演进。

[打包器](../../../scripts/pack-dev.mjs)把模组身份留在根目录的 `About/`，共用语言和图标放入 `Common/Languages/` 与 `Common/Textures/`。游戏版本相关的 `Assemblies/`、`Defs/` 与 `UsKernel/` 放入 `1.7/`。新增版本要分别验证游戏引用、目标运行时、发现路径和清单。

| 相对 `1.7/` 的文件 | 加载者与职责 |
| --- | --- |
| `Assemblies/UniversalSqueaker.Authoring.dll` | 游戏发现。公开声明、通知和扩展接口与原生 Def、Comp 外壳一起编译，回调转交获选内核。 |
| `Assemblies/UniversalSqueaker.Hosting.dll` | 游戏发现。登记宿主、验证发现层、选举内核、确认调用资格和管理范围。装配前不静态引用内核。 |
| `UsKernel/UniversalSqueaker.Kernel.dll` | Hosting 选定后加载。包含 Core 纯领域规则、运行时会话、发布、补丁和原生输出适配。Core 全部源码仍须能独立编译，不接触游戏类型、宿主或产品内容。 |
| `Assemblies/UniversalSqueaker.dll` | 仅官方包。游戏发现的 Mod 入口、管理补丁、原版窗口、玩家设置与官方内容。 |

嵌入宿主分发前三个 DLL 和自己的 `UsKernel/UsKernelManifest.xml`，另有宿主本身的入口与内容。官方包分发四个 DLL、官方清单和独立接入声明。嵌入框架不含官方 Mod、最终表定义、菜单或窗口，也不依赖任何 UI 适配器。官方开发版显式启用 Icespar 时才另带适配器和资源。

## 启动、接管与失效

1. [宿主入口](../../../Source/UniversalSqueaker.Hosting/UsHost.cs)在 Mod 构造时调用 `UsHost.Attach`。首个调用只触发一次全局选择。[引导层](../../../Source/UniversalSqueaker.Hosting/UsLocatorEntry.cs)按游戏实际加载目录核对全部启用模组，先排除发现层身份冲突。后续选举无法修复已经分裂的原生类型。
2. `UsKernelManifest.xml` 描述所提供的内核。接入需求可单独声明在 `UsKernelRequirement.xml`。只装配一份可信、兼容的 Kernel。落选或报价被拒不撤销有效需求。不兼容的调用者不能注册、声明、写入或提供通知。
3. `IsAccepted` 表示获准，定义、资源和配置就绪后 `IsReady` 才成立。装配失败时撤销本次接线，不再加载第二套内核，也不写入假默认值。
4. 官方包通过[管理资格判定](p0.md#同一个宿主如何工作)后统一管理。即使内核来自 Worker，玩家仍使用官方设置。宿主继续提供声音和事件，收起分配入口，保留私有文件。移除官方端并重启后，宿主恢复自己的入口和偏好。

## 官方端与中立框架

普通包和包内 `fallbacks` 按分配和精确目标供音。官方端获权后才[读取 VF1 与玩家覆盖](https://github.com/Coahuilite/UniversalSqueaker/blob/v0.8.2/Source/UniversalSqueaker.RimWorld.Entry/OfficialProfiles.cs)，通过[根音源接口](https://github.com/Coahuilite/UniversalSqueaker/blob/v0.8.2/Source/UniversalSqueaker/Core/Audio/IRootAudioSource.cs)按主体根和动作提供可选的最终表。没有官方内容时，普通包和包内备用仍能工作。

[声音服务](https://github.com/Coahuilite/UniversalSqueaker/blob/v0.8.2/Source/UniversalSqueaker.Kernel/RootAudioHost.cs)检查真实资源，发布不可变索引。已接入的对象在下次机会使用新索引，新增仅靠表接入的种族需要重启。提交后发布失败时保留可用快照，提示已保存待采用。选音顺序见 [D6](p0.md#回退与动作竞争)。

## 一次响应如何返回

[游戏适配器](../../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs)提供主体、时机和事实。Kernel 找到该实例的唯一会话，传入生效快照和 [IResponseOutput](../../../Source/UniversalSqueaker/Core/Responses/ResponseDecision.cs)。Core 决定资格、供音、冷却、抽取和调制。请求派发时，原生适配器再核对对象、位置和资源，返回回执给原会话结算。

| 回执 | 同次机会的处理 |
| --- | --- |
| `Rejected` | 预检拒绝，不推进派发保护。 |
| `AlreadyActive` | 已在播放，不刷新。 |
| `Indeterminate` | 只保护，不确认。 |
| `Dispatched` | 确认派发。玩家是否听到还需独立证据。 |

诊断保留本次判定，不重算、不重抽、不补播。新操作没有记录时，旧事件不能证明新操作已派发。

## 结束本局不等于结束内核

切换视图、转交物品或取消离场只需复核声音资格，仍在场的对象保留会话和冷却。确认退回主菜单、直接换档或新开游戏时，[结束路径](../../../Source/UniversalSqueaker.Kernel/NativeSessionEnd.cs)清理旧局的实例、持续音、观察和录制，阻止迟到回调挂回。即使新局复用编号也不得继承旧状态。进程保留服务与合法设置，不重复选举或安装补丁。

旧设计、阶段评审和决策表可从 `git ls-tree -r 5377bc7 docs/openspec/changes/us08-embedded-framework` 追溯。
