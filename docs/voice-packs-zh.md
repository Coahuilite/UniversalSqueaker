# 为 US 0.7 制作声音包

## 给人类角色加一声选中回应

假设你的模组已经有一条名叫 `MyHello` 的 `SoundDef`。想让玩家选中人类角色时有机会听到它，在模组的 `Defs` 目录里放一份 XML：

```xml
<Defs>
  <UniversalSqueaker.UsVoicePackDef>
    <defName>US_MyHumanVoice</defName>
    <label>人类选中回应</label>
    <declaration>
      <subject>Human</subject>
      <entries>
        <li>
          <key>hello</key>
          <action>us.core/Select</action>
          <sound>MyHello</sound>
        </li>
      </entries>
    </declaration>
  </UniversalSqueaker.UsVoicePackDef>
</Defs>
```

- **给谁？** 在 `subject` 填游戏里的 `defName`，不用写它属于什么类型。只给某个异种配音时，再在旁边加一行 `<child>异种的定义名</child>`。
- **什么时候？** `us.core/Select` 是选中动作的完整 ID。给受伤配音就写 `us.core/Wounded`。可以从[十五个官方动作的 XML](examples/OfficialFifteen.xml)里挑需要的条目。
- **播什么？** 把 `MyHello` 换成实际的声音定义名，不填文件名。声音也可以来自[另一个模组](examples/ReferencedAudio.xml)，记得声明依赖。

`label` 是玩家在设置里看到的包名。`US_MyHumanVoice` 是包的定义名，`hello` 是这条映射在包内的唯一键。加第二条时，复制整个 `<li>`，给它另一个键。即使两条都用 `MyHello`，它们仍是两条独立的映射。

**只想给已有动作配音，写到这里就够了。** 不需要 C#、开发模式或另一份行为定义。普通发行构建会自动启用[默认响应规则](openspec/specs/ordinary-policy/spec.md)，但不会替玩家选包。打开 US 设置，在首屏搜索「人类选中回应」，核对同一行的对象是人类，再点**分配**。原版窗口和 Icespar 窗口都这样操作。

### 给选中回应加几条备选录音

把 `hello_01.ogg` 和 `hello_02.ogg` 放在模组的 `1.7/Sounds/MyVoice/Select/` 下，在 `1.7/Defs/` 下定义上例的 `MyHello`。两条录音放进同一个 `subSounds` 条目，游戏每次从中挑一条。路径相对 `Sounds/`，不写扩展名。

如果模组有 `LoadFolders.xml`，在 `v1.7` 里明确列出 `1.7`。只在 About 声明支持 1.7、另建一个同名目录还不够：加载表若只写到 `v1.6`，游戏可能照旧表加载，跳过新录音和程序集。

```xml
<Defs>
  <SoundDef>
    <defName>MyHello</defName>
    <context>MapOnly</context>
    <subSounds>
      <li>
        <grains>
          <li Class="AudioGrain_Clip"><clipPath>MyVoice/Select/hello_01</clipPath></li>
          <li Class="AudioGrain_Clip"><clipPath>MyVoice/Select/hello_02</clipPath></li>
        </grains>
        <volumeRange>50~50</volumeRange>
        <pitchRange>1~1</pitchRange>
        <distRange>15~70</distRange>
      </li>
    </subSounds>
  </SoundDef>
</Defs>
```

用自己的前缀替换文件夹和定义名，以免两个包撞名。选用 Ogg Vorbis 时，检查成品的实际编码和解码峰值：同一批 `.ogg` 里也可能混有 Ogg FLAC。保留原件，只转换需要处理的副本。听到别的声音时，先和包内录音比对，尤其是已有最终回退音的种族。

### 从 0.6 换过来

在 `UsVoicePackDef` 的 `declaration` 里，用上面的 `subject` 替换 `race`，或者整组 `family`、`namespace`、`target`。**只写新字段。** 保持包的 `defName`、条目键和准确的异种不变。不要批量替换行为来源、玩家模板或设置文件里的字段。

比如一栋建筑也叫 “human”，但它的定义名是 `MyMod_HumanBuilding`，就不会收到 `Human` 的声音。US 看游戏加载完的定义，不看显示名，也不另选一次覆盖顺序。只有 `ThingDef` 和 `WorldObjectDef` 两张表里**都**有同一个定义名时，才需要说明查哪张表：在 `subject` 上加 `kind="Thing"` 或 `kind="WorldObject"`。

### 给物品、建筑和世界对象配音

仍然用开头的 XML。改包名、`subject` 和 `sound`，保留 `us.core/Select`。普通物品和世界对象都不写 `child`，也不添加角色组件。

