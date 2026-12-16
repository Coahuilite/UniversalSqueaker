# Universal Squeaker

> **0.7 开发版**：声音包改用 `<subject>Human</subject>`。请先[迁移旧声明](docs/voice-packs-zh.md#从-06-换过来)。接入拆分版的 C# 作者需改用对应的 **Contracts.V07**。

[English](./README.md) | **中文**

Universal Squeaker（US）让 RimWorld 里的角色、物品、建筑和世界对象在发生特定事件时发出声音。比如给角色分配一组问候语，给钢材分配金属轻响，给世界地图的聚落分配一声铃响。同一类对象可以共用声音包，每个实例分别计算冷却。

## 当前状态

[0.8.x 研发线](docs/openspec/changes/us08-embedded-framework/design.md)已确定采用同一套可嵌入框架，官方管理端可选。下文的使用和接入说明仍对应 0.7。

**0.7.0 开发候选，尚未发布。** 目标是 RimWorld 1.7（net10.0）。本版沿用 0.6 的响应算法，改用分体程序集和新的[对象声明](docs/openspec/changes/us06-unified-subject-and-embedded/proposal.md)。[实机结果](docs/development/specification/kernel-evolution.md)按版本列出，[待办](TODO.md)只列未完成项。

## 给玩家

### 先分配声音包

1. 按 **[Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) → US → 适配 0.7 的声音包** 排序。声音包依赖的种族等模组也要启用。US 不含录音，随附的 Ratkin 回退表引用的是游戏自带的声音。
2. 从主菜单、选项里的 **US 语音** 或模组设置打开 US。看到「待分配」时直接点进去。**安装不会自动分配。**
3. 在首屏按对象或声音包浏览，也可以搜名称、定义名、作者或来源。核对对象，在声音包旁点**分配**或**取消分配**。开启**已分配**筛选时，刚取消的行会保留到下次搜索或切换筛选，方便改回。
4. 想听角色的选中回应，试着点一次玩家可控、清醒且没倒地的角色。连续选择同一只角色默认有 0.3 秒冷却；可以马上选另一只。

**旧包没了，想换一个？** 切到**按对象**，搜对象名或旧包标识，也可以筛选**声音包缺失**。同一对象的备选包会列在旁边，不计入匹配数。点**移除…**，核对对象和完整标识。确认只会移除这一条分配，保留其他选择和所有声音包文件。要启用替代包，再点它旁边的**分配**。只想看匹配的配对时，切到**按声音包**。

**已经卸了种族模组？** 点**对象未加载**，核对保留的种族和声音包标识。想等重装后再用就保留；想清掉一条就点**移除…**，确认后不会影响其他分配或调音。

**找不到刚装的种族？** 搜名称、定义名或来源，也可以打开**筛选 → 显示无包对象**。原版窗口的开关就在列表上方。点 **+ 异种**就能在种族下方查看异种。启用 Biotech 后，人类（种族 `Human`）和智人种（异种 `Baseliner`）共用一个标题，仍是两种身份。浏览不会分配声音包。

### 没听到声音？

- **静音**表示 US 总音量为零。在原版窗口顶部或 Icespar 左下角调高音量。点百分比可输入 `12.5`。新音量保留一位小数，旧值显示为 `<0.1%` 时仍有音量。
- **已关闭**表示播放模式是**禁用**。在**全局声音**（原版窗口为**输出**）里选**回退**可优先使用已分配的包，也可在这里检查回应频率。分配不会改变播放模式。看到**已关闭 · 静音**时，两项都要改。
- 动作旁的 **0× · 静音**表示这个动作的音量倍率为零。可将倍率改为正数。选**继承**会恢复上层的值，它也可能是零。动作开关另行控制。
- **看最近一次判定。** 打开**为什么没响？**查看最近的事件。在原版窗口，从记录点**查找声音包**，再进对应行的**动作**检查开关。包有可用声音，不代表每个动作都有录音；「已派发」只表示已请求播放。
- **只恢复需要的一项。** 选**继承**只撤掉该项覆盖。若曾把某个种族的最终回退音设为无声，可在原版窗口进种族行的**动作 → 单独静音的回退音**恢复继承。确认后回退表立即单独保存。

### 想再调细一点？

**Icespar 是可选前置。** 要使用侧栏和下列进阶工具，只启用一份兼容的 Icespar（`coahuilite.icespar`），排在 US 前。**可以单独更新 Icespar**，完整替换它的目录后重启游戏即可。两个窗口共用同一份设置。

- 点**详情**看来源和作者，点**查看标识**核对对象与包的 ID。展开**筛选**可按类别查找，也能只看已分配的包。
- 例如，给钢铁分配声音包后，点那一行的**调音**，右侧就能调所有钢铁的选中回应。**继承**沿用上层设置，**关 / 开**只覆盖开关。点数值可精确输入，留空恢复该项继承。
- 想和聚落对照？点聚落的**详情**，右边仍然调钢铁。分组和筛选也不会换目标。要调聚落，点它的**切换调音**。
- 其他动作从**全部动作与高级设置**进入，选动作后点**调整**。不支持快速调音时会直接打开动作列表。角色有征召、进食等专属条件，物品没有。
- 在**全局声音**里拖动回应频率，或点数值输入 `1.375` 这样的正数倍率。下方的**开始衰减**和**最大距离**控制空间声音随距离变弱的范围。
- 在**创作工具**中编辑回退表或导入动作预设。已有表和新建列表都能按来源和分配情况筛选。回退表单独保存。
- **设置 → 诊断**：按对象名或实例编号查最近一次事件。若角色随后又做了状态检查，两次结果分开显示。游戏的选中提示音和 US 派发的声音是两回事。
- 左下角的**重置窗口**只恢复窗口大小和位置。窗口已经够不到时，按住 **Ctrl** 再打开 US。希望拖动时整个窗口跟着鼠标走？在**设置 → 窗口与入口**打开**拖动时显示整个窗口**，重新打开 US 即可。

没有安装 Icespar 时，US 直接打开原版设置。如果侧栏打不开，仍可在原版窗口继续编辑。请确认 Icespar 支持失焦保存、滑块越界拖动、整窗移动和窗口命令回执。部分早期的 `0.3.0` 构建缺少这些功能。要临时使用原版窗口，关闭 US 后**按住 Shift 再打开**。

输完数字，点别处或按 Enter 保存，按 Esc 取消本次输入。**如果数值被拒绝，或窗口恢复了中断的编辑**，请核对后点**应用**，或只取消本次输入。在你做出选择前，按 Esc、切页或关窗都会保留输入框。

若设置文件写入失败，解决问题后点**重试**。即使放弃本窗口尚未写入的修改，也不会撤销已保存的内容。

更新时完全退出游戏，把旧 US 目录移出 Mods，再放入完整的新目录。**保持原目录名**即可沿用原有设置；无需清理 Config 或存档。

## 它是怎么工作的

| 问题 | 由谁决定 |
| --- | --- |
| 哪个包可用？ | 声音包给出精确的定义名，US 查询游戏实际加载的定义。角色还可指定异种。 |
| 谁在冷却？ | 对象自己的 `ResponseSession`。物品换了持有者，冷却仍属于物品。 |
| 什么动作能触发？ | 地图和世界选择器报告真实选中，专用适配器补充对象有的事实。新事件由了解事件的模组报告。 |
| 声音从哪来？ | 地图声音使用对象或持有者的位置；世界地图用镜头提示音，不借用殖民地坐标。 |

[Core](Source/UniversalSqueaker/Core/) 决定资格、冷却、选音和调制；[Kernel](Source/UniversalSqueaker.Kernel/) 管实例、配置和游戏输出。[原生页](Source/UniversalSqueaker.Standalone/)和 [Icespar 页](Source/UniversalSqueaker.UI.Icespar/)共用同一份设置会话。详见[实现地图](docs/development/specification/implementation.md)。

## 给语音包作者

- [作者指南](docs/voice-packs-zh.md)与[可加载示例](docs/examples/)
- 规格中的[音频选择](docs/openspec/specs/audio-selection/spec.md)与[十五个官方动作](docs/openspec/specs/official-actions/spec.md)
- 从旧版本迁移：[0.6 升级说明](docs/upgrade-0.6-zh.md)

## 给贡献者

先[选受影响的检查](docs/build-and-debug.md#select-the-checks-affected-by-a-local-change)，或直接[构建拆分包](docs/build-and-debug.md)。带 FL 的全量验证检查的是单体工程，不能代替拆分版检查。打包使用 Node.js 20+ 和 PowerShell 7。

| 文档 | 用途 |
| --- | --- |
| [docs/specification.md](docs/specification.md) | 已采用的 0.6 规格；本版另见 [0.7 变更](docs/openspec/changes/us06-unified-subject-and-embedded/proposal.md) |
| [docs/openspec/specs/](docs/openspec/specs/) | 按能力拆分的规格正文 |
| [docs/development/specification/open-issues.md](docs/development/specification/open-issues.md) | 实现偏差与证据状态 |
| [docs/build-and-debug.md](docs/build-and-debug.md) | 构建、门禁与诊断 |
| [docs/fl08-consumer-migration-zh.md](docs/fl08-consumer-migration-zh.md) | 历史参考：如何消费固定的 FerriteLib 0.8 |
| [docs/release-runbook-zh.md](docs/release-runbook-zh.md)、[docs/push-privacy-gate.md](docs/push-privacy-gate.md) | 发布流程与隐私门禁 |
| [docs/README.md](docs/README.md) | 完整文档目录与历史 |
| `AGENTS.md`、`MEMORY.md`、`TODO.md` | 开发代理的工作规则、持久事实与待办，不是用户文档 |

## 身份

- packageId：`coahuilite.universalsqueaker`
- 命名空间 / Def 前缀 / 诊断前缀：`UniversalSqueaker` / `US_` / `usdiag`
- 源自 Squeaky Ratkin。US 独立分发，不捆绑 Icespar、FerriteLib 或 `0Harmony.dll`。
- 许可：[MPL-2.0](LICENSE)
