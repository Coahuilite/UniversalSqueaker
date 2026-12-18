# Universal Squeaker 文档

**0.8.x 研发候选，仅面向 RimWorld 1.7 / net10.0。** [玩家指南](../README.zh-CN.md)介绍安装和分配。[架构决议](openspec/changes/us08-embedded-framework/design.md)说明预期行为，[待办](../TODO.md)记录尚待确认的事项。

## 声音包与宿主接入

| 任务 | 从这里开始 |
| --- | --- |
| 给已有动作配音 | [第一声选中回应](voice-packs-zh.md#给人类角色加一声选中回应) · [依赖官方 US 的地图音示例](examples/ResourcePack/) · [迁移 0.6 声明](voice-packs-zh.md#从-06-换过来) |
| 使用自己的录音 | [即用模组](examples/RecordedVoice/) · [单文件模板](examples/RecordedVoice/Defs/RecordedVoice.xml) · [放置录音](voice-packs-zh.md#给选中回应加几条备选录音) · [只调一条声音](voice-packs-zh.md#只调一条声音) |
| 给自己的事件配音 | [完工时回应](voice-packs-zh.md#让工作者在完工时回应) · [XML 声明与地图音](examples/DeclaredNotification.xml) · [C# 声明](examples/DeclaredNotification.cs) |
| 改条件、继承或调制 | [已有动作的变化](voice-packs-zh.md#在已有动作上做变化) · [进阶示例与离线用例](voice-packs-zh.md#改条件继承和调制) |
| 独立承载声音服务 | [Worker 组装与同装行为](voice-packs-zh.md#把框架嵌入自己的模组) · [宿主代码](examples/EmbeddedHost.cs) · [配套元数据与声音声明](examples/Worker/) |
| 了解设置权限 | [C# 引用和设置结果](voice-packs-zh.md#c-引用与设置写入) · [启用自有包](../Source/UniversalSqueaker.Authoring/UsHostPacks.cs) · [动作覆盖](examples/CommittedOverride.cs) |
| 分清声音来源与最终回退 | [独立声音包](examples/ResourcePack/) · [引用方式](voice-packs-zh.md#引用哪一个声音) · [官方最终回退表](mod-structure-reference-zh.md#官方管理端与声音来源) |

## 代码、构建与维护

- [包结构与源码入口](mod-structure-reference-zh.md) · [贡献指南](../CONTRIBUTING.md) · [构建和检查](build-and-debug.md) · [作者编译工程](../tools/UniversalSqueakerExternalAuthorTests/UniversalSqueakerExternalAuthorTests.csproj)
- [规格索引](specification.md) · [响应往返时序](openspec/changes/us08-embedded-framework/design.md#一次响应如何返回) · [实现地图](development/specification/implementation.md) · [会话结束路径](../Source/UniversalSqueaker.Kernel/NativeSessionEnd.cs)
- [原版事实](development/specification/facts.md) · [与 SR 的差异](development/specification/sr-comparison.md) · [来源覆盖](development/specification/coverage.md) · [历史证据](development/specification/evidence.md) · [开放偏差](development/specification/open-issues.md)
- [变更方法](development/specification/changes.md) · [隐私检查](push-privacy-gate.md) · [发布流程](release-runbook-zh.md)

## 按版本查历史

旧单体、RimWorld 1.6 和 FerriteLib 已退出本线生产构建。离线历史检查和早期实机记录只适用于各自标出的对象与版本。

- 0.7 拆分版的[开发范围](openspec/changes/us06-unified-subject-and-embedded/proposal.md)、[实例与配置](openspec/changes/us06-unified-subject-and-embedded/design.md)、[选举原案](openspec/changes/us06-unified-subject-and-embedded/election.md)和[按版本记录的实机结果](development/specification/kernel-evolution.md)。
- 0.6 的[旧配置升级](upgrade-0.6-zh.md)、[固定 FL 0.8 消费](fl08-consumer-migration-zh.md)、[单体诊断和离线工作台](development/monolith-ui-zh.md)和 [RC1 说明](releases/v0.6.0-rc1.md)。
- 其他阶段记录和试用反馈见[历史索引](history/README.md)。
