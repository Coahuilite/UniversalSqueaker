# Universal Squeaker 仓库与安装包结构

本文描述 RimWorld **1.7 / net10.0** 的开发候选版，尚未发布。[About.xml](../About/About.xml) 声明官方身份 `coahuilite.universalsqueaker` 和 Harmony 依赖。产品、框架和引导器各有版本，参见[工程属性](../Directory.Build.props)和[打包器](../scripts/pack-dev.mjs)。

| 组件 | 当前候选 | 用途 |
| --- | --- | --- |
| 官方 Universal Squeaker | 0.8.6 | 玩家安装的模组，提供设置、诊断和官方入口 |
| Framework 与 SDK | 0.8.7 | Framework 提供多个兼容模组可共用的声音服务，嵌入宿主将 SDK 源码编入自己的程序集 |
| Bootstrap | 程序集 `1.0.0.0`，协议 1 | 供游戏发现原生类型，核对各宿主需求并加载选中的服务 |

## 安装包由脚本构造

[打包器](../scripts/pack-dev.mjs)在新输出目录生成玩家包和嵌入包，开发构建默认位置为 `dist/dev/`。加 `--zip` 可同时生成对应压缩包。

```text
UniversalSqueaker/                        玩家包
├─ About/                                 About.xml、Preview.png、ModIcon.png
├─ Common/                                Languages/、Textures/
├─ LICENSE
├─ version.txt
└─ 1.7/
   ├─ Assemblies/
   │  ├─ UniversalSqueaker.Bootstrap.dll
   │  └─ UniversalSqueaker.dll            官方入口
   └─ UsFramework/
      ├─ Manifest.xml                     官方 Requirement 和带 SHA-256 的 Candidate
      └─ UniversalSqueaker.Framework.dll

UniversalSqueaker.Framework/              嵌入包
├─ LICENSE
├─ framework-sdk-zh.md
├─ SDK/                                   宿主编译所需的 C# 源码
└─ 1.7/
   ├─ Assemblies/
   │  └─ UniversalSqueaker.Bootstrap.dll
   └─ UsFramework/
      ├─ Manifest.xml                     仅含带 SHA-256 的 Candidate
      └─ UniversalSqueaker.Framework.dll
```

- **玩家**把整个 `UniversalSqueaker/` 放入 `Mods/`，或直接安装已内置框架的第三方模组。两种方式均需要 Harmony。普通 XML 声音包只需声明依赖，玩家无需另装嵌入包。
- **嵌入宿主作者**保留自己的 About 和模组入口。将 `SDK/*.cs` 编进宿主程序集，US 依赖只静态引用 Bootstrap。把嵌入包里的 `1.7/` 合入本模组，向其中的 `UsFramework/Manifest.xml` 加入自己的 `Requirement`，保留原有 `Candidate` 和原镜像。若使用 `LoadFolders.xml`，确保游戏能加载这些目录。详见[宿主组装](framework-sdk-zh.md#组装宿主)和[可独立构建的 Companion](examples/Companion/)。
- **从上一代引导方式升级**时，先退出游戏并备份设置。宿主作者应重编宿主并整套替换旧版程序集和清单。玩家应更新相关模组，整目录替换，保留安装目录名。不要将旧 DLL 留在根目录或版本目录中。同代宿主之间按各自声明的版本范围接入。详见[玩家设置恢复](player-guide-zh.md#升级与恢复设置)和[宿主升级](framework-sdk-zh.md#升级与故障定位)。

**同代宿主使用不同的版本下界。** 当前官方 US 和 Companion 都允许从 Framework 0.8.3 起的兼容版本。Worker 依赖 0.8.4 新增的 [`defaultVolume`](voice-packs-zh.md#设置整包的默认音量) 和 `UsClient.PackVolume`，所以声明 `min="0.8.4"`。三者都使用 Bootstrap 协议 1。具体范围见[宿主清单示例](framework-sdk-zh.md#组装宿主)。

若产品依赖来源解释和同格式可选设置往返，请编入 0.8.5 或更新的兼容 SDK 并声明 `min="0.8.5"`。需要[按目标调整概率或共享冷却](voice-packs-zh.md#只改动作的概率和共享冷却)时声明 `min="0.8.6"`。较早服务仍能用旧语法和已知控件，具体边界见[同代版本与扩展](framework-sdk-zh.md#同代版本与扩展)。

## 官方管理端与声音来源

游戏自动加载 `Assemblies/` 中的入口和 Bootstrap。Bootstrap 从已启用的模组中选择一份通过清单与 `SHA-256` 核验的 Framework，优先满足更多宿主，再比较版本和构建时间。Framework 留在 `UsFramework/`，由引导器加载。兼容的宿主即使未提供最终选中的镜像也可接入。若只有部分宿主不兼容，启动提示会列出受影响的模组。可从[关于窗口和日志](player-guide-zh.md#查看版本与反馈问题)核对各组件的实际提供者与 `SHA-256` 摘要，并与 GitHub Release 发布的 `SHA256SUMS.txt` 对照。

官方 US 管理普通内容包和宿主主动委托的内容。独立宿主默认自行管理，使用原生 `ModSettings` 保存私有偏好并通过薄 SDK 发布配置，提供 Framework 不会取得其他模组的设置权。

两个包均不附录音，也不替玩家分配声音包。新装时播放开关已启用，没有分配时保持静默。只有已分配包的常规音参与选音，允许明确引用游戏原版录音。旧版播放模式、包内备用音和最终回退表均已退役。见[第一次分配](player-guide-zh.md#先让一个角色回应你)和[旧包迁移](voice-packs-zh.md#迁移已有声音包)。

## 仓库中的权威入口

源码工程名与交付文件名分别反映开发分工和加载边界。

- [Hosting 工程](../Source/UniversalSqueaker.Hosting/UniversalSqueaker.Hosting.csproj)生成 Bootstrap，编入原生 Def、Comp 和公开接入契约。[薄 SDK 源码](../Source/UniversalSqueaker.SDK/)由打包器一起交付给宿主，不含文件读写引擎。
- [Core 工程](../Source/UniversalSqueaker.Core/UniversalSqueaker.Core.csproj)可独立编译。[Kernel 工程](../Source/UniversalSqueaker.Kernel/UniversalSqueaker.Kernel.csproj)将规则与游戏运行时编入 Framework。
- [Entry 工程](../Source/UniversalSqueaker.RimWorld.Entry/UniversalSqueaker.RimWorld.Entry.csproj)生成官方入口，拥有管理会话、设置文件和原版窗口。显式提供 `--icespar-root` 的开发构建还会在官方包的 `1.7/` 下增加 `UsUI/UniversalSqueaker.UI.Icespar.dll`、`Defs/US_SettingsStyles.xml`、`Layouts/US_Settings.xml` 和 `Icespar.Validation.json`。外部 Icespar、Harmony 和游戏程序集均由运行环境提供。具体命令见[构建指南](build-and-debug.md)。
