<a href="About/Preview.png"><img src="About/ModIcon.png" align="right" width="84" alt="Universal Squeaker 美术预览"></a>

# Universal Squeaker

[English](README.md) · **简体中文** · **0.8.0** · 仅支持 RimWorld **1.7**

让殖民者打声招呼，让一堆钢材叮一声，给世界地图上的聚落配一口钟。Universal Squeaker（US）让你给 RimWorld 里的角色、物品、建筑和世界对象分配声音。

**[马上试试](#让殖民者回应你)** · **[制作声音包](#制作声音包)** · **[了解技术](#工作原理)** · [反馈问题](https://github.com/Coahuilite/UniversalSqueaker/issues)

## 让殖民者回应你

**声音包需要另装。** 想先听听效果，可以把[短鸣 · Pocket Chirps](docs/examples/ResourcePack/) 的整个 `ResourcePack/` 目录复制到游戏的 `Mods/` 下。这个示例给人类角色配了两种选中回应，无需自己录音。

1. 依次启用 [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) → Universal Squeaker → 短鸣或其他兼容声音包。
2. 从主菜单或选项打开 **US 语音**，搜索包名，核对目标，点**分配**。安装后不会自动分配。
3. 把「短鸣」分配给「人类」后，选中一位清醒且没有倒地的人类殖民者。马上再选另一位试试，每个人的冷却单独计算。

**没听到声音？** 打开「US 语音 → 为什么没响？」刷新记录。[查看安装、调音与排障指南](docs/player-guide-zh.md)

如果只装了自带 US 的模组，请从那个模组的入口管理声音。独立的框架下载包供作者使用。

## 制作声音包

给已有动作配音只需 XML。在「短鸣」的副本里打开 [PocketChirps.xml](docs/examples/ResourcePack/Defs/PocketChirps.xml)，把 `<declaration>` 里的内容换成下面两行。重新启动游戏，分配声音包，选中人类角色就能试听原版的 `Pawn_Boomrat_Call`。

```xml
<subject>Human</subject>
<sounds><Select>Pawn_Boomrat_Call</Select></sounds>
```

[使用自己的录音](docs/examples/RecordedVoice/) · [查看内置动作](docs/examples/OfficialFifteen.xml) · [报告新事件](docs/examples/DeclaredNotification.cs) · [嵌入 US](docs/examples/EmbeddedHost.cs) · [作者指南](docs/author-guide-zh.md)

## 工作原理

声音包用 `Human` 这样的定义名指定对象。选中角色时，[Core](Source/UniversalSqueaker/Core/) 检查这名角色的冷却，挑选符合条件的声音。[Kernel](Source/UniversalSqueaker.Kernel/) 请求游戏播放，再把结果交回这名角色的 `ResponseSession`。所以前一位殖民者刚回应过，下一位仍然可以马上出声。

[规格](docs/specification.md) · [实现地图](docs/development/specification/implementation.md) · [构建与验证](docs/build-and-debug.md) · [参与贡献](CONTRIBUTING.md) · [全部文档](docs/README.md)

---

作者 [Coahuilite](https://github.com/Coahuilite) · 源自 Squeaky Ratkin，独立分发 · [MPL-2.0](LICENSE) · [版本记录](https://github.com/Coahuilite/UniversalSqueaker/releases)

包标识 `coahuilite.universalsqueaker` · 命名空间 `UniversalSqueaker` · Def 前缀 `US_` · 诊断前缀 `usdiag`
