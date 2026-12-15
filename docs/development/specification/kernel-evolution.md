# 继续开发 US 内核，从哪一版开始？

排查一只 Pawn 为什么没响，先看[实际调用链](implementation.md#kernel-与-core)。接入[新的服务对象](../../openspec/changes/us06-unified-subject-and-embedded/design.md)，先分清实例和设置归属。当前交付顺序见 [TODO](../../../TODO.md)。

## 0.7 的声音包

声音包写 [`subject`](../../voice-packs-zh.md#给人类角色加一声选中回应)。[加载器](../../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs)先从游戏的最终定义确定对象，再检查能否提供服务。叫 “human” 的建筑不会冒充人类。Pawn、普通 Thing 和 WorldObject 都交给原有的 `ResponseSession`。给建筑加选中音可以只配包；完工等新事件要由知道实际实例的模组报告。

一个包有几条声音，其中一条缺失，其他声音照用，缺失原因留在定义诊断里。出现引用失败且没有一条声音能绑定时才报告 `PackAudioUnavailable`。作者主动把条目全部关掉不属于这种失败。

**现在用 1.7。** [拆分版构建](../../build-and-debug.md#split-standalone-release-candidate-without-ferritelib)使用 net10.0，Kernel 直接引用 [Waylith](implementation.md#17-的时钟和发声由谁负责)。两份本地包分别以 `Ratkin`、`Kiiro_Race` 为目标。包内 V07 能读出各自的 15 个动作；外部作者的两个示例只需引用游戏和 V07。

### 1.7 对象与设置候选

独立版把[实例、声音位置和配置](implementation.md#从选中到声音位置)分开。物品和建筑用定义名选包；世界对象走另一张定义表和选中入口。两份独立内容包分别给 `Steel` 配地图音，给 `Settlement` 配世界镜头音，只引用 Core 的素材。包放在 US 之外，不随主模组发放。核对时要在同一次选中里匹配对象编号、定义、包和实际请求的声音；只看到世界格或原版点击声不够。

[包管理与分配](implementation.md#设置从哪打开由谁保存)是两种界面的首屏。一个玩家包包含原版窗口和可选适配器。按[构建指南](../../build-and-debug.md#split-standalone-release-candidate-without-ferritelib)另装匹配的 Icespar，只有适配器引用它。按住 Shift 从原入口打开可直接用原版窗口；这也能绕开界面库已经挂窗却没有成功绘制内容的情况。不能从“已排队”判断绘制成功，也不能靠几帧没有展示回执就判断绘制失败。

**`06a3d08` 的离线检查。** 两份 1.7 发行候选都用 Harmony `3.0.0.0` 编译。基础版不需要界面库。完整版使用 Icespar UI `0.1.0+95ff246e68d1e6920a08ed34d5ef11014e312d56` 的配对程序集；只把 US 适配器、布局和校验声明加入成品。在 Harmony、Core、ProjectCalcite、US 的顺序下，用随 SDK 提供的 `Validate-Mod.ps1` 校验成品，得到 `effective / Valid`，无诊断项。这一步检查声明的布局、主题和绑定。

两份[作者示例](../../build-and-debug.md#compile-against-the-dll-the-author-receives)使用成品中的 `Contracts.V07` 和 1.7 游戏引用编译通过。现有检查覆盖了选择反馈、响应链和设置提交；设置检查使用 Scribe 替身，不经过新窗口的待写记录。

### 首屏分配和真实选中

**Icespar 实机基线 · `06a3d08`。** 在 1.7.5028 rev893 的一次 RwHarness Dev Watch 中，用 Quick Test 开图，US 仍用普通策略。十二项选单中，ProjectCalcite 在 Core 和 US 之间，四个内容包在 US 后面。Bootstrap 已挂接，Core、Kernel 和界面适配器匹配本轮成品。两个种族都有组件，四个包和各自的 Select 定义都已载入。三项外部商人补丁错误单列，本轮正常退出。

**从分配到保存。** 主菜单打开的 1280 × 800 英文首屏同时列出 Kiiro、Ratkin、钢材和聚落。分配后切到“只看已分配”，取消钢材，它仍留在原行，隔离配置里只剩聚落。恢复钢材后，重开窗口仍见两项已分配。按包查看时，包名在前、对象在后。

游戏内选项也能打开同一页。把钢材 Select 的“启用”从继承改为显式开启，有效值没变，来源变为玩家，文件多了 `hasEnabled`。恢复继承后该字段消失，界面重新显示默认来源。

**是否真的改变选音？** 游戏暂停在同一个 tick。下列选择均在同次点击中匹配了主体、定义、操作号和 US 回执。聚落选中的是对象本身，不是世界格。

| 对象 | 操作号 | 当时的分配 | US 回执 |
| --- | --- | --- | --- |
| `Thing/6035` · 钢材 | 2 | 钢材、聚落 | `US_LocalSteelTap_Select` 已派发 |
| `WorldObject/69` · 聚落 | 3 | 钢材、聚落 | `US_LocalSettlementBell_Select` 已派发 |
| `Thing/6038`、`Thing/6035` · 两堆钢材 | 4、5 | 只留聚落 | 均为 `NoBoundAudio`，未请求播放 |
| `Thing/6035` · 同一堆钢材 | 6 | 恢复钢材 | `US_LocalSteelTap_Select` 再次派发 |
| `WorldObject/93` · 另一聚落 | 7 | 钢材、聚落 | `US_LocalSettlementBell_Select` 已派发 |

操作 1 同时打开了检查栏，有 US 响应但没有取得同次点击匹配，未列入上表。“系统 → 诊断”能读到 69 号聚落的包、声音和判定时剩余的 0.3 秒，也能读到 6035 号钢材没有可用声音的原因。静音运行只验到了原生请求返回。部分输入前后宿主光标或前台采样不一致，不能据此确认宿主未受干扰。

**后续样式 · `68c59f4`。** 实机里“分配”“已分配”和搜索框都很像正文。默认主题只给强调按钮上色。`68c59f4` 给分配按钮用强调色，已分配状态和输入框用独立描边，当前栏目用圆点标记。只在启用 `projectcalcite.core` 时加载 [US 的专用样式](../../../1.7/Defs/US_SettingsStyles.xml)。新成品通过同一套 SDK 的 `effective / Valid` 校验，未再开游戏。实机结果属于前一份成品，不能据此确认新样式的显示效果。

### Icespar 工作台

**从玩家入口看配对。** `73dbfea` 配上 Icespar 后，首屏把包标识和未安装的 Ratkin 也列在两份可用包旁边。新版[分配页](implementation.md#设置从哪打开由谁保存)先给出对象、声音包和分配状态。点“详情”才展开来源和作者，再点“查看标识”看 ID。英文版 `e3921ec` 通过了 SDK 校验，但实机侧栏只显示了“Output ·”，模式名被截掉。把模式移到音量条上方后，能读到完整的“US volume · Fallback”。

**检查条件。** `909d149` 和 `e8fd2dd` 的同包成品都通过了上面的配对 SDK 校验（`effective / Valid`，无诊断项）。每版都用包内 V07 编译了两份作者示例。RwHarness Watch 在 1.7.5028 rev893、1280 × 800 下依次加载 Harmony、Core、ProjectCalcite、US、钢材包、聚落包。两轮的 US Core、Kernel、Icespar 适配器均匹配本轮成品，两个包及其 Select 定义均已载入。私有输入，静音，正常退出。

**分配与覆盖 · `909d149`。** 从英文主菜单分配钢材，音量从 100% 调到 90%，关窗切简中再打开，两项保留。钢材“选中”的启用项从继承改为关，显示玩家覆盖；单项恢复继承后读到默认开启。

改为按包查看，打开“只看已分配”，取消钢材后计数从 1 / 1 变为 0 / 1，原行还能重新分配。在禁用模式下把两包都分配好，仍提示不播放。开图前手动切回“回退”，总音量恢复到 100%。

**分配会改变真实选择的结果。** 同一轮 Dev Quick Test 使用普通 US 策略，一直暂停在 tick 1150。从游戏内选项改变分配，关窗再选。下面每次都在一次点击中匹配了实例和 US 回执。

| 操作号 | 实例 | 当时的分配 | 选中结果 |
| --- | --- | --- | --- |
| 1 | 钢材 `Thing/14395` | 两包 | 派发 `US_LocalSteelTap_Select` |
| 2 | 聚落 `WorldObject/44` | 两包 | 派发 `US_LocalSettlementBell_Select` |
| 3 | 钢材 `Thing/14395` | 只留聚落 | `NotRequested / NoBoundAudio` |
| 4 | 钢材 `Thing/14395` | 恢复钢材 | 再次派发 `US_LocalSteelTap_Select` |

操作 3 后重开仍只有聚落已分配。“为什么没响？”显示同一堆钢材没有可用声音。派发只验到原生播放请求返回。

**数字编辑 · `e8fd2dd`。** 上一版的音量倍数提示混入了开关写法，编辑时也看不到对象。本轮从英文主菜单打开钢材的音量倍数，切简中后检查了音量、音调和交互间隔。编辑框显示对象、生效值和来源，分别解释 0 表示静音、音调必须大于 0、间隔使用真实秒。总音量预填 100，原值应用后再打开继承中的动作倍数，输入仍为空。取消整行恢复后关窗重开，钢材仍已分配。本轮未开图；键盘录入和长名单滚动[待验](../../../TODO.md#now-native-objects-and-pack-assignment)。

两轮切简中时，游戏均汇总报告 39 项翻译错误，未指明来源。两轮日志检索 `Exception` 均无匹配。`e8fd2dd` 的中英 Keyed XML 各有 1093 个键，无重复或键名差异。

### Icespar 双栏调音

**先区分在看谁、在改谁。** 在 `b95f704` 上调钢铁时，展开聚落详情会收起钢铁的调音栏。`81d5fb9` 把两种选择分开，筛到只剩世界对象仍能调钢铁，但按包查看时，聚落的双语包名被截断，标识和状态挤在一起。`fcfc1f7` 给包名和标识各自留出整行。此时重置弹窗里最醒目的仍是执行键。

**检查条件 · `991f9d7`。** 同包成品搭配独立安装的 Icespar UI `0.2.0+2a121e42`，SDK 校验为 `effective / Valid`，无诊断项。两份作者示例用包内 V07 编译通过。RwHarness Watch 在 1.7.5028 rev893、1280 × 800 下依次加载 Harmony、Core、ProjectCalcite、US、钢材包和聚落包。实载 Core、Kernel、界面适配器匹配成品，两包和各自的 Select 定义均已载入。私有输入，静音，正常退出。

**切换与对照。** 从英文主菜单的待分配入口打开，两包都未分配。手动分配钢铁，按包查看聚落详情和完整标识时，右侧仍能把钢铁音量调到 0.9×。关窗换简中再开，分配和倍数都保留。把钢铁调到 0.8×，聚落详情仍显示 1×。分配聚落后，将列表筛到没有结果，再筛到只剩世界对象，右侧仍是钢铁。点“切换调音”才换成聚落，读到继承的 1×。

**确认与取消。** 精确输入页突出“应用”，用预填的 0.8 提交。重置弹窗突出“取消”，右侧“重置所有玩家设置”保持暗底，英文版悬停时也只微微泛红。点“取消”后仍为 2 / 2，钢铁仍是 0.8×。未执行重置。

一次连续点击后只取得分配列表的末帧，未确认中间切换；上述调音结果来自逐步操作。

**实机选中。** 同一轮 Dev Quick Test 使用普通 US 策略，暂停在 tick 503。从游戏内选项改变分配，关窗后重新选中。只列同一次操作匹配到的实例和回执。

| 操作号 | 实例 | 当时的分配 | 选中结果 |
| --- | --- | --- | --- |
| 2 | 钢铁 `Thing/34356` | 两包 | 派发 `US_LocalSteelTap_Select` |
| 3 | 聚落 `WorldObject/98` | 两包 | 派发 `US_LocalSettlementBell_Select` |
| 5 | 钢铁 `Thing/34356` | 只留聚落 | `NotRequested / NoBoundAudio` |
| 7 | 钢铁 `Thing/34356` | 恢复钢铁 | 再次派发 `US_LocalSteelTap_Select` |

操作 5 后重开显示 1 / 2，“为什么没响？”显示同一堆钢铁没有可用声音。本轮只验到原生请求返回，未验听感。切简中时仍有 39 项未注明来源的翻译错误汇总。键盘输入、Shift 接管和界面故障交接仍[待验](../../../TODO.md#now-native-objects-and-pack-assignment)。

### 六族与原版异种

**目录和供给的对照。** `991f9d7` 的分配页只从包、保留的选择和已有回退表取对象。装了种族但没有声音包时，搜索也找不到它。`33798d9` 给两种界面接入独立的[加载定义目录](implementation.md#设置从哪打开由谁保存)。首屏仍先列出配对。按对象搜索或主动显示无包对象时，用种族或异种自己的定义名、译名和来源匹配。不会因为看到一个异种就创建 `Human` 的子域。

**检查输入。** RimWorld 1.7.5028 rev893，Royalty、Ideology、Biotech、Anomaly、Odyssey 全开。NewRatkinPlus 和 Kiiro Race 各配一份本地声音包，Nivarian Race、Raven Race、Miho 和 Wolfein Race 不配包。另有钢材、聚落两包。

**离线结果。** `33798d9` 同包成品搭配 Icespar UI `0.2.0+2a121e42`，SDK 校验为 `effective / Valid`，无诊断项。两份外部作者示例都用成品中的 V07 和 1.7 游戏引用编译通过。[现有身份检查](../../build-and-debug.md#select-the-checks-affected-by-a-local-change)使用给定的定义快照，不能确认模组实际加载或搜索结果。

**实载。** RwHarness E1.5c 在 US 专项中列出六个外部包的七条版本建议，未拦截。23 项按审阅顺序加载。游戏从对应包读到 `Ratkin`、`Kiiro_Race`、`NivarianRace_Pawn`、`Raven_Race`、`Alien_Miho`、`Wolfein_Race`，并从 Core 读到 `Human`，七项都有种族数据。Miho 用了 1.6 目录，Raven 和 ChezhouLib 共用旧资源、载入 1.7 程序集。US Core、Kernel、Icespar 适配器与成品匹配，四个声音包和各自的 Select 定义已加载。

**界面。** 英文主菜单点待分配入口，首屏 0 / 4。打开“显示无包对象”后页数增加，但 1280 × 800 的首屏仍是原来四行；再筛到角色才直接看到人类与 Miho。翻页看到了 Wolfein、智人种等条目，右侧调音仍是先前选择的 Ratkin。手动分配 Ratkin 和 Kiiro 后，隔离配置只写入这两项。切简中重开为 2 / 4。人类（种族 `Human`，Core）和智人种（异种 `Baseliner`，Biotech）各自独立，均无分配按钮。未逐行核对全部结果，尤其是 Odyssey 的 `Starjack`；未在搜索框键入，也未在本轮打开原版页。

**Quick Test。** 普通 US 策略，静音。原生选择器分别选中可控人类和生成的非可控 Miho。开发菜单的两次种族筛词未得到输入确认，不据此声称试过 Ratkin 或 Kiiro 的选中回应。暂停在 tick 1389 时，钢铁 `Thing/3448` 在操作 4 未请求声音（`NoBoundAudio`），从选项分配钢材包后，操作 6 对同一堆钢铁派发 `US_LocalSteelTap_Select`。部分宿主光标或前台采样不一致。

**`33798d9` 的地图轮失败。** US 就绪，游戏正常退出，但有七条错误：生成初始健康状态时两条 `RemoteRepairerImplant` 缺少身体部位，四条身体或头部贴图缺失，生成 Miho 后一条 HAR 附件渲染路径除零。调用栈涉及 HAR，尚未定位到单一模组。能读取种族定义不代表这组模组在 1.7 完全兼容。

#### 图标和实际搜索

**发现机制和随包数据。** 六个种族名是本轮核对实载的输入，不是 US 的发现名单。启动时[采集器](../../../Source/UniversalSqueaker/Catalog/VerseDefinitionCollector.cs)遍历加载的定义，要求种族有 `race` 数据、类别为 Pawn、实例类型能赋给 `Verse.Pawn`。在这一轮，HAR 类型只提供分类信息。成品仍带有既有的[鼠族回退表](../../../1.6/Defs/VF1_Ratkin_FallbackProfile.xml)，与其他维护者数据一样经[回退表入口](../../../Source/UniversalSqueaker/Runtime/SqueakKernelAdapter.cs)参与声音供给和可编辑域。判断发现是否独立，应同时看没有声音包和回退表的种族。

**无包首屏和图标。** `4bc9977` 用同一组 23 项、同一 SDK 在英文主菜单复查。1280 × 800 下，两种界面开启“显示无包对象”后都直接列出 Core 的 Human、Miho、Anomaly 的 Human（`CreepJoiner`）和 Nivarian。六族都有各自的图像：Kiiro 和 Ratkin 的配对行、Miho 和 Nivarian 的目录行，以及检索到的 Wolfein 和 Raven。人类用通用角色图，Biotech 的 `Baseliner` 是白色圆脸，Odyssey 的 `Starjack` 是尖耳面具。

**实际键入。** Icespar 和 Shift 打开的原版页都用来源包 ID 片段 `MelonDove` 找到 Wolfein，用定义名 `Raven_Race` 找到 Raven，用显示名 Human 同时找到两个不同来源的种族。原版页输入 `Nira mech` 还能找到 `Nivarian_MechUnit`。Icespar 的调音对象始终是 Ratkin，隔离配置只有手动分配的 Ratkin，没有动作改写。该轮 Watch 正常结束，限主菜单，未重跑上述地图场景。

**首字失焦。** 整段输入能命中结果，却不能证明能连续打字。`4bc9977` 的 Icespar 搜索框在出现或隐藏“清除”时失去焦点，重新点击后可继续输入。原版也有编辑未确认的回执，但焦点仍在，`K` 后直接输入 `iiro` 得到 Kiiro。

`a19dff5` 给“清除”保留固定宽度，空查询仍隐藏按钮。Icespar 连续输入 `K`、`iiro` 找到 Kiiro，全选退格后直接输入 `Nira mech` 得到对应条目。打开无包目录后分两次输入 `M`、`elonDove` 找到白狼头像的 Wolfein，再换成 `Raven_Race`、`Starjack`、`Baseliner`，右栏始终在调钢材。首字、续写和删空均有编辑确认。

**同包不同图。** 搜索来源名称 `Nivarian Race` 有六条结果。用两种界面分别查定义名，种族 `NivarianRace_Pawn` 是蓝猫黄眼，异种 `AegisNivarian`（Nivari Custos）是白色尖耳脸，均无包。另一个同源种族 `Nivarian_DamageDummyRace` 用通用图。原版首词的编辑回执未确认；画面、同一输入框的字符数和后续全选替换都与实际键入一致。

**保存和派发。** `a19dff5` 与相同 SDK 配对，校验为 `effective / Valid`，无诊断项；两份作者示例针对成品 V07 编译通过。Watch 实载 23 项，顺序及 US 模块与审阅成品一致。Icespar 分配、取消、再分配钢材后，隔离配置的选择数依次为 1、0、1。检索后 Shift 点击入口打开原版，仍只有钢材已分配，无动作改写。Quick Test 加载时点击回执超时，未补点，随后进入地图。普通 US 策略、静音，暂停在 tick 3092，选中钢材 `Thing/34288`，操作 1 派发 `US_LocalSteelTap_Select`。本轮通过，游戏正常退出；本轮未生成 Miho，先前的渲染问题仍待定位。

#### 主种族和跨包异种

`16edac5` 在两种界面共用的[按对象列表](../../../Source/UniversalSqueaker.UI/Assignments.cs)中加入可展开的种族行。游戏的 `XenotypeDef` 没有主种族字段。把某个种族允许使用的所有异种都归给它也不成立：例如鼠族允许使用原版吸血鬼。现有[分组依据](implementation.md#设置从哪打开由谁保存)与声音包的准确目标分开。

**从扩展定义得到的预期。** 以下是原始定义和补丁的对照，实载结果见表后。

| 对照 | 关联证据与边界 |
| --- | --- |
| 涅瓦莲 | 角色类型和玩家派系都列出 `AegisNivarian`、`LuminNivarian`、`PulsarNivarian`。同包的假人和机体不能仅因同源就成为子项。 |
| 绮罗 | Kiiro Race Gene Patch 和绮罗暹罗扩展分别向绮罗的生成表写入 `KiiroXenotype`、`KiiroXenotype_Siamese`。前者未声明支持 1.7，需看实际加载的目录和补丁。 |
| OA 鼠族基因扩展 | 11 个异种中，9 个有正生成权重。`OAGene_RatkinBase` 和 `OAGene_PrimordialRatkin` 由补丁加入鼠族的 HAR 允许名单，预期靠目录补缺归入鼠族。另有 `OAGene_BatRatkin` 图标，但对应异种定义已注释，不计入 11 项。 |

**补缺范围。** `a50f77f` 只在[定义采集器](../../../Source/UniversalSqueaker.Kernel/VerseDefinitionCollector.Groups.cs)补充缺失的关联。核对了配对 HAR 1.7 程序集的公开字段类型、鼠族的限制开关和 OA 对允许及排除名单的改动。鼠族原本允许的吸血鬼仍归 Human。US 成品不引用或捆绑 HAR 程序集。

**离线检查。** RW1.7.5028 rev893、net10.0，`16edac5` 和 `a50f77f` 同包成品均配 Icespar UI `0.2.0+2a121e42`。SDK 校验 `effective / Valid`，无诊断项。两份作者示例针对各自成品 V07 编译通过。`16edac5` 的准确域检查通过 9 项，使用调用方提供的身份快照，不验证目录采集。RwHarness 审阅了 26 项：在前一轮全 DLC 选单中暂去 Miho，加入 OA 框架、OA 鼠族基因扩展、绮罗基因补丁和暹罗扩展。改动前后选单顺序相同，仅替换 US。

**实机目录。** 先前 `a19dff5` 在枚举 Steam 订阅时遇到设备不可用，未到 US 加载。后来同一选单的 26 项全部载入。`71c58b9` 在 Icespar UI 0.2.0 里展开鼠族并连续滚动，看到了 OA 的 11 项，包括只在允许名单里的 Initial Ratkin、Tribe Ratkin；第 12 项是 NewRatkinPlus 的 `RK_XenoType_Ratkin`。绮罗两项、涅瓦莲三项都在本族下，机体和假人另列。Human 与 Baseliner 共用标题，下面有 Sanguophage 和 Odyssey 的 Starjack。

**为什么要取滚动锚点？** 在这一版滚到底部调钢材，进完整调音再返回，右栏仍是钢材，左栏却回到了绮罗。打开“显示无包对象”后，新条目也可能留在视口上方。记住目标和行键还不够。

**原版对照。** `0e03ec6` 只去掉前置，25 项全部载入。原版展开上述种族，异种数和归属一致。重启后进入钢材调音，选中动作的音量为 0.875×，返回仍在钢材。按缺失筛选保留两个鼠族旧键和可选包。Esc 退出移除确认后两条都在；按包确认移除 `Quiet`，长键和钢材调音仍在。

### 缺失分配和最后一次输入

**条件。** 以下配对使用 1.7.5028 rev893、1280 × 800、静音 RwHarness Watch。US `739b365`、`71c58b9`、`0e03ec6` 分别用 Icespar UI `0.2.0+2a121e42` 打包，SDK 校验均为 `effective / Valid`，两份[外部示例](../../build-and-debug.md#compile-against-the-dll-the-author-receives)用各自成品的 V07 编译通过。隔离输入取自已有 v1 配置副本，补上 Verse 的 `Class="UniversalSqueaker.GameSettings"` 标记和两条失效鼠族包键，并非玩家原件。

**逐条移除。** 在 `a3cbad6` 搜旧键 `Quiet` 会把同族可用包藏起来。`739b365` 按对象搜索时保留备选；按包仅列匹配项。确认移除短键后，长键、绮罗和钢材分配都还在。另点分配才写入新鼠族包。随后 Shift 打开的原版窗口取消过一次移除，确认后只删长键，新包仍在。该轮 13 项选单有三条外部商人补丁错误，未用它判断跨包异种。

**关窗和重启。** `a3cbad6` 输入 `1.375` 直接点标题栏关闭，重开仍为 1×。原版改到 2× 后整份写入成功，下一轮读回 2×。`71c58b9` 在 Icespar 输入 `1.375` 再点标题栏关闭，原版重开与新进程载入这份文件都显示 1.375×。标记和分配保留。输入 0 关窗时，原版接到未提交的 0，纠正为 1.75× 后保存。钢材快速调音输入 0.875 后进入完整调音，文件多了 `Thing / Steel / us.core/Select` 的音量覆盖，返回仍显示 0.875×。关闭重置确认没有执行重置。

**写入失败。** 在 `71c58b9` 的原版窗口改为 1.125×，临时持有隔离文件的读句柄阻止替换。关闭和重试都没能覆盖 1.375×；释放句柄再点重试，写入 1.125× 并退出窗口。在 `0e03ec6` 不载入前置，给副本的设置节点另加未知属性。纠正输入后整份保存报 `ConfigDocumentAttributesUnrecognized`，界面和诊断均可读。Esc 和标题栏关闭都没有放弃修改。明确放弃后原文未变，重开为原来的 2×。这几轮没有并发的外部写入者。

### Icespar 0.3 的关窗和列表

**配对。** 从 `2b38e35` 起，只接 `coahuilite.icespar`。下列检查使用 Icespar `0.3.0+d173bda0`、RW1.7.5028 rev893、1280 × 800，游戏运行在静音的隔离区。26 项选单保持上面的顺序，只替换前置和 US；前置排在 US 前。原版对照用同一个 US 成品，不另编一份。

**一条旧键。** 把原版保存过的文件交给 `2b38e35`。按对象先输 `O` 再输 `riginal`，一个匹配，旁边能分配本地鼠族包；按包只剩旧键。点标题栏 × 退出移除确认，记录还在。另行确认后，文件中只剩绮罗和钢材分配，钢材的音量仍为 0.875×。点分配才增加鼠族新键。窄栏搜长键时，包和标题都只显示前缀；新分配的备选仍标作 Other。这是 `a6059ea` 修改命中摘要和已分配标记的原因。

**子项和来源。** 在鼠族调音旁搜 `OAGene_PrimordialRatkin`，命中 Initial Ratkin；改搜 `ancot.kiiroracegenepatch`，只命中绮罗的异种。右侧一直是鼠族。清词后回到折叠列表。Shift 进入原版，手动展开鼠族后搜 `KiiroXenotype_Siamese`，只返回暹罗一项；再搜 `oark.ratkinfaction.geneexpand`，返回 11 项。清词后绮罗收起，鼠族仍展开 12 项。

**最后一个数值。** 在 `2b38e35` 输入 0 后点标题栏 ×，Icespar 原窗保留输入和错误提示。改成 3.125，暂时阻止替换文件再点 ×，原窗显示 3.125×，磁盘仍是 1.75×。占用期间点重试没有覆盖旧值；解除占用后点重试，写入 3.125× 并关窗。Shift 重开原版页，频率仍是 3.125×，没有取最近的 2×。这里验证的是重新打开，不是把正在编辑的模态窗交给原版。

**同一份配置能否整份保存？** 把上一步实际写出的 v1 文档分别交给 `a50f77f` 和 `a6059ea`。两次只加载 Harmony、Core、US、钢材包、聚落包。两版都能读出 3.125×。在原版输出页点同一个 0.5× 档：

| US | 操作后 | 关闭与文件 |
| --- | --- | --- |
| `a50f77f` | 界面显示 0.5×，同时报 `InvalidDataException:ConfigDocumentAttributesUnrecognized`。 | 关窗仍失败，明确放弃后文件未变，仍是 3.125×。 |
| `a6059ea` | 界面显示 0.5× 和已保存。 | 正常关闭。只有 `activity` 改成 0.5，原来的类标记、三条分配、钢材调音都在。 |

两次都正常退出。第二轮里鼠族和绮罗的定义未加载，两个包键只显示为保留。勾选缺失后列表为空。随后用 `a6059ea` 和配对前置重启，18 项选单包括 Royalty、Biotech、鼠族、绮罗及其扩展。三条记录都显示为已分配，钢材选中动作仍显示 0.875×，输出页读回 0.5×。

**窗口边界。** 同一轮从右下角缩小窗口，拖动标题栏。按住 × 移出再松开，窗口仍在。点 × 再重开，窗口大小为 746 × 516，左上角在 (356, 155)。从系统页重置窗口后，前置记录恢复到 1000 × 720、(140, 40)，US 设置文件原文不变。

**选档和滚动。** 在 `a6059ea` 把指针移到频率条的 2×、拖出轨道松开，设置文件均未变。点击中档为 1×，拖动可选 2×。日志从自动拖到禁用，再从原地直接拖到开启，第二次只有悬停标记，没有窗口命令或设置变更。隔离输入收到按下、移动和释放，但这不能证明控件收到了整次手势。连续音量条能写入，却把小数末位换到下一行。鼠族展开后滚到底，钢材从快速调音进入全部动作再返回，右侧正确，左栏又回到绮罗。

**返回钢材。** `f784ef1` 在切走前取可见行和偏移。仍用 18 项选单，重复钢材的来回操作，左栏停在原来的位置，上方仍是鼠族的末几项异种，右栏仍是钢材 0.875×。从创建候选点进野牛再返回，列表也停在原位。确认创建后，野牛进入已有表，新增的是独立的 VF1 文件。重新定位到每次拖动的起点后，频率依次读到 2×、1×，日志依次写入禁用、开启；前置的音量条仍把 58.45324 换行，US 显示 58.45%，文件值为 0.58453238。

**搜索与编辑。** 同版原版和 Icespar 窄栏的摘要都能看到查询词 `Original`。同时选中“已分配”和“缺失”，收起筛选再清词，两项和鼠族调音都还在。去掉前一项，Esc 退出移除确认，文档原文未变。确认移除后只剩绮罗和钢材；另点分配，鼠族行显示已分配，仍是零条缺失匹配。手动展开鼠族，搜 `Travel`、收起命中的子项再清空，恢复 12 项。按来源搜 `Gene Expand` 得 11 项，进全部动作再返回仍保留查询词和鼠族调音。

**关闭与放弃。** 输入 0 后按 Esc、点标题栏 ×，可选窗保留原文供纠正，文件仍是 1.75×。改成 1.37512345 直接点 ×，文件、重开后的数值按钮和 Shift 打开的原版输入框都读到 1.37512345；轨道上的浮点摘要不是保存精度。另输 5.0625 后按 Esc，只撤销该次输入。另一轮只载入 Harmony、Core、前置、US、钢材包和聚落包，重用带未知属性的隔离文档。改频率再点 ×，可选窗显示 `ConfigDocumentAttributesUnrecognized`。在放弃确认中点 × 回到重试界面，明确放弃才退出，文件与输入原文一致。

### 紧凑行和选中回执

**配对。** US `1ddc43e` 配 Icespar `0.3.0+18e18997`。本轮从同一份 SDK 取编译引用和游戏前置，US 重新打包。1.7.5028 rev893、net10.0，SDK 校验为 `effective / Valid`，无诊断项。两份外部示例针对成品 V07 编译通过。中英 Keyed XML 各有 1157 个键，键名一致，没有重名。

**缺失行。** 在上面的 18 项选单里重开含一条鼠族旧键的 v1 文档。默认宽度下，异种按钮在鼠族标题旁，缺失摘要、状态、详情和移除在同一行。点详情能读到完整键。右侧调音打开时仍可展开异种。接近最小宽度时，长摘要和异种标题缩略，状态与操作各自可读。恢复宽度后详情仍在。长键在词内断行。

**读数。** 同一轮在 164 × 34 的音量条上拖动。松手时显示 → 48.34，移开后显示 48.34，旁边的精确输入入口为 48.34%。悬停到别处显示 → 25.85。三次都没有换行。文件仍为 0.483363301。日志从自动拖到禁用，再从同一位置拖到开启，最后的配置为 `Enabled`。两次都观察到按下取得捕获、松开释放捕获。这一轮每次拖动前都先移到起点，不能解释上个配对直接接续拖动时的漏改。

**同一堆钢材。** 另一轮加载 Harmony、Core、Icespar、US、钢材和聚落包。游戏开启开发模式，在主菜单分配钢材后进入 Quick Test，US 使用普通策略、开启诊断。暂停后在游戏选项打开 US，界面模块与成品的标识一致。在这个窗口取消分配，关窗后文件不再有钢材分配；重开显示未分配。重新分配后文件中又有该键。

| 暂停时选中 `Thing/7973` | 真实选择和决策 | 关联范围 |
| --- | --- | --- |
| 首次分配后 | 原生选中 Steel，同一时段有该对象的派发记录 | 点击回执为 `scene_changed`，不计为直接匹配 |
| 取消分配后 | 操作 2，`NoBoundAudio`、`NotRequested` | `matched` |
| 重新分配后 | 操作 3，`US_LocalSteelTap_Select`、`Dispatched`、`NativeCallReturned` | `matched` |

两轮都在隔离区静音运行，正常退出。选中结果验证的是派发，不是听感。

### Esc 取消的是哪一步

`f784ef1` 在 Icespar 窗口里按 Esc 会校验刚输入的 0，报错后不能直接取消。原版页在同一操作下退出编辑。两种情况需要分开：尚未提交时取消当前字段；已经提交失败的文本留给玩家处理。

`1bacd1e` 沿用 Icespar `0.3.0+18e18997` 和 18 项选单。SDK 校验为 `effective / Valid`，两份作者示例用成品 V07 编译成功。两端实际操作如下：

| 操作 | 可选窗口 | 原版窗口 |
| --- | --- | --- |
| 输入 0 后按 Esc | 回到 1.75×，文件未变 | 回到 1.37512345× |
| 再输入 0，点标题栏 ×，然后按 Esc | 仍能看到待纠正的 0 | 留在恢复页，保留 0 |

可选窗修正为 1.37512345 后，Esc 没有放弃这次纠正，点 × 才保存。随后 Shift 重开原版页，读到同一数值。原版明确放弃失败的字段后正常关闭。重开并在移除确认中按 Esc，只退确认，旧键还在。最终文件相对本轮输入只改了 `activity`。本轮正常退出。

### 连续拖动和窄窗编辑

以下对照都用 RW1.7.5028 rev893、1280 × 800、18 项隔离选单。每次更换前置都用同版 SDK 重新打包。US `94c7dcd` 的产品代码为 `1bacd1e`。

**第二拖没有提交。** 在音量条上从 100% 拖到 43.84%，松手后文件为 0.438399285。从刚才的落点直接拖向 89.93%，预览单行显示 → 89.93，实心手柄仍在 43.84%，文件未变。Icespar `0.3.0+18e18997` 和 `0.3.0+0a20ce84` 都有这个结果。

第二次按下时取得捕获，松开时已无捕获，也没有新的窗口请求。在 `0a20ce84` 上，第一次移动就已失去捕获，此时呈现和回执仍是按下时的同一代。从点击选定的位置直接拖动也会漏改。每次先移动指针再拖的成功记录不能覆盖这条路径。

**只恢复鼠族的备用表。** 在 `18e18997` 上把鼠族 Call 从继承 `US_Voice_Chatter` 改成静音，文件只增加该动作的覆盖。打开恢复确认时覆盖仍在。明确清除后，该表不再有覆盖，页面显示已保存和继承的声音，音量与声音包分配未变。

**窄窗仍能编辑音量。** 用 `0a20ce84`，先给鼠族分配声音包，打开调音，点左下角的总音量，再把窗口从 1000 缩到 838 像素宽。两个 US 包的有效加载校验均为 `effective / Valid`。

| US | 缩窄时 | 结束编辑 |
| --- | --- | --- |
| `94c7dcd` | 输入框随左栏消失，页脚仍能点应用 | 点取消才离开编辑状态 |
| `b2a87c6` | 左栏和输入框完整可见，暂时收起调音栏。连续两次点减号后，精确输入框显示 80 | 取消后恢复鼠族调音。再次编辑并缩至接近最小尺寸，滚动到聚落，点应用，鼠族调音和列表位置都保留 |

**从鼠族事件回到分配。** `b2a87c6` 在开发模式的 Quick Test 中使用普通 US 策略。先在原版页分配鼠族包。搜索 `Ratkin` 时有 13 项，取消勾选“显示无包对象”后只剩 1 项，点该条件旁的 × 又回到 13 项。把总音量从 100 改写为 68 后按 Esc，仍在原页，数值回到 100，输入框已失焦。

暂停在 tick 1277，选中受控的 `RatkinColonist`。游戏选中对象、派发记录和原版“为什么没响？”都指向 `Pawn/38804`，Select 的回执是 `Dispatched`。详情显示 `Ratkin`。点“查找声音包”带回这个词，已分配的鼠族包旁展开 12 个异种，第一项为 Ratkin Biochemical Type I。文件仍只有原来的鼠族分配。这次事件指向种族，不是某个异种的独立派发。

### 不装 Icespar 的原版窗口

**检查条件。** 下列候选均按[同包构建](../../build-and-debug.md#split-standalone-release-candidate-without-ferritelib)保留 `UsUI`，不带 Icespar。配对 SDK 校验均为 `effective / Valid`，无诊断项；两份作者示例针对各自成品中的 V07 编译通过。RwHarness Watch 使用 1.7.5028 rev893，不加载界面库，私有输入、静音运行。实载 Core 和 Kernel 模块标识与当轮成品一致，正常退出。部分宿主光标或前台采样不一致，不能据此确认宿主未受干扰。

**分配界面 · `73dbfea`。** 在 1.7.5028 rev893 的 1280 × 800 窗口里，先用英文打开，再从主菜单切到简体中文。带钢材、聚落两个包时，原版页显示两行，声波两侧是对象与包。切换“按声音包”后两列交换，已分配的行同时显示“已分配”“有可用声音”和“取消分配”。“只看已分配”下取消钢材，计数从 1 / 1 变为 0 / 1，原行可重新分配；改变筛选后显示空结果，清除筛选又能看到两行。只加载 Harmony、Core 和 US 时，首屏直接说明如何启用声音包。两轮切换语言重开后，麦克风和文字都正常显示。

带包时，总音量 90% 和钢材分配在关窗重开后保留。操作过禁用再恢复使用包、调整回应频率、隐藏再显示主菜单入口和取消恢复确认。钢材的“选中”从继承改为关，再恢复继承，显示的来源从玩家回到默认值。

取消钢材分配后进入 Dev Quick Test，保持普通 US 策略。暂停在 tick 406，选中钢材 `Thing/4554`，操作 2 未请求播放（`NoBoundAudio`）。从“为什么没响？”展开详情，点“查找声音包”带回 `Steel`，首屏只剩对应的未分配行。明确点“分配”、Esc 清除搜索、关窗后再选同一堆钢材，操作 4 派发了 `US_LocalSteelTap_Select`。

两轮切简中时游戏均汇总报告 39 项翻译错误，未指明来源。`73dbfea` 成品的中英 Keyed XML 均可解析，各 1075 个键，键名一致、无重复。两行列表没有触发长名单滚动。

**带声音包 · `9e3f100`。** Harmony、Core、US、钢材包、聚落包按此顺序加载。1280 × 800 英文主菜单的待分配入口直接打开管理页，两个包起初都没有勾选。分配后按包查看，打开“只看已分配”，取消钢材时原行仍可操作。关窗后提示消失，重新打开时只勾着聚落，总音量保留在 90%。恢复到 100% 后，在 Vanilla 下勾选钢材没有改变模式；取消钢材并明确切回 Fallback。Remix 的第二次确认可用 Esc 取消。

Quick Test 使用普通 US 策略。暂停在 tick 258，从游戏选项打开原版页，展开最近事件，点“查找声音包”把定义名带回首屏。钢材和聚落各自筛到对应行，按包查看时保留搜索词，Esc 清除。下表只列同一次点击匹配了对象和请求的对照：

| 实例 | 操作号 | 设置与结果 |
| --- | --- | --- |
| `Thing/34089` · 钢材 | 2 → 4 | 未分配时为 `NoBoundAudio`；从记录找到钢材包，勾选后派发 `US_LocalSteelTap_Select`。 |
| `WorldObject/4` · 聚落 | 6 → 8 | 继承世界对象的 Select 关闭设置时为 `ActionOrScopeRejected`；同类设置恢复继承后派发 `US_LocalSettlementBell_Select`。 |

聚落单独开启时，来源是玩家对 Settlement 的覆盖。恢复继承后读到同类的关闭值，重开仍然如此；同类也恢复继承后，读到默认开启。隔离配置最终保留两组分配，两层 Select 均不再含显式开关。此前的 `84a49d3` 另验过 Disabled 恢复使用声音包、0.5 倍频率重开读回和聚落单项关闭后恢复继承。

**不装声音包 · `b33b102`。** 仅加载 Harmony、Core 和 US，未预置诊断配置。入口没有待分配提示，首屏引导启用声音包和前置，没有列出未安装的 Ratkin。清空筛选可回到初始列表。关闭主菜单和选项两个快捷入口后，从“选项 → 模组设置 → Universal Squeaker”重新打开，能把两个入口都恢复。

这个版本将异种记录的搜索词改为种族定义名，避免漏掉种族包。已核对[响应帧](../../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs)、[记录跳转](../../../Source/UniversalSqueaker.Standalone/NativeSettingsPage.Recent.cs)和[搜索条件](../../../Source/UniversalSqueaker.UI/Assignments.cs)，未在游戏中操作异种。上述自动填词不等于键盘输入，派发也不等于实听。其余待验项见 [TODO](../../../TODO.md#now-native-objects-and-pack-assignment)。

### Pawn 实机基线 · `6734440`

以下记录属于加入普通对象和新设置界面**之前**的候选。

**实机启动。** RwHarness 在 1.7.5028 rev893 关闭开发者模式，只加载 Harmony、Core 和 US `6734440`。Bootstrap 已挂接，Kernel 启动完成；实载 Core 和 Kernel 的模块标识与交付包分别一致。仅看 `0.7.0.0` 无法区分它和 `ff88293`。

**双包加载。** 另一轮用原样的九项选单进入主菜单。`Ratkin` 和 `Kiiro_Race` 都挂上了 US 组件，两份声音包及 `US_LocalRatkinVoice_Select`、`US_LocalKiiroVoice_Select` 均已载入。NewRatkinPlus 的三条商人库存补丁错误没有阻止这些定义加载。两包最初都未勾选。在 US Voices 按种族分别启用后，重开窗口和本轮隔离配置都能看到各自的选择。

**一张图核对两族。** 用同一份 `6734440` Release，保留 US 普通策略。RimWorld 的 Dev 模式用于 Quick Test、生成角色和查看日志；逐次响应另由 US 的 [`diagnosticLogging`](../../../Source/UniversalSqueaker/Settings/GameSettings.ExposeData.cs) 设为 `Enabled`。在游戏里勾选两个包，用 Spawn Pawn 分别放置两只 `RatkinColonist` 和两只 `Kiiro_Colonist`。右键退出工具后，按选中 ID 对照 [`kernel.response`](../../../Source/UniversalSqueaker/Logging/SqueakLogProtocol.cs) 的对象、动作、声音来源和回执。

| Fallback 模式下的选择 | Ratkin | Kiiro |
| --- | --- | --- |
| 两包启用 | Ratkin 包的 Select | Kiiro 包的 Select |
| 只留 Kiiro 包 | 内置回退 `US_Voice_Angry` | 仍用 Kiiro 包 |
| 只留 Ratkin 包 | 恢复 Ratkin 包 | `NoBoundAudio`，未请求播放 |
| 再次启用两包 | Ratkin 包的 Select | 恢复 Kiiro 包 |

同一局中，点击地图和顶栏头像都触发了选中回应。17 次目标角色的 Select 决策中，15 次派发给对应种族包，另外两次是表中的取消勾选对照。两族的征召、解除征召、移动和呼叫也分别命中自己的包，还观察到 Ratkin 进食和 Kiiro 娱乐。

**为什么原始汇总显示失败？** 游戏正常退出，实载模块、两包挂接和 53 条响应记录都在。开启详细日志后，[启动消息](../../../Source/UniversalSqueaker/Logging/SqueakLog.cs)末尾附带结构化字段。该轮 RwHarness 只匹配以原句结尾的行，漏认了 Kernel 启动。修正识别后，`us-review` 只读复核同一轮记录，确认 Kernel 已启动、两包已就绪；原始汇总保留，未重启游戏。

**怎样少开游戏、少传图？** 让用户在本机旁观。操作者先看 `state` 和增量 `actions`，从新日志里只取本次响应的对象、动作、时间、来源和回执。定位新控件、核对视觉结果或遇到异常时再取必要画面，优先看局部。已结束的轮次先查留存证据；能在同一张图上切换的条件，不另开一局。

**同种两只会不会互相挡住？** 前一局逐次点击太慢。后续在同一版 US 上用两只可控 Ratkin，暂停后先逐只选中，再让游戏原生 Selector 跨帧复选。按 US 单调时钟，A → B → A 用了 0.1987763 秒。A 和 B 分别播放 `select_01`、`select_02`。第三步选回 A 时，原版 `ColonistSelected` 仍在播放，US 则因 `InteractionDeadline` 未请求播放，也没有延长 A 的截止时间。距首次选择 0.7472452 秒时再选 A，`select_01` 恢复播放。

**录到了什么？** 三次派发都对应到各自的 Waylith 声音实例，播放帧前进，各取到 120 毫秒非零信号。源端使用线性衰减，最小和最大距离分别为 15、50，空间混合为 1。游戏保持静音，正常退出后在本机回放了第一段。取样点不能证明[最终空间混音和游戏内听感](../../../TODO.md#pawn-baseline-before-the-host-change)。Kiiro 已确认选中派发，本轮到时后不再为它另开一局取样。

**此前的声明迁移。** 原解析器在读取新版示例时报告 `Unknown/duplicate field subject`。迁移后，现有声明与决策检查通过 932 项，完整 Core 通过 134 项，域适配通过 9 项，游戏替身通知链通过 67 项，玩家模板通过 5 项。1.6 工程包中，外部作者引用的是 V07；旧 V06 实物被同一编译入口拒绝。[跨库同名与告警](../../../TODO.md#open-work-and-acceptance)仍需在游戏中确认。

### 为什么全量验证不能替代拆分包检查

**最高优先级是验对交付物。** [CI](../../../.github/workflows/ci.yml) 监听 `main` 和 `0.6.x`，使用 FL 构建单体。[Node](../../../scripts/verify-local.mjs) 和 [PowerShell](../../../scripts/verify-local.ps1) 的第 37 组都把 `UniversalSqueaker.dll` 交给作者。即使全绿，也没编译包里的 V07。[发布检查](../../../scripts/check-pack-readiness.mjs)还要求 About 把 FL 列为必需前置，与拆分包只声明加载顺序的做法冲突。不要为了通过这个检查改回硬依赖。

**日常开发按改动走。** 改 XML 先跑读取全部示例的检查；动解析、选音或原生接入，再加[对应的现有检查](../../build-and-debug.md#select-the-checks-affected-by-a-local-change)。改公开接口，直接[打包并编译作者](../../build-and-debug.md#compile-against-the-dll-the-author-receives)。这几条命令不用先准备 FL，也不用等界面测试。

**拆分打包已有入口。** `pack-dev.ps1` 已经转交 Node，产品版本和作者代际现在从 [Directory.Build.props](../../../Directory.Build.props) 进入工程与打包。两个全量验证器还各自维护还原和分组；合并前先保住纯 PowerShell 调用条件、临时目录隔离及历史检查，别再复制一份分组表。

**可以先省掉什么？** 两个全量入口都按目录还原了 13 个工具项目，却不调度其中的 Reset 和 DefinitionDirectory。下次改验证器，让实际选中的任务决定还原哪些项目，单独运行的工具自己还原。不要为此砍掉它们的检查。日常任务用 [TODO](../../../TODO.md) 指向一份结果即可，不再把同样的进度分别抄进规格、记忆和提交说明。

## 0.6 拆分记录 · `e1ce3bb`

**先保住正在接受服务的对象。** 另一个模组取消离图时，这只 Pawn 仍在场，US 就不该提前清掉它的冷却和持续音。[离图补丁](open-issues.md#despawn-被取消时的会话寿命)现在等游戏确认后再清理。同一局内，编号用来找会话，原生对象用来确认归属。作者看到的 `Pawn/<id>` 没变。

**把重复工作从每次响应里拿掉。**

- 定义发布时，按事实列出明确订阅它的动作。发生受伤事件时，直接找这些动作，不扫整张动作表。正在持续播放的动作也可以直接按键查。
- [原生采样](../../../Source/UniversalSqueaker/Game/UsPawnFacts.cs)仍然现查能力和事实。固定的是名字：原循环每次为 14 个动作各拼接至少两次事实键，现在只在初始化时生成。每次采样少了至少 28 次字符串拼接，这是从代码数出的操作，不是耗时测量。
- [响应会话](../../../Source/UniversalSqueaker/Core/Responses/ResponseSession.cs)读已发布的配置，不再为一个动作复制整份作者绑定。每个候选仍可解释，只有选到声音才组合调制参数。首次选音和持续复核共用目标域，实际供音来源另记。

### 为什么每次响应少做了事，代码却多了？

| RW1.6 Release | 拆分基线 `9fe20e6` | 本轮 `e1ce3bb` | 净变化 |
| --- | ---: | ---: | ---: |
| Kernel | 7,400 | 7,368 | −32 |
| Core | 4,821 | 4,898 | +77 |
| 合计 | 12,221 | 12,266 | +45 |

当时的减半目标按这套口径是最多保留 6,110 行。两次都用项目实际编译的文件和条件符号，由 Roslyn 统计含有效语法的行，不计 UI、测试、生成文件、空行和纯注释。

Kernel 把两条播放路径的准备、标记和释放合在了一起。Core 却要同时处理索引、已经采样的会话，以及直接传入可变参数的老调用。省掉一次查找或复制，并不会自动消除这几种输入之间的区别。

**没有采用的方案。** 我们试过在 [ResponseFrame](../../../Source/UniversalSqueaker/Core/Responses/RuntimeView.cs) 和 [DecisionInput](../../../Source/UniversalSqueaker/Core/Responses/ResponseDecision.cs) 外再包一层。这样可以少建几张空表，但每读一个字段都要判断来自哪边，还得复制一份采样对象。离线行为检查通过，原生分配和耗时没有对照。

看一次选择就能分清边界：由谁响应、这次发生了什么、当时有哪些事实，只需采一次。候选动作和有效配置则由会话结合定义和配置算出。旧调用允许直接提供决策输入，不能强迫它先造一只 Pawn，或改成由 US 重新推算。改造时要对照[两种入口](../../../Source/UniversalSqueaker/Core/Responses/ResponseSession.cs)，保住作者回调前的取值、交互秒与模拟 tick、选音顺序和四种派发回执。

### Thing 和 WorldObject 已经能直接发声了吗？

在这次 0.6 拆分时，作者还要写 `race`，原生通知也只接收 Pawn。0.7 更换了作者写法，没有借此扩大原生通知的支持范围。两类原生接入是[设计分工](../../openspec/changes/us06-unified-subject-and-embedded/design.md#谁需要知道它是-thing)。

下一种接入要走完一条实际路径：报告哪台机器完工、选音、从机器所在位置播放、机器真正离开时释放。WorldObject 也需要自己的事实和位置来源。只构造出一个合法的配置键，不足以说明它能响应。

### 本地验证到哪里

| 入口 | 本次本地 Release 结果 | 边界 |
| --- | --- | --- |
| 纯 Core | Gate 1 冻结语料与重复生成均零差异；17、32 分别通过 932、134 项。net472 与 net10.0 的程序集只引用基础类库。 | 不证明新的 Thing 或 WorldObject 宿主已接入。 |
| 游戏适配层 | Gate 33 通过 9 项。选择、摄入结果路由、原生事件、缺失目标、动态输出和 Gate 34 通知链均通过。 | 使用平台替身。离图补丁、游戏内播放和帧耗仍待实机核验。 |
| [RW1.6 拆分包](../../build-and-debug.md#compile-against-the-dll-the-author-receives) | 用实际包内的 `01_UniversalSqueaker.Contracts.V06.dll` 编译外部作者。作者 DLL 只引用 `mscorlib`、`Assembly-CSharp` 和 `UniversalSqueaker.Contracts.V06`。Kernel 的引用表没有 FL。 | 本次未验证配套 FL 的旧单体、1.7 原生 Kernel 或多份 US 的实际绑定。 |

## 三个版本，三种证据

| US 版本 | 值得保留的结果 | 不能从中推断什么 |
| --- | --- | --- |
| `bb2b9f0` · 现行线的核对点 | 已包含 `bbce3ad` 的内核修复、定义目录冷构建修复及后续维护规则。独立版 [SqueakerMod](../../../Source/UniversalSqueaker/UniversalSqueaker.cs) 启动游戏适配层，运行时仍需要外置 FL 0.9.x。 | [现有检查](open-issues.md#内核检查覆盖)能区分通知、选择和派发，不能证明原生离图时机或多份 US 同时安装的行为。 |
| `03d4366` · 首轮拆分 | 已有主体域、独立 Core、只读选举和设置写入保护。旧单体能被识别并拒绝。只改名复制 Core 的私用 SDK 已撤回。 | 拒绝旧包不代表新包能启动。旧文档里的“写盘必须低于 1 ms”已撤销；同步提交成功仍表示写完。 |
| `9fe20e6` · 后续拆分候选 | 包含前两条历史。独立版已经能走固定配对的加载路径，声音内核与 FL 分开。 | 未合入上述现行线。这个候选不能证明仅安装嵌入包就可运行，也不能用来取消现行版前置。 |

**为什么不直接照搬早期方案？** 统一服务对象 v2.1 和嵌入模式 v3.1 确定了实例、配置和选举的分工。2026-12-04 批准的拆分方案保留既有作者入口，把 FL 依赖限于可选的完整界面，首版只信任指定的官方配对。这个决定解释了候选为什么这样改；[现行版](../../specification.md)的依赖和旧调用条件仍按原规格执行。

下面沿 `9fe20e6` 的拆分结构定位。`Core/` 和 `Game/` 在 `Source/UniversalSqueaker/` 下，各拆分项目在 `Source/` 下。可用 `git show 9fe20e6:Source/UniversalSqueaker.Bootstrap/UsLocatorEntry.cs` 对照旧版，不用切换分支。

## 看一个对象，不要只看它的配置键

- **实例。** [FindNativeSession](../../../Source/UniversalSqueaker.Kernel/NativeSubjects.cs) 在本局按 Thing 编号或世界对象编号找槽，再核实对象引用。换 Game 要释放旧会话，即使新世界复用了这个数字。不要把种族、包 ID 或播放位置传给作者当作实例。
- **作者。** `IUsDefinitionProvider.Collect(ProviderBatch)` 收集事实和规则。一次采样的 `IUsFactSource.Capture(string subject)` 与 `IUsResponseRule.Evaluate(ResponseContext)` 都应看到同一个[实例键](../../openspec/changes/us06-unified-subject-and-embedded/author-contract.md)。拆分后由 `UniversalSqueaker.Kernel/ContractAdapter.cs` 转换契约类型。不能把同名的 Core 类型直接当作 Contracts 类型，也不能给[旧通知入口](../../voice-packs-zh.md)增加宿主注册前提。
- **设置。** `Core/Audio/SubjectDomain.cs` 中的 `Host / Target / SubTarget` 表示类别。`ConfigAncestor` 能表达配置继承。要确认一项设置是否生效，还得查 `BehaviorConfiguration.Resolve` 和 `BehaviorSources.cs` 实际合并了哪些层。合法旧键逐项保留，旧 NonPawn 的命名空间不会变成 Pawn 的种族。
- **声音。** `SqueakPoolRegistry.Select` 与 `Authorizes` 共同区分精确域和目标根。旧的音频接口遇到 `TryToAudioDomain` 返回 false，要跳过该路径，不能造一个 Race。能表示 WorldObject 的配置键，不等于能让它在游戏里发声。

接入新对象时，让知道该事件的适配器报告事实、位置和实际退出，由原会话决定和结算。没有落地或 `TickerType.Never` 的物品，不能假定它会定期更新，也不为它更改游戏的更新频率。统计当前可服务对象时，不创建会话、不抽取随机数。

若将来支持作者直接写在定义中的声音（`inlineSounds`），只在 Fallback 或 Remix 的原有各层均无候选时采用。不多占一次抽签，不绕过静音，也不因此自动挂组件。第一次播放和持续播放的复核都用同一条资格规则。

## 多份 US 缺的不是排序器

顺着[选举设计](../../openspec/changes/us06-unified-subject-and-embedded/election.md)看三个断点：

**一、没有独立版，谁来启动？** 目前只有 `UniversalSqueaker.Standalone/SqueakerMod.cs:20` 调用 `UsLocatorEntry.AttachStandalone`。它登记独立版的需求，遍历实际启用包，最后把独立版目录名和设置标识传给 `Attach`。合作模组需要一个不依赖独立版构造函数的共同入口。不能伪造一个独立版目录来凑齐参数。

**二、能排出名次，是否有权加载？** `UsKernelDiscovery.Record` 分别收下清单里的需求和可用文件。它能保留文件损坏但声明仍有效的客户。公开的 `AddPackage` 与 `AddOfflinePackageRoot` 只供观察，`IsBindingAuthorized` 恒为 false。生产调用从 `AddBindingPackage` 进入，按 `OfficialPair.Accepts` 确认目标和固定文件，再让 `UsKernelSelector` 排序。直接编译出来的空信任表不能用于生产。需求完全独立于载荷时，还要核实谁提供需求、何时收齐。

**三、落选的文件与不兼容的客户有没有被混为一谈？** `UsKernelCompatibility.Accept` 判断客户能否使用获选服务。文件落选的模组仍可能兼容。反过来，`IncompatibleClientPackageIds` 列出了不兼容的包，但 `SqueakerRuntime.Initialize` 仍然遍历全部 `UsProviderDef` 并创建提供器。源码中没有看到这份名单在此处起作用。应在实例化前核对来源，沿通知、声明、提供器和宿主注册逐个查到实际使用处；不要阻止游戏正常读取其他模组的 XML。

### 绑定之后还要看什么

1. **真实文件。** `scripts/pack-dev.mjs` 生成分目标的 `Assemblies/` 与 `UsKernel/`。前者放引导、作者契约（0.7 使用 `Contracts.V07`）及独立版外壳；后者放配套的 Core、Kernel 和 `UsKernelManifest.xml`。作者 DLL 保持原生发现，不随包捆绑 Harmony 或 FL。
2. **真实服务。** `KernelComposition.Attach` 核对实际程序集并读取设置。等 `GameBootstrap` 准备好定义、音频和配置，`ReadyToServe` 才让通知通过。进程槽避免重复绑定；绑定完成不等于已经就绪。失败时核对补丁、委托和资源的实际退出。
3. **真实写入。** `SqueakerBehaviorOverrides` 区分 `KernelUnavailable`、`Rejected`、`Queued`、`Committed`。保存过的设置要重启读回，再看下一次合法选音是否采用。扫描范围外的类型曾在设置读完后、读取 VF1 时再次解析失败。`9fe20e6` 将受限解析延长到内核寿命，只补本内核的匹配类型。仍需核对 VF1、存档和失败退出；若再出现，先查类型归属和整个加载周期。

### 手头的证据，和下一次该看哪里

在 `9fe20e6` 上，作者示例已经能直接引用编译目录里的 Contracts。上面这轮改用实际包内文件，核对作者最后引用的是哪个程序集。

**先选对作者示例。** 在 `9fe20e6` 里，Gate 37 把单体交给了只认拆分契约的项目。反过来，把 `bb2b9f0` 的设置示例交给只有 Contracts 的作者项目，编译器找不到 `SqueakerMod` 和 `GameSettings`（`CS0246`）。[现在的入口](../../build-and-debug.md#compile-against-the-dll-the-author-receives)按指定 DLL 的程序集身份选择设置示例：两个完整验证脚本的 Gate 37 仍验证单体，拆分版另用包内 Contracts 直接编译。两条路径共用同一个通知示例。

**再让真实模组使用它。** 先看一个合作模组在没有独立版时能否找到服务，再引入第二个，交换加载顺序。在 1.7 核对实际程序集、作者回调、派发次数和设置归属。依赖独立版的旧声音包不能证明嵌入启动成功。完整的判据见[怎样确认真的只有一份 US](../../openspec/changes/us06-unified-subject-and-embedded/election.md#怎样确认真的只有一份-us)。
