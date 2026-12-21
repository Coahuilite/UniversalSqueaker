# Universal Squeaker 发布流程

**0.8.1 正式包**的共享内核在启动日志中标记为 `release`，上传目录的 `version.txt` 标记为 `build=steam`。本批双包和工坊目录均出自 `dd86f64`。[GitHub RC2](https://github.com/Coahuilite/UniversalSqueaker/releases/tag/v0.8.0-rc2) 保留为预发布版。对照[批次记录](archive/0.8/evidence.md#rc2-预发布)区分实际交付与早期游戏验证。

## 首发候选交付核对

1. 确认[首发范围](archive/0.8/design.md#首发边界)、目标游戏、编译引用和干净提交。RC2 不含 P2/P3。按[构建指南](build-and-debug.md)运行离线检查与原生打包，保存两个 ZIP 的 SHA-256。首发只带原版窗口，不传 Icespar SDK。
2. [检查内容](mod-structure-reference-zh.md)。玩家包有四个 DLL、官方需求文件与清单。宿主包有三个 DLL 和嵌入清单。同一构建的 Authoring、Hosting 和 Kernel 应逐份相同。不要带上调试、Icespar 或旧目录文件。用实际交付的框架编译 [Worker](voice-packs-zh.md#组装-worker)。
3. 在获准的客户端核对单装、同装、管理端不提供内核、移除管理端的读取与写权。区分原生发现、选举、实际声音与重启读回。先备份模组、配置与存档，升级时整目录替换，回退时一起恢复配套版本。对照[待办](../TODO.md)逐项记录哪些结论仍需人确认。
4. 公开前核对[许可](../LICENSE)、对应源码和分发渠道。分别说明玩家 ZIP 与作者 ZIP 的用途、最低依赖、安装目录和退回方式。不要公开日志、存档、录音或个人路径。

## Steam 本地上传

按[同批打包命令](build-and-debug.md#stage-steam-and-the-matching-zips)构建。仅复制输出目录下的 `steam/UniversalSqueaker/` 到本地上传位置。用 Steam 版游戏上传时核对包名、版本和可见性。更新既有条目时仅在上传副本中保留其原有身份。未经确认不新建条目。构建脚本不操作工坊。

## 对外发布前

以 [GitHub Releases](https://github.com/Coahuilite/UniversalSqueaker/releases) 统一记录各版变化。正式版说明区分首发功能和相对上一候选版的改动，列出依赖、下载选择与升级注意事项。每次从同一份说明提炼中英文 Steam 更新日志，单独交付 BBCode，放在上传目录之外。工坊介绍保留上手步骤、作者主页、项目和问题反馈入口。

- 先检查完整历史和实际待推范围，见[隐私流程](push-privacy-gate.md)。对候选包分别检查 ZIP 目录、展开内容和原始扫描结果，保留所有告警及复核依据。
- [CI](../.github/workflows/ci.yml)执行离线组。原生打包、外部示例编译和实机验收各自取证。若在 GitHub 按默认文件名发布两份 ZIP，获准后可运行 `node scripts/verify-release.mjs --tag <tag> --delivery-dir <目录>` 核对已发布的文件集合与服务端摘要。[核对工具](../scripts/verify-release.mjs)仍支持早期单资产命令。
- 在推送、标签、发布和 Workshop 更新各自获准后执行对应操作。发布后从真实入口重新下载并比对双方摘要。
