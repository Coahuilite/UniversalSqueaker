# 创作与技术指南

[首页](../README.zh-CN.md) · [English](author-guide.md) · [玩家指南](player-guide-zh.md)

从[短鸣示例](examples/ResourcePack/)开始。它给人类角色的选中和征召动作配音，使用游戏和 US 已有的声音。复制示例后，请为自己的模组和定义换用唯一标识。

## 给语音包作者

- **给已有动作配音**可用 [XML 简写](voice-packs-zh.md#给人类角色加一声选中回应)，在声明中写 `<subject>Human</subject>` 和 `<sounds><Select>Pawn_Boomrat_Call</Select></sounds>`，不用带 DLL。多种声音的写法见 [XML 声音包示例](examples/ResourcePack/)。进阶规则和自定义动作仍可用 `entries`。旧包见 [迁移已有声音包](voice-packs-zh.md#迁移已有声音包)。
- **引用声音**时，直接写最终加载的 `SoundDef.defName`，例如 `Pawn_Boomrat_Call`。移除旧版 `core/`、`self/` 和模组标识前缀。依赖其他模组的声音时，在模组元数据里声明依赖。详见[声音引用](voice-packs-zh.md#引用哪一个声音)。
- **报告新事件**由知道实际对象的模组声明动作并[通知 US](examples/DeclaredNotification.cs)。C# 调用方请引用 1.7 的 `UniversalSqueaker.Authoring.dll` 重新编译。
- **独立运行**可参考 [Worker 宿主示例](voice-packs-zh.md#把框架嵌入自己的模组)和[接入代码](examples/EmbeddedHost.cs)。将 `UniversalSqueaker.Framework/1.7/` 整体合入宿主的 `1.7/`，编译时另引 Hosting。宿主保留自己的模组身份、设置入口和内容。 当前所有同时加载框架的宿主（含官方 US）须使用同一批交付物。仅更新一个宿主可能使所有宿主无法接入。

详见[作者指南](voice-packs-zh.md)、[示例](examples/)、[音频选择](voice-packs-zh.md#可选的最终回退表)和[十五个官方动作](examples/OfficialFifteen.xml)。

## 它是怎么工作的

| 问题 | 由谁决定 |
| --- | --- |
| 哪个包可用？ | 声音包给出精确的定义名，US 查询游戏实际加载的定义。角色还可指定异种。 |
| 谁在冷却？ | 对象自己的 `ResponseSession`。物品换了持有者，冷却仍属于物品。 |
| 什么动作能触发？ | 地图和世界选择器报告真实选中，专用适配器补充对象有的事实。新事件由了解事件的模组报告。 |
| 声音从哪来？ | 地图声音使用对象或持有者的位置；世界地图用镜头提示音，不借用殖民地坐标。 |

[Core](../Source/UniversalSqueaker/Core/) 决定资格、冷却、选音和调制。[Kernel](../Source/UniversalSqueaker.Kernel/) 提供游戏音频适配器，把播放回执交回原会话结算。[原版窗口](../Source/UniversalSqueaker.RimWorld.Entry/)通过官方设置会话读写。[Icespar 适配器](../Source/UniversalSqueaker.UI.Icespar/)与[切换机制](../Source/UniversalSqueaker.RimWorld.Entry/OptionalSettingsPage.cs)留在源码中，供单独构建开发版。

## 给贡献者

先读[贡献指南](../CONTRIBUTING.md)、[包结构](mod-structure-reference-zh.md)与[构建和检查](build-and-debug.md)。按[子系统](development/subsystems.md)查内核服务与官方管理端的职责。

| 文档 | 用途 |
| --- | --- |
| [规格索引](specification.md)和[现行决议](archive/0.8/p0.md) | 核对各项保证适用的版本和范围。 |
| [实现地图](development/specification/implementation.md)和[待验收项](../TODO.md#remaining-acceptance) | 查实际调用路径和剩余缺口。 |
| [发布流程](release-runbook-zh.md)和[隐私门禁](push-privacy-gate.md) | 准备交付。 |
| [文档目录](README.md) | 按版本找历史指南与证据。 |
