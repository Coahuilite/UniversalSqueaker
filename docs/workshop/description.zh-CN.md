# EVERY THING IN THE WORLD ANSWERS

![Universal Squeaker 总览](https://raw.githubusercontent.com/Coahuilite/UniversalSqueaker/main/docs/workshop/images/zh-01.png)

点击殖民者，听一声招呼；点击钢材，听一声*叮*的脆响；点击世界地图聚落，听远处钟鸣。\
但 US 不止于点击——手离开鼠标，殖民者在干活、吃饭、闲聊、负伤或崩溃时，同样会按声音包自行回应。

**Universal Squeaker（US）** 是 RimWorld 1.7 的通用声音框架——底层直接对接地图实体（**Thing**）与世界对象（**WorldObject**），游戏里有定义的对象都能通过声音包发声。

- **运行要求** — 仅限 RimWorld 1.7 · 需要 [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) · [搜索相关模组](https://steamcommunity.com/workshop/browse/?appid=294100&searchtext=Universal+Squeaker) · 偏好设置独立于存档。

## 三步上手

**装好声音包却没有声音？** US 本体不含录音。原本单装就有声的包，交给 US 管理后也需要手动分配。

1. 启用 [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) → Universal Squeaker → 兼容声音包，并启用声音包所需的种族等前置。
1. 点击主菜单的 **Universal Squeaker** 或选项里的 **US 语音**。在 **声音包分配** 页搜索对象或包名。
1. 核对对象和声音包名称，点击该行的 **分配**。回到游戏，试试包里支持的动作。例如，包里有选中音时，可以选中一名清醒、未倒地且受你控制的对应种族角色。

**查看推荐是可选的。** 分配声音包只选择录音。如果包提供调音建议，点 **查看推荐** 可以核对目标和涉及的动作。确认更换行为来源后，该对象使用的其他包也会受影响。

![两大底层域与动作边界](https://raw.githubusercontent.com/Coahuilite/UniversalSqueaker/main/docs/workshop/images/zh-02.png)

## 两大底层域与动作边界

- **Thing（地图上的一切）** — 角色（支持异种）、动物、物品、建筑，乃至其他模组新增的任意 ThingDef，统一按定义名接入。
- **WorldObject（世界地图对象）** — 聚落、远行队、地点等 WorldObjectDef 同样可配音，使用独立镜头音，不借用地图坐标。
- **交互与日常皆可触发** — 选中冷却按个体分别计算（连点两位殖民者互不打断）；角色内置 15 项交互与自主状态动作，其余 Thing 与 WorldObject 原生支持选中及模组自定义事件。

![三步上手](https://raw.githubusercontent.com/Coahuilite/UniversalSqueaker/main/docs/workshop/images/zh-03.png)

*图中示例包仅用于展示游戏内界面；Ratkin 与 Kiiro 请安装各自适用的声音包。*

![调音与实机排障](https://raw.githubusercontent.com/Coahuilite/UniversalSqueaker/main/docs/workshop/images/zh-04.png)

## 调音与排障

- **音量与频率** — 窗口顶部调总音量；在 **输出** 调低 **回应频率** 或听音衰减距离；在 **动作 → 相关动作** 单独关闭某一项。
- **没听到声音** — 核对已分配、播放开启与音量非零；打开 **为什么没响？** 点 **刷新** 搜索对象名，直接查看本局判定原因。
- **旧版升级** — 先备份设置，整包替换旧版及内置旧代 US 的模组。旧播放模式、备用音与内置鼠族回退表已退役，现仅播已分配包的常规音。详见 [升级与恢复设置](https://github.com/Coahuilite/UniversalSqueaker/blob/main/docs/player-guide-zh.md#升级与恢复设置)。
- **独立宿主模组** — 内置 US 且独立管理的模组保留各自设置，请在对应模组窗口调整。

![给模组作者](https://raw.githubusercontent.com/Coahuilite/UniversalSqueaker/main/docs/workshop/images/zh-05.png)

## 给模组作者

为已有动作配音只需几行 XML，无需 C#。仓库附带 Ogg 录音目录模板与行为来源示例；进阶场景可通过 C# 上报自定义事件，或将 US 框架嵌入自己的模组独立运行。

[玩家指南与升级](https://github.com/Coahuilite/UniversalSqueaker/blob/main/docs/player-guide-zh.md) · [创作与技术指南](https://github.com/Coahuilite/UniversalSqueaker/blob/main/docs/author-guide-zh.md) · [声音包与框架接入](https://github.com/Coahuilite/UniversalSqueaker/blob/main/docs/voice-packs-zh.md) · [短鸣 · XML 示例](https://github.com/Coahuilite/UniversalSqueaker/tree/main/docs/examples/ResourcePack) · [录音模板](https://github.com/Coahuilite/UniversalSqueaker/tree/main/docs/examples/RecordedVoice)\
[Coahuilite 的 GitHub 主页](https://github.com/Coahuilite) · [项目源码](https://github.com/Coahuilite/UniversalSqueaker/tree/main) · [反馈问题与建议（Issues）](https://github.com/Coahuilite/UniversalSqueaker/issues)

---

图示角色来自 [NewRatkinPlus](https://steamcommunity.com/sharedfiles/filedetails/?id=1578693166) 与 [Kiiro Race](https://steamcommunity.com/sharedfiles/filedetails/?id=2988200143)，按声音包要求安装种族模组即可。
