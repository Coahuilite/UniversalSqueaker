# EVERY THING IN THE WORLD ANSWERS

想象一下……\
点击殖民者，听他一声招呼；\
点击钢材，听见一声*叮*的脆响；\
点击世界地图上的聚落，回响一声钟鸣。

搭配声音包后，Universal Squeaker（US）能让游戏里的每一个角色、物品、建筑乃至世界对象，皆有声音回应。每个对象的冷却单独计算——即便两位殖民者共用同一套语音，轮流点击也能接连回应你，互不影响。

**仅支持 RimWorld 1.7 · 需要 [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) · 不写入存档，移除不影响现有存档。**\
**US 本体不携带任何音频文件，声音包需另行订阅或安装。**

## 上手只需三步

1. 按顺序启用 Harmony → Universal Squeaker → 兼容的声音包（记得同时启用声音包依赖的种族等模组）。
1. 从主菜单或选项打开 **US 语音**，搜索种族或包名，核对目标对象后点击 **分配**。声音包安装后不会自动分配。
1. 进入存档，选中一位该种族的殖民者（需清醒、受你控制且未倒地），即可听到回应。嫌太热闹？可在窗口中调低回应频率，或单独关闭某些动作。

**没听到声音？**打开 **US 语音 → 为什么没响？**，刷新本局记录，搜索殖民者名字即可查看最近一次判定的详情。

**想让鼠族在没有声音包时也能回应？** 在 **US 语音 → 输出 → 逐级回退** 右侧点 **展开**，勾选 **使用回退表**。自 0.8.2 起，这项默认关闭，旧版升级后也需手动开启。开启后，当所有声音包均无法提供本次回应所需的声音时，US 会尝试使用回退表。官方鼠族（Ratkin）回退表使用游戏原版动物音效。

## 给你的模组配音

为选中、征召等已有动作配音，只需编写 XML。可从 GitHub 仓库下载示例包 [短鸣 · Pocket Chirps](https://github.com/Coahuilite/UniversalSqueaker/tree/main/docs/examples/ResourcePack) 直接参考；想使用自己的录音，可查看 [录音模板](https://github.com/Coahuilite/UniversalSqueaker/tree/main/docs/examples/RecordedVoice)。模组作者也可以通过 C# 上报自定义事件，或将 US 框架嵌入自己的模组。

[玩家指南](https://github.com/Coahuilite/UniversalSqueaker/blob/main/docs/player-guide-zh.md) · [创作与技术指南](https://github.com/Coahuilite/UniversalSqueaker/blob/main/docs/author-guide-zh.md) · [声音包与框架接入](https://github.com/Coahuilite/UniversalSqueaker/blob/main/docs/voice-packs-zh.md)\
[Coahuilite 的 GitHub 主页](https://github.com/Coahuilite) · [项目源码](https://github.com/Coahuilite/UniversalSqueaker/tree/main) · [反馈问题与建议（Issues）](https://github.com/Coahuilite/UniversalSqueaker/issues)
