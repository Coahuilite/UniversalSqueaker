# Universal Squeaker 发布流程

**0.8.x 暂停发布。** [开发打包](build-and-debug.md#build-the-official-mod-and-the-embedded-payload)只生成 RimWorld 1.7 / net10.0 本地候选。旧单体的 FerriteLib 配对、双目标封包和 RC 流程已退出当前开发线。原流程仅供追溯，见 `git show 6aa9de8:docs/release-runbook-zh.md`。

## 首发候选交付核对

**0.8.0，RimWorld 1.7，源码 `8dee35005ae00dacad353fa296fd2596c02ce111`。** 两份压缩包来自[同一原版构建](development/specification/kernel-evolution.md#首发原版窗口)。开发分支另含首发后的功能，不要从分支顶端重打包替换。

| 下载对象 | 文件 | SHA-256 |
| --- | --- | --- |
| 玩家 | `UniversalSqueaker.zip` | `847f0589fddc4c60fa67abb23eb04e80fe827c58823f6b73a76faa4543dafad5` |
| 嵌入框架的宿主作者 | `UniversalSqueaker.Framework.zip` | `810ad01d8048e552d8576105077beff8004a156fa770791e2df00471bd030613` |

- 玩家安装官方目录，启用 Harmony。普通内容包按需安装。[宿主作者](voice-packs-zh.md#把框架嵌入自己的模组)合入嵌入包内的两个目录，沿用自己的模组入口和依赖。不要把框架包当独立模组装入游戏。
- 0.8 不承诺沿用旧配置或混装不同批次的框架。升级前保留现有模组、配置和存档副本。回退时先退出游戏，一起恢复此前配套的官方端、宿主和配置，需要时使用升级前的存档。
- 官方包内有 [MPL-2.0 许可](../LICENSE)。嵌入包内只有五个共享 DLL 和宿主清单。分发时同时提供许可、两份摘要和对应源码的获取方式。先核实公开来源指向上述提交，再面向玩家和作者分别说明。
- 2026-12-20 在本地逐文件核对。官方包 18 个文件与[有声客户端](development/specification/kernel-evolution.md#首发有声实机对照)投放目录一致，嵌入包 6 个文件与构建目录一致。五个共享 DLL 逐个相同。检查过两张图标、程序集调试信息、资源名和两类清单。
- [归档审查](../scripts/engine/software-pack.mjs)检查两份 ZIP 的清单与解压内容，两个目录和 24 个解压文件的隐私检查均通过。额外把 ZIP 整体交给通用 `--candidate-list` 时，两份均报 `personal-path`。命中位于同一个 Hosting DLL 的 DEFLATE 数据内，相对偏移 29504，连续可打印片段长 4 字节。解压后的 DLL 和归档元数据无相应路径。保留这项原始结果供发布复核，未加豁免。

## 对外发布前

按本次选定的渠道确认独立验收、源码可达性、许可、版本和回退说明。发布前对最终提交范围重跑[历史隐私审查](push-privacy-gate.md)。授权发布后，从实际下载入口取回两份文件，复核摘要和用途。

- **发布入口与资产。** [现有 CI](../.github/workflows/ci.yml)只跑离线检查，未覆盖本地原生打包和 Gate 37。当前没有按标签构建并发布这两份产物的工作流。[旧资产核对脚本](../scripts/verify-release.mjs)按单个命名 ZIP 比对已有发布，不能代替两份产物的交付核对。若选择手动发布，使用上表已验证的两份文件。
- **原版窗口。** 如需重建，按[首发修订](../TODO.md#p1-existing-player-and-author-paths)构建，不传 `--icespar-root` 或 `-IcesparRoot`。同时核对 `version.txt` 的提交和 `build=release-candidate-native`。从同一次构建取官方包与嵌入包，逐一比对[五个共享 DLL](build-and-debug.md#build-the-official-mod-and-the-embedded-payload)的摘要。即使提交和标签相同，[改用不同编译引用](development/specification/kernel-evolution.md#首发关键路径离线复核)也可能产生不同的 DLL。检查[目录清单](mod-structure-reference-zh.md)，排除适配器、布局、样式和验证声明。带侧栏的开发包和包含首发后功能的原版包都不能替代首发候选。
- **候选验收。** 需要区分实际交付文件、外部示例编译、原生加载与玩家操作。官方包和嵌入宿主单独启用、同时启用时的唯一响应与管理退让、恢复单装后的本地偏好，以及原版设置的覆盖范围，以[待办](../TODO.md)和对应候选证据为准。旧版结果不外推。
- **公开范围。** 只发布获准的文件。保留原始日志、测试存档、录音与截图在本机。页面可见性和实际下载内容需要分开确认。

本页不授权推送、打标签、GitHub 发布或 Workshop 更新。没有真实发布时不创建发布结论。
