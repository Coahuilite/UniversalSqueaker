# Universal Squeaker 仓库与安装包结构

0.8.x 当前支持 RimWorld **1.7 / net10.0**。[About.xml](../About/About.xml) 声明官方身份 `coahuilite.universalsqueaker` 和 Harmony 依赖。[工程属性](../Directory.Build.props)分别管理产品版本和作者 API 代际。

## 安装包由脚本构造

[打包器](../scripts/pack-dev.mjs)在新输出目录生成两个包，默认位置为 `dist/dev/`。加 `--zip` 会同时生成对应压缩包。安装时选用干净目录，避免游戏继续发现旧版根目录下的 DLL。

- **玩家**把整个 `UniversalSqueaker/` 放入 Mods。保留根目录的 `About/`、`LICENSE` 和 `version.txt`，共用资源在 `Common/Languages/` 和 `Common/Textures/`。玩家包和 Steam 上传副本的 `About/` 含 `About.xml`、工坊预览图 `Preview.png` 和模组图标 `ModIcon.png`。
- **嵌入宿主的作者**把 `UniversalSqueaker.Framework/` 里面的 `1.7/` 合入自己的模组根目录，保留自己的 About 和入口。若使用自定义加载表，请确认它会加载合入的版本目录。普通 XML 声音包无需复制框架。详见[作者指南](voice-packs-zh.md)。

```text
1.7/
├─ Assemblies/                         游戏自动加载
│  ├─ UniversalSqueaker.Authoring.dll   作者接口、Def 和 Comp
│  ├─ UniversalSqueaker.Hosting.dll     登记、核验、选举
│  └─ UniversalSqueaker.dll             仅官方，管理入口和原版窗口
├─ UsKernel/
│  ├─ UniversalSqueaker.Kernel.dll      由 Hosting 选中后加载，含 Core
│  ├─ UsKernelManifest.xml              本包提供的内核
│  └─ UsKernelRequirement.xml           仅官方，独立声明服务需求
└─ Defs/                               仅官方，默认回退表和声音定义
```

**官方四个 DLL，嵌入框架三个 DLL。** 两包共用同批构建的 Authoring、Hosting 和 Kernel，清单各自保留。嵌入清单 `EmbeddedCarrier` 同时声明需求，身份取自宿主。官方清单 `OfficialStandalone` 只描述供给。请勿把 Kernel 移入 `Assemblies/`，也不要混用不同批次的 DLL。

## 官方管理端与声音来源

官方包默认自带内核，能独立运行。要验证管理资格与内核供给是否独立，可在**测试副本**里保留官方 `UsKernelRequirement.xml`，只移出官方 `UsKernelManifest.xml` 和 `UniversalSqueaker.Kernel.dll`，同时启用同批嵌入宿主。管理端仍需通过身份和兼容性核验。没有任何合格内核时，服务无法启动。

[官方回退表](../1.7/Defs/VF1_Ratkin_FallbackProfile.xml)只在实际加载有效 `Ratkin` 角色种族时生效。[配套声音定义](../1.7/Defs/VF1_Ratkin_Voices.xml)引用游戏本体的音频。自 0.8.2 起，逐级回退默认只查已分配包的常规音和匹配的包内备用音。玩家开启[使用回退表](player-guide-zh.md#先让一个角色回应你)后，所有合格动作都用不上这些声音时，才查最终表。嵌入框架不含这张表和 VF1 编辑逻辑。两包均不附录音，不替玩家分配声音包。

## 仓库中的权威入口

源码按职责分层，发行按加载边界合并。纯 [Core 工程](../Source/UniversalSqueaker.Core/UniversalSqueaker.Core.csproj)可独立验证，[Kernel 工程](../Source/UniversalSqueaker.Kernel/UniversalSqueaker.Kernel.csproj)直接编入完整规则树。[游戏组件](../Source/UniversalSqueaker.RimWorld/NativeShells.cs)由 [Authoring 工程](../Source/UniversalSqueaker.Authoring/UniversalSqueaker.Authoring.csproj)编入。具体命令见[构建指南](build-and-debug.md)。

0.8 首发只交付原版窗口。显式提供 `--icespar-root` 的开发构建额外从 [Icespar 适配器目录](../Source/UniversalSqueaker.UI.Icespar/)取材，在官方包的 `1.7/` 下增加 `UsUI/UniversalSqueaker.UI.Icespar.dll`、`Defs/US_SettingsStyles.xml`、`Layouts/US_Settings.xml` 和 `Icespar.Validation.json`。外部 Icespar、Harmony 和游戏程序集均由运行环境提供。
