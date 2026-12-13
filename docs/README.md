# Universal Squeaker 文档

US 0.6.x 的行为权威从[现行规格](specification.md)进入。当前开发线使用 FerriteLib 0.9.x（API `[0.9.0, 0.10.0)`），分别构建 RW1.6/net472 与 RW1.7/net10；1.7 原生验收待完成，FL 0.9.x 尚无面向玩家的公开正式下载包。普通Release自动装配和普通默认已采用；十五包逐项人审、原生Config／画面／听感保实际证据缺口。已知代码偏差不被文档整理视作修复。

| 你的任务 | 入口 |
| --- | --- |
| 给一个种族配音 | [给人类角色加一声选中回应](us-kernel-0.6-authoring-zh.md#给人类角色加一声选中回应) · [查看所有官方动作的写法](examples/0.6/OfficialFifteen.xml) |
| 现有动作不够用 | [为动作增加条件](us-kernel-0.6-authoring-zh.md#在已有动作上做变化) · [让工作者在完工时回应](us-kernel-0.6-authoring-zh.md#让工作者在完工时回应) · [完整示例](examples/0.6/) |
| 找当前能力、连接、adapter及产品默认 | [现行规格与组合图](specification.md) |
| 了解 US 下一步：同种族的两只 Pawn 怎么分别响应？两个模组都带 US，谁来启动？ | [服务对象](openspec/changes/us06-unified-subject-and-embedded/design.md) · [多份 US 的选举](openspec/changes/us06-unified-subject-and-embedded/election.md) · [代码做到哪了](development/specification/kernel-evolution.md) |
| 排查通知已处理却无声、选包后未采用或持续音提前结束 | [Kernel 与 Core：从入口查到结算和释放](development/specification/implementation.md#kernel-与-core) · [选择现有检查](build-and-debug.md#select-the-checks-affected-by-a-local-change) |
| 升级旧计时字段／恢复选定来源域 | [升级说明](upgrade-0.6-zh.md) |
| 查源码入口、来源／反例、SR差异与开放项 | [开发映射](development/specification/implementation.md)、[事实](development/specification/facts.md)、[SR](development/specification/sr-comparison.md)、[实现偏差](development/specification/open-issues.md) |
| 核旧条款去向／验收层 | [来源覆盖](development/specification/coverage.md)、[稳定ID与证据](development/specification/evidence.md) |
| 构建与固定依赖 | [Build and debug](build-and-debug.md)、[历史 FL 0.8 消费参考](fl08-consumer-migration-zh.md)、[模组结构](mod-structure-reference-zh.md) |
| 准备发布 | [发布流程](release-runbook-zh.md)、[隐私门禁](push-privacy-gate.md)、[0.6rc1说明](releases/v0.6.0-rc1.md) |
| 阅读旧版本／阶段 | [历史档案](history/README.md)；被替代规格全文见 `git show 537e930:docs/archive/specs-before-20261029/README.md` |

[旧0.5 XML指南](voicepack-authoring-0.5-zh.md)仅服务对应旧下载，不是当前兼容义务。S1–S3、旧候选和旧测试的数值／运行接受保原身份；产品规格与运行状态分开。公开文档自持，不依赖私有管理目录。stage闭集不包含开发文档。
