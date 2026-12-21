---
name: us-voicepack-authoring
description: >-
  制作、修改、迁移或排查 Universal Squeaker 0.8 的 XML 声音包。
  涵盖 SoundDef、UsVoicePackDef、种族与异种、物品、世界对象、年龄变体、彩蛋、包内备用音和事件映射。
  用于内容制作与核对，不用于改写主模组触发逻辑。
---

# Universal Squeaker 声音包制作

适用于 RimWorld 1.7。先按[作者指南](../../../docs/voice-packs-zh.md)核对目标、依赖和游戏实际加载目录。只读咨询不改文件。获得实现授权后，完成请求范围内的内容和静态检查，保留无关素材、配置和稳定身份。

## 选入口

- **给已有动作配音。** 普通包只需 XML。依赖官方 US 时，参考[短鸣的元数据](../../../docs/examples/ResourcePack/About/About.xml)和[可直接使用的地图音示例](../../../docs/examples/ResourcePack/Defs/PocketChirps.xml)。已有依赖时沿用实际提供者。不要复制框架 DLL、添加组件补丁或擅自分配包。
- **使用自己的录音。** [录音模板](../../../docs/examples/RecordedVoice/Defs/RecordedVoice.xml)同时声明地图音和包。录音放在有效加载目录的 `Sounds/ExampleStudio/Select/`。同步更换示例前缀、定义名、目录和引用。模板不含录音，不能把未提供的音频当作可用素材。
- **给事件配音。** [引用完整动作 ID](../../../docs/voice-packs-zh.md#给别人已经声明的事件配音)。映射只提供声音。若缺少真实事件，指出需要由谁声明和上报，不虚构通知、事实、目标 Def 或音频。确需独立宿主时转到 [Worker 指南](../../../docs/voice-packs-zh.md#把框架嵌入自己的模组)。

## 核对内容

1. 用唯一的 `packageId` 与包 `defName`。在 `UsVoicePackDef.declaration` 用 `subject` 写实际定义名，异种另加 `child`。只在 ThingDef 和 WorldObjectDef 同名时用 `kind` 消歧。迁移时保留已有条目键、交叉引用和目标，不批量改行为来源与设置。
2. 声音引用写最终加载的 `SoundDef.defName`，不加包名前缀。角色与地图物品用 `MapOnly` 且各子声音 `onCamera=false`。世界对象用 `WorldOnly` 且 `onCamera=true`，也可用纯镜头的 `Any`。
3. `sounds` 可用内置动作简写 `<Select>`，自定义动作用 `<li action="完整动作ID">`。同一动作只写一组。完整 `entries` 写唯一 `key` 和完整 `action`。同动作、同年龄可以有多个变体或彩蛋。检查年龄筛选、彩蛋开关、权重和键冲突。
4. [行为来源](../../../docs/voice-packs-zh.md#用甲的录音和乙的调音)由玩家选择。子动作自己声明条件和声音。`fallbacks` 随本包分配生效，官方最终表由管理端提供。首发原版窗口没有预设导入口。
5. 对制作或修改后的完整文件用 XML 解析器核对语法，另核对目标、动作 ID、路径、依赖和实际资源。区分静态检查、游戏加载、玩家分配、真实派发和听感。未授权实机时说明未验部分，附[最短试听与排查步骤](../../../docs/voice-packs-zh.md#勾选后没听见)。
