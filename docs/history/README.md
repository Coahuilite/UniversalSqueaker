# 从 Git 查旧版资料

在仓库根目录用 `git show <提交>:<路径>` 读原文，无需切换工作树。下表列的是文档快照，不代表其中的成品由该提交构建。旧版实机、性能和授权结论仅适用于原输入。

| 查什么 | 提交 | 路径 |
| --- | --- | --- |
| 0.5 玩家设置与声音包格式 | `29a06fc` | `docs/current-behavior-0.5-zh.md`、`docs/voicepack-authoring-0.5-zh.md` |
| 0.6 OneShot、资源绑定与配置恢复 | `29a06fc` | `docs/us-kernel-0.6-s1-zh.md`、`docs/us-kernel-0.6-s2-zh.md`、`docs/us-kernel-0.6-s3-zh.md` |
| 规格整编前的原稿与更早 UI 调查 | `537e930` | `docs/archive/specs-before-20261029/README.md`、`docs/archive/README.md` |
| 旧配对、编译身份、试作与授权边界 | `29a06fc` | `docs/build-and-debug.md`、`docs/history/README.md` |
| 1.6 单体与 FL 的逐轮记录 | `29a06fc` | 在 `docs/development/` 下查 `ui-diagnostics-20261105.md`、`ui-attack-20261110.md`、`ui-responsiveness-20261110.md`、`diagnostics-screen-mark-20261106.md` 和 `offline-workbench-*.md` |
| 0.7 拆分、窗口、对象与地图实测 | `29a06fc` | `docs/development/specification/kernel-evolution.md` |
| 玩家反馈原编号、试用和前置兼容对照 | `47342f7` | `TODO.md` |

例如，维护旧下载中的声音包时，用 `git show 29a06fc:docs/voicepack-authoring-0.5-zh.md`。新包请用[开发版作者指南](../voice-packs-zh.md)。旧档案中部分“0.7”指当年的 FerriteLib 界面版本，并非 US 产品版本。
