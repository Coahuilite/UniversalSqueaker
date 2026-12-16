# Universal Squeaker 文档

**研发 0.8.x**：[架构决议与装箱边界](openspec/changes/us08-embedded-framework/design.md) · [响应往返时序](openspec/changes/us08-embedded-framework/design.md#一次响应如何返回) · [退回主菜单的清理缺口](development/specification/open-issues.md#退回主菜单时结束本局) · [下一步](../TODO.md#08x-embedded-framework)。

**代码基线 0.7**：RimWorld 1.7 / net10.0，拆分内核，原版设置可独立使用，Icespar 可选。**维护 0.6**：按原 FL 合同分别处理 1.6 与 1.7。先按版本选入口，再看该版本的验证范围。

## 0.7：声音包、设置与内核

| 任务 | 从这里开始 |
| --- | --- |
| 给角色配音或迁移旧包 | [第一声选中回应](voice-packs-zh.md#给人类角色加一声选中回应) · [十五个官方动作](examples/OfficialFifteen.xml) · [从 0.6 迁移](voice-packs-zh.md#从-06-换过来) |
| 增加条件或新动作 | [变化已有动作](voice-packs-zh.md#在已有动作上做变化) · [完工时回应](voice-packs-zh.md#让工作者在完工时回应) · [示例](examples/) |
| 排查选包、无声或持续音提前结束 | [从入口查到结算和释放](development/specification/implementation.md#kernel-与-core) · [设置和保存](development/specification/implementation.md#设置从哪打开由谁保存) · [两种诊断](development/specification/implementation.md#拆分版诊断接入检查) |
| 构建、换前置或验收 | [打包与外部作者编译](build-and-debug.md#split-standalone-release-candidate-without-ferritelib) · [按版本查实机结果](development/specification/kernel-evolution.md) · [未验事项](../TODO.md) |
| 核对 0.7 对象与选举原案 | [开发范围](openspec/changes/us06-unified-subject-and-embedded/proposal.md) · [实例与配置](openspec/changes/us06-unified-subject-and-embedded/design.md) · [多份 US 的选举](openspec/changes/us06-unified-subject-and-embedded/election.md) |

## 0.6：单体维护与发布

- [已采用规格](specification.md) · [升级旧配置](upgrade-0.6-zh.md) · [两个目标分别构建](build-and-debug.md#monolith-with-ferritelib-separate-16-and-17-inputs) · [模组结构](mod-structure-reference-zh.md)
- [原版事实](development/specification/facts.md) · [与 SR 的差异](development/specification/sr-comparison.md) · [来源覆盖](development/specification/coverage.md) · [验收证据](development/specification/evidence.md) · [开放偏差](development/specification/open-issues.md)
- [旧 FL 0.8 消费](fl08-consumer-migration-zh.md) · [单体诊断、性能与离线工作台](development/monolith-ui-zh.md)
- [发布流程](release-runbook-zh.md) · [0.6 RC1 说明](releases/v0.6.0-rc1.md)

各线提交前都要做[隐私检查](push-privacy-gate.md)。旧指南、阶段记录与试用反馈从[历史索引](history/README.md)查回。
