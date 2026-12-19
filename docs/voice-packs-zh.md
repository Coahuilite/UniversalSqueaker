# 为 US 0.8.x 制作声音包与嵌入框架

本文面向 **RimWorld 1.7 / US 0.8.x 研发候选**。给已有动作配音只要 XML。你可以先试一声游戏自带的地图音，也可以直接[放入自己的录音](#给选中回应加几条备选录音)。给其他模组已经声明的事件配音也只要 XML。需要[报告自己的事件](#让工作者在完工时回应)或[不依赖官方模组独立运行](#把框架嵌入自己的模组)时再看 C# 示例。

## 给人类角色加一声选中回应

在你的模组里新建 `Defs/HumanVoice.xml`。下面的例子依赖官方 US 模组，声音用游戏自带的 `Pawn_Boomrat_Call`，不需要自己录音、编译 DLL 或声明新动作。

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

1. 在 `About/About.xml` 中把 `coahuilite.universalsqueaker` 列入 `modDependencies` 和 `loadAfter`，让官方模组先加载。可参考[完整元数据](examples/ResourcePack/About/About.xml)。为模组和声音包分别选定独有的 `packageId` 和 `defName`。两者合起来标识玩家选择的包，不要随意改名。
2. 启用模组后，打开 **US 语音**，搜索 `label` 里的「人类选中回应」，核对目标是人类，点**分配**。安装不会自动分配普通声音包。使用 Fallback 模式时，可以先只分配这一个包。
3. 在当前地图点选一名玩家控制、清醒、未倒地的人类角色。若只听见游戏本身的选中提示，见[排查步骤](#勾选后没听见)。

换目标就改 `subject`，填游戏里的定义名。只给某个异种配音时，在 `subject` 之后加 `<child>异种的定义名</child>`。换动作就改 `Select`，例如受伤时用 `Wounded`。内置动作可以省略 `us.core/` 前缀。其他动作写[完整 ID](#让工作者在完工时回应)。动作区分大小写，每个动作在 `sounds` 下只写一组。

**想让角色睡觉时出声？** 在上面示例的 `sounds` 里加一行 `<Sleep>Pawn_Boomrat_Call</Sleep>`。它给[内置动作](../Source/UniversalSqueaker/Core/Definitions/BuiltInPawnContracts.cs) `us.core/Sleep` 配音。US 在状态检查时读取[当前任务的睡眠标志](../Source/UniversalSqueaker/Game/UsPawnFacts.cs)，没有当前任务驱动器时状态未知。角色睡着后仍受间隔和其他播放条件限制。只想在刚入睡时响一次，需要另有能观察到那一刻的事件。

### 引用哪一个声音

**填游戏最终加载的 `SoundDef.defName`。** 原版、本包和[其他模组的声音](examples/ReferencedAudio.xml)都用同一种写法。下面的例子用 `Pawn_Boomrat_Call` 引用原版声音，用 `Example_PocketChirps_Greeting` 引用本包声音，用 `US_Voice_Chatter` 引用官方 US 的定义。最后一条复用原版录音，无需安装鼠族。

游戏完成原生声音解析后，US 按需绑定包和回退表引用的声音。同名时使用游戏最终查到的对象。请给自己的定义取独有名称，把必需的声音、种族和动作提供者写进 `About/About.xml` 的 `modDependencies`，用 `loadAfter` 声明加载顺序。声音引用不接受文件路径、网址或旧版 `core/`、`self/`、`other.package/` 前缀。改用裸名时保留动作 ID 中的斜线。

### 同一个动作换着响

想从完整模组改起，可以用[短鸣 · Pocket Chirps](examples/ResourcePack/)（`example.pocketchirps`）。它有[自带的声音定义](examples/ResourcePack/Defs/ChirpSound.xml)和[声音包声明](examples/ResourcePack/Defs/PocketChirps.xml)。下面两种写法二选一。

**等权**：在 `sounds` 里把原来的 `Select` 换成列表，每个 `li` 是一个变体。两条都可用时，机会相同。

```xml
<Select>
  <li>Example_PocketChirps_Greeting</li>
  <li>US_Voice_Chatter</li>
</Select>
```

**带权**：短鸣示例把第一条展开，给它 3 份权重，第二条省略权重就是 1 份。`Draft` 是独立的征召动作，不参加选中时的抽取。

```xml
<sounds>
  <Draft>Pawn_Boomrat_Call</Draft>
  <Select>
    <li><sound>Example_PocketChirps_Greeting</sound><weight>3</weight></li>
    <li>US_Voice_Chatter</li>
  </Select>
</sounds>
```

**省略可选字段时**，格式版本 `formatVersion` 为 `1`，包和变体的 `weight` 也都是 `1`。同一来源层先按包权重选包，再按变体权重在包内选。多写几条不会提高整个包的份额，也不会增加动作触发次数。变体默认启用、适用全年龄、不是彩蛋，音量 `volume` 和音调 `pitch` 都是 1 倍。要关闭某条用 `<enabled>false</enabled>`，不要把权重写成零。

**何时要写条目键？** 简写会自动生成内部键，供本次加载时排序、诊断和复核持续音使用。不要跨版本依赖它的格式。同一动作重复使用同一声音时，给每个变体起独立的键，例如 `<li><key>greeting</key><sound>MySound</sound></li>`。一个包内的条目键必须唯一。

**少一个声音会怎样？** US 会跳过缺失的声音和未加载动作的映射，其他合格变体仍可参与。重复键、未知简写组、非法权重等声明错误会让整个包失效。

### 给选中回应加几条备选录音

**只想试自己的录音？** 复制整个 [RecordedVoice 模组目录](examples/RecordedVoice/)，按下面第 2 步放好录音再启用。本机试用无需改 XML。准备自己的发布包时，换成唯一的 `packageId`、定义名和声音目录。不要发布未获授权的音频。

1. 已有模组时，复制[录音目录模板](examples/RecordedVoice/Defs/RecordedVoice.xml)到自己模组的 `Defs/`。这一个文件包含地图 `SoundDef` 和引用它的声音包，无需再复制开头的选中示例。按[第一步](#给人类角色加一声选中回应)声明模组依赖。
2. 将一条或多条短录音放入 `Sounds/ExampleStudio/Select/`，例如 `hello_01.ogg`。正式制作时，把 `ExampleStudio` 统一换成自己的前缀，包括文件夹、两个 `defName`、`clipFolderPath` 和 `Select` 中的声音名。
3. 启用模组，在 **US 语音** 搜索 `recorded greeting`，给人类分配这个包。试听时只分配这一个包，点选当前地图上符合条件的人类角色。

`AudioGrain_Folder` 从 `Sounds/` 下的相对目录读取录音。增减同组录音不用改 XML。US 选中这一条 `SoundDef`，游戏再从目录中选片。只想指定某一个文件时，把模板中的目录 `li` 换成 `<li Class="AudioGrain_Clip"><clipPath>ExampleStudio/Select/hello_01</clipPath></li>`，省略扩展名。

如果模组通过 `LoadFolders.xml` 另选 `1.7/`，把 `Defs/` 和 `Sounds/` 一起放在 `1.7/` 下，检查 `v1.7` 确实选中这个目录。选用 Ogg Vorbis 时，检查成品的实际编码和解码峰值。同一批 `.ogg` 里也可能混有 Ogg FLAC。保留原件，只转换需要处理的副本。

### 只调一条声音

把模板中的 `<Select>ExampleStudio_Greeting</Select>` 换成下面一组，只把这一条选中回应调到原音量的 60%。

```xml
<Select>
  <li><sound>ExampleStudio_Greeting</sound><volume>0.6</volume></li>
</Select>
```

同一目录中的录音共用这份调整。要分别调音量、音调或权重，给每组录音定义独立的 `SoundDef`，在同一个 `Select` 下各写一条 `li`。要给整个动作提供可选默认值，见[行为来源](#改条件继承和调制)。这两种操作都无需写玩家设置。

### 从 0.6 换过来

已有的 `subject` 和完整 `entries` 可以照用。删除声音来源前缀，例如把 `self/MySound` 改成 `MySound`。更早的包在 `UsVoicePackDef` 的 `declaration` 里，用上面的 `subject` 替换 `race`，或者整组 `family`、`namespace`、`target`。**只写新字段。** 保持包的 `defName`、条目键和准确的异种不变。不要批量替换行为来源、玩家模板或设置文件里的字段。

官方管理端现在使用 `Mod_<folder>_UniversalSqueakerMod.xml`。旧开发版 `Mod_<folder>_SqueakerMod.xml` 保留原样，当前版本不导入、不覆盖。请在游戏内重新核对分配和调音。

比如一栋建筑也叫 “human”，但它的定义名是 `MyMod_HumanBuilding`，就不会收到 `Human` 的声音。US 看游戏加载完的定义，不看显示名，也不另选一次覆盖顺序。只有 `ThingDef` 和 `WorldObjectDef` 两张表里**都**有同一个定义名时，才需要说明查哪张表：在 `subject` 上加 `kind="Thing"` 或 `kind="WorldObject"`。

### 给物品、建筑和世界对象配音

仍然用开头的 XML。改包名、`subject` 和 `Select` 里的声音引用。普通物品和世界对象都不写 `child`，也不添加角色组件。

| 想让谁响 | `subject` 的内容 | 给它的 SoundDef |
| --- | --- | --- |
| 地图上的一堆钢材 | `Steel` | `context` 用 `MapOnly`，每个子声音的 `onCamera` 为 `false`。 |
| 一栋建筑 | 该建筑的 ThingDef 定义名 | 同上。不要拿建造它的工人当声音位置。 |
| 世界地图上的聚落 | `Settlement` | 用 `WorldOnly` 和 `onCamera=true`。也接受纯镜头的 `Any`。 |

不需要为普通物品伪造清醒、征召、年龄等事实。给物品配音时，先用无年龄标签的条目。两堆钢材用同一份设置，选中冷却互不影响。物品被带在身上时，声音位置跟随持有者，实例身份不变。世界对象用镜头提示音，不会按殖民地地图上的某个格子播放。

**让机器完工时发声**需要有人知道是哪台机器刚刚完工。声音包只负责为这件事配音；实际事件由接入机器的模组[声明并通知](#让工作者在完工时回应)。

### 勾选后没听见？

只有游戏接受这次选择、需要播放反馈，而且最终选中了这个角色，才有机会听到回应。连续点击还受选中间隔限制，默认为 0.3 秒，按现实时间计算。

- **找不到包**：检查模组加载顺序、`subject` 拼写、`defName` 和条目键。只有简写组能写 `<Select>`；完整条目要写 `<action>us.core/Select</action>`。
- **包在，声音却不可用**：核对 `defName`、依赖和录音能否加载。角色用 `MapOnly`，子声音的 `onCamera` 均为 `false`。一次性动作不能使用持续音，持续动作可用单发素材。若有引用失败且全包都没有绑定到声音，查 `PackAudioUnavailable`。
- **响的是别的声音**：核对异种、同一目标分配的其他包和[播放模式](#可选的最终回退表)。游戏自己的选中反馈不等于 US 已派发声音。
- **动作成立却无声**：再看玩家开关、音量和冷却。使用 Icespar 界面时，在**设置 → 诊断**中查该实例的**最近事件**，核对原因、实际请求的声音和当时的剩余冷却。详见[选中资格](openspec/specs/official-actions/spec.md)和[声音选择](openspec/specs/audio-selection/spec.md)。

### 可选的最终回退表

对于角色的同一个动作，**Fallback** 依次考虑异种常规音、同种族常规音、当前精确目标已分配包的[包内备用音](#在已有动作上做变化)和种族最终回退表。异种不会借用父种族包的备用音。**Remix** 在胜出动作有声音的层之间等权抽取，**Vanilla** 只查最终表，**Disabled** 不派发。

多个动作同时成立时，**Fallback** 先按优先级从高到低找已分配包能供音的动作。同优先级按完整动作 ID 的序数升序比较。所有候选都没有合适的包内声音时，才按相同顺序查最终表。例如播种者还在移动，`Move` 只有最终表配音，`Work` 有玩家包配音，就选 `Work`。如果它被关闭、仍在冷却或播放失败，这次机会结束，不再补播 `Move`。见[四种模式对照](openspec/changes/us08-embedded-framework/p0.md#回退与动作竞争)。

**只有官方管理端提供 VF1 最终回退表。** 官方模组在根目录 `Defs/` 提供[鼠族动作表](../Defs/VF1_Ratkin_FallbackProfile.xml)和[配套声音定义](../Defs/VF1_Ratkin_Voices.xml)。只有加载了有效的 `Ratkin` 种族才采用这张表。它把十五个动作映射到使用原版音频片段的声音，不附带录音，也不替玩家分配普通声音包。嵌入框架不含 VF1 的类型、配置、默认内容或编辑器，不要把这两份 XML 复制进宿主。

仅靠新表为一个原先没有声明的种族启用响应时，完整重启游戏以安装组件。已接入种族的表可在带 Icespar 侧栏的官方管理端单独编辑保存。编辑器的声音列表只提供 Core 中可用的单发地图音。普通声音包即使引用原版录音，仍按普通包参与选音，Vanilla 模式不会选到它。取消最后一个包时会保留该目标的空选择，官方默认音仍按模式生效。持续音会复核原来的包、条目和声音。取消原包后，即便另一个包引用相同录音，也不能让这段持续音继续播放。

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

- `declaration` 下的 `sounds` 可以给内置动作或其他已声明动作配音。`entries` 的每个 `li` 必须写 `key` 和完整 `action`，再选一个 `sound` 或一个非空的 `sounds` 列表。条目内的列表只列声音引用，共享该条目的权重。相同资源在这个列表内会去重。简写与完整条目可以共存，键不能相撞。
- `age` 可填 `Baby`、`Toddler`、`Child`、`Adult`。同包同动作先找精确年龄组，没有才用全年龄。若精确组已存在，因彩蛋许可或资源缺失而筛空，也不会再用同包全年龄。`egg` 标记彩蛋；上面的 `Skip` 跳过年龄调制，不取消年龄筛选。
- 包权重写在 `declaration`，变体权重写在 `li`。`weight`、`pitch` 都要用有限正数；`volume` 用有限非负数，可以为零。简写里展开的 `li` 也能写 `age`、`egg`、`enabled`、`volume`、`pitch` 和 `participation`。
- `fallbacks` 给这个包的每个动作至多一个备用音，按完整动作 ID 写，沿用同一套声音引用语法。它跟着包的分配生效，不是 VF1，不需要官方回退表。

### 改条件、继承和调制

**给新动作起名。** 在 `UsActionDef` 的 `declaration` 中省略 `key`，US 会用声明模组的 `packageId` 和该 `UsActionDef` 的 `defName` 组成完整动作 ID，例如 `example.worker/InjuredSelect`。显式填写时按原样使用，例如 `example/InjuredSelect`。ID 区分大小写，`us.core/` 留给内置动作。动作与通知共用 ID，多个声明争用同一 ID 时冲突项都无法注册。声音包可以引用其他作者的动作，无需重新声明。

**把触发条件写全。** `baseAction` 只继承通用设置。要在选中受伤角色时换声，子动作自己写 `<condition><all><ref>us.core/SelectEvent</ref><ref>us.core/HasCurrentInjury</ref></all></condition>`。实际响应主体由本次事件或状态确定。子动作不继承父动作的声音、条件、发声器官要求、优先级、播放形态、共享冷却开关或选中和进食的专属限制。缺少父动作或形成继承环时，依赖该链的动作不可用。

**省略与零不同。** 声明中省略 `chance`、`talkingEnabled` 和适用的间隔可沿父动作取默认值。选中、征召和解除征召使用真实秒 `interactionIntervalSeconds`，模拟事件和状态使用游戏刻 `intervalTicks`（行为设置中叫 `simulationIntervalTicks`）。只有父子都能使用的时钟才逐层传递，两个单位不换算。显式 `0` 取消本动作的相应间隔，其他适用限制仍生效。

**同一次机会只选一个动作。** 先看条件和适用的声音。没有可用声音的动作让位，不会提前抽签。其余按 `priority` 从高到低竞争，平手按完整动作 ID 的序数升序。子动作想优先响就明确提高优先级。例如，受伤选中动作没有可用声音，普通选中动作仍可凭自己的条件和录音胜出。胜出后遇到静音、冷却、概率未中或输出拒绝，本次结束。

在游戏中试听，请先用[地图音示例](examples/ResourcePack/)或[自己的录音](examples/RecordedVoice/Defs/RecordedVoice.xml)。下表是历史机制与离线用例，适合按字段查阅。移植时把 `Ratkin` 和 `US_RatkinExp_*` 换成实际加载的目标和声音。[十五动作清单](examples/OfficialFifteen.xml)、最小进食包、选中资格和进食扩展保留了 `Click` 占位。`Click` 是镜头音，角色在地图上发声请换成 `Pawn_Boomrat_Call` 等地图音。

| 想做的事 | 从哪里开始 |
| --- | --- |
| 给工作、受伤或进食配音 | [两条声音映射](examples/AudioOnly.xml) · [最小进食包](examples/EatMinimal.xml) |
| 选中受伤角色时换一种回应 | 看[受伤选中示例](examples/IdentitySelect.xml)的 `UsActionDef`。示例两条映射用的是同一声音；要听出区别，改 `injured` 的 `sound`。 |
| 单独调整选中资格 | [选中资格示例](examples/SelectQualifications.xml)演示怎样明确要求角色清醒等条件。官方选中动作的三项默认资格不会自动复制给子动作。 |
| 新增独立动作，或细分进食过程 | [进食扩展](examples/EatExtensions.xml)。示例明确写出进食过程和受伤条件，并为子动作单独要求发声器官。 |
| 提供一套可选的行为默认值 | [行为来源](examples/BehaviorSource.xml)要单独选定。[玩家模板](examples/PlayerTemplate.xml)要手动导入，导入不会绑定行为来源。 |
| 按年龄或心情调音，或使用持续音 | [调制和持续音示例](examples/Responses.xml) · [调制与输出规则](openspec/specs/audio-output/spec.md) |

**需要核对字段时**，看[声明解析与简写展开](../Source/UniversalSqueaker/Core/Definitions/DefinitionCatalog.cs)、[条目校验与缺失隔离](../Source/UniversalSqueaker/Core/Definitions/AudioInputBuilder.cs)和[游戏资源绑定](../Source/UniversalSqueaker/Runtime/UsAudioBindings.cs)。

**玩家设置优先。** 包的 `participation` 定义调制参与方式；同包的 `actionParticipation` 可以按动作改写，条目里的 `participation` 再细化到变体。行为来源可以给出行为默认值，但不能替玩家决定条目的调制参与方式。行为来源和玩家设置都可逐项覆盖启用、音量、音调、说话开关及适用的间隔。先处理作者设置，再处理玩家设置。每一方先从通用到具体（如种族再到异种），同一目标内再从父动作到子动作。比如玩家关闭父动作，作者开启子动作也不会让它响。玩家在同一目标单独开启子动作则可覆盖父项。明确填的 `0` 和 `false` 都算设置。见[0.8 的继承规则](openspec/changes/us08-embedded-framework/p0.md#作者能依赖哪些含义)。

### 用甲的录音和乙的调音

先分配甲的声音包。如果乙为同一个目标提供了[行为来源](examples/BehaviorSource.xml)，在 [Icespar 设置页](../README.zh-CN.md#想再调细一点)打开这个目标的动作列表，在「此目标的行为来源」点「来源」，选乙提供的条目。单独分配甲的包不会替你选择乙。乙的模组移除后，仍可读取[有效的调音快照](../Source/UniversalSqueaker/Core/Configuration/BehaviorSources.cs)。快照里没有录音，移除甲后能否出声仍取决于其他可用声音和播放模式。

如果只想复制一次参数，可以导入作者提供的[玩家模板](examples/PlayerTemplate.xml)。[导入](../Source/UniversalSqueaker/Settings/BehaviorPresetImporter.cs)只在所选目标上把模板列出的参数写成玩家覆盖。模板以后改动不会自动改写这些值。想让某项重新跟随上层，就在该项选「继承」。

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

这里响应的是**完成工作的角色**。通知返回 `true` 表示已处理这次输入。角色还在冷却时也可以返回 `true`，但不会出声。只有要引入新事实或调制算法时，才需要[提供器接口](../Source/UniversalSqueaker/Core/Definitions/DefinitionCatalog.cs)。通过 `IUsDefinitionProvider.Collect` 提供 `IUsFactSource` 或 `IUsResponseRule`。缺少事实时 US 不会猜条件成立，也不会改播 Call。

如果要响的是机器本身，把真实的 `Thing` 传给 `SqueakerNotifications.TryProcess(machine, actionId)`；聚落等世界对象用 `TryProcessWorldObject(settlement, actionId)`。这两个入口也接受注册过的同一个 `NotificationContract`。要有对应定义的声音包，地图物品须在当前游戏地图上或由地图上的对象持有，世界对象须还在世界中。不要把种族名或实例编号当成对象传入。

自定义通知属于模拟事件，用游戏 tick。玩家交互用真实秒。两者的间隔不叠加。独立的 Crying、Giggling 等动作仍可声明；旧 `SqueakVoicePackDef`、旧组件动作计划和未声明的字符串不能代替动作定义。见[声明规则](openspec/specs/core-contracts/spec.md)和[响应时机](openspec/specs/response-opportunities/spec.md)。

## 把框架嵌入自己的模组

[Worker Voices](examples/Worker/) 演示宿主如何随自己的内容带上框架。目录里只有模组元数据和声明，还需要[宿主源码](examples/EmbeddedHost.cs)编译出的程序集和[完整的嵌入包](mod-structure-reference-zh.md)。如果只想换声音，使用上面的 XML 即可。

**与其他宿主或官方模组同装时**，各方使用同一次构建的五个框架 DLL，保留各自的清单。0.8 首发不保证旧开发版调用程序集可用。更新时请成套替换框架，按当前 API 重新编译宿主。

### 组装 Worker

1. 以 [About](examples/Worker/About/About.xml) 和[声音声明](examples/Worker/Defs/WorkerVoice.xml) 为起点。示例的 `packageId` 是 `example.worker`，依赖 Harmony，无需声明官方 US 依赖。
2. 把同次构建的 `UniversalSqueaker.Framework/` 内的 `Assemblies/` 和 `UsKernel/` 原样合到宿主根目录，保留 `EmbeddedCarrier` 清单。不要在宿主目录内再嵌套 `UniversalSqueaker.Framework/`。不要从官方包补入 `UniversalSqueaker.dll`、`UsUI/` 或官方清单。
3. 用 `net10.0` 和对应 1.7 游戏引用编译宿主源码，引用 `Assemblies/UniversalSqueaker.Authoring.dll` 和同目录的 `UniversalSqueaker.Hosting.dll`。[外部作者工程](../tools/UniversalSqueakerExternalAuthorTests/UniversalSqueakerExternalAuthorTests.csproj)通过 `UniversalSqueakerArtifactPath` 选择 Authoring，通过 `RimWorld17Dir` 选择游戏引用。示例的 Harmony 补丁使用 `Harmony17ArtifactPath` 指定的 DLL，省略时使用 `Lib.Harmony` 2.4.2 编译。可直接参考[作者工程编译命令](build-and-debug.md#compile-against-the-dll-the-author-receives)。
4. 把编译出的 `Example.Worker.dll` 放进宿主的 `Assemblies/`，无需复制其他编译输出或游戏、Harmony 依赖。将示例改作自己的模组时，为程序集、包、Def 和动作选独立名称，同步更新所有引用。

```text
Worker/
├─ About/About.xml
├─ Defs/WorkerVoice.xml
├─ Assemblies/
│  ├─ Example.Worker.dll
│  ├─ UniversalSqueaker.Authoring.dll
│  ├─ UniversalSqueaker.Hosting.dll
│  └─ UniversalSqueaker.RimWorld.dll
└─ UsKernel/
   ├─ UniversalSqueaker.Core.dll
   ├─ UniversalSqueaker.Kernel.dll
   └─ UsKernelManifest.xml
```

### 从启用到通知

- **接入服务时**，在宿主自身的 `Mod` 构造函数里调用 `UsHost.Attach(content)`，保留返回的 [UsHostBinding](../Source/UniversalSqueaker.Hosting/UsHost.cs)。`IsAccepted` 表示宿主已获接纳。`IsReady` 才表示服务就绪。未就绪时查看 `Failure`，不要自行创建第二个内核。
- **单装 Worker 时**，在 Worker Voices 设置里勾选 **Worker voice**。示例在游戏线程用 `UsHostPacks.Read("WorkerVoice")` 读回偏好，可写时才调用 `SetEnabled("WorkerVoice", enabled)`。`Last request` 显示上次请求结果，`Settings saved this session` 统计本次启动的实际写入。`Queued` 后勾选状态可能已更新，等保存与采用完成，再重启核对。
- **写入失败后再改**，`SaveFailure` 仍可报告上次失败。`SavePending` 表示还有未写入的修改，`PublicationPending` 表示设置仍待运行时采用。[示例窗口](examples/EmbeddedHost.cs)分别显示这三项，不能从其中一项推断另外两项。
- **与官方模组同装时**，用 `IsManaged` 判断官方端是否已接管。接管后隐藏宿主的语音设置入口，在 **US 语音** 中给人类分配 **worker voice**。宿主仍可报告事件，本地偏好保留，不自动导入官方设置。移除官方端并重启后，宿主从自己的 `Mod_<folder>_UniversalSqueaker.xml` 读回原偏好。请按 `IsManaged` 和 `CanWriteSettings` 判断写权。
- **示例有两种触发方式**。选中符合条件的人类角色使用 `us.core/Select`。另一条 `example.worker/ColonyReady` 来自 `WorkerArrival` 对 `Pawn.SpawnSetup` 的 Harmony 后置补丁。进入游玩状态后，每局只对首个新生成到地图、清醒且未倒地的 `Human` 自由殖民者尝试通知一次。读档恢复已有角色时会跳过。示例无需在存档中增加 `GameComponent`。
- **两条映射都用 `Pawn_Boomrat_Call`。** [Worker 声明](examples/Worker/Defs/WorkerVoice.xml)将 `Select` 和 `example.worker/ColonyReady` 放在同一个 `sounds` 下。后者展开变体保留原先的 `arrival` 键。要区分两次请求，请换成容易辨认的不同声音，结合事件和派发记录判断。成功编译或听到一次声音都不能证明同装时仅派发了一次。

## C# 引用与设置写入

从旧工程迁移时，用当前包根目录下的 `Assemblies/UniversalSqueaker.Authoring.dll` 替换旧 Contracts.V07 引用并重新编译。声明、通知和一般作者调用无需引用 Core、Kernel 或官方管理端。使用宿主接入时再引用 Hosting。直接调用旧 `SqueakerMod` 或 `GameSettings` 的代码需要改写。普通声明和通知提供者没有设置写权。已获接纳但未登记为宿主的提供者调用覆盖接口，会收到 `SettingsAuthorityUnavailable`。

### 启用自己声明的包

在游戏线程先检查 `IsReady`、`IsManaged` 和 `CanWriteSettings`，再处理[自有包接口](../Source/UniversalSqueaker.Authoring/UsHostPacks.cs)每次调用的结果。`Read` 和 `SetEnabled` 用的是包的 `defName`。`Enabled`、`Disabled` 表示当前偏好；请求与现状相同时不必再保存。`UnknownPack` 时核对归属和声明是否被接受；`Unavailable`、`NotAuthorized` 不算成功，收到 `ManagedByOfficial` 应让出写权。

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

- `Queued` **只表示已接受并排队**，无论来自包开关还是动作覆盖，都不是写盘回执。即使当前效果已改变，保存仍可能失败。通过宿主的 `UsHostBinding` 查看是否待保存（`SavePending`）、失败原因（`SaveFailure`）、写盘次数（`PhysicalSaveCount`）和运行时是否仍待采用（`PublicationPending`）。这些状态只反映当前宿主自己的设置。
- 动作覆盖返回 `Rejected` 或 `KernelUnavailable` 时查看 `diagnostic`。例如 `OutsideHostScope` 表示越过宿主权限，`ManagedByOfficial` 表示应交给官方端。
- 确需先写盘再采用，见[两种调用的对照示例](examples/CommittedOverride.cs)。`CommitOverride` 返回 `Committed` 才表示已写盘。若诊断以 `Committed:RuntimePublishFailed` 开头，文件已提交，只修复运行时发布，不要重复写盘。见[配置提交](openspec/specs/configuration-publication/spec.md)。

## 不经过游戏的纯 Core 调用

以下面向维护纯 Core 调用方的开发者。游戏模组使用上面的作者入口，保持 `UsKernel/` 私有。[受控提供者用例](examples/Extensions.xml)中的 `ControlledExampleProvider` 来自私有 Core，只用于离线演示。单独复制这份 XML 不能给游戏增加事实。游戏扩展应自行实现 Authoring 的 `IUsDefinitionProvider` 并在 `UsProviderDef` 中指向自己的提供者。

- 游戏里由 US 查表。纯 Core 没有游戏数据库，调用方给 `VoicePackDeclaration.Subject` 赋值，在 `AudioInputBuilder.AddPack` 的声明和声音绑定函数之间传入解析好的 `BehaviorDomain`。目标和子目标必须与声明一致。包选择键仍是 `packageId:DefName`。
- 纯 Core 仍可把 `NonPawn` 的 `BehaviorDomain` 放入 `ResponseFrame`，调用 `ResponseSession.Respond(RuntimeView, ResponseFrame, policy, ...)`。持续音的 `Review` 沿用同一套默认值。旧对象域使用自己的命名空间和目标，不套用 Pawn 的指令范围、说话、进食或选中资格，也不接受这些专属设置。这个纯 Core 入口与游戏中传入实际 `Thing` 或 `WorldObject` 的通知入口分开使用。
- 手动查询默认值时，`BehaviorContract.DeclaredDefaults(action, family)` 和 `Defaults(action, policy, family)` 接受 `"Pawn"`、`"Thing"`、`"WorldObject"` 和 `"NonPawn"`。省略 family 的旧重载仍按 Pawn 处理。高层调用不用改走 `DecisionInput`。

发布前检查完整 XML、动作 ID、继承关系、目标、参数和资源依赖。离线检查能验证声明和请求。实际听感、选包、保存重开和不同模式，要在对应游戏版本里分别确认。