| 想让谁响 | `subject` 的内容 | 给它的 SoundDef |
| --- | --- | --- |
| 地图上的一堆钢材 | `Steel` | `context` 用 `MapOnly`，每个子声音的 `onCamera` 为 `false`。 |
| 一栋建筑 | 该建筑的 ThingDef 定义名 | 同上。不要拿建造它的工人当声音位置。 |
| 世界地图上的聚落 | `Settlement` | 用 `WorldOnly` 和 `onCamera=true`。也接受纯镜头的 `Any`。 |

不需要为普通物品伪造清醒、征召、年龄等事实。给物品配音时，先用无年龄标签的条目。两堆钢材用同一份设置，选中冷却互不影响。物品被带在身上时，声音位置跟随持有者，实例身份不变。世界对象用镜头提示音，不会按殖民地地图上的某个格子播放。

**让机器完工时发声**需要有人知道是哪台机器刚刚完工。声音包只负责为这件事配音；实际事件由接入机器的模组[声明并通知](#让工作者在完工时回应)。

### 勾选后没听见？

在地图上点选一名由玩家控制、清醒且没有倒地的人类角色。只有游戏接受这次选择、需要播放反馈，而且最终选中了这个角色，才有机会听到回应。连续点击还受选中间隔限制，默认为 0.3 秒，按现实时间计算。

- **包没出现**：检查 `subject` 的拼写和大小写、前置模组、包名和条目键。动作必须写完整 ID，不能把 `us.core/Select` 简写成 `Select`。
- **响的是别的声音**：异种自己的常规音排在种族常规音之前。Fallback 取第一个有声音的层，Remix 在有声音的层间抽选。Vanilla 只读最终回退表，Disabled 不派发。
- **动作成立却无声**：检查实际加载的 `SoundDef`、播放条件、音量和玩家开关。使用 Icespar 界面时，在**系统 → 诊断**中查该实例的**最近事件**，核对原因、实际请求的声音和当时的剩余冷却。出现选择反馈不等于 US 已派发。详见[选中资格](openspec/specs/official-actions/spec.md)和[声音选择](openspec/specs/audio-selection/spec.md)。

## 在已有动作上做变化

| 想做的事 | 从哪里开始 |
| --- | --- |
| 给工作、受伤或进食配音 | [两条声音映射](examples/AudioOnly.xml) · [最小进食包](examples/EatMinimal.xml) |
| 选中受伤角色时换一种回应 | 看[受伤选中示例](examples/IdentitySelect.xml)的 `UsActionDef`。示例两条映射用的是同一声音；要听出区别，改 `injured` 的 `sound`。 |
| 单独调整选中资格 | [选中资格示例](examples/SelectQualifications.xml)演示怎样明确要求角色清醒等条件。官方选中动作的三项默认资格不会自动复制给子动作。 |
| 新增独立动作，或细分进食过程 | [进食扩展](examples/EatExtensions.xml)。继承只带来父动作的固定条件。子动作有自己的 ID、优先级、声音和设置。 |
| 提供一套可选的行为默认值 | [行为来源](examples/BehaviorSource.xml)要单独选定。[玩家模板](examples/PlayerTemplate.xml)要手动导入，导入不会绑定行为来源。 |
| 按年龄或心情调音，或使用持续音 | [调制和持续音示例](examples/Responses.xml) · [调制与输出规则](openspec/specs/audio-output/spec.md) |

**同一个动作有多种声音。** 每条映射用 `sound` 或 `sounds` 其中一种。包的 `weight` 决定先选中哪个包，条目的 `weight` 决定包内变体的份额。多写几条不会让这个包更常被选中。条目音量可以为零，`pitch` 必须是有限正数。年龄与彩蛋筛选见[音频选择](openspec/specs/audio-selection/spec.md)。

**玩家改了作者给的值。** 声音包决定自己的声音和调制参与方式。行为来源可以给出默认值，玩家随后按通用、种族、异种的顺序逐项覆盖。玩家明确填的 `0` 和 `false` 都算设置；玩家也可以改变条目的调制参与方式，行为来源不能替玩家做这个选择。见[配置规则](openspec/specs/behavior-configuration/spec.md)。

## 让工作者在完工时回应

如果现有动作没有表达你要报告的事件，先声明，再由知道事件确实发生的代码通知 US。下面两种写法选一种：

- **XML 声明**：[示例](examples/DeclaredNotification.xml)声明了 `example.worker/XmlFinished` 并配好声音。工作完成时调用 `SqueakerNotifications.TryProcess(pawn, "example.worker/XmlFinished")`。
- **C# 声明**：[示例](examples/DeclaredNotification.cs)在定义初始化阶段调用一次 `Register()`。完工时把实际工作者传给 `TryProcessWorkFinished`。它使用注册时的同一个 `Contract`；同名新对象不能替代它。给这个示例配音时，动作 ID 用 `example.worker/Finished`。

这里响应的是**完成工作的角色**。通知返回 `true` 表示已处理这次输入。角色还在冷却时也可以返回 `true`，但不会出声。只有要引入新事实或调制算法时，才需要[提供器接口](openspec/changes/us06-unified-subject-and-embedded/author-contract.md)：通过 `IUsDefinitionProvider.Collect` 提供 `IUsFactSource` 或 `IUsResponseRule`。缺少事实时 US 不会猜条件成立，也不会改播 Call。

如果要响的是机器本身，把真实的 `Thing` 传给 `SqueakerNotifications.TryProcess(machine, actionId)`；聚落等世界对象用 `TryProcessWorldObject(settlement, actionId)`。这两个入口也接受注册过的同一个 `NotificationContract`。要有对应定义的声音包，地图物品须在当前游戏地图上或由地图上的对象持有，世界对象须还在世界中。不要把种族名或实例编号当成对象传入。

自定义通知属于模拟事件，用游戏 tick。玩家交互用真实秒。两者的间隔不叠加。独立的 Crying、Giggling 等动作仍可声明；旧 `SqueakVoicePackDef`、旧组件动作计划和未声明的字符串不能代替动作定义。见[声明规则](openspec/specs/core-contracts/spec.md)和[响应时机](openspec/specs/response-opportunities/spec.md)。

## C# 引用与设置写入

| 你使用的版本 | 编译引用 | 修改一行动作设置 |
| --- | --- | --- |
| 0.7 拆分版 · RimWorld 1.7 | 包内的 `1.7/Assemblies/01_UniversalSqueaker.Contracts.V07.dll` | [通过 SqueakerBehaviorOverrides 请求修改](examples/CommittedOverride.cs) |
| 单体工程 | 对应目标的 `UniversalSqueaker.dll` | [通过 Mod 或 GameSettings 修改](examples/monolith/CommittedOverride.cs) |

两者都要引用游戏程序集。当前拆分版的[外部作者示例](build-and-debug.md#compile-against-the-dll-the-author-receives)按 `net10.0` 和对应的 1.7 游戏程序集编译，不用引用 Core 或 Kernel。声明通知时内核须已绑定，发送时须已就绪。使用 `SqueakerMod` 或 `GameSettings` 的代码不能只换 DLL；单体的 `TryCommitBehaviorSource` 能切换行为来源，拆分候选还没有对等的公开入口。

普通设置修改不承诺立即写盘。拆分版的 `Queued` 表示已排队，`Committed` 或单体 `TryCommit…` 返回 `true` 才表示已写入。若随后报告 `Committed:RuntimePublishFailed`，只需修复运行时发布，不要重复写盘。内核不可用或请求被拒绝时，不能当作已经保存。见[配置提交](openspec/specs/configuration-publication/spec.md)。

## 不经过游戏的纯 Core 调用

- 游戏里由 US 查表。纯 Core 没有游戏数据库，调用方给 `VoicePackDeclaration.Subject` 赋值，在 `AudioInputBuilder.AddPack` 的声明和声音绑定函数之间传入解析好的 `BehaviorDomain`。目标和子目标必须与声明一致。包选择键仍是 `packageId:DefName`。
- 纯 Core 仍可把 `NonPawn` 的 `BehaviorDomain` 放入 `ResponseFrame`，调用 `ResponseSession.Respond(RuntimeView, ResponseFrame, policy, ...)`。持续音的 `Review` 沿用同一套默认值。旧对象域使用自己的命名空间和目标，不套用 Pawn 的指令范围、说话、进食或选中资格，也不接受这些专属设置。游戏里的通用非 Pawn 宿主尚未交付。
- 手动查询默认值时，`BehaviorContract.DeclaredDefaults(action, family)` 和 `Defaults(action, policy, family)` 接受 `"Pawn"` 或 `"NonPawn"`。省略 family 的旧重载仍按 Pawn 处理。高层调用不用改走 `DecisionInput`。
- 迁到 1.7 后，0.7 的声音包声明写法不变。C# 模组需改用 1.7 的 V07 并重新编译，不能直接沿用 1.6 的 DLL。

发布前检查完整 XML、动作 ID、继承关系、目标、参数和资源依赖。离线检查能验证声明和请求。实际听感、选包、保存重开和不同模式，要在对应游戏版本里分别确认。
