# US 0.8 创作与分配设计复核

**接着讨论时，从[角色和实例](#角色和实例)开始。** 玩家把声音给了灰风，再次召唤后要不要跟过去？给了伊蕾娜，复制体应不应该一起变？这两问能区分「给这个角色配音」和「只改我选中的这个人」。

本文由 US 项目负责人维护，复核 `0.8.x` 的[设计](design.md)和[自主决策](decisions.md)。以 `5f9501b` 为阅读基线，开发候选仍是 `18aa5ed`。**维护者方向**用来约束下一轮设计，**提案**仍需审阅。示例只讲语义，不能直接当成可用 XML。改变接口、实现或证据时回查相应章节。任务和验收统一见[开发清单](../../../../TODO.md#08x-embedded-framework)。

**开发进度。** [既有验证](../../../development/specification/kernel-evolution.md#08x-开发候选)覆盖纯 Core、装箱和原生装载。录音模板成功挂载，Worker 的通知回执为 `Ineligible`、`NotRequested`，只观察到未派发分支。仍需证明玩家选包后重开生效、符合条件时实际出声以及退出清理。这些证据没有覆盖下文的改动提案。

## 先记住玩家和作者各自要做什么

| 场景 | 维护者方向 | 还要分清的事 |
| --- | --- | --- |
| 装好 US 和官方支持的种族 | 无需另找声音包就有合适的声音。官方管理页分开展示，框架按声音包处理。 | 官方内容怎么展示、玩家怎样覆盖、运行时怎样选音。 |
| 给已有动作配音 | 作者知道动作和 `SoundDef.defName` 就能引用声音。声音包是随模组加载的 XML，本轮不支持热重载。 | 持久化选择需要包身份。框架内部区分声音条目不必要求作者逐条命名。 |
| 扩充动作 | XML 表达数据、条件和调音。C# 提供游戏里真实发生的事。子动作默认继承设置，允许玩家显式覆盖，不自动借用父动作的声音。 | 设置继承、条件成立、找到可用声音分别判断。 |
| 只想改一部分 | 动作、对象和具体实例都有使用场景。普通创作者无需先学会全部底层机制。 | 原创角色可能有专属定义，也可能靠模组逻辑认出。先确定玩家要选的是谁。 |

**兼容边界已确认。** 本轮只涉及 US，未发布的接口和旧配置可断开，不需要旧配置兼容。`SqueakerMod` 已决定退役。[决策 05](decisions.md)保留旧物理句柄的动机不再成立。候选的 [UniversalSqueakerMod 入口](../../../../Source/UniversalSqueaker.RimWorld.Entry/SqueakerMod.cs)仍声明 `US.SettingsHandle = SqueakerMod`，[UsHost](../../../../Source/UniversalSqueaker.Hosting/UsHost.cs)还用这个值判定管理端。单改类名或文件名不能完成退役。这个决定不授权覆盖旧文件、改写存档或改动其他产品。

## 官方默认声音与播放模式

VF1 是候选中按种族保存动作到声音映射的表。以鼠鼠为例，[Ratkin 表](../../../../Defs/VF1_Ratkin_FallbackProfile.xml)把 15 个动作映射到 7 个 [US_Voice 定义](../../../../Defs/VF1_Ratkin_Voices.xml)，复用原版豚鼠等录音。与本仓库历史 `a291ecb` 对照，动作映射和音频参数有历史来源。维护者要保留的是开箱即用的体验。表文件、专用编辑器和独立供音路径都是可重新审阅的实现选择。

现有[选择链](../../../../Source/UniversalSqueaker/Core/Audio/SqueakPoolRegistry.cs)已规定 Pawn 的声音优先级。

| 玩家模式 | 候选的选音语义 |
| --- | --- |
| `Vanilla` | 只用内置默认声音。这里的名称不表示一切由 Core 提供的 `SoundDef`。 |
| `Fallback` | 依次取可用的异种包、种族包、精确目标的包内后备、官方默认。 |
| `Remix` | 从有声音的层中等概率选层。单层塞进更多条目不会增加该层的份额。 |
| `Disabled` | 关闭响应。 |

**提案。** 让官方包沿用普通包的声明、绑定和播放路径，选择时保留「官方默认」的角色。直接混入普通种族池会改变 `Vanilla` 和 `Remix` 的结果。无需再加一套优先级。仍要决定玩家自建表、逐动作清空和恢复默认怎样表达，以及只有官方默认时如何让种族获得响应能力。只装嵌入宿主时不要求存在官方内容。

## 自由引用和条目身份

候选已支持裸名。[BindReference](../../../../Source/UniversalSqueaker/Runtime/UsAudioBindings.cs)先用游戏的 `DefDatabase<SoundDef>` 按名字查找，再核对[音频来源索引](../../../../Source/UniversalSqueaker/Core/Audio/AudioSourceIndex.cs)所记录的身份。可选的 `core/`、`self/` 和指定包名只能拒绝来自其他提供方的同名声音，不能从多个同名定义中改选一个。**维护者要自由引用。** 谁提供声音和谁有权修改某个声音包是两件事。

| 信息 | 用途与简化提案 |
| --- | --- |
| 声音名 | 直接用 `defName`。去掉来源前缀和只服务于来源断言的校验。缺失声音、用途不符的地图或镜头音效仍需能定位。重名时是否完全沿用游戏的结果需明确。 |
| 包身份 | 玩家选择以[包目录](../../../../Source/UniversalSqueaker/Game/VoicePackDirectory.cs)的 `packageId:defName` 持久化。去掉声音的来源限定不会消除包选择或宿主写入权限。 |
| 条目身份 | [声明展开](../../../../Source/UniversalSqueaker/Core/Definitions/DefinitionCatalog.cs)生成 `auto:<动作>:<原始声音引用>`。同动作同声音、不同调音仍会撞键。候选的持续播放、稳定排序、诊断等需要能区分条目。可考虑只在本次装载期间分配内部身份，逐项核对消费者后再定是否保留作者键。 |
| 索引 | 每次加载定义时完成绑定，保留频繁使用的目标、动作和声音查询。玩家改选择只改筛选。删掉重复的查询和重建前须确认用途，静态包本身不能证明删索引会更快。 |

已有录音可以使用[录音示例](../../../examples/RecordedVoice/)的 `AudioGrain_Folder`。游戏处理目录内的录音。简单映射不必暴露每个底层选项，进阶作者仍能分别控制权重和条件。

## 动作已有 Def，身份仍有多套

**纠正最初判断。** `d5f781b` 已有 `UsActionDef`，`9083105` 已校验完整动作身份，`5f1d4e4` 可追到通知入口。[实际编译项](../../../../Source/UniversalSqueaker.RimWorld/UniversalSqueaker.RimWorld.csproj)通过 `US_DISCOVERY_CONTRACT` 纳入 [UsActionDef 和 UsNotificationDef](../../../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs)。前者把 XML 的 `<key>` 读到 `declaration.Key`，后者有 `actionId`。[适配器](../../../../Source/UniversalSqueaker.Kernel/ContractAdapter.cs)转换声明后，[目录](../../../../Source/UniversalSqueaker/Core/Definitions/DefinitionCatalog.cs)按字符串注册，[内置动作](../../../../Source/UniversalSqueaker/Core/Definitions/BuiltInPawnContracts.cs)则由 C# 直接建表。

能追到的是既有实现被沿用。没有证据把多套身份归因于维护者要求 XML 调音、C# 入口、框架中立或兼容旧配置。提案以动作 Def 的 `defName` 作为唯一公开标识，装载时仍可编译为不依赖 Verse 的执行计划。需要保住的是原生事件接入、跨模组引用、条件求值和通知结果，没发现这些能力必须依赖作者重复填写身份。

**选举胜方生成内置 Def 的提案。** 以 1.7.5041 rev1065 原版源码静态核对，`LoadedModManager.CreateModClasses` 期间已有机会通过 `UsHost.Attach` 参加选举。`PlayDataLoader.DoPlayLoad` 中的 `DefGenerator.GenerateImpliedDefs_PreResolve` 可供胜方在交叉引用完成前用 `AddImpliedDef` 注册。这个时间点已赶不上 XML 补丁和 `ParentName`。还要处理[声明归属](../../../../Source/UniversalSqueaker.Kernel/ContributionAccess.cs)要求的 `modContentPack`、原 C# 登记去重、内置名称冲突和无管理端宿主。候选实测使用的 1.7.5028 rev893 没有验证过这条新路径。

## 继承、条件与声音

**维护者方向。** 保留一个可多级继承的 `baseAction`，仅负责设置继承和界面归类。条件由作者自由组合。只配 `Eat` 时沿用原来的 `Eat`，作者给具体阶段配音后才有该阶段的响应。候选 `DefinitionCatalog.AddActions` 目前会把父子条件自动相与，还带入部分父动作约束，和这个方向有差距。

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

**留给下一轮的决定。** 先用「重召后的灰风」和「同 kind 的伊蕾娜复制体」确定角色匹配的范围，再讨论玩家点选单个 Pawn 时覆盖多久、跨读档如何识别和清理。角色与种族、异种、单动作和个人选择交叉时，优先级、无可用声音和显式静音的语义还没定。实例持久化仍受卸载安全约束，不能从本局对象编号推导跨存档身份，也没有授权向存档写入 US 永久数据。
