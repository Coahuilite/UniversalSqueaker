# Universal Squeaker 发布流程

**0.8.x 暂停发布。** [开发打包](build-and-debug.md#build-the-official-mod-and-the-embedded-payload)只生成 RimWorld 1.7 / net10.0 本地候选。旧单体的 FerriteLib 配对、双目标封包和 RC 流程已退出当前开发线。原流程仅供追溯，见 `git show 6aa9de8:docs/release-runbook-zh.md`。

## 恢复前的缺口

- **发布入口与资产。** [现有 CI](../.github/workflows/ci.yml)只跑离线检查，未覆盖本地原生打包和 Gate 37。当前没有按标签构建并发布这两份产物的工作流。[旧资产核对脚本](../scripts/verify-release.mjs)按单个命名 ZIP 比对已有发布，不能代替两份产物的交付核对。官方 Mod 与嵌入载荷的分发方式、版本与来源对应、许可、获取和回退说明仍需确定。
- **原版窗口。** 按[首发修订](../TODO.md#p1-existing-player-and-author-paths)构建，不传 `--icespar-root` 或 `-IcesparRoot`。同时核对 `version.txt` 的提交和 `build=release-candidate-native`。从同一次构建取官方包与嵌入包，逐一比对[五个共享 DLL](build-and-debug.md#build-the-official-mod-and-the-embedded-payload)的摘要。即使提交和标签相同，[改用不同编译引用](development/specification/kernel-evolution.md#首发关键路径离线复核)也可能产生不同的 DLL。检查[目录清单](mod-structure-reference-zh.md)，排除适配器、布局、样式和验证声明。带侧栏的开发包和包含首发后功能的原版包都不能替代首发候选。
- **候选验收。** 需要区分实际交付文件、外部示例编译、原生加载与玩家操作。官方包和嵌入宿主单独启用、同时启用时的唯一响应与管理退让、恢复单装后的本地偏好，以及原版设置的覆盖范围，以[待办](../TODO.md)和对应候选证据为准。旧版结果不外推。
- **公开范围。** 尚需针对拟公开版本确认完整可达历史的[隐私审查](push-privacy-gate.md)、图片和二进制人工检查、已知限制与各渠道授权。页面可见性和实际下载内容需要分开确认。

本页不授权推送、打标签、GitHub 发布或 Workshop 更新。没有真实发布时不创建发布结论。
