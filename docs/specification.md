# Universal Squeaker 0.8 规格

适用 RimWorld 1.7 和 .NET 10。针对具体问题，先查下面的行为约定，再用[实现地图](development/specification/implementation.md)寻找负责代码。开发分支含首发范围以外的功能。实际验证覆盖见[证据](development/specification/kernel-evolution.md)与[待办](../TODO.md)。

## 谁能做什么

| 问题 | 约定 |
| --- | --- |
| 需要安装什么 | [官方包和嵌入包](openspec/changes/us08-embedded-framework/design.md#按加载条件装箱)共享一套框架。游戏发现公开类型与宿主引导，Hosting 在核验后只装载一份内核。各宿主使用同批构建。 |
| 谁能管理和写设置 | [宿主权限](openspec/changes/us08-embedded-framework/p0.md#同一个宿主如何工作)区分内容贡献、接入、提供内核与统一管理。官方管理入口可以使用宿主的内核。未获管理权时，合格宿主只管自己的偏好。 |
| 玩家能改什么 | [首发范围](openspec/changes/us08-embedded-framework/design.md#首发边界)规定原版窗口可用项。设置保存在 Config。取消、保存失败和提交后发布失败各有不同的恢复语义。框架不向存档写入永久业务数据。 |
| 声音包能决定什么 | [作者约定](openspec/changes/us08-embedded-framework/p0.md#作者能依赖哪些含义)区分身份、行为、声音和调用权限。普通包可为已有动作配音。新动作需要定义与实际触发方。 |
| 一个机会如何结算 | [回退和竞争](openspec/changes/us08-embedded-framework/p0.md#回退与动作竞争)约束四种模式。先判断能否供音，同一机会最多派发一次。通知获处理、生成请求、派发成功和实际听见分别取证。 |
| 什么时候清理 | [生命周期](openspec/changes/us08-embedded-framework/design.md#结束本局不等于结束内核)以成功离图和实际结束游戏为界。取消、换图、重载与退局不能简单等同。 |

## 玩家设置与升级

**从 0.8 的有效 v1 文件开始，后续版本要能恢复玩家选择。** 格式号独立于游戏版本、US 版本、作者 API 和提供内核的模组。兼容范围是 US 写出的设置及其含义。自定义声音、事件与行为贡献请走[作者入口](voice-packs-zh.md)，不要让另一个模组直接改写玩家文件。

| 文件（游戏的 `Config/` 下） | 归属 |
| --- | --- |
| `Mod_<folder>_UniversalSqueakerMod.xml` | 官方管理端，沿用 RimWorld 1.7 的模组目录名和入口类名。 |
| `Mod_<folder>_UniversalSqueaker.xml` | 每个未受统一管理的合格宿主自己的 US 偏好。使用专用标识，避开宿主自己的 ModSettings。 |
| `UniversalSqueaker_Profile_<race>.xml` | 官方最终回退表的独立副本。按种族和来源版本处理，使用[独立存储](../Source/UniversalSqueaker/Fallback/SqueakFallbackProfileStore.cs)。 |

`<folder>` 指实际安装目录名。换用本地或 Workshop 目录时可能变化。退出游戏后再备份或恢复，确认新旧文件属于同一模组，保留目标原件。不要把宿主文件当官方设置导入，也不要通过改格式号转换旧文件。

### v1 的兼容范围

- 主文件沿用 `SettingsBlock/ModSettings`。其中唯一的 `responseConfigurationFormat` 为 `1`。[序列化入口](../Source/UniversalSqueaker/Settings/GameSettings.ExposeData.cs)决定可省略的默认值。新增选项应让旧文件在缺省时保有原行为。更新字段、枚举或默认值时，核对[格式读取](../Source/UniversalSqueaker/Settings/UsConfigFormat.cs)与[保存和撤销](development/specification/implementation.md#改了设置下一次读什么)。
- 保留全局播放、距离、入口和显示偏好。`audioSelections` 保留目标与包键，区分未选择、明确清空和暂时缺包。`behaviorSources` 保留来源与快照。`playerResponses` 保留动作、作用域和显式覆盖，缺省、零和关闭各有含义。本局选择、诊断历史和草稿不跨局。
- 文件缺失时从默认值开始。遇到不认识的顶层字段、缺失或不支持的格式号、无法读取或解析的 XML 时保留原件，拒绝覆盖。能解析的文件仍会按字段规则处理，例如无效的播放模式会变成关闭。官方无法安全读取时管理入口可能不可用。先退出游戏，备份该文件，再用匹配版本恢复，或将文件移出 Config 后重新设置。
- 不导入 v1 之前的实验格式。未来如果无法按 v1 保留原意，需随新格式提供旧文件的读取或迁移路径，失败时保留原件。无需旧程序反读新格式，也不承诺 XML 排版或运行时类结构不变。

## 变更和追溯

按[变更方法](development/specification/changes.md)核对受影响的调用方、相邻保证和实际结果。打包纪律见[开发与交付边界](../AGENTS.md#development-and-delivery-boundaries)。发布另按[发布流程](release-runbook-zh.md)确认。

旧版本的规格、原生范围、开发记录和检查输入在各自版本仍然有效。需要原文时从 `git show 5377bc7:docs/specification.md` 及其所引路径读取。不要把早期版本的实测范围直接套到 1.7。
