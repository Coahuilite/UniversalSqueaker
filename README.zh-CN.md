<a href="About/Preview.png"><img src="About/ModIcon.png" align="right" width="84" alt="Universal Squeaker 模组图标"></a>

# Universal Squeaker

[English](README.md) · **简体中文** · [**下载 0.8.2**](https://github.com/Coahuilite/UniversalSqueaker/releases/tag/v0.8.2) · 仅支持 RimWorld **1.7**

想象一下……点击殖民者，听他一声招呼；点击钢材，听见一声脆响；点击聚落，回响一声钟鸣。搭配声音包后，Universal Squeaker（US）能让游戏里的每一个角色、物品、建筑乃至世界对象，皆有声音回应。

**[马上试试](#让殖民者回应你)** · **[制作声音包](#制作声音包)** · **[工作原理](#工作原理)** · [反馈问题](https://github.com/Coahuilite/UniversalSqueaker/issues)

## 让殖民者回应你

**US 本体不携带任何音频，声音包需另行安装。** 想先试听效果，可以从本仓库把示例包 [短鸣 · Pocket Chirps](docs/examples/ResourcePack/) 的整个 `ResourcePack/` 目录复制到游戏的 `Mods/` 下。它为人类角色配好了两种选中回应，无需自己录音。

1. 按顺序启用 [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) → Universal Squeaker →「短鸣」或其他兼容声音包。
2. 从主菜单或选项打开 **US 语音**，搜索包名，核对目标对象后点击**分配**（安装后不会自动分配）。
3. 将「短鸣」分配给「人类」后，选中一位清醒且未倒地的人类殖民者，即可听到回应。马上再点另一位试试——每个人的冷却单独计算，互不影响。

**没听到声音？** 打开 **US 语音 → 为什么没响？** 刷新本局记录即可排查。[查看安装、调音与排障指南](docs/player-guide-zh.md)

若只安装了内置 US 的第三方模组，直接从该模组自带的入口管理声音即可；发布页中另附的独立框架包仅供模组作者嵌入使用。

## 制作声音包

为已有动作配音只需编写 XML。在你复制出来的「短鸣」目录里打开 [PocketChirps.xml](docs/examples/ResourcePack/Defs/PocketChirps.xml)，把 `<declaration>` 里的内容替换成下面两行。重启游戏、分配声音包后，选中人类角色就能听到原版爆炸鼠的叫声。

```xml
<subject>Human</subject>
<sounds><Select>Pawn_Boomrat_Call</Select></sounds>
```

[使用自己的录音](docs/examples/RecordedVoice/) · [查看内置动作](docs/examples/OfficialFifteen.xml) · [上报自定义事件](docs/examples/DeclaredNotification.cs) · [嵌入 US](docs/voice-packs-zh.md#把框架嵌入自己的模组) · [创作与技术指南](docs/author-guide-zh.md)

## 工作原理

声音包通过 `Human` 这样的定义名指定目标，每个对象各自维护一份 `ResponseSession`。选中角色时，[Core](Source/UniversalSqueaker/Core/) 检查该角色的冷却并挑选合适声音，[Kernel](Source/UniversalSqueaker.Kernel/) 请求游戏播放后再将结果回执交回同一会话。因此前一位殖民者刚回应过，下一位仍能立即出声。

[规格](docs/specification.md) · [子系统导航](docs/development/subsystems.md) · [实现地图](docs/development/specification/implementation.md) · [构建与验证](docs/build-and-debug.md) · [参与贡献](CONTRIBUTING.md) · [全部文档](docs/README.md)

---

作者 [Coahuilite](https://github.com/Coahuilite) · 源自 Squeaky Ratkin，独立分发 · [MPL-2.0](LICENSE) · [版本记录](https://github.com/Coahuilite/UniversalSqueaker/releases)

包标识 `coahuilite.universalsqueaker` · 命名空间 `UniversalSqueaker` · Def 前缀 `US_` · 诊断前缀 `usdiag`
