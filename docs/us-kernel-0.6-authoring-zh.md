# 为 US 0.6 制作声音包

## 给人类角色加一声选中回应

假设你的模组已经有一条名叫 `MyHello` 的 `SoundDef`。想让玩家选中人类角色时有机会听到它，在模组的 `Defs` 目录里放一份 XML：

```xml
<Defs>
  <UniversalSqueaker.UsVoicePackDef>
    <defName>US_MyHumanVoice</defName>
    <declaration>
      <race>Human</race>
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

- **给谁？** `Human` 是种族的 `defName`。换种族就改 `race`。只给某个异种配音，才加 `child`，填这个种族下实际可用的异种 `defName`。
- **什么时候？** `us.core/Select` 是选中动作的完整 ID。给受伤配音就写 `us.core/Wounded`。可以从[十五个官方动作的 XML](examples/0.6/OfficialFifteen.xml)里挑需要的条目。
- **播什么？** 把 `MyHello` 换成实际的声音定义名，不填文件名。声音也可以来自[另一个模组](examples/0.6/ReferencedAudio.xml)，记得声明依赖。

`US_MyHumanVoice` 是包的定义名，`hello` 是这条映射在包内的唯一键。加第二条时，复制整个 `<li>`，给它另一个键。即使两条都用 `MyHello`，它们仍是两条独立的映射。

**只想给已有动作配音，写到这里就够了。** 不需要 C#、开发模式或另一份行为定义。新包不会自动选中。在语音管理里找到对应的种族或异种，勾选你的包。普通发行构建会自动启用[默认响应规则](openspec/specs/ordinary-policy/spec.md)。

### 勾选后没听见？

先用 Fallback 模式，在地图上点选一名由玩家控制、清醒且没有倒地的人类角色。只有游戏接受这次选择、需要播放反馈，而且最终选中了这个角色，才有机会听到回应。连续点击还受选中间隔限制，默认为 0.3 秒，按现实时间计算。

- **包没出现**：检查种族、包名和条目键。动作必须写完整 ID，不能把 `us.core/Select` 简写成 `Select`。
- **响的是别的声音**：异种自己的常规音排在种族常规音之前。Fallback 取第一个有声音的层，Remix 在有声音的层间抽选。Vanilla 只读最终回退表，Disabled 不派发。
- **动作成立却无声**：检查实际加载的 `SoundDef`、播放条件、音量和玩家开关。出现选择反馈不等于 US 已派发。详见[选中资格](openspec/specs/official-actions/spec.md)和[声音选择](openspec/specs/audio-selection/spec.md)。

## 在已有动作上做变化

| 想做的事 | 从哪里开始 |
| --- | --- |
| 给工作、受伤或进食配音 | [两条声音映射](examples/0.6/AudioOnly.xml) · [最小进食包](examples/0.6/EatMinimal.xml) |
| 选中受伤角色时换一种回应 | 看[受伤选中示例](examples/0.6/IdentitySelect.xml)的 `UsActionDef`。示例两条映射用的是同一声音；要听出区别，改 `injured` 的 `sound`。 |
| 单独调整选中资格 | [选中资格示例](examples/0.6/SelectQualifications.xml)演示怎样明确要求角色清醒等条件。官方选中动作的三项默认资格不会自动复制给子动作。 |
| 新增独立动作，或细分进食过程 | [进食扩展](examples/0.6/EatExtensions.xml)。继承只带来父动作的固定条件。子动作有自己的 ID、优先级、声音和设置。 |
| 提供一套可选的行为默认值 | [行为来源](examples/0.6/BehaviorSource.xml)要单独选定。[玩家模板](examples/0.6/PlayerTemplate.xml)要手动导入，导入不会绑定行为来源。 |
| 按年龄或心情调音，或使用持续音 | [调制和持续音示例](examples/0.6/Responses.xml) · [调制与输出规则](openspec/specs/audio-output/spec.md) |

**同一个动作有多种声音。** 每条映射用 `sound` 或 `sounds` 其中一种。包的 `weight` 决定先选中哪个包，条目的 `weight` 决定包内变体的份额。多写几条不会让这个包更常被选中。条目音量可以为零，`pitch` 必须是有限正数。年龄与彩蛋筛选见[音频选择](openspec/specs/audio-selection/spec.md)。

**玩家改了作者给的值。** 声音包决定自己的声音和调制参与方式。行为来源可以给出默认值，玩家随后按通用、种族、异种的顺序逐项覆盖。玩家明确填的 `0` 和 `false` 都算设置；玩家也可以改变条目的调制参与方式，行为来源不能替玩家做这个选择。见[配置规则](openspec/specs/behavior-configuration/spec.md)。

## 让工作者在完工时回应

如果现有动作没有表达你要报告的事件，先声明，再由知道事件确实发生的代码通知 US。下面两种写法选一种：

- **XML 声明**：[示例](examples/0.6/DeclaredNotification.xml)声明了 `example.worker/XmlFinished` 并配好声音。工作完成时调用 `SqueakerNotifications.TryProcess(pawn, "example.worker/XmlFinished")`。
- **C# 声明**：[示例](examples/0.6/DeclaredNotification.cs)在定义初始化阶段调用一次 `Register()`。完工时把实际工作者传给 `TryProcessWorkFinished`。它使用注册时的同一个 `Contract`；同名新对象不能替代它。给这个示例配音时，动作 ID 用 `example.worker/Finished`。

这里响应的是**完成工作的角色**。通知返回 `true` 表示已处理这次输入。角色还在冷却时也可以返回 `true`，但不会出声。只有要引入新事实或调制算法时，才需要[提供器接口](openspec/changes/us06-unified-subject-and-embedded/author-contract.md)：通过 `IUsDefinitionProvider.Collect` 提供 `IUsFactSource` 或 `IUsResponseRule`。缺少事实时 US 不会猜条件成立，也不会改播 Call。

自定义通知属于模拟事件，用游戏 tick。玩家交互用真实秒。两者的间隔不叠加。独立的 Crying、Giggling 等动作仍可声明；旧 `SqueakVoicePackDef`、旧组件动作计划和未声明的字符串不能代替动作定义。见[声明规则](openspec/specs/core-contracts/spec.md)和[响应时机](openspec/specs/response-opportunities/spec.md)。

## C# 引用与设置写入

| 你使用的版本 | 编译引用 | 修改一行动作设置 |
| --- | --- | --- |
| 现行单体 | 对应目标的 `UniversalSqueaker.dll` | [通过 Mod 或 GameSettings 修改](examples/0.6/monolith/CommittedOverride.cs) |
| 拆分候选 | 包内的 `Assemblies/01_UniversalSqueaker.Contracts.V06.dll` | [通过 SqueakerBehaviorOverrides 请求修改](examples/0.6/CommittedOverride.cs) |

两者都要引用游戏程序集。拆分版不用引用 Core 或 Kernel；声明通知时内核须已绑定，发送时须已就绪。仓内的[外部作者编译示例](build-and-debug.md#compile-against-the-dll-the-author-receives)用的是 1.6.4871 引用。使用 `SqueakerMod` 或 `GameSettings` 的代码不能只换 DLL；单体的 `TryCommitBehaviorSource` 能切换行为来源，拆分候选还没有对等的公开入口。

普通设置修改不承诺立即写盘。拆分版的 `Queued` 表示已排队，`Committed` 或单体 `TryCommit…` 返回 `true` 才表示已写入。若随后报告 `Committed:RuntimePublishFailed`，只需修复运行时发布，不要重复写盘。内核不可用或请求被拒绝时，不能当作已经保存。见[配置提交](openspec/specs/configuration-publication/spec.md)。

## 兼容旧声明与纯 Core 调用

- 种族包也可以显式填写 `family/namespace/target/child`，不要同时用 `race` 和 `target`。包的选择键是 `packageId:DefName`，声音的实际提供者由 US 绑定，不需要手填 `AudioId`。
- 纯 Core 仍可把 `NonPawn` 的 `BehaviorDomain` 放入 `ResponseFrame`，调用 `ResponseSession.Respond(RuntimeView, ResponseFrame, policy, ...)`。持续音的 `Review` 沿用同一套默认值。旧对象域使用自己的命名空间和目标，不套用 Pawn 的指令范围、说话、进食或选中资格，也不接受这些专属设置。游戏里的通用非 Pawn 宿主尚未交付。
- 手动查询默认值时，`BehaviorContract.DeclaredDefaults(action, family)` 和 `Defaults(action, policy, family)` 接受 `"Pawn"` 或 `"NonPawn"`。省略 family 的旧重载仍按 Pawn 处理。高层调用不用改走 `DecisionInput`。
- RimWorld 1.6 与 1.7 共用声音包 XML。现行单体需要各自的程序集和匹配的 FL 0.9.x 载体。发布前兼容范围见[现行规格](specification.md)，旧字段迁移见[升级指南](upgrade-0.6-zh.md)。

发布前检查完整 XML、动作 ID、继承关系、目标、参数和资源依赖。离线检查能验证声明和请求。实际听感、选包、保存重开和不同模式，要在对应游戏版本里分别确认。
