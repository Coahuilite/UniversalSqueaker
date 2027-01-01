# Universal Squeaker 0.8 规格

## Purpose

本规格定义 **Universal Squeaker 0.8.x**（当前基线 `US 0.8.6` / `Framework 0.8.7`，Bootstrap 协议 `1`，RimWorld 1.7 / `.NET 10` / Harmony）的对外行为契约，合并了已完成实施并定型的死活分层、透明 `SHA-256` 完整性校验、原生 `ModSettings` v2、多运行域隔离、开关双态与 P1 作者调参基线。

实现入口见[子系统导航](development/subsystems.md)与[实现地图](development/specification/implementation.md)，构建与六域验证见[构建说明](build-and-debug.md)，版本运行记录见[历史证据索引](archive/README.md)。已退役的 0.8.2 旧基线（Hosting/Authoring/Kernel 三件套、四模式回退、VF1 表与 v1 设置）归档在标签 [`v0.8.2`](https://github.com/Coahuilite/UniversalSqueaker/blob/v0.8.2/docs/specification.md)。

## Requirements

### Requirement D7 · 交付与接入

US 采用**死活分层**交付：

- **死层（不可热更，随外部宿主冻结）**：`1.7/Assemblies/UniversalSqueaker.Bootstrap.dll`（固定版本 `1.0.0.0`）与随嵌入包提供的约 200 行薄源码 `SDK/`（`UsClient.cs`、`Configuration.cs`、`Observations.cs`）。Bootstrap 仅持有稳定的原生壳类型（捕获原始 `XmlNode` 交由 Framework 解析）、作者回调接口、候选核验选举与 `Resolve(id, major)` 绑定；不含文件 IO、设置逻辑或后台重试泵。
- **活层（每进程唯一）**：`1.7/UsFramework/UniversalSqueaker.Framework.dll`（置于原版自动发现目录外），包含纯 BCL `Core`、原生游戏适配器、运行域、XML 语法演进与可扩展能力。
- **平等消费者**：官方 Mod 另含 `1.7/Assemblies/UniversalSqueaker.dll`、`About/`、`Common/` 与含 `Requirement` + `Candidate` 的 `1.7/UsFramework/Manifest.xml`；嵌入包仅含 Bootstrap、Framework、`Candidate` 清单、`LICENSE`、`framework-sdk-zh.md` 与 `SDK/`。纯 XML 声音包无需携带 C#、Bootstrap 或 SDK。

#### Scenario · 透明 SHA-256 核验与选举

- **WHEN** 任意宿主在自己的 `Verse.Mod(ModContentPack)` 构造函数中调用 `UsHost.Attach(content)`。
- **THEN** Bootstrap 扫描所有活动 `LoadFolders.xml` 目录中的有效清单与候选，逐份核验 `target`、`protocol`、`version`、`buildTimeUtc`、PE 元数据及实际 DLL 字节的真实小写 `SHA-256`（不做进程内离线 PKI 验签）。合并同目标、同协议、同版本、同摘要的副本，排除同版同刻不同摘要的歧义组，按“覆盖兼容宿主数 → Framework 版本 → 构建时间”降序至多装载一份 Framework。GitHub Releases 公示 `SHA256SUMS.txt`，官方「关于」窗口透明展示已加载三组件的版本、提供者 Mod 与 `SHA-256`。

#### Scenario · 载体与准入分离及调用者隔离

- **WHEN** 首调宿主自身需求不兼容或自带候选被拒，另有合法候选服务其他宿主；或非所属 CLR 程序集尝试调用另一个宿主的 `UsHostBinding.Resolve`。
- **THEN** 候选提供与宿主准入相互独立：即使首调者被拒，选举仍须为兼容宿主完成；拒绝结果非阻塞提示且不影响主菜单与读档。`IsAccepted` 表示准入，`IsReady` 表示服务、定义、资源与本域配置就绪。`UsHostBinding.Resolve(id, major)` 校验真实调用程序集，拒绝跨程序集盗用。主菜单切换语言时由原引导器复核同一安装并原位重绑原生资源，不重新选举、不重装补丁。

### Requirement D1 · 产品自治与主动委托

每个获准宿主在 Framework 中拥有独立的运行域（`RuntimeDomain`），默认各自自治。官方 US 仅作为平等消费者管理自身及普通 XML 声音包，不因同装或提供 Framework 自动接管其他宿主，也不提供反射界面接管机制。

#### Scenario · 自治与自愿委托

- **WHEN** 独立嵌入宿主提供或共享 Framework，默认使用自身原生 `ModSettings`；随后选择在注册 `OnCatalog` 前调用 `client.DelegateTo("coahuilite.universalsqueaker")`，之后再撤回委托或卸载官方 US。
- **THEN** 委托前双方设置与开关完全隔离。委托生效期间，该宿主内容进入受托域统一管理，不再由私有域重复派发。受托方缺席或撤回委托后，重启恢复宿主原有自治偏好。配置文件互不导入。

### Requirement D2 · 分配、配置提交与持久化

设置采用 **v2 原生 `ModSettings` 基线**（`responseConfigurationFormat=2`，来源快照格式 1、语义 1），经 RimWorld 原生 `LoadedModManager.ReadModSettings` / `WriteModSettings`（`SafeSaver.Save`）持久化。独立宿主自治保存自有 `ModSettings` 并通过 `UsClient.Publish(UsSnapshot)` 发布本域快照。

#### Scenario · 写入避让、高版本只读与发布重试

- **WHEN** 编辑触发保存时游戏正处于活跃 `Scribe` 会话（`Scribe.mode != LoadSaveMode.Inactive`）；或读取到无法识别的未来格式号/损坏配置；或配置已落盘但运行时发布失败。
- **THEN** 活跃 `Scribe` 期间延迟落盘并在安全时机合并重试；遇到未来格式号或无法解析的配置文件时保留原件、拒绝覆盖并暂停受影响域（只读拒写）；已落盘但发布失败时保留已提交状态，重试发布不重复写盘。清空目标的最后一项包分配保留显式空选择，与未决定、缺包和停用播放严格区分。

### Requirement D3 · 资源身份与持续授权

供音 SHALL 仅来自已分配包的常规条目，以最终加载的 `SoundDef.defName` 为准，核对可播放性、上下文、年龄与精确域。普通包可显式引用原版 `SoundDef`；历史 VF1 最终回退表与包内 `<fallbacks>` 不再供音。

#### Scenario · 启动时被拒绝的声音恢复可用

- **WHEN** 已接纳的包引用了加载中的声音，随后原提供方的同一声音对象在启动收尾、开局或读档就绪时通过完整音频池检查。
- **THEN** 恢复原声明对应的可播放候选，保留分配、年龄和目标限制。再次打开设置时显示当前可用状态。未通过检查的声音继续隔离。

#### Scenario · 跨域持续音隔离与回收

- **WHEN** 设置或分配变化，或原生音频句柄失活，或另一运行域在同一主体上触发播放。
- **THEN** 持续音仅认原运行域、来源包、条目键与实际 `SoundDef`，其他包同名声音不能续播；句柄失活后清槽释放且不重复请求停止；不同运行域的持续音互不抢占，单域内仍按动作优先级决定是否替换。

### Requirement D4 · 动作身份与通知

动作与通知 MUST 共用全局唯一完整 ID（内置动作以 `us.core/` 为前缀并支持简写；原生 `UsActionDef` 省略 `key` 时默认取 `packageId/defName`）。获准宿主在构造函数定义收集前登记 C# 通知。

#### Scenario · 冲突裁决与域内路由

- **WHEN** 多份有效声明占用同一完整 ID；或两个运行域共用同一内置动作/显式通知。
- **THEN** 冲突项均不可用，调换加载顺序不能选出胜者；无效声明不能抢占有效 ID。原生事件可分别进入各合格域；显式 C# 通知按已核验的声明归属（含有效委托关系）路由，不跨无关域广播。处理返回 `true` 仅表示输入已受理，不等同于已派发或实际听见。

### Requirement D5 · 行为继承与目标动作调参

行为配置 SHALL 逐字段解析：玩家覆盖优先于作者行为来源，作者行为来源优先于动作默认值；同层内由宽到窄（种族 → 精确异种）、由祖先到子项（沿 `baseAction`）。省略表示继承，显式 `false` 与 `0` 均保留。

#### Scenario · 目标动作级概率与共享冷却

- **WHEN** 作者在 `UsBehaviorSourceDef` 中为点名动作声明可选的 `chance`（`0..1`）、`checkSharedCooldown` 或 `writeSharedCooldown`，或包声明 `defaultVolume` / `recommendedBehaviorSource`。
- **THEN** 三项调参仅在明确点名动作上生效（不自动传播到第三方子动作，玩家覆盖与预设不接受这三项），注册期拒绝为纯真实时间动作设置 `checkSharedCooldown`。`UsVoicePackDef` 的 `defaultVolume` 作为省略单条音量时的包级默认倍率；`recommendedBehaviorSource` 仅向同域精确目标提供可选查看与显式确认入口，不静默绑定或覆盖玩家选择。

### Requirement D6 · 供音与动作竞争

播放状态仅保留 **`Enable`** 与 **`Disable`**（旧版 `Fallback` / `Vanilla` / `Remix` 四模式已退役）。同一主体的每次机会在**每个运行域内** MUST 至多派发一次，不同运行域允许同时播放并各自维护音量、听距、冷却与持续音。

#### Scenario · 域内竞争与输出回执

- **WHEN** 运行域处于 `Enable`，且同一主体有多个满足条件的动作。
- **THEN** 按优先级降序、完整 ID 序数升序预检：角色动作先查精确异种常规包、再查种族常规包；缺声记 `NoBoundAudio`、不占冷却并继续下一个候选。选出首个有声动作后，若被禁用、冷却、概率、说话能力或输出失败拦下，本次机会即在该域结束。输出回执严格区分 `Rejected`、`AlreadyActive`、`Indeterminate` 与 `Dispatched`；查阅历史记录不触发重抽或补播。`Disable` 阻止本域新播放并停止本域持续音，保留既有分配与参数。

### Requirement D8 · 实例与游戏会话

运行时会话 MUST 按当前 `Game`、运行域与主体实例严格隔离。US 不向 RimWorld 存档写入永久业务组件，卸载 US 后存档保持可加载。

#### Scenario · 离场防取消与退局清理

- **WHEN** 第三方前缀取消 `Pawn.DeSpawn`，或玩家取消退局、切换视图、真正退回主菜单或读取另一存档。
- **THEN** 确认原版离场实际执行且局次未变才释放实例；仍在场的有效实例保留会话与冷却。真正结束本局时清理所有域的实例、持续音、观察状态与历史记录，阻止迟到回调或编号复用污染新局；进程级服务与补丁保持存活，不重复选举。

### Requirement P1 · 官方原版窗口

官方 Mod SHALL 独立提供完整的 RimWorld 原版设置窗口（不依赖任何外部 UI 库；可选 Icespar 侧栏本轮保持离线），提供目标与包检索、包分配、`Enable`/`Disable` 开关、全局音量/频率/听距控制、说话能力与彩蛋开关、按目标相关性过滤并按 `baseAction` 分组的动作列表（支持「全部动作」与完整 ID 检索）、行为来源选择与「查看并采用推荐行为来源」确认流程、近期判定诊断，以及展示已加载三组件版本/来源/`SHA-256` 的「关于」窗口。

主菜单使用 **Universal Squeaker** 全称，选项快捷入口和窗口标题使用 **US 语音 / US Voices**。分配提示在页面内显示。关闭窗口不代表已选择，未决定的对象仍可提示。明确取消最后一项分配后不再为该对象提示。提示本身不改变分配、播放开关或音量。

## 玩家设置与升级

设置保存在 RimWorld `Config/` 目录下，格式号独立于游戏版本与 US 版本：

| 文件（游戏 `Config/` 下） | 归属 |
| --- | --- |
| `Mod_<folder>_UniversalSqueakerMod.xml` | 官方管理端（v2 原生 `ModSettings`，`responseConfigurationFormat=2`）。 |
| 各自治宿主自己的原生 `ModSettings` 文件 | 未委托的独立嵌入宿主，遵循宿主自身 `Verse.Mod` 持久化命名，与官方设置互不干扰。 |

- 文件缺失时从默认值初始化（默认 `Enable`）；本地副本与 Steam 订阅并存时仍以声明 `packageId` 识别包与设置归属（忽略临时 `_steam` 后缀）。
- 遇到不支持的未来格式号、无法读取或解析的 XML 时保留原件、拒绝覆盖，并暂停对应运行域。
- 历史 `v1` 自动迁移、`.v1.bak` 备份与 `VF1` 私有回退表已退役；从 `v0.8.2` 升级的玩家建议先退出游戏备份旧配置，再以 v2 基线重新配置。

## 变更与追溯

- 架构边界与验证红线见 [AGENTS.md](../AGENTS.md#development-and-delivery-boundaries) 与[构建说明](build-and-debug.md)。
- 外部契约或高风险行为变更按已安装 WLAM 技能（或[变更方法](development/specification/changes.md)）执行；发布与公示见[发布流程](release-runbook-zh.md)。
- 历史演进记录留存在 [P0-2](development/specification/p0-2.md)、[P0 规格差异归档](development/specification/p0-delta.md)、[P1 调参设计记录](development/specification/p1-authoring.md) 及[按版本归档证据](archive/README.md)。
