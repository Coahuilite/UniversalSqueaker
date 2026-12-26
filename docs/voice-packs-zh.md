# 为 US 0.8.x 制作声音包与嵌入框架

适用于 RimWorld 1.7 与 US 0.8.x。第一次制作声音包，可先看[创作与技术指南](author-guide-zh.md)。

| 想做什么 | 从哪里开始 |
| --- | --- |
| 不录音、不编译，先让 Human 选中时发声 | 将[短鸣](examples/ResourcePack/)整个目录复制到 Mods，启用 Harmony、官方 US 和短鸣。按下节分配，搜索「短鸣」。 |
| 给已有动作换录音 | [录音模板](#给选中回应加几条备选录音)需要放入自己的音频。仅写 XML。 |
| 给其他模组的事件配音 | [引用动作 ID](#给别人已经声明的事件配音)，由事件提供者报告时机。 |
| 增加新事件 | [声明和通知](#从自己的代码报告事件)，需从真实代码上报。 |
| 不依赖官方模组独立运行 | 按 [Worker](#把框架嵌入自己的模组) 编译宿主，随模组带上嵌入框架。 |

## 给人类角色加一声选中回应

自建普通声音包时，在自己的模组内新建 `Defs/HumanVoice.xml`。下面的声音来自游戏，普通包无需附带任何 US 程序集。

```xml
<Defs>
  <UniversalSqueaker.UsVoicePackDef>
    <defName>Example_HumanVoice</defName>
    <label>人类选中回应</label>
    <declaration>
      <subject>Human</subject>
      <sounds>
        <Select>Pawn_Boomrat_Call</Select>
      </sounds>
    </declaration>
  </UniversalSqueaker.UsVoicePackDef>
</Defs>
```

1. 参考[完整元数据](examples/ResourcePack/About/About.xml)，在 `About/About.xml` 的 `modDependencies` 和 `loadAfter` 中列出 `coahuilite.universalsqueaker`。模组的 `packageId` 和声音包的 `defName` 合起来标识玩家的选择，发布后保持稳定。

   从 0.8.1 起，即使本地副本和订阅副本同时存在，也使用 `About.xml` 声明的包名。RimWorld 为区分安装临时追加的 `_steam` 不写入包键、默认动作 ID 或行为来源 ID。原本就带这个后缀的声明保留原名。显式动作和通知 ID 按原文使用，宿主无需为工坊另改清单。
2. 启用模组并重启游戏，在 **US 语音** 搜索「人类选中回应」，给人类勾选**分配**。安装普通包后仍要分配。初次试听可选择 Fallback，只分配这一个包。
3. 在地图点选一名玩家控制、清醒、未倒地的人类角色。若只有游戏点击声，见[排查步骤](#勾选后没听见)。

`subject` 填实际定义名。给某个异种配音时，另写 `<child>异种的定义名</child>`。内置动作可省略 `us.core/`，如受伤用 `Wounded`。其他动作用 `<li action="完整动作ID">`。动作区分大小写，在 `sounds` 中每个动作只写一组。

想让角色睡觉时出声，可在 `sounds` 加 `<Sleep>Pawn_Boomrat_Call</Sleep>`。内置 `us.core/Sleep` 在状态检查时读取[当前任务的睡眠标志](../Source/UniversalSqueaker/Game/UsPawnFacts.cs)，没有当前任务驱动器时状态未知。若只想在刚入睡时响一次，需要能观察到这一刻的事件。

### 引用哪一个声音

填最终加载的 **`SoundDef.defName`**。原版、本包和[其他模组的声音](examples/ReferencedAudio.xml)写法相同。不要填文件路径、网址或包名前缀。必需的音频、种族和动作提供者写入 `modDependencies`，用 `loadAfter` 声明加载顺序。自有定义取独有名称，同名时 US 只能看到游戏最终解析的对象。

### 同一个动作换着响

[短鸣的声音包](examples/ResourcePack/Defs/PocketChirps.xml)同时引用原版 `Pawn_Boomrat_Call`、[本包定义](examples/ResourcePack/Defs/ChirpSound.xml)和官方 US 的 `US_Voice_Chatter`。后者复用原版录音，无需安装鼠族。把原例的 `sounds` 整段换成以下内容时，也要带上本包的声音定义。

```xml
<sounds>
  <Draft>Pawn_Boomrat_Call</Draft>
  <Select>
    <li><sound>Example_PocketChirps_Greeting</sound><weight>3</weight></li>
    <li>US_Voice_Chatter</li>
  </Select>
</sounds>
```

- 征召用 Draft，选中用 Select。选中时两条可用变体的权重为 3 比 1。去掉 `weight` 就等权。同一来源层先按包权重选包，再按变体权重选条目。增加变体不提高整个包的份额。
- 省略 `formatVersion`、包和变体权重时均为 1。变体默认启用、全年龄、普通音，`volume` 和 `pitch` 均为 1 倍。关闭一条用 `<enabled>false</enabled>`。
- 简写自动生成内部键，供本次加载排序、诊断和持续音复核。同一动作重复使用同一声音时，给每个变体写不同的键，例如 `<li><key>greeting</key><sound>MySound</sound></li>`。包内键必须唯一。
- 缺失资源或未加载动作不影响其他合格变体。重复键、未知简写组和非法权重等声明错误会使整个包失效。

### 给选中回应加几条备选录音

1. 复制整个 [RecordedVoice 模组](examples/RecordedVoice/)，或将[一个 XML 文件](examples/RecordedVoice/Defs/RecordedVoice.xml)放进已有模组的 `Defs/`。它已包含地图 SoundDef 和声音包。已有模组仍需声明[官方 US 依赖](#给人类角色加一声选中回应)。
2. 在 `Sounds/ExampleStudio/Select/` 放入一条或多条短录音，例如 `hello_01.ogg`。准备发布时替换示例 `packageId` 和 `ExampleStudio` 前缀，同步更新目录、两个 `defName`、`clipFolderPath` 和声音引用。只发布获授权的素材。
3. 启用后，在 **US 语音** 搜索 `recorded greeting`，给人类分配这个包并试听。

`AudioGrain_Folder` 使用相对 `Sounds/` 的路径。增减同组录音无需改 XML，US 选中 SoundDef 后由游戏选录音。固定单个文件可改用 `<li Class="AudioGrain_Clip"><clipPath>ExampleStudio/Select/hello_01</clipPath></li>`，省略扩展名。

如果模组通过 `LoadFolders.xml` 另选 `1.7/`，把 `Defs/` 和 `Sounds/` 放在同一个有效加载目录。使用 Ogg Vorbis 时核对实际编码和解码峰值，扩展名相同的文件也可能是 Ogg FLAC。保留原件，只转换副本。

### 只调一条声音

把模板中的 `<Select>ExampleStudio_Greeting</Select>` 换成下面一组，只把这一条选中回应调到原音量的 60%。

```xml
<Select>
  <li><sound>ExampleStudio_Greeting</sound><volume>0.6</volume></li>
</Select>
```

同一目录中的录音共用这份调整。要分别调音量、音调或权重，给每组录音定义独立的 `SoundDef`，在同一个 `Select` 下各写一条 `li`。要给整个动作提供可选默认值，见[行为来源](#改条件继承和调制)。这两种操作都无需写玩家设置。

### 迁移已有声音包

保留包名、条目键、异种和完整动作 ID。已有 `subject` 与 `entries` 可以照用。只在 `UsVoicePackDef.declaration` 里把 `race` 或整组 `family`、`namespace`、`target` 换成 `subject`。声音引用只留定义名，例如把 `self/MySound` 改为 `MySound`。不要批量替换动作 ID、行为来源或玩家设置里的字段。[玩家设置](specification.md#玩家设置与升级)由 US 管理，声音包迁移不改写它。

### 给物品、建筑和世界对象配音

使用开头的 XML，改包名、`subject` 和声音引用。不写 `child`，也无需添加角色组件。仅当 ThingDef 和 WorldObjectDef 有同名定义时，才在 `subject` 上用 `kind="Thing"` 或 `kind="WorldObject"` 消歧。

| 想让谁响 | `subject` 的内容 | 给它的 SoundDef |
| --- | --- | --- |
| 地图上的一堆钢材 | `Steel` | `context` 用 `MapOnly`，每个子声音的 `onCamera` 为 `false`。 |
| 一栋建筑 | 该建筑的 ThingDef 定义名 | 同上。不要拿建造它的工人当声音位置。 |
| 世界地图上的聚落 | `Settlement` | 用 `WorldOnly` 和 `onCamera=true`。也接受纯镜头的 `Any`。 |

普通物品先用无年龄标签的条目。两堆钢材共用配置，各有自己的选中冷却。持有中的物品随持有者定位。给机器完工配音还需要接入方[报告真实事件](#从自己的代码报告事件)。

### 勾选后没听见？

只有游戏接受选择、需要播放反馈且选中该对象时才有机会派发。连续点选受间隔限制，默认按真实时间计 0.3 秒。

| 症状 | 先检查 |
| --- | --- |
| 找不到包 | 模组依赖和加载目录、`subject`、`defName`、条目键。完整条目的 `action` 要写 `us.core/Select`。 |
| 声音不可用 | 核对定义和录音。角色用 `MapOnly`，所有子声音的 `onCamera` 均为 `false`。一次性动作不能用持续音，持续动作可用单发素材。有引用失败且全包无绑定时查 `PackAudioUnavailable`。 |
| 响了别的声音 | 检查异种、同一目标分配的其他包和[播放模式](#可选的最终回退表)。 |
| 动作成立却静音 | 看模式、音量和动作开关。在原版窗口**为什么没响？**中刷新并搜索实例，点**查看详情**。核对本次游戏刻、原因、声音和冷却，新操作不一定留下记录。 |

### 可选的最终回退表

对于角色的同一个动作，**Fallback** 依次考虑异种常规音、同种族常规音、当前精确目标已分配包的[包内备用音](#在已有动作上做变化)。异种不会借用父种族包的备用音。自 0.8.2 起，**输出 → 逐级回退 → 展开 → 使用回退表** 默认为关闭，也适用于旧版升级。这个开关只控制 Fallback 的最终表，包内备用音照常参与。**Remix** 在胜出动作有声音的层之间等权抽取，**Vanilla** 只查最终表，**Disabled** 不派发。

多个动作同时成立时，**Fallback** 先按优先级从高到低找已分配包能供音的动作。同优先级按完整动作 ID 的序数升序比较。只有玩家开启了**使用回退表**，且所有候选都没有合适的包内声音时，才按相同顺序查最终表。例如播种者还在移动，`Move` 只有最终表配音，`Work` 有玩家包配音，就选 `Work`。如果它被关闭、仍在冷却或播放失败，这次机会结束，不再补播 `Move`。见[开启回退表时的四种模式对照](archive/0.8/p0.md#回退与动作竞争)。

**只有官方管理端提供 VF1 最终回退表。** 官方 `1.7/Defs/` 下的[鼠族动作表](../1.7/Defs/VF1_Ratkin_FallbackProfile.xml)和[声音定义](../1.7/Defs/VF1_Ratkin_Voices.xml)在加载有效 Ratkin 种族时提供默认音。嵌入框架不含官方表，不要将这些 XML 复制到宿主。

仅靠新表接入种族需要重启。原版窗口可在种族的**动作 → 单独静音的回退音**中恢复继承，首发不含建表和改配音编辑器。即使普通包引用原版录音，Vanilla 也不会选中它。取消最后一个普通包保留空选择，最终表仍按模式生效。取消原包会使原持续音失去资格，其他包的同名录音不能代替原条目续播。

## 在已有动作上做变化

### 完整条目和包内备用音

想把几种声音编成一个变体时，用 `entries`。把开头的 `declaration` 整段替换为下面这段，选中成年角色时从两个可用声音中等权挑一个，整条共用一组音量和调制设置。受伤时另用单个声音。

```xml
<declaration>
  <subject>Human</subject>
  <entries>
    <li>
      <key>adult-greeting</key>
      <action>us.core/Select</action>
      <sounds>
        <li>Pawn_Boomrat_Call</li>
        <li>US_Voice_Chatter</li>
      </sounds>
      <age>Adult</age>
      <volume>0.8</volume>
      <participation><li key="us.core/Age">Skip</li></participation>
    </li>
    <li>
      <key>hurt</key>
      <action>us.core/Wounded</action>
      <sound>US_Voice_Wounded</sound>
    </li>
  </entries>
  <fallbacks>
    <li action="us.core/Select">Pawn_Boomrat_Call</li>
  </fallbacks>
</declaration>
```

- `entries` 每条写唯一 `key` 和完整 `action`，再选一个 `sound` 或非空的 `sounds` 列表。内层列表共享变体权重，相同资源会去重。完整条目和简写可以共存。
- `age` 可填 `Baby`、`Toddler`、`Child`、`Adult`。同包同动作先找精确年龄组，没有才用全年龄。已存在的精确组因彩蛋许可或资源缺失而筛空时，不再用同包全年龄。上例的 `Skip` 跳过年龄调制，仍做年龄筛选。
- `egg` 标记彩蛋，玩家可在**输出 → 彩蛋音效**开启，默认关闭。`weight`、`pitch` 要用有限正数，`volume` 用有限非负数。简写中的展开变体也能设置年龄、彩蛋、启用、音量、音调和调制参与。
- `fallbacks` 给本包每个动作至多一个备用音，按完整动作 ID 写。它跟着包的分配生效，无需官方最终表。

### 改条件、继承和调制

**动作身份。** `UsActionDef` 的 `declaration` 省略 `key` 时，ID 为声明模组的 `packageId/defName`。显式填写时按原样使用。`us.core/` 留给内置动作。动作与通知共用 ID，冲突项都无法注册。使用别人的动作时直接引用，无需重新声明。

**触发条件。** `baseAction` 只继承通用设置。受伤选中的子动作须自己声明 `<condition><all><ref>us.core/SelectEvent</ref><ref>us.core/HasCurrentInjury</ref></all></condition>`。声音、条件、发声器官要求、优先级、播放形态、共享冷却开关和动作专属资格均不继承。缺少父动作或形成环时，依赖该链的动作不可用。要让子动作优先响，应明确提高 `priority` 并提供可用的声音。

**省略与零。** 省略 `chance`、`talkingEnabled` 和适用间隔可沿父动作取值。选中、征召、解除征召使用真实秒 `interactionIntervalSeconds`。模拟事件和状态用游戏刻 `intervalTicks`，在行为设置中叫 `simulationIntervalTicks`。父子只传递同类时钟。显式 `0` 取消该间隔，其他限制仍生效。

**玩家设置优先。** 玩家设置可以覆盖行为来源的默认值。每一方先从通用到具体，同一目标内再从父动作到子动作。例如玩家关闭父项，作者开启子项也不会响，玩家单独开启子项可覆盖父项。调制参与由包的 `participation`、动作的 `actionParticipation`、条目的 `participation` 逐层细化。见[继承规则](archive/0.8/p0.md#作者能依赖哪些含义)。

以下 XML 用于查字段。移植时将 `Ratkin`、`US_RatkinExp_*` 换成实际目标和声音。[十五动作清单](examples/OfficialFifteen.xml)等例子中的 `Click` 是镜头音，角色发声请换成 `Pawn_Boomrat_Call` 等地图音。

| 想做的事 | 从哪里开始 |
| --- | --- |
| 工作、受伤或进食 | [映射](examples/AudioOnly.xml) · [最小进食包](examples/EatMinimal.xml) |
| 受伤选中时换声 | [受伤选中](examples/IdentitySelect.xml)的两条映射用同一声音。要听出区别，替换 `injured` 的 `sound`。 |
| 调整选中资格 | [选中资格](examples/SelectQualifications.xml)演示如何明确要求清醒等条件。 |
| 细分进食过程 | [进食扩展](examples/EatExtensions.xml)为子动作分别声明进食条件与发声要求。 |
| 提供行为默认值 | [行为来源](examples/BehaviorSource.xml)由玩家对目标选择。首发原版窗口不支持导入预设。 |
| 按年龄或心情调音，或使用持续音 | [调制和持续音](examples/Responses.xml) |

核对字段可查[声明解析](../Source/UniversalSqueaker/Core/Definitions/DefinitionCatalog.cs)、[条目校验](../Source/UniversalSqueaker/Core/Definitions/AudioInputBuilder.cs)和[游戏资源绑定](../Source/UniversalSqueaker/Runtime/UsAudioBindings.cs)。

### 用甲的录音和乙的调音

先分配甲的声音包。如果乙为同一目标提供了行为来源，打开原版窗口的**动作 → 仅此对象 → 此目标的行为来源 → 更换**，选择乙。只有可编辑且有候选或保留绑定的目标才显示这一行。确认会立即保存当前设置，包括待保存的修改。分配和玩家覆盖保持原样。

移除乙后仍可使用[快照](../Source/UniversalSqueaker/Core/Configuration/BehaviorSources.cs)中的有效调音。更换来源会替换快照，选**继承／不指定来源**会清除该目标的绑定和快照。快照不含录音，移除甲后能否出声取决于其他可用声音和模式。

## 让工作者在完工时回应

### 给别人已经声明的事件配音

在声音包的 `sounds` 下加一组，`action` 填提供者给出的完整动作 ID。下例假设事件为 `example.worker/Finished`，且你的模组已定义地图音 `Example_Done`。

```xml
<sounds>
  <Select>Pawn_Boomrat_Call</Select>
  <li action="example.worker/Finished">Example_Done</li>
</sounds>
```

同一动作要换着响或调音量，就把上面的完工组替换成下面这一组。外层 `li` 只接收 `action` 属性，内层 `li` 按原有变体格式填写。

```xml
<li action="example.worker/Finished">
  <li><sound>Example_Done</sound><weight>3</weight><volume>0.6</volume></li>
  <li>Pawn_Boomrat_Call</li>
</li>
```

`<Select>` 与 `<li action="us.core/Select">` 指同一动作，在 `sounds` 下同时出现会使声明失效。外层 `action` 必须写完整 ID，不能写 `Finished`。映射只负责供音。提供动作的模组未启用时，这一组不会注册事件，其他有效映射仍可用。

### 从自己的代码报告事件

先声明一次，再在真实完工时通知 US。下面是两种独立做法，选一种即可。`XmlFinished` 和 `Finished` 是两个不同的动作，不能把一个示例的通知接到另一个示例的声音映射。

- **XML 声明**见[完工通知和地图音](examples/DeclaredNotification.xml)。它声明 `example.worker/XmlFinished` 并为人类提供同名动作的声音。分配后，在事件发生处调用 `SqueakerNotifications.TryProcess(pawn, "example.worker/XmlFinished")`。
- **C# 声明**见[完工通知代码](examples/DeclaredNotification.cs)。宿主在自己的 Mod 构造函数中确认 `UsHost.Attach(content)` 返回的 `IsAccepted` 后，立即调用一次 `Register()`。框架收集动作和声音前就结束登记，等到 `IsReady`、主菜单或换档时再注册会收到 `NotificationDeclarationRequiresDefinitionPhase`。完工时把实际工作者传给 `TryProcessWorkFinished`，并使用登记时的同一个 `Contract`。上面 `example.worker/Finished` 的短写可用于这个示例。

通知返回 `true` 表示已处理输入。角色仍在冷却时也可能返回 `true`。机器发声用 `SqueakerNotifications.TryProcess(machine, actionId)`，聚落发声用 `TryProcessWorldObject(settlement, actionId)`。传入真正的实例，另为相应定义配音。物品需在地图上或由地图上的对象持有，世界对象须仍在世界中。

增加新事实或调制算法时，通过 [IUsDefinitionProvider.Collect](../Source/UniversalSqueaker/Core/Definitions/DefinitionCatalog.cs) 提供 `IUsFactSource` 或 `IUsResponseRule`，让 `UsProviderDef` 指向自己的实现。[受控提供者示例](examples/Extensions.xml)只用于离线演示，单独复制 XML 无法在游戏里增加事实。

## 把框架嵌入自己的模组

[Worker Voices](examples/Worker/) 只有元数据和声明，需要编译[宿主源码](examples/EmbeddedHost.cs)，再带上[嵌入框架](mod-structure-reference-zh.md)。**同装时，官方包和所有宿主共用同一批 Authoring、Hosting、Kernel，保留各自的内核清单。** 更新时成套更换并重新编译，不能依赖版本号相同或旧开发版二进制兼容。

**如果同装后所有宿主都不能用**，先核对每个启用模组实际加载的框架。出现 `DiscoveryBuildConflict` 时，报出的模组提供了与已加载文件不同的程序集。交换顺序可能只改变报出的名字。退出游戏，确认各宿主使用配套交付物后再启动。不要单独替换冲突 DLL 或删除玩家设置。见[双宿主对照](archive/0.8/evidence.md#sr-与-worker-双宿主)。

**仅提供语音内容的宿主**可以在官方 US 启用时只挂载内容。以下 `LoadFolders.xml` 片段适用于这样的布局。宿主 DLL、框架和清单都在 `1.7/`，全部语音声明与资源都在 `1.7/Content/`，根目录没有宿主入口。

```xml
<v1.7>
  <li>/</li>
  <li IfModNotActive="coahuilite.universalsqueaker">1.7</li>
  <li>1.7/Content</li>
</v1.7>
```

这条路径会一并停用宿主代码。需要自行登记动作、上报事件或运行其他 C# 功能的模组不能直接照搬。没有官方 US 时仍会挂载完整框架，同装其他独立宿主仍须同批。

### 组装 Worker

1. 复制 [Worker 目录](examples/Worker/)，保留根目录的 [About](examples/Worker/About/About.xml) 和[声音声明](examples/Worker/Defs/WorkerVoice.xml)。示例的 `packageId` 为 `example.worker`，依赖 Harmony，无需声明官方 US 依赖。
2. 把解压后 `UniversalSqueaker.Framework/` **里面的 `1.7/`** 合入 Worker 根目录。保留 `EmbeddedCarrier` 清单。避免多套一层 `UniversalSqueaker.Framework/` 或 `1.7/`。不要从官方包复制管理 DLL、官方清单或需求声明。
3. 按[作者工程编译命令](build-and-debug.md#compile-against-the-dll-the-author-receives)使用 `net10.0`、1.7 游戏引用及 Harmony。[外部作者工程](../tools/UniversalSqueakerExternalAuthorTests/UniversalSqueakerExternalAuthorTests.csproj)的 `UniversalSqueakerArtifactPath` 指向当批 `UniversalSqueaker.Framework/1.7/Assemblies/UniversalSqueaker.Authoring.dll`，工程从同目录引用 Hosting。
4. 只把输出的 `Example.Worker.dll` 放进 `Worker/1.7/Assemblies/`。若宿主自定义了 `LoadFolders.xml`，确认游戏能加载版本目录和声明所在目录。改作自己的模组时，同步更换程序集名、包名、Def、动作和引用。

```text
Worker/
├─ About/About.xml
├─ Defs/WorkerVoice.xml
└─ 1.7/
   ├─ Assemblies/
   │  ├─ Example.Worker.dll
   │  ├─ UniversalSqueaker.Authoring.dll
   │  └─ UniversalSqueaker.Hosting.dll
   └─ UsKernel/
      ├─ UniversalSqueaker.Kernel.dll
      └─ UsKernelManifest.xml
```

### 从启用到通知

- 在宿主自己的 `Mod` 构造函数中调用 `UsHost.Attach(content)`，保留 [UsHostBinding](../Source/UniversalSqueaker.Hosting/UsHost.cs)。`IsAccepted` 表示获准，`IsReady` 才表示服务就绪。失败时查看 `Failure`，不要另起内核。
- 单装 Worker 时，在 Worker Voices 设置中勾选 **Worker voice**。示例在游戏线程读回偏好，可写时才请求修改。等待保存和采用完成，再重启核对。
- 同装官方包时，依据 `IsManaged` 让出设置入口。即使内核来自 Worker，官方端也能管理。玩家在 **US 语音** 给人类分配 **worker voice**。宿主仍可报告事件。私有偏好不自动导入，移走官方端并重启后从 `Mod_<folder>_UniversalSqueaker.xml` 恢复。仅凭 `CarrierPackageId` 无法判断写权。
- [示例声音包](examples/Worker/Defs/WorkerVoice.xml)给选中和 `example.worker/ColonyReady` 都配了 `Pawn_Boomrat_Call`。普通空投开局时，`WorkerArrival` 在 `Pawn.SpawnSetup` 后对每局首个符合条件的新生成、清醒且未倒地的自由 Human 殖民者尝试通知一次。读档恢复已有角色会跳过。用动作 ID 和 `arrival` 条目区分通知与点选。

## C# 引用与设置写入

声明、通知和扩展引用当批 `1.7/Assemblies/UniversalSqueaker.Authoring.dll`，接入宿主另引同目录的 `UniversalSqueaker.Hosting.dll`。不要引用私有 Kernel 或管理入口。Def 和 Comp 已随 Authoring 提供，Core 规则已随 Kernel 提供。普通内容作者没有设置写权。

### 启用自己声明的包

在游戏线程检查 `IsReady`、`IsManaged` 和 `CanWriteSettings`。[UsHostPacks](../Source/UniversalSqueaker.Authoring/UsHostPacks.cs) 的 `Read` 和 `SetEnabled` 使用包的 `defName`。`Enabled`、`Disabled` 表示当前偏好。`UnknownPack` 时核对归属和声明。`Unavailable`、`NotAuthorized` 表示未成功，收到 `ManagedByOfficial` 应让出写权。

### 按种族替换动作覆盖值

**启用包和覆盖动作是两种权限。** 单装 Worker 可以给原版 `Human` 提供并启用自己的声音包，却不能以宿主身份改人类的工作设置。单装宿主只能改自己拥有的目标。下面的 `ownedRace` 要传入宿主自己定义的种族名，在游戏线程调用。

```csharp
using UniversalSqueaker;

public static class WorkVolume
{
    public static BehaviorOverrideResult QueueQuietWork(string ownedRace, out string diagnostic)
        => SqueakerBehaviorOverrides.QueueRaceOverride(ownedRace, CoreActions.Work,
            new BehaviorValues { Volume = 0 }, out diagnostic);
}
```

[`QueueRaceOverride`](../Source/UniversalSqueaker.Authoring/SqueakerBehaviorOverrides.cs) **整行替换这个种族对该动作的覆盖值**。上例显式把工作音量设为零。如果这一行原来还有自定义音调，省略 `Pitch` 会让它恢复继承。要保留的覆盖值须一起提交。`QueueOverride` 和 `CommitOverride` 也会整行替换。只想调整自己包里的一条录音时，直接用[变体音量](#只调一条声音)。

### 怎样判断是否保存

- `Queued` 只表示已排队。宿主通过 `UsHostBinding` 分别检查待保存 `SavePending`、上次失败 `SaveFailure`、实际写入次数 `PhysicalSaveCount`、待采用 `PublicationPending`。这些状态只反映自己的设置。
- 动作覆盖返回 `Rejected` 或 `KernelUnavailable` 时查看 `diagnostic`。`OutsideHostScope` 表示越权，`ManagedByOfficial` 表示交给官方端。
- 需要先写盘再采用时，参考[提交示例](examples/CommittedOverride.cs)。`CommitOverride` 返回 `Committed` 才表示已写盘。若诊断以 `Committed:RuntimePublishFailed` 开头，文件已提交，只修复运行时发布。

发布前核对完整 XML、动作 ID、继承链、目标、游戏实际加载的目录和资源依赖。静态检查与编译无法证明派发、听感、保存重开或同装时只响应一次。
