# Universal Squeaker 文档

**未发布开发候选 · RimWorld 1.7 · .NET 10**。查看[各组件版本](mod-structure-reference-zh.md)和[玩家包与嵌入包的用途](mod-structure-reference-zh.md#安装包由脚本构造)。

- [玩家指南](player-guide-zh.md) · [Player guide](player-guide.md) · [排查为什么没响](player-guide-zh.md#没听到声音)
- [创作与技术指南](author-guide-zh.md) · [Creating voice packs and mods](author-guide.md) · [声音包与宿主接入详解](voice-packs-zh.md)
- [子系统导航](development/subsystems.md) · [实现地图](development/specification/implementation.md) · [待办](../TODO.md)
- 开发候选见 [P1 作者调参与原版管理界面](development/specification/p1-authoring.md)和[实机验收记录](archive/0.8/evidence.md#p1-原版窗口与宿主收尾)。
- [现行规格](specification.md)仍保留已发布版本的约定。架构变更见 [P0 决策](development/specification/p0-2.md)、[规格差异](development/specification/p0-delta.md)与[实机证据](archive/0.8/evidence.md#p0-开发候选)。已退役的 VF1 源码可从 [v0.8.2 规格](https://github.com/Coahuilite/UniversalSqueaker/blob/v0.8.2/docs/specification.md)回查[当时的存储实现](https://github.com/Coahuilite/UniversalSqueaker/blob/v0.8.2/Source/UniversalSqueaker/Fallback/SqueakFallbackProfileStore.cs)。

## 声音包与宿主接入

| 任务 | 从这里开始 |
| --- | --- |
| 给已有动作配音 | [第一声选中回应](voice-packs-zh.md#给人类角色加一声选中回应) · [依赖官方 US 的地图音示例](examples/ResourcePack/) · [迁移旧声明](voice-packs-zh.md#迁移已有声音包) |
| 使用自己的录音 | [目录模板](examples/RecordedVoice/) · [单文件模板](examples/RecordedVoice/Defs/RecordedVoice.xml) · [放置录音](voice-packs-zh.md#给选中回应加几条备选录音) · [跨动作复用](voice-packs-zh.md#同一条录音用于装备和闲置) · [只调一条声音](voice-packs-zh.md#只调一条声音) · [整包默认音量](voice-packs-zh.md#设置整包的默认音量) |
| 给自己的事件配音 | [完工时回应](voice-packs-zh.md#让工作者在完工时回应) · [XML 声明与地图音](examples/DeclaredNotification.xml) · [C# 声明](examples/DeclaredNotification.cs) |
| 改条件、继承或调制 | [已有动作的变化](voice-packs-zh.md#在已有动作上做变化) · [进阶示例与离线用例](voice-packs-zh.md#改条件继承和调制) |
| 让选中少响，保留紧接着的受伤回应 | [基础概率与共享冷却](voice-packs-zh.md#只改动作的概率和共享冷却) · [安静巡逻](examples/QuietPatrol/) |
| 独立承载声音服务 | [嵌入宿主指南](framework-sdk-zh.md) · [组装 Worker](voice-packs-zh.md#组装-worker) · [宿主代码](examples/EmbeddedHost.cs) · [配套元数据与声音声明](examples/Worker/) · [独立工程 Companion](examples/Companion/) |
| 了解设置权限 | [自治与委托](framework-sdk-zh.md#能力与独立管理) · [启用自有包](voice-packs-zh.md#启用自己声明的包) · [动作覆盖](examples/CommittedOverride.cs) · [替换官方管理端](examples/SwitchManager/) |
| 分清供音和分配 | [引用哪一个声音](voice-packs-zh.md#引用哪一个声音) · [启用与选音](voice-packs-zh.md#启用与选音) · [官方管理端与声音来源](mod-structure-reference-zh.md#官方管理端与声音来源) |
| 从旧版升级 | [恢复玩家设置](player-guide-zh.md#升级与恢复设置) · [迁移声音包](voice-packs-zh.md#迁移已有声音包) · [升级嵌入宿主](framework-sdk-zh.md#升级与故障定位) |

## 代码、构建与维护

- [包结构与源码入口](mod-structure-reference-zh.md) · [贡献指南](../CONTRIBUTING.md) · [构建和检查](build-and-debug.md) · [作者编译工程](../tools/UniversalSqueakerExternalAuthorTests/UniversalSqueakerExternalAuthorTests.csproj)
- [宿主发现与接入](development/subsystems.md#接入与发现) · [内核服务](development/subsystems.md#内核服务) · [官方管理端](development/subsystems.md#官方管理端) · [响应往返时序](archive/0.8/design.md#一次响应如何返回)
- [按版本查蓝图与证据](archive/README.md) · [任务与验收](../TODO.md)
- [工坊中文草稿](workshop/description.zh-CN.md) · [Workshop draft](workshop/description.md) · [发布与只读演练](release-runbook-zh.md)
- [变更方法](development/specification/changes.md) · [隐私检查](push-privacy-gate.md) · [发布流程](release-runbook-zh.md)
