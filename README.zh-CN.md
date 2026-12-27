<a href="About/Preview.png"><img src="About/ModIcon.png" align="right" width="84" alt="Universal Squeaker 模组图标"></a>

# Universal Squeaker

[English](README.md) · **简体中文** · [**下载 0.8.2**](https://github.com/Coahuilite/UniversalSqueaker/releases/tag/v0.8.2) · [0.8.2 玩家指南](https://github.com/Coahuilite/UniversalSqueaker/blob/v0.8.2/docs/player-guide-zh.md) · 仅支持 RimWorld **1.7**

选中殖民者时听见一声招呼，点选钢材时听见一声脆响。Universal Squeaker（US）让声音包能响应角色、物品、建筑和世界对象的动作。

**本分支是尚未发布的 US 0.8.4 开发候选，使用 Framework 0.8.5。** 从 0.8.2 升级之前，请先备份设置并阅读[升级说明](docs/player-guide-zh.md)。

**[马上试试](#让殖民者回应你)** · **[制作声音包](#制作声音包)** · **[工作原理](#工作原理)** · [反馈问题](https://github.com/Coahuilite/UniversalSqueaker/issues)

## 让殖民者回应你

**US 本体不携带任何音频，声音包需另行安装。** 想先试听效果，可以从本仓库把示例包 [短鸣 · Pocket Chirps](docs/examples/ResourcePack/) 的整个 `ResourcePack/` 目录复制到游戏的 `Mods/` 下。它为人类角色配好了两种选中回应，无需自己录音。

1. 按顺序启用 [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) → Universal Squeaker →「短鸣」或其他兼容声音包。
2. 从主菜单或选项打开 **US 语音**，搜索包名，核对目标对象后点击**分配**（安装后不会自动分配）。
3. 将「短鸣」分配给「人类」后，选中一位清醒且未倒地的人类殖民者，即可听到回应。马上再点另一位试试——每个人的冷却单独计算，互不影响。

**没听到声音？** 先检查输出是否启用和音量是否合适，再打开 **US 语音 → 为什么没响？** 刷新本局记录即可排查。[查看安装、调音与排障指南](docs/player-guide-zh.md)

独立模组内置 US 时，默认在该模组的设置里管理声音。框架包供作者嵌入，玩家不需要把它单独安装为 Mod。

## 制作声音包

为已有动作配音只需编写 XML。在你复制出来的「短鸣」目录里打开 [PocketChirps.xml](docs/examples/ResourcePack/Defs/PocketChirps.xml)，把 `<declaration>` 里的内容替换成下面两行。重启游戏、分配声音包后，选中人类角色就能听到原版爆炸鼠的叫声。

```xml
<subject>Human</subject>
<sounds><Select>Pawn_Boomrat_Call</Select></sounds>
```

[使用自己的录音](docs/examples/RecordedVoice/) · [查看内置动作](docs/examples/OfficialFifteen.xml) · [上报自定义事件](docs/examples/DeclaredNotification.cs) · [嵌入 US](docs/voice-packs-zh.md#把框架嵌入自己的模组) · [创作与技术指南](docs/author-guide-zh.md)

## 工作原理

声音包通过 `Human` 这样的定义名指定目标。启用后只会使用已分配包的常规声音。旧播放模式、备用音和回退表已退役。

独立模组可共用一份 Framework，各自保留设置、冷却与持续音。同一角色可能同时得到不同产品的回应。官方开关仅控制 US 和主动委托给它的内容。[替换管理端](docs/examples/SwitchManager/)与原版窗口共用同一份设置。

**嵌入 US。** 将 `UniversalSqueaker.Framework.zip` 中的 SDK 源码编入自己的模组。US 程序集只引用 Bootstrap `1.0.0.0`（协议 1）。见 [SDK 说明](docs/framework-sdk-zh.md)和[独立宿主示例](docs/examples/Companion/)。

[规格](docs/specification.md) · [子系统导航](docs/development/subsystems.md) · [实现地图](docs/development/specification/implementation.md) · [构建与验证](docs/build-and-debug.md) · [参与贡献](CONTRIBUTING.md) · [全部文档](docs/README.md)

---

作者 [Coahuilite](https://github.com/Coahuilite) · 源自 Squeaky Ratkin，独立分发 · [MPL-2.0](LICENSE) · [版本记录](https://github.com/Coahuilite/UniversalSqueaker/releases)

包标识 `coahuilite.universalsqueaker` · 命名空间 `UniversalSqueaker` · Def 前缀 `US_` · 诊断前缀 `usdiag`
