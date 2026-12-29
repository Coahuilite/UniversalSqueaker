# 为 US 0.8.x 制作声音包与嵌入框架

**适用于 RimWorld 1.7、Bootstrap 协议 1 和未发布的 Framework 0.8.7 开发候选。** 已发布的旧宿主与开发候选有不同的加载契约。使用旧版时请查对应发行标签，升级前阅读[宿主迁移说明](#把框架嵌入自己的模组)。第一次制作声音包，可先看[创作与技术指南](author-guide-zh.md)。

| 想做什么 | 从哪里开始 |
| --- | --- |
| 不录音、不编译，先让 Human 选中时发声 | 将[短鸣](examples/ResourcePack/)整个目录复制到 Mods，启用 Harmony、官方 US 和短鸣。按下节分配，搜索「短鸣」。 |
| 给已有动作换录音 | [录音模板](#给选中回应加几条备选录音)需要放入自己的音频。仅写 XML。 |
| 同一条录音用于两个动作 | [一声两用](#同一条录音用于装备和闲置)直接引用游戏录音，分别设置权重和音量。 |
| 调整现有动作多久响一次 | [安静巡逻](#只改动作的概率和共享冷却)保持原动作和声音映射，按目标调概率和共享冷却。 |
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
2. 启用模组并重启游戏，在 **US 语音** 搜索「人类选中回应」，给人类勾选**分配**。安装普通包后仍要分配。初次试听时，启用播放，暂时只给这个目标分配一个包。
3. 在地图点选一名玩家控制、清醒、未倒地的人类角色。若只有游戏点击声，见[排查步骤](#勾选后没听见)。

`subject` 填实际定义名。给某个异种配音时，另写 `<child>异种的定义名</child>`。内置动作可省略 `us.core/`，如受伤用 `Wounded`。其他动作用 `<li action="完整动作ID">`。动作区分大小写，在 `sounds` 中每个动作只写一组。

想让角色睡觉时出声，可在 `sounds` 加 `<Sleep>Pawn_Boomrat_Call</Sleep>`。内置 `us.core/Sleep` 在状态检查时读取[当前任务的睡眠标志](../Source/UniversalSqueaker/Game/UsPawnFacts.cs)，没有当前任务驱动器时状态未知。若只想在刚入睡时响一次，需要能观察到这一刻的事件。

### 引用哪一个声音

填最终加载的 **`SoundDef.defName`**。原版、本包和[其他模组的声音](examples/ReferencedAudio.xml)写法相同。不要填文件路径、网址或包名前缀。必需的音频、种族和动作提供者写入 `modDependencies`，用 `loadAfter` 声明加载顺序。自有定义取独有名称，同名时 US 只能看到游戏最终解析的对象。

### 同一个动作换着响

[短鸣的声音包](examples/ResourcePack/Defs/PocketChirps.xml)使用原版 `Pawn_Boomrat_Call` 和 `Pawn_Chick_Call`，另有一个[本包的声音定义](examples/ResourcePack/Defs/ChirpSound.xml)复用原版录音。把原例的 `sounds` 整段换成以下内容时，也要带上本包的声音定义。

```xml
<sounds>
  <Draft>Pawn_Boomrat_Call</Draft>
  <Move>Pawn_Chick_Call</Move>
  <Select>
    <li><sound>Example_PocketChirps_Greeting</sound><weight>3</weight></li>
    <li>Pawn_Chick_Call</li>
  </Select>
</sounds>
```

- 征召用 `Draft`，移动用 `Move`，选中用 `Select`。选中时两条可用变体的权重为 3 比 1。去掉 `weight` 就等权。同一来源层先按包权重选包，再按变体权重选条目。增加变体不提高整个包的份额。
- 省略 `formatVersion`、包和变体权重时均为 1。变体默认启用、全年龄、普通音，`pitch` 默认为 1 倍。没有显式 `volume` 时用[包默认音量](#设置整包的默认音量)，未设置包默认音量时为 1 倍。关闭一条用 `<enabled>false</enabled>`。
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

### 同一条录音用于装备和闲置

把[一声两用](examples/SharedRecording/)整个目录复制到 Mods，启用 Harmony、官方 US 和这个示例。重启后在 **US 语音** 搜索「一声两用」，给人类分配。让角色装备一件武器，或等他停步闲置。选中角色本身不会触发这两个动作。

[完整 XML](examples/SharedRecording/Defs/SharedRecording.xml) 用一个地图 `SoundDef` 和一个 `AudioGrain_Clip` 指向游戏里的单条爆炸鼠录音。两个动作都引用 `Example_SharedRecording_Chirp`，各有小鸡叫声作为备选。

| 动作 | 短叫与小鸡的权重 | 抽到短叫时的音量倍率 |
| --- | --- | --- |
| 装备事件 `Equip` | 3 比 1 | 省略，沿用本包默认值 1 |
| 闲置状态 `Call` | 3 比 7 | 仅这条引用设为 `0.77` |

两条均可用且已选中这个包时，短叫在装备组占 75%，在闲置组占 30%。动作条件、间隔和概率决定这次是否有机会播放。同一供音层先按**包权重**选包，再按当前动作的**变体权重**选条目。把唯一一条的 `weight` 调小，仍然只会抽到它。只想降低闲置短叫的音量，改 `Call` 里的 `volume` 即可，装备和小鸡声都不受影响。

想核对抽到了哪一条，打开 **为什么没响？ → 查看详情**。先核对角色、游戏刻和动作，再看声音条目。两次都抽到短叫时，条目键会分别包含 `us.core/Equip` 和 `us.core/Call`，声音名都是 `Example_SharedRecording_Chirp`。详情中的动作音量来源与这条录音的倍率分开计算。

换成自己的录音时，把文件放在 `Sounds/ExampleStudio/Clips/chirp.ogg`，将唯一的 `clipPath` 改为 `ExampleStudio/Clips/chirp`。两个动作随之一起换声。移到另一动作只需移动那条 `li`，保留原动作则复制引用。发布前换用自己的包名、定义名和目录，更新所有引用。

需要给每条录音独立分组、调权或调音量时，每条建一个这样的 `SoundDef`。一组录音始终共用参数时，[目录模板](#给选中回应加几条备选录音)更省事。US 选中该定义后，游戏从 `AudioGrain_Folder` 选片，US 的变体权重只管整组。

### 设置整包的默认音量

Framework 0.8.4 新增 `defaultVolume`。在 `declaration` 中与 `subject` 并列填写。[Worker 的人类包](examples/Worker/Defs/WorkerVoice.xml)将其设为 `0.65`。下面在此基础上单独调整移动条目。

```xml
<declaration>
  <subject>Human</subject>
  <defaultVolume>0.65</defaultVolume>
  <sounds>
    <Select>Pawn_Boomrat_Call</Select>
    <Move>
      <li><sound>Pawn_Boomrat_Call</sound><volume>0.4</volume></li>
    </Move>
  </sounds>
</declaration>
```

选中条目使用 `0.65`，移动条目使用 `0.4`。无论简写变体还是完整条目，显式 `volume` 都直接替代包默认值，二者不相乘。省略 `defaultVolume` 时默认值为 `1`。这两个音量字段均接受有限非负数，最大为 `float.MaxValue`。显式 `0` 表示零音量。动作设置、系统音量和游戏混音仍会影响听感。

只要宿主依赖这个 XML 字段，就要在自己的需求中声明 `min="0.8.4"` 或更高版本。纯 XML 包若还需兼容 0.8.3，请省略新字段，分别在条目中写 `volume`。旧版解析器会拒绝带未知字段的声明。保留 `formatVersion` 为 `1`，无需更换 Bootstrap 协议。

### 迁移已有声音包

保留包名、条目键、异种和完整动作 ID。已有 `subject` 与 `entries` 可以照用。只在 `UsVoicePackDef.declaration` 里把 `race` 或整组 `family`、`namespace`、`target` 换成 `subject`。声音引用只留定义名，例如把 `self/MySound` 改为 `MySound`。不要批量替换动作 ID、行为来源或玩家设置里的字段。[玩家设置](#怎样判断是否保存)由产品管理，声音包迁移不改写它。

原版仍按原名称发现 Def 和组件。Bootstrap 保留完整的 `declaration` 节点，由选出的 Framework 解释并校验。升级语法时保留这些入口。某个声明加载失败时，不会把解析到一半的内容当成有效映射。即使是 `enabled=false` 的条目，也必须满足格式、键和数值要求。

旧 `<fallbacks>` 在声明中只留下包级诊断 `IgnoredLegacyFallbacks`。框架忽略其中的引用，仍会校验和处理其他普通条目。要让某条旧录音继续参与选音，将它明确写到相应的 `sounds` 组或 `entries` 中。若已有同名组，向组内增加变体。这样它会与其他普通条目一起参与抽取。只含旧备用音的包不能供音。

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
| 响了别的声音 | 检查异种、同一目标分配的其他包及其他启用的独立产品。见[选音顺序](#启用与选音)。 |
| 动作成立却静音 | 看本产品的播放开关、分配、音量和动作开关。在原版窗口**为什么没响？**中刷新并搜索实例，点**查看详情**。核对本次游戏刻、原因、声音和冷却，新操作不一定留下记录。 |

<a id="可选的最终回退表"></a>

### 启用与选音

**启用**时，只有已分配包提供的普通映射可以发声，包括包内明确引用的原版录音。**禁用**会阻止该产品的新播放，并停止它的持续音。新装默认启用。旧设置中的 Fallback、Remix 或缺省模式迁为启用，Vanilla、Disabled 或无法识别的模式迁为禁用。VF1 最终表不再供音。旧包见[迁移已有声音包](#迁移已有声音包)。

1. 每个产品分别处理自己有资格响应的对象。同一产品内，多个动作同时成立时，按优先级从高到低检查，同优先级按完整动作 ID 的序数升序比较。
2. 对于同一动作，角色先查精确异种分配的普通条目，没有可播放的再查种族分配。物品和世界对象只查自己的目标。没有可用映射的动作让给后续候选。
3. 选定胜出动作后，即使它被静音、仍在冷却或派发失败，本次机会也结束。例如同时移动和工作时，若 `Move` 没有普通映射而 `Work` 有，后者可胜出。若胜出的 `Work` 未能播放，不补播其他动作。

取消最后一个包会保留空选择。取消持续音的原包，其他包即使也引用同一录音，也不能替原条目续播。一次原生操作可能分别触发两个自治产品，各自在自己的运行域中结算。排查时要核对产品、目标、动作和包键。

## 在已有动作上做变化

<a id="完整条目和包内备用音"></a>

### 完整条目与变体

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
        <li>Pawn_Chick_Call</li>
      </sounds>
      <age>Adult</age>
      <volume>0.8</volume>
      <participation><li key="us.core/Age">Skip</li></participation>
    </li>
    <li>
      <key>hurt</key>
      <action>us.core/Wounded</action>
      <sound>Pawn_Boomrat_Call</sound>
    </li>
  </entries>
</declaration>
```

- `entries` 每条写唯一 `key` 和完整 `action`，再选一个 `sound` 或非空的 `sounds` 列表。内层列表共享变体权重，相同资源会去重。完整条目和简写可以共存。
- `age` 可填 `Baby`、`Toddler`、`Child`、`Adult`。同包同动作先找精确年龄组，没有才用全年龄。已存在的精确组因彩蛋许可或资源缺失而筛空时，不再用同包全年龄。上例的 `Skip` 跳过年龄调制，仍做年龄筛选。
- `egg` 标记彩蛋，玩家可在**输出 → 彩蛋音效**开启，默认关闭。`weight`、`pitch` 要用有限正数，`volume` 用有限非负数。简写中的展开变体也能设置年龄、彩蛋、启用、音量、音调和调制参与。

### 只改动作的概率和共享冷却

**默认都不用填。** 同一产品里，同一个角色的多个动作共用一段冷却时间。选中回应可能因此推迟紧随其后的受伤声。想让选中少响，又不延长共享冷却，可以在行为来源里这样写。需要实际胜选的 Framework 0.8.6 或更新的兼容版。

```xml
<UniversalSqueaker.UsBehaviorSourceDef>
  <defName>QuietPatrol</defName>
  <declaration family="Pawn" target="Human">
    <action key="us.core/Select" chance="0.45" interactionIntervalSeconds="3" writeSharedCooldown="false" />
    <action key="us.core/Move" writeSharedCooldown="false" />
    <action key="us.core/Wounded" checkSharedCooldown="false" />
  </declaration>
</UniversalSqueaker.UsBehaviorSourceDef>
```

把[安静巡逻](examples/QuietPatrol/)复制到 Mods，启用 Harmony、官方 US 和示例。给人类分配声音，然后在 **动作 → 仅此对象 → 此目标的行为来源 → 更换** 选 `example.quietpatrol/QuietPatrol`。只分配声音保留原节奏。玩家选用后，来源会影响**同一产品内这个目标的所有包**，也可用于别人的录音。取消分配仍会保留来源。想恢复上层设置，选**继承／不指定来源**。

**可选的推荐入口。** 在 `UsVoicePackDef` 的 `<declaration recommendedBehaviorSource="example.quietpatrol/QuietPatrol">` 上用完整来源 ID 指明建议。US 0.8.6 配合 Framework 0.8.7 会在分配页显示**查看推荐**，玩家可预览新旧来源点名的动作再确认。每包各自推荐，不按加载顺序取舍。仅同产品、同一精确目标且可选的来源会出现。来源缺失、歧义或目标不符时仍可使用正常录音。省略属性或由早期服务读取时，没有这个快捷入口。

| 可省略的动作属性 | 何时生效 |
| --- | --- |
| `chance` | 从 0 到 1 的有限基础概率，替代该动作原有的基础概率。上例的选中是 45% 起算，事件系数和活动度仍会影响结果，最高为 100%。状态直接使用基础概率，活动度影响成功后的等待。语言能力仍单独判定。 |
| `checkSharedCooldown` | `true` 要求已有共享冷却结束，`false` 允许该模拟动作忽略它。上例的受伤回应仍受自己的间隔限制。 |
| `writeSharedCooldown` | `true` 允许派发时延长共享冷却，`false` 保持原期限。上例的移动只改写入，仍按原规则检查。原生派发结果不确定时同样按写入设置保护，拒绝和维持已有持续音不会刷新冷却。 |

**两个时钟。** 选中、征召和解除征召只检查自己的真实秒间隔。它们可以写共享冷却，不能设置 `checkSharedCooldown`。普通策略还豁免死亡和精神崩溃。对确定无法检查的动作填写该属性会拒绝该目标的来源。能同时响应交互与模拟的自定义动作只在模拟时检查。既有期限不会被清零，已经推迟的状态检查也不会提前。

**哪些动作会跟着变。** 同一动作的种族值可由精确异种逐项覆盖，省略保留上层或原动作的值。显式 `0` 和 `false` 有效。这三个属性不会传给其他 ID 的子动作。`UsActionDef` 中的元素名仍为 `chance`、`checkShared` 和 `writeShared`，声明概率的父子继承不变。玩家已有的开关、间隔和其他覆盖保持优先。

**怎样核对。** [完整示例](examples/QuietPatrol/Defs/QuietPatrol.xml)还把闲置 `Call` 的基础概率设为零。动作有声并胜出后，概率未中也结束本次机会，不改投其他动作或包。在**为什么没响？ → 查看详情**中核对当时的动作、来源和判定原因。一次派发无法证明概率分布或实际听感。

**旧版兼容。** 旧服务会拒绝含新属性的行为来源，仍可单独加载合法声音包。兼容基线 0.8.5 能在保存时保留快照里的可选值，但降级期间可能忽略它们，连 `chance="0"` 也可能恢复出声。需要持续关闭时请用玩家动作开关。详见[版本与快照](framework-sdk-zh.md#同代版本与扩展)。

### 改条件、继承和调制

**动作身份。** `UsActionDef` 的 `declaration` 省略 `key` 时，ID 为声明模组的 `packageId/defName`。显式填写时按原样使用。`us.core/` 留给内置动作。动作与通知共用 ID。跨产品重复声明也会冲突，冲突项都无法注册。使用别人的动作时直接引用，无需重新声明。动作、条件实现和配音要能在同一运行域找到。

**触发条件。** `baseAction` 只继承通用设置。受伤选中的子动作须自己声明 `<condition><all><ref>us.core/SelectEvent</ref><ref>us.core/HasCurrentInjury</ref></all></condition>`。声音、条件、发声器官要求、优先级、播放形态、共享冷却开关和动作专属资格均不继承。缺少父动作或形成环时，依赖该链的动作不可用。要让子动作优先响，应明确提高 `priority` 并提供可用的声音。

**省略与零。** 在动作声明里省略 `chance`、`talkingEnabled` 和适用间隔可沿父动作取值。选中、征召、解除征召使用真实秒 `interactionIntervalSeconds`。模拟事件和状态用游戏刻 `intervalTicks`，在行为设置中叫 `simulationIntervalTicks`。父子只传递同类时钟。显式 `0` 取消该间隔，其他限制仍生效。

**玩家设置优先。** 玩家设置可以覆盖行为来源的默认值。每一方先从通用到具体，同一目标内再从父动作到子动作。例如玩家关闭父项，作者开启子项也不会响，玩家单独开启子项可覆盖父项。调制参与由包的 `participation`、动作的 `actionParticipation`、条目的 `participation` 逐层细化。见[继承规则](archive/0.8/p0.md#作者能依赖哪些含义)。

以下 XML 用于查字段。移植时将 `Ratkin`、`US_RatkinExp_*` 换成实际目标和声音。[十五动作清单](examples/OfficialFifteen.xml)等例子中的 `Click` 是镜头音，角色发声请换成 `Pawn_Boomrat_Call` 等地图音。

| 想做的事 | 从哪里开始 |
| --- | --- |
| 工作、受伤或进食 | [映射](examples/AudioOnly.xml) · [最小进食包](examples/EatMinimal.xml) |
| 受伤选中时换声 | [受伤选中](examples/IdentitySelect.xml)的两条映射用同一声音。要听出区别，替换 `injured` 的 `sound`。 |
| 调整选中资格 | [选中资格](examples/SelectQualifications.xml)演示如何明确要求清醒等条件。 |
| 细分进食过程 | [进食扩展](examples/EatExtensions.xml)为子动作分别声明进食条件与发声要求。 |
| 提供行为默认值 | [行为来源](examples/BehaviorSource.xml)由玩家对目标选择。[玩家预设](examples/PlayerTemplate.xml)是另一种稀疏模板，须由支持导入的界面显式复制，原版窗口目前不提供导入按钮。 |
| 按年龄或心情调音，或使用持续音 | [调制和持续音](examples/Responses.xml) |

核对字段可查[声明解析](../Source/UniversalSqueaker/Core/Definitions/DefinitionCatalog.cs)、[条目校验](../Source/UniversalSqueaker/Core/Definitions/AudioInputBuilder.cs)和[游戏资源绑定](../Source/UniversalSqueaker/Runtime/UsAudioBindings.cs)。

### 用甲的录音和乙的调音

先确认甲和乙属于同一产品的目录，再分配甲的声音包。如果乙为同一目标提供了行为来源，打开原版窗口的**动作 → 仅此对象 → 此目标的行为来源 → 更换**，选择乙。只有可编辑且有候选或保留绑定的目标才显示这一行。确认会立即保存当前设置，包括待保存的修改。分配和玩家覆盖保持原样。

移除乙后仍可使用[快照](../Source/UniversalSqueaker/Core/Configuration/BehaviorSources.cs)中的有效调音。更换来源会替换快照，选**继承／不指定来源**会清除该目标的绑定和快照。快照不含录音，移除甲后，只有同一运行域内其他已分配包仍有合格的普通映射，才能继续供音。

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

`<Select>` 与 `<li action="us.core/Select">` 指同一动作，在 `sounds` 下同时出现会使声明失效。外层 `action` 必须写完整 ID，不能写 `Finished`。映射只负责供音。提供动作的模组未启用或在另一自治产品中时，本域无法用这条映射响应事件，其他有效映射仍可用。普通 XML 内容进入官方 US 的公共运行域。若动作由独立宿主提供，应把配音放入该产品，或由宿主主动委托给公共产品。

### 从自己的代码报告事件

在自己的 Mod 构造函数直接调用 `UsHost.Attach(content)`，确认 `IsAccepted` 后再启用 US 相关代码。通知只声明一次。运行时由声明所属模组在真实完工时、游戏主线程上通知 US。知道完整 ID 不能代替声明方报告事件。下面是两种独立做法，选一种即可。`XmlFinished` 和 `Finished` 是两个不同的动作，不能把一个示例的通知接到另一个示例的声音映射。

- **XML 声明**见[完工通知和地图音](examples/DeclaredNotification.xml)。它声明 `example.worker/XmlFinished` 并为人类提供同名动作的声音。将 XML 与上报代码放在同一个模组，分配后，在事件发生处调用 `SqueakerNotifications.TryProcess(pawn, "example.worker/XmlFinished")`。
- **C# 声明**见[完工通知代码](examples/DeclaredNotification.cs)。宿主在自己的 Mod 构造函数中确认 `UsHost.Attach(content)` 返回的 `IsAccepted` 后，立即调用一次 `Register()`。框架收集动作和声音前就结束登记，等到 `IsReady`、主菜单或换档时再注册会收到 `NotificationDeclarationRequiresDefinitionPhase`。完工时把实际工作者传给 `TryProcessWorkFinished`，并使用登记时的同一个 `Contract`。上面 `example.worker/Finished` 的短写可用于这个示例。

通知返回 `true` 表示已处理输入。角色仍在冷却时也可能返回 `true`。机器发声用 `SqueakerNotifications.TryProcess(machine, actionId)`，聚落发声用 `TryProcessWorldObject(settlement, actionId)`。传入真正的实例，另为相应定义配音。物品需在地图上或由地图上的对象持有，世界对象须仍在世界中。

**通知的条件何时可用？** `NotificationContract` 的 `restriction` 只能引用声明时已登记的事实。若依赖稍后收集的作者事实，先登记通知，再用 `UsActionDef` 编写附加条件。定义收集结束后、读档和换局时都不能重新登记通知。

1. [Companion 的 C# 入口](examples/Companion/CompanionMod.cs)获准后登记 `example.companion/Arrived`。此时先不引用自定义的地图事实。
2. 收集[Companion 定义](examples/Companion/Defs/CompanionSounds.xml)时，`CompanionMap` 提供 `example.companion/ViewingHome`。后置动作 `example.companion/HomeArrival` 用 `all` 要求 `example.companion/Arrived/Notification` 和 `example.companion/ViewingHome`。即使已设 `baseAction`，也要显式写出这些条件。
3. 游戏中，符合示例限定的角色成功完成 `Goto` 时，代码只用登记时的 `Arrived` 通知对象上报一次。正查看家园地图时，`HomeArrival` 才能满足两个条件。声音包给 `HomeArrival` 配音即可。

增加新事实或调制算法时，通过 [IUsDefinitionProvider.Collect](../Source/UniversalSqueaker.Authoring/AuthorContracts.cs) 提供 `IUsFactSource` 或 `IUsResponseRule`，让 `UsProviderDef.providerClass` 指向自己的实现。声明与实现必须归入同一运行域。[受控提供者示例](examples/Extensions.xml)只用于离线演示，单独复制 XML 无法在游戏里增加事实。

## 把框架嵌入自己的模组

[Worker Voices](examples/Worker/) 提供元数据和声明。还要编译[宿主源码](examples/EmbeddedHost.cs)，合入[嵌入交付包](framework-sdk-zh.md#组装宿主)。完整编译命令和 SDK 用法见[嵌入宿主指南](framework-sdk-zh.md)。自治宿主可独立于官方 US 运行，仍需加载 Harmony。

**迁移旧宿主。** 退出游戏，备份 Config。所有实际启用的旧宿主都要清理旧 `UniversalSqueaker.Hosting.dll`、`UniversalSqueaker.Authoring.dll`、旧 `UsKernel/` 镜像和清单，按新契约重新编译入口。保留原模组 ID、文件夹名、设置路径和内容标识。不要把新旧框架叠装。如果还有无法升级的旧宿主，先停用冲突宿主，或恢复完整旧组合。[历史双宿主记录](archive/0.8/evidence.md#sr-与-worker-双宿主)只适用于旧组合。

**同代更新。** 保持 Bootstrap 的原生类型和程序集身份稳定。升级兼容的 Framework 时，原样替换镜像和已签候选记录，保留本宿主自己的需求。依赖新增能力或 XML 语义时提高 `min`。构建时间只用于同版重制品排序，无法表达接口要求。开发包只在信任相同开发公钥的环境中使用。

**仅提供语音内容的宿主**可以在官方 US 启用时只挂载内容。以下 `LoadFolders.xml` 片段适用于这样的布局。宿主 DLL、框架和清单都在 `1.7/`，全部语音声明与资源都在 `1.7/Content/`，根目录没有宿主入口。

```xml
<v1.7>
  <li>/</li>
  <li IfModNotActive="coahuilite.universalsqueaker">1.7</li>
  <li>1.7/Content</li>
</v1.7>
```

这条路径会一并停用宿主代码。需要自行登记动作、上报事件或运行其他 C# 功能的模组不能直接照搬。没有官方 US 时仍会挂载完整框架。若要保留自己的 C# 通知和其他功能，改用下文的显式委托。

### 组装 Worker

1. 复制 [Worker 目录](examples/Worker/)，保留根目录的 [About](examples/Worker/About/About.xml) 和[声音声明](examples/Worker/Defs/WorkerVoice.xml)。示例的 `packageId` 为 `example.worker`，依赖 Harmony，无需声明官方 US 依赖。
2. 把解压后 `UniversalSqueaker.Framework/` 里的 `1.7/` 合入 Worker 根目录，保留交付物中与 `1.7/` 平级的 `SDK/` 供编译。不要复制官方管理端和官方需求。
3. 编辑 `1.7/UsFramework/Manifest.xml`，在 `<UsFramework>` 内给现有的 `<Candidate .../>` 添加下面这个同级元素。不要改动已签字段和镜像。

   ```xml
   <Requirement packageId="example.worker" target="RimWorld17" protocol="1" min="0.8.4" maxExclusive="1.0.0"/>
   ```

4. 依[作者工程编译命令](framework-sdk-zh.md#从交付包编译)使用 `net10.0`、1.7 游戏引用及 Harmony。[外部作者工程](../tools/UniversalSqueakerExternalAuthorTests/UniversalSqueakerExternalAuthorTests.csproj)的 `UniversalSqueakerArtifactPath` 指向 `UniversalSqueaker.Framework/1.7/Assemblies/UniversalSqueaker.Bootstrap.dll`。将整组 `SDK/*.cs` 与宿主入口编入同一程序集。
5. 将输出的 `Example.Worker.dll` 放进 `Worker/1.7/Assemblies/`。使用 `LoadFolders.xml` 时确认入口、清单、候选和 Def 都在实际挂载的目录中。改作自己的模组时，同步更换程序集名、包名、需求、Def、动作和引用。

```text
Worker/
├─ About/About.xml
├─ Defs/WorkerVoice.xml
└─ 1.7/
   ├─ Assemblies/
   │  ├─ Example.Worker.dll
   │  └─ UniversalSqueaker.Bootstrap.dll
   └─ UsFramework/
      ├─ Manifest.xml
      └─ UniversalSqueaker.Framework.dll
```

当前 Worker 的 [XML](examples/Worker/Defs/WorkerVoice.xml) 和[设置页](examples/EmbeddedHost.cs)依赖 0.8.4 新增的 `defaultVolume` 与 `UsClient.PackVolume`，请用相应 SDK 编译并提高 Worker 的下界。[Companion 工程](examples/Companion/Companion.csproj)使用已有功能，可保留 `min="0.8.3"`。同代升级时可以保留已编译的 Companion，用新版 Worker 核对两种加载顺序。见[Companion 组装说明](examples/Companion/README.md)。

清单元素和字段名区分大小写。需求的 `packageId` 要与实际模组一致。版本用三个非负整数段，包含下界，排除上界。每个包至多一个需求和一个候选。需求和候选分开核验。只消费服务的宿主可以保留 Bootstrap 与需求，省去候选和镜像，但必须另有启用包提供兼容镜像。只提供候选的包没有接入权，也不计入兼容宿主数。

首次有效接入会读取所有已挂载的清单，包括尚未运行构造函数的宿主。引导器先逐份核对协议、目标、签名、版本、构建时间和实际 DLL 摘要。相同版本与摘要的副本合并，采用最新的有效签名时间。同版同刻却有不同可信摘要时，排除该组。只剩一份时直接核定准入，多份时依次选兼容宿主更多、版本更高、已签时间更新的镜像。首调者和官方包均无优先权。

候选损坏或落选的宿主仍可按合法需求接入。即使首调者不兼容，其他获准宿主仍可启动。没有可信镜像、没有兼容宿主、公共类型冲突或绑定失败时，检查 `usdiag US Bootstrap` 日志里的触发者、范围、镜像来源、排除原因和接入名单。修正后重启，不要在当前进程另起服务，也不要删除玩家设置。

### 从启用到通知

1. 在宿主自己的 `Mod` 构造函数中直接调用 `UsHost.Attach(content)`，保留 [UsHostBinding](../Source/UniversalSqueaker.Hosting/UsHost.cs)。调用程序集须能唯一归属于当前启用包。若 `IsAccepted` 为假，显示 `Failure`，跳过 US 相关登记、补丁和配置，保留其他功能。
2. 获准后立即登记 C# 通知，再创建 `new UsClient(binding)`。在订阅目录前选择是否委托。即使申请了委托，也要创建并保留 `new EmbeddedSettings(client, content)`。只有最终自治的产品收到目录回调，加载、验证并发布首份快照。此时不要等 `IsReady`。
3. 运行时检查 `IsReady` 和 `Failure`。查看 `FrameworkVersion` 和 `CarrierPackageId` 可以确认实际提供服务的版本和载体。写权由当前产品的授权决定。
4. 在 **Worker Voices** 中启用 **Enable Worker playback**，勾选 **Worker voice for humans**。[示例包](examples/Worker/Defs/WorkerVoice.xml)给选中、移动、`example.worker/ColonyReady` 和 `example.worker/Finished` 都配了 `Pawn_Boomrat_Call`。新游戏中，`WorkerArrival` 对首位新生成、清醒且未倒地的自由 Human 殖民者尝试一次 XML 通知，跳过读档恢复。成功完成 `DoBill` 时，`WorkerFinished` 对实际工作者报告 C# 通知。用动作 ID 和 `arrival`、`finished` 条目区分。

设置页还可单独勾选 **Signal when selecting a settlement**，为 `WorkerSettlement` 启用世界地图上的聚落选中提示。这个包使用 `WorldOnly` 和镜头音，独立于 `WorkerVoice` 的人类配音。

**选择委托。** 同装官方包时，Worker 默认仍自治。在 Worker 设置里勾选 **Use Universal Squeaker after restarting RimWorld**，重启后 Worker 会尝试 `client.DelegateTo("coahuilite.universalsqueaker")`。委托成功后，仅接收方管理该内容，玩家在 **US 语音** 给人类分配 **worker voice**。Worker 仍可报告事件，私有声音文件不打开、不合并、不覆盖。若请求未获接受，Worker 继续自治。取消委托并重启后恢复自己的偏好。更换同一产品的管理界面仍共用原设置写入者，不增加运行域。

## C# 引用与设置写入

声明、通知、Def、组件和提供者接口随 Bootstrap 交付。只引用 `1.7/Assemblies/UniversalSqueaker.Bootstrap.dll`，不要引用私有 Framework、官方管理端或另建共享 SDK 程序集。普通 XML 包无需清单或 DLL。C# 登记、通知上报、提供者回调和能力调用都要求模组已通过接入。即使只消费其他包提供的镜像，也要提交自己的需求并检查 `IsAccepted`。

宿主使用 [UsClient](../Source/UniversalSqueaker.SDK/UsClient.cs) 调用能力。直接查询时，从原接入程序集调用 `binding.Resolve(id, major)`，当前主版本为 `1`，未知或不支持的能力返回 `null`。先核对委托类型，再调用。详细标识见[能力与独立管理](framework-sdk-zh.md#能力与独立管理)。

在声音包收录后，于游戏主线程调用 `client.PackVolume("WorkerVoice")`，对应能力 `us.audio.packVolume` 主版本 `1`。它只读本模组声明的包默认音量，Worker 委托后也可读。结果不含单条 `volume` 覆盖或玩家设置。缺少能力、尚未收录或查不到自有包时，结果可能为 `null`，应显示不可用，保留 `0` 的真实含义。

### 启用自己声明的包

在游戏主线程检查 [EmbeddedSettings](../Source/UniversalSqueaker.SDK/EmbeddedSettings.cs) 的 `Writable`。用 `SetEnabled(true)` 启用本产品，再调用 `SetPack("WorkerVoice", true)` 分配自己声明的包。参数取包的 `defName`。用 `ReadPack("WorkerVoice")` 读回偏好，返回 `null` 表示无法取得当前状态。勾选后仍需满足播放条件并有合格映射。

### 按种族替换动作覆盖值

自治宿主可修改自己目录中目标与动作的组合。Worker 的包面向 `Human`，因此可给本产品的人类角色设置工作音量，其他产品的 `Human` 配置保持独立。下例放在编入 SDK 的宿主程序集内，`settings` 是已获权的 `EmbeddedSettings` 实例。

```csharp
using System.Text.Json.Nodes;
using UniversalSqueaker.Sdk;

internal static class WorkVolume
{
    internal static bool QueueQuietWork(EmbeddedSettings settings, out string diagnostic)
        => settings.QueueOverride(new UsOverride
        {
            Family = "Pawn", Target = "Human", Action = "us.core/Work",
            Values = new JsonObject { ["Volume"] = 0d }
        }, out diagnostic);
}
```

`QueueOverride` 与 `CommitOverride` 都会**整行替换**。上例只显式保留零音量，若原行还有自定义音调，省略 `Pitch` 会恢复继承。需要保留的覆盖值须一起提交。仅调整自己包内某一条录音时，直接用[变体音量](#只调一条声音)。

若只想改玩家的一项覆盖，使用 0.8.5 SDK 的 [`QueueFields` 或 `CommitFields`](framework-sdk-zh.md#只改一项玩家覆盖)。同样提交 `Volume = 0` 时，已有音调仍保留。传入 `["Volume"] = null` 只清除这一项。可在 [Worker 设置页](examples/EmbeddedHost.cs)操作 Human 的 Select 音量，核对其他字段和重启状态。依赖[可选扩展往返](framework-sdk-zh.md#同代版本与扩展)时，使用 0.8.5 SDK 并声明 Framework 下界 0.8.5。

### 怎样判断是否保存

- 在主线程更新时调用 `Tick()`，关窗或写设置时调用 `Flush()`。普通编辑尝试立即发布，保存排队进行。检查 `SavePending`、`SaveFailure` 和实际写入计数 `PhysicalSaveCount`。这些属性属于本产品的 `EmbeddedSettings`。
- [提交示例](examples/CommittedOverride.cs)演示两种顺序。`QueueOverride` 返回 `true` 表示已接受编辑。`CommitOverride` 返回 `true` 表示已写盘。返回 `false` 时看 `diagnostic`，例如 `OutsideHostScope` 表示目标或动作不在当前目录范围内。
- 运行时是否采用另看 `PublicationPending` 和 `PublicationFailure`。已落盘但未发布时，保留原件，让更新流程重试发布或显式调用 `Retry()`，无需重复提交文件。
- 自治 SDK 使用游戏 Config 下经文件名清理的 `Mod_<FolderName>_UniversalSqueaker.xml`。首次获权保存旧 v1 时先留存原始字节，再提交 v2。遇到未知格式、文件被外部改动或写权失效时，先排除冲突，避免覆盖原件。

发布前核对完整 XML、动作 ID、继承链、目标、有效加载目录和资源依赖。实机分别检查单装、两种加载顺序、委托与撤回、保存重启、派发和听感。编译成功不能证明这些运行结果。
