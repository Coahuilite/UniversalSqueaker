# Universal Squeaker 文档

**Universal Squeaker 0.8.x · RimWorld 1.7 · .NET 10**

- [玩家指南](player-guide-zh.md) · [Player guide](player-guide.md) · [排查为什么没响](player-guide-zh.md#没听到声音)
- [创作与技术指南](author-guide-zh.md) · [Creating voice packs and mods](author-guide.md) · [声音包与宿主接入详解](voice-packs-zh.md)
- [现行规格](specification.md) · [实现地图](development/specification/implementation.md) · [待办](../TODO.md)

## 声音包与宿主接入

| 任务 | 从这里开始 |
| --- | --- |
| 给已有动作配音 | [第一声选中回应](voice-packs-zh.md#给人类角色加一声选中回应) · [依赖官方 US 的地图音示例](examples/ResourcePack/) · [迁移 0.6 声明](voice-packs-zh.md#迁移已有声音包) |
| 使用自己的录音 | [即用模组](examples/RecordedVoice/) · [单文件模板](examples/RecordedVoice/Defs/RecordedVoice.xml) · [放置录音](voice-packs-zh.md#给选中回应加几条备选录音) · [只调一条声音](voice-packs-zh.md#只调一条声音) |
| 给自己的事件配音 | [完工时回应](voice-packs-zh.md#让工作者在完工时回应) · [XML 声明与地图音](examples/DeclaredNotification.xml) · [C# 声明](examples/DeclaredNotification.cs) |
| 改条件、继承或调制 | [已有动作的变化](voice-packs-zh.md#在已有动作上做变化) · [进阶示例与离线用例](voice-packs-zh.md#改条件继承和调制) |
| 独立承载声音服务 | [Worker 组装与同装行为](voice-packs-zh.md#把框架嵌入自己的模组) · [宿主代码](examples/EmbeddedHost.cs) · [配套元数据与声音声明](examples/Worker/) |
| 了解设置权限 | [C# 引用和设置结果](voice-packs-zh.md#c-引用与设置写入) · [启用自有包](../Source/UniversalSqueaker.Authoring/UsHostPacks.cs) · [动作覆盖](examples/CommittedOverride.cs) |
| 分清声音来源与最终回退 | [独立声音包](examples/ResourcePack/) · [引用方式](voice-packs-zh.md#引用哪一个声音) · [官方最终回退表](mod-structure-reference-zh.md#官方管理端与声音来源) |

## 代码、构建与维护

- [包结构与源码入口](mod-structure-reference-zh.md) · [贡献指南](../CONTRIBUTING.md) · [构建和检查](build-and-debug.md) · [作者编译工程](../tools/UniversalSqueakerExternalAuthorTests/UniversalSqueakerExternalAuthorTests.csproj)
- [规格索引](specification.md) · [设置文件与升级](specification.md#玩家设置与升级) · [响应往返时序](archive/0.8/design.md#一次响应如何返回) · [实现地图](development/specification/implementation.md) · [会话结束路径](../Source/UniversalSqueaker.Kernel/NativeSessionEnd.cs)
- [按版本查蓝图与证据](archive/README.md) · [任务与验收](../TODO.md)
- [工坊中文简介](workshop/description.zh-CN.md) · [Workshop description](workshop/description.md) · [发布与只读演练](release-runbook-zh.md)
- [变更方法](development/specification/changes.md) · [隐私检查](push-privacy-gate.md) · [发布流程](release-runbook-zh.md)
