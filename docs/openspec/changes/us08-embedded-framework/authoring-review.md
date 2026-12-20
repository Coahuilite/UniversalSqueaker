# US 0.8 创作与分配设计复核

**0.8 首发范围已冻结。** 先让玩家装好后听见预期的声音，能改、能保存，也能安全退出。首轮[实机对照](../../../development/specification/kernel-evolution.md#实机选包与退局)已有结果，剩余工作见[开发清单](../../../../TODO.md#08x-embedded-framework)。角色分配和统一规则编辑器留给后续评审。

本文由 US 项目负责人维护，复核 `0.8.x` 的[设计](design.md)和[自主决策](decisions.md)。冻结时的文档基线为 `9ba9e51`，产品候选为 `18aa5ed`。下表区分本次交付与后续探索。[P0–P3 架构审阅](architecture-review.md)对照了动作身份、继承和分配方案的兼容成本，开发线采用的取舍见 [P0 决议](p0.md)。下文保留讨论依据，示例只讲语义。当前可用的 XML 见[作者指南](../../../voice-packs-zh.md)。

## 首发边界

2026 年 12 月 19 日冻结，目标为香港时间 12 月 20 日结束前发布。发布仍取决于该候选的实机验收、[交付核对与授权](../../../release-runbook-zh.md)。冻结后只处理下面的交付缺口和阻断这些行为的缺陷。

| 首发必须兑现 | 后续版本再评审 |
| --- | --- |
| 官方管理端让已支持的鼠鼠开箱有声。能选包、调整、关闭、重启后实际生效。VF1 统一运行时供音，仅 `Fallback` 调整跨动作优先顺序，见 [D6](p0.md#回退与动作竞争)。 | 自选兜底包、多级回退、VF1 存储与编辑器重构、用规则配置播放模式。 |
| 作者用现有动作和录音做出可播放的 XML 包，按 `SoundDef.defName` 自由引用。保留缺失和用途不符的提示。已有扩展动作、通知和嵌入宿主能独立工作。 | 统一成 `UsRuleDef`、调整全部标签、选举后动态生成内置 Def、重做条目身份、动作与事实的声明及继承。继续按模组装载，不增加热重载。 |
| 保留已有选包、调音、作者来源和玩家覆盖。官方管理端只交付[原版窗口](p0.md#交付边界)。官方端与嵌入宿主按 [D7](p0.md#交付边界) 共用同批框架，隔离故障。同一机会至多响应一次，移除官方端后可恢复宿主偏好。 | 按名字、角色条件或单个实例做分配，跨作者拆分来源，新建可视化规则编辑器、关系图、更新比较和 XML 导出。 |
| 退役旧 `SqueakerMod` 句柄，无旧配置兼容任务。切局、退局、卸载不污染存档。 | 不为兼容撤回的旧目标增加迁移器。其他产品接入需另行安排。 |

**原版管理范围。** 玩家能管理分配，调节全局播放和常用动作，选择目标的行为来源，恢复单独静音的回退音，按实例查看历史判定。首发保留已有精细覆盖的读写语义，不提供完整 VF1 编辑器、预设导入或逐字段数值编辑。Icespar 适配器和切换机制保留在源码中。

**冻结时的差距。** 旧句柄仍参与管理端识别，裸名仍经过归属索引，实际选包、派发、听感和退局证据也未齐。保留现有候选作对照，修复后在待交付文件上复验。若要改变以上边界，由维护者明确决定。

**实施进度。** `18aa5ed` 上已核对模板选包、播放模式与默认音编辑。`22d51a6` 已退役旧句柄和音源归属限制，确定动作身份、设置继承与缺声让位规则。[实测](../../../development/specification/kernel-evolution.md#p0-实机对照)覆盖宿主接管、私有偏好恢复、保存重试和正常退局。首发候选 `8dee350` 的[原版窗口](../../../development/specification/kernel-evolution.md#原版窗口实机对照)和[有声实机对照](../../../development/specification/kernel-evolution.md#首发有声实机对照)补齐了选包生效、冷启动、关闭与内置采矿动作竞争的证据。下文保留当时的讨论。未实施的扩展仍按[后续优先级](architecture-review.md#p2-增量开放)处理。

## 先记住玩家和作者各自要做什么

| 场景 | 维护者方向 | 还要分清的事 |
| --- | --- | --- |
| 装好 US 和官方支持的种族 | 无需另找声音包就有合适的声音。官方管理页分开展示，框架按声音包处理。 | 官方内容怎么展示、玩家怎样覆盖、运行时怎样选音。 |
| 给已有动作配音 | 作者知道动作和 `SoundDef.defName` 就能引用声音。声音包是随模组加载的 XML，本轮不支持热重载。 | 持久化选择需要包身份。框架内部区分声音条目不必要求作者逐条命名。 |
| 扩充动作 | XML 表达数据、条件和调音。C# 提供游戏里真实发生的事。子动作默认继承设置，允许玩家显式覆盖，不自动借用父动作的声音。 | 设置继承、条件成立、找到可用声音分别判断。 |
| 只想改一部分 | 动作、对象和具体实例都有使用场景。普通创作者无需先学会全部底层机制。 | 原创角色可能有专属定义，也可能靠模组逻辑认出。先确定玩家要选的是谁。 |

**兼容边界已确认。** 本轮只涉及 US，未发布的接口和旧配置可断开，不需要旧配置兼容。`SqueakerMod` 已决定退役。[决策 05](decisions.md)保留旧物理句柄的动机不再成立。`18aa5ed` 的 [UniversalSqueakerMod 入口](../../../../Source/UniversalSqueaker.RimWorld.Entry/UniversalSqueakerMod.cs)当时仍声明 `US.SettingsHandle = SqueakerMod`，[UsHost](../../../../Source/UniversalSqueaker.Hosting/UsHost.cs)当时还用这个值判定管理端。单改类名或文件名不能完成退役。这个决定不授权覆盖旧文件、改写存档或改动其他产品。

## 官方默认声音与播放模式

VF1 是候选中按种族保存动作到声音映射的表。以鼠鼠为例，[Ratkin 表](../../../../Defs/VF1_Ratkin_FallbackProfile.xml)把 15 个动作映射到 7 个 [US_Voice 定义](../../../../Defs/VF1_Ratkin_Voices.xml)，复用原版豚鼠等录音。与本仓库历史 `a291ecb` 对照，动作映射和音频参数有历史来源。维护者要保留的是开箱即用的体验。表文件、专用编辑器和独立供音路径都是可重新审阅的实现选择。

**分配只记录玩家给谁选了哪些包。** 安装一个包让它可供选择，在管理页给鼠族勾选该包才建立分配。切换模式保留这个选择。普通包引用游戏原版录音也仍属于普通包。VF1 为受支持的种族提供最终回退，无需伪造一次玩家勾选。

**0.8 复核结论。** [D6 的四种模式对照](p0.md#回退与动作竞争)取代冻结时按单个动作讨论回退的提案。选择器可以共用，但把 VF1 直接放进普通种族包池会改变原版和混音的结果。自定义兜底包失效后要保留空白还是恢复官方默认，留待该功能立项时再定。

## 自由引用和条目身份

`18aa5ed` 的 `BindReference` 曾在按名字查找后核对来源。可选的 `core/`、`self/` 和指定包名只能拒绝来自其他提供方的同名声音，不能从多个同名定义中改选一个。[现行绑定器](../../../../Source/UniversalSqueaker/Runtime/UsAudioBindings.cs)按 `SoundDef.defName` 取最终对象。修改设置仍需要相应所有者的授权。

| 信息 | 用途与简化提案 |
| --- | --- |
| 声音名 | 直接用 `defName` 并沿用游戏的最终解析结果。缺失声音、用途不符的地图或镜头音效仍需能定位。 |
| 包身份 | 玩家选择以[包目录](../../../../Source/UniversalSqueaker/Game/VoicePackDirectory.cs)的 `packageId:defName` 持久化。去掉声音的来源限定不会消除包选择或宿主写入权限。 |
| 条目身份 | [声明展开](../../../../Source/UniversalSqueaker/Core/Definitions/DefinitionCatalog.cs)生成 `auto:<动作>:<原始声音引用>`。同动作同声音、不同调音仍会撞键。候选的持续播放、稳定排序、诊断等需要能区分条目。自动键只在本次加载中使用。需要区分同一声音的多个变体时写不同的显式键。 |
| 索引 | 每次加载定义时完成绑定，保留频繁使用的目标、动作和声音查询。玩家改选择只改筛选。删掉重复的查询和重建前须确认用途，静态包本身不能证明删索引会更快。 |

已有录音可以使用[录音示例](../../../examples/RecordedVoice/)的 `AudioGrain_Folder`。游戏处理目录内的录音。简单映射不必暴露每个底层选项，进阶作者仍能分别控制权重和条件。

## 动作已有 Def，身份仍有多套

**纠正最初判断。** `d5f781b` 已有 `UsActionDef`，`9083105` 已校验完整动作身份，`5f1d4e4` 可追到通知入口。[实际编译项](../../../../Source/UniversalSqueaker.RimWorld/UniversalSqueaker.RimWorld.csproj)通过 `US_DISCOVERY_CONTRACT` 纳入 [UsActionDef 和 UsNotificationDef](../../../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs)。前者把 XML 的 `<key>` 读到 `declaration.Key`，后者有 `actionId`。[适配器](../../../../Source/UniversalSqueaker.Kernel/ContractAdapter.cs)转换声明后，[目录](../../../../Source/UniversalSqueaker/Core/Definitions/DefinitionCatalog.cs)按字符串注册，[内置动作](../../../../Source/UniversalSqueaker/Core/Definitions/BuiltInPawnContracts.cs)则由 C# 直接建表。

能追到的是既有实现被沿用。没有证据把多套身份归因于维护者要求 XML 调音、C# 入口、框架中立或兼容旧配置。最初提案只用 `defName`。P0 保留完整动作 ID，在省略 XML 的 `key` 时用 `packageId/defName` 推导身份。需要保住的是原生事件接入、跨模组引用、条件求值和通知结果，没发现这些能力必须依赖作者重复填写身份。

**选举胜方生成内置 Def 的提案。** 以 1.7.5041 rev1065 原版源码静态核对，`LoadedModManager.CreateModClasses` 期间已有机会通过 `UsHost.Attach` 参加选举。`PlayDataLoader.DoPlayLoad` 中的 `DefGenerator.GenerateImpliedDefs_PreResolve` 可供胜方在交叉引用完成前用 `AddImpliedDef` 注册。这个时间点已赶不上 XML 补丁和 `ParentName`。还要处理[声明归属](../../../../Source/UniversalSqueaker.Kernel/ContributionAccess.cs)要求的 `modContentPack`、原 C# 登记去重、内置名称冲突和无管理端宿主。候选实测使用的 1.7.5028 rev893 没有验证过这条新路径。

## 继承、条件与声音

**维护者方向。** 保留一个可多级继承的 `baseAction`，仅负责设置继承和界面归类。条件由作者自由组合。只配 `Eat` 时沿用原来的 `Eat`，作者给具体阶段配音后才有该阶段的响应。`18aa5ed` 曾把父子条件自动相与。开发线现在要求子动作自己声明完整条件，见 [P0 的继承与竞争](p0.md#作者能依赖哪些含义)。

| 问题 | 待审的具体做法 |
| --- | --- |
| 玩家禁用了父动作，能单独打开子动作吗？ | 可继承字段逐项向上找最近显式值。`false` 和 `0` 有效，清除覆盖后恢复继承。子项可以单开，全局关闭等限制仍有效。各动作独立记自己的冷却，是否读写共享冷却另计。 |
| 能直接给 `IsSleeping` 配音吗？ | 探索只向作者暴露一类可引用、可配音的动作。今天的 `SleepState` 和 `Sleep` 示范了额外包装的成本。底层仍须有人观察睡眠。持续睡眠、刚睡着、睡眠中间隔发声要区分。 |
| 引用一个动作，会播放它吗？ | 提案让 `condition` 用同一种 `ref` 引用本模组或其他提供方的条件。只取本次的真、假或未知，不执行被引用动作，不把玩家静音、冷却、随机结果计入事实。无需同时引入独立的复合事实 Def 和另一套触发器语法。 |
| 条件能按顺序执行流程吗？ | 有序短路只影响一次求值。跨时刻顺序、次数和中断需要提供者保留历史。事件要能唤醒间接引用者，状态要有重新检查的时机。装载时分别检查继承与引用的循环。 |
| 无声动作会不会挡住有声动作？ | 条件可被引用，无配音时不参与声音竞争。[候选决策](../../../../Source/UniversalSqueaker/Core/Responses/ResponseDecision.cs)先选条件成立的动作，再取声音。提案在竞争前只判断有无适用供音，不提前抽签。静音、冷却或抽签失败后不能擅自改播另一条。父子都有声音时如何竞争仍待定。 |

**用具体事件检查语义。**

- 进食可以分成准备、执行、完成。`IngestionProcess` 为真且未执行，不能证明 Pawn 正在赶往食物。`Thing.Ingested` 返回一次和整个作业完成也有区别，一个作业可以吃多口，中断清理不代表完成。子动作需要准确的观察依据。
- 火炮的装填、发射、退壳可由外部提供者分别报告。退壳可以归在火炮动作下，无须同一刻还满足「正在发射」。穿甲弹发射可以组合发射事件和弹种条件。如果需要证明先装填再发射，应由能观察过程的一方提供依据。

**界面提案。** 首次配音只选对象、已有动作和声音。在进阶入口再展开条件、来源、继承和调音。只供引用且没有声音的动作是否默认隐藏，有别于能否给它第一次配音。作者调音还受[写入范围](../../../development/specification/open-issues.md#普通调用者与宿主写权)约束，现有 `QueueRaceOverride` 是整行写入。

## 角色和实例

**用一次分配来区分需求。** 「只有在进食完成时才叫」细分的是动作。「让所有灰风用这个包」选择的是对象。「这局选中的灰风，只有吃饭时换成这段声音」同时限制了实例和动作。为每个角色复制一套 `Select`、`Eat` 等动作会让作者反复声明同一个身份条件。

**候选的边界。** [ResolvePackSubject](../../../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs)识别 `ThingDef` 或 `WorldObjectDef`，Pawn 按种族，可细到受支持的 `XenotypeDef`。[分组代码](../../../../Source/UniversalSqueaker.Kernel/VerseDefinitionCollector.Groups.cs)用到 `PawnKindDef` 不代表[包选择](../../../../Source/UniversalSqueaker/Core/Configuration/BehaviorConfiguration.cs)也认它。[原生响应](../../../../Source/UniversalSqueaker.Kernel/NativeSubjects.cs)已有实例键，作用是区分本局响应主体，未提供跨读档的个人分配。

**看生成之后。** 原版 1.7.5041 rev1065 的 `PawnGenerator.TryGenerateNewPawnInternal` 从请求的 kind 取得种族，直接设阵营时可以保留 kind。普通类人后来通过 `Pawn.SetFaction` 加入玩家阵营时，在非任务借住等条件下可能改成阵营的 `basicMemberKind`。`Pawn.ExposeData` 保存的是当时的 kind。每个模组都要看实际入队和复用路径。

| 1.7 案例与可复查入口 | 角色怎么被认出 | 对配音分配的含义 |
| --- | --- | --- |
| 渡鸦 `ZuoYao.RavenRace` 1.1.7，`Defs/Features/CustomPawn/<角色>/PawnKind.xml`，`GameComponent_SpecialPawnUnlocks` | 七位共用 `Raven_Race`，各有 `Raven_PawnKind_*`。名册分别生成预览与实机 Pawn，直接设阵营，回收后可复用，必要时恢复 kind。 | 给 Binah 这一类角色配音可按 `Raven_PawnKind_Binah`。只给名册中的那一位则要区分同 kind 的其他实例。名册私有记录不能当成通用接口。 |
| 灰风 `local.graywind` 0.2.1，`Defs/FixedPawnDefs/GrayWind.xml`，`GrayWindUtility.IsActualGrayWind`，`GrayWindRecallUtility.Recall` | `GrayWind` 是声明唯一的 `FixedPawnDef`，`GWFixedHuman_GrayWind` 用 Human 生成。真身判定接受 `GrayWind_Identity` 或 `GrayWind_VirtualNervousSystem` 任一 Hediff。召回会销毁原 Pawn 并清理注册，允许重召。 | 角色配音可以跟随作者的真身条件，实例覆盖应明确是否随原 Pawn 终止。较宽的 `IsGrayWind` 会认其他特性或血液标记。即便真身标记也不能证明带标记的复制体已排除。 |
| 伊蕾娜 `ElainaSyalisSparkle.ElainaMilira`，About 未标版本，`1.7/Defs/Elaina_Pawn.xml`，`GameComponent_ElainaVisit.Join`，`ElainaXenoGuard.Her` | 招募后必要时恢复 `Elaina_Kind`。基础判定看 kind，其他子系统还看 `Elaina_MagicPower`。启用 Biotech 和 `Ancot.MiliraRaceGenePatch` 时，复制补丁可标记同 kind 复制体并剥离专属基因，异种判定另行排除它。 | 选「所有同 kind」和「只认本尊」有可观察的区别。不能把可选基因或某一子系统的例外当作所有安装都具备的角色定义。 |

这些结论来自模组 XML 和程序集的静态阅读，未运行游戏、外部生成库或兼容组合。未发现这几个模组显式接入 US。版本或依赖变化时须复查相应入口。

**PM 提案，尚未定案。** 先让作者为一组动作共用一个对象条件。普通场景直接选已有定义，特殊身份可由能认出角色的提供方报告。让玩家在目标下选择整包，按需再细到某个动作。继承包选择时，子动作仍只查自己的声音。无需在框架里硬编码上表的角色名、私有字段或兼容补丁。

**后续设计线索。** 作者能用条件表达某类角色。重召后的灰风、伊蕾娜的复制体是否命中，取决于作者选择的条件。玩家也可以给普通包指定适用对象，例如把一套声音分给所有当前称呼为风信子的鼠鼠，另一套给金鸢尾兰。只选同名者中的某一位才需要实例身份。称呼、原名和翻译后的显示文本需分开核实。重名、改名、同类覆盖的优先级和跨读档寿命尚未决定。不能从本局对象编号推导跨存档身份或向存档写入 US 永久数据。

## 后续设计备忘

**先保留玩家想做的事。** 方案可以用甲的配音和乙的调音，玩家只改夜眠音量，清除后再按来源取值。跟随按组，修改按项。复制保留当时的值，跟随保留引用。固定为当前值和清除覆盖今天可能听起来一样，作者更新后结果不同。没有实际需求支撑逐字段跨任意规则跟随，暂不做。父动作上的玩家设置与子动作上的作者推荐冲突时，优先顺序仍待决定。

**候选模型。** 探索用一种命名规则表达条件、动作配置和来源关系。作者按动作合写声音与调音，采用者可分别读取。管理页可按用途展示同一规则，需单独知道哪些方案被采用。被引用、条件成立、参与选音、确实播放分别判断。条件引用只读取事实。配置继承不改配音目标。声音变体的权重、录音修正和动作调音各有作用范围。互相读取不同字段可能没有递归，循环要看实际读取的数据。

**创作练习的限度。** 三种写法用同一道题，三种模型各独立交一次首稿。九份都满足八项配置和三项理解要求。合写时每份填写六次动作目标，分写时为十一次。五份提到 `baseAction` 的归类或继承范围。练习只说明这道题的书写量和歧义线索，不能判定真人偏好、运行正确性或选定标签。保留 `matches`、`forAction`、`soundsFrom`、`tuningFrom` 与按位置解释 `ref` 的对照，停止扩充题目。

**管理端的价值假设。** 从最近一次响应回到对象和动作，看清声音、参数来源，预览改动范围，再做局部调整。预览与运行共用解析语义，不能消耗正式随机序列或写入冷却。玩家无需理解图或 XML。先用真人操作确认现有界面哪里难用，再决定需要哪些工具。
