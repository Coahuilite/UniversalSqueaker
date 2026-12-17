# 为 US 0.8.x 制作声音包与嵌入框架

本文对应 **RimWorld 1.7 / net10.0 研发候选**。按你能提供的信息选择接入方式。

| 要做的事 | 最少需要什么 |
| --- | --- |
| 给已有动作换声音 | [声音包 XML](#给人类角色加一声选中回应)和可用的 `SoundDef`。可以依赖官方模组，无需复制框架。 |
| 报告自己的事件 | [声明动作](#让工作者在完工时回应)，由知道实际对象的代码发通知。调用方引用 Authoring。 |
| 让玩家只装你的模组和 Harmony 就能使用这套声音服务 | [嵌入框架](#把框架嵌入自己的模组)，另引 Hosting，并提供自己的声音声明和管理入口。 |

以下从官方管理端的分配流程开始。两个候选包默认都没有声音包或录音，示例文件需由作者选择并装入自己的模组。

## 给人类角色加一声选中回应

假设你的模组已有名为 `MyHello` 的 `SoundDef`，希望玩家选中人类角色时有机会听到它。在模组的 `Defs/` 下放一份 XML。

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

**只想给已有动作配音，写到这里就够了。** 不需要 C#、开发模式或另一份行为定义。依赖官方模组时，在模组元数据里声明 `coahuilite.universalsqueaker`，让它先加载。安装内容不会自动分配。打开 US 设置，在首屏搜索「人类选中回应」，核对同一行的对象是人类，再点**分配**。原版窗口和 Icespar 窗口都这样操作。

### 给选中回应加几条备选录音

把 `hello_01.ogg` 和 `hello_02.ogg` 放在模组的 `Sounds/MyVoice/Select/` 下，在 `Defs/` 下定义上例的 `MyHello`。两条录音放进同一个 `subSounds` 条目，游戏每次从中挑一条。路径相对 `Sounds/`，不写扩展名。

上例按模组根目录布局。如果自己的模组通过 `LoadFolders.xml` 另选 `1.7/`，就把上述两处都放在 `1.7/` 下，并检查 `v1.7` 选中了这个目录。只在 About 声明版本不会修正错误的加载表。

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

0.7 的 `subject` 写法沿用至此。更早的包在 `UsVoicePackDef` 的 `declaration` 里，用上面的 `subject` 替换 `race`，或者整组 `family`、`namespace`、`target`。**只写新字段。** 保持包的 `defName`、条目键和准确的异种不变。不要批量替换行为来源、玩家模板或设置文件里的字段。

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
- **动作成立却无声**：检查实际加载的 `SoundDef`、播放条件、音量和玩家开关。使用 Icespar 界面时，在**设置 → 诊断**中查该实例的**最近事件**，核对原因、实际请求的声音和当时的剩余冷却。出现选择反馈不等于 US 已派发。详见[选中资格](openspec/specs/official-actions/spec.md)和[声音选择](openspec/specs/audio-selection/spec.md)。

### 可选的最终回退表

[鼠族 VF1 示例](examples/OptionalFallback/Defs/)把十五个动作映射到引用游戏原版音频的 `SoundDef`，不随默认包加载。需要示范数据时，把配置表和声音定义两个 XML 一起放进独立内容模组的 `Defs/`，并确保目标 `Ratkin` 已加载。换目标或共存多个示例时，同步改种族名、定义名和引用。

最终回退表独立于普通声音包分配。仅靠新表为一个原先没有声明的种族启用响应时，完整重启游戏以安装组件。已接入种族的表可在带 Icespar 侧栏的官方管理端单独编辑保存。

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

如果现有动作没有表达你要报告的事件，先声明，再由知道事件确实发生的代码通知 US。下面两种写法选一种。

- **XML 声明**：[示例](examples/DeclaredNotification.xml)声明了 `example.worker/XmlFinished` 并配好声音。工作完成时调用 `SqueakerNotifications.TryProcess(pawn, "example.worker/XmlFinished")`。
- **C# 声明**：[示例](examples/DeclaredNotification.cs)在定义初始化阶段调用一次 `Register()`。完工时把实际工作者传给 `TryProcessWorkFinished`。它使用注册时的同一个 `Contract`；同名新对象不能替代它。给这个示例配音时，动作 ID 用 `example.worker/Finished`。

这里响应的是**完成工作的角色**。通知返回 `true` 表示已处理这次输入。角色还在冷却时也可以返回 `true`，但不会出声。只有要引入新事实或调制算法时，才需要[提供器接口](../Source/UniversalSqueaker/Core/Definitions/DefinitionCatalog.cs)。通过 `IUsDefinitionProvider.Collect` 提供 `IUsFactSource` 或 `IUsResponseRule`。缺少事实时 US 不会猜条件成立，也不会改播 Call。

如果要响的是机器本身，把真实的 `Thing` 传给 `SqueakerNotifications.TryProcess(machine, actionId)`；聚落等世界对象用 `TryProcessWorldObject(settlement, actionId)`。这两个入口也接受注册过的同一个 `NotificationContract`。要有对应定义的声音包，地图物品须在当前游戏地图上或由地图上的对象持有，世界对象须还在世界中。不要把种族名或实例编号当成对象传入。

自定义通知属于模拟事件，用游戏 tick。玩家交互用真实秒。两者的间隔不叠加。独立的 Crying、Giggling 等动作仍可声明；旧 `SqueakVoicePackDef`、旧组件动作计划和未声明的字符串不能代替动作定义。见[声明规则](openspec/specs/core-contracts/spec.md)和[响应时机](openspec/specs/response-opportunities/spec.md)。

## 把框架嵌入自己的模组

[Worker Voices](examples/Worker/) 演示宿主如何随自己的内容带上框架。目录里只有模组元数据和声明，还需要[宿主源码](examples/EmbeddedHost.cs)编译出的程序集和[完整的嵌入包](mod-structure-reference-zh.md)。如果只想换声音，使用上面的 XML 即可。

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
- **单装 Worker 时**，在 Worker Voices 设置里勾选 **Worker voice**。示例在游戏线程调用 `UsHostPacks.Read("WorkerVoice")` 和 `SetEnabled("WorkerVoice", enabled)`，使用自己声明的包的 `defName`。`Enabled` 或 `Disabled` 表示当前偏好。只有可写时才提供修改。
- **与官方模组同装时**，兼容宿主应共用一套服务。以 `IsManaged` 判断官方管理端是否已接管。接管时隐藏宿主的语音设置入口，改在 **US 语音** 中给人类分配 **worker voice**。宿主仍可报告事件。保留自己的本地偏好，移除官方端并重启后应恢复使用。不要根据加载顺序、`CarrierPackageId` 或是否打开窗口推断谁能写入。
- **示例有两种触发方式**。选中符合条件的人类角色使用 `us.core/Select`。另一条 `example.worker/ColonyReady` 来自 `WorkerArrival` 对 `Pawn.SpawnSetup` 的 Harmony 后置补丁。进入游玩状态后，每局只对首个新生成到地图、清醒且未倒地的 `Human` 自由殖民者尝试通知一次。读档恢复已有角色时会跳过。示例无需在存档中增加 `GameComponent`。
- **两条映射都用原版 `Click` 作占位**。要区分选中反馈和自己的回应，请换成容易辨认的声音，结合事件和派发记录判断。成功编译或听到一次点击都不能证明同装时仅派发了一次。

## C# 引用与设置写入

从旧工程迁移时，用当前包根目录下的 `Assemblies/UniversalSqueaker.Authoring.dll` 替换旧 Contracts.V07 引用并重新编译。声明、通知和一般作者调用无需引用 Core、Kernel 或官方管理端。使用宿主接入时再引用 Hosting。直接调用旧 `SqueakerMod` 或 `GameSettings` 的代码需要改写。

**启用自有包和覆盖目标动作是两种权限。** Worker 可以为原版 `Human` 提供并启用自己的包，但不因此获得修改原版人类动作的宿主权限。单装宿主的动作覆盖只限其拥有的目标。官方管理时，嵌入宿主收到 `ManagedByOfficial` 应让出写入。检查 `CanWriteSettings` 并处理每次请求的返回值。

- [自有包设置](../Source/UniversalSqueaker.Authoring/UsHostPacks.cs)的 `Queued` 表示已排队。通过绑定读取 `SavePending`、`SaveFailure` 和 `PublicationPending`，分别判断是否待保存、保存失败或待运行时采用。`UnknownPack` 时核对定义名和包归属。`Unavailable`、`NotAuthorized` 均不能视为成功。
- [动作覆盖示例](examples/CommittedOverride.cs)演示有权限的调用方如何通过 `SqueakerBehaviorOverrides` 替换一整行动作覆盖。`QueueOverride` 的 `Queued` 仅表示已排队。`CommitOverride` 的 `Committed` 表示已写盘。若诊断为 `Committed:RuntimePublishFailed`，只修复发布，避免重复写盘。见[配置提交](openspec/specs/configuration-publication/spec.md)。

## 不经过游戏的纯 Core 调用

以下面向维护纯 Core 调用方的开发者。游戏模组使用上面的作者入口，保持 `UsKernel/` 私有。

- 游戏里由 US 查表。纯 Core 没有游戏数据库，调用方给 `VoicePackDeclaration.Subject` 赋值，在 `AudioInputBuilder.AddPack` 的声明和声音绑定函数之间传入解析好的 `BehaviorDomain`。目标和子目标必须与声明一致。包选择键仍是 `packageId:DefName`。
- 纯 Core 仍可把 `NonPawn` 的 `BehaviorDomain` 放入 `ResponseFrame`，调用 `ResponseSession.Respond(RuntimeView, ResponseFrame, policy, ...)`。持续音的 `Review` 沿用同一套默认值。旧对象域使用自己的命名空间和目标，不套用 Pawn 的指令范围、说话、进食或选中资格，也不接受这些专属设置。这个纯 Core 入口与游戏中传入实际 `Thing` 或 `WorldObject` 的通知入口分开使用。
- 手动查询默认值时，`BehaviorContract.DeclaredDefaults(action, family)` 和 `Defaults(action, policy, family)` 接受 `"Pawn"` 或 `"NonPawn"`。省略 family 的旧重载仍按 Pawn 处理。高层调用不用改走 `DecisionInput`。

发布前检查完整 XML、动作 ID、继承关系、目标、参数和资源依赖。离线检查能验证声明和请求。实际听感、选包、保存重开和不同模式，要在对应游戏版本里分别确认。
