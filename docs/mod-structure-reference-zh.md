# Universal Squeaker 仓库与安装包结构

0.8.x 研发候选仅面向 RimWorld **1.7 / net10.0**。官方模组的 `packageId` 是 `coahuilite.universalsqueaker`，许可为 [MPL-2.0](../LICENSE)。[产品版本和作者 API 代际](../Directory.Build.props)分别管理。[模组元数据](../About/About.xml)声明游戏版本、Harmony 依赖和加载顺序。

## 安装包由脚本构造

[pack-dev](../scripts/pack-dev.mjs) 默认在新的 `dist/dev/` 下生成两个并列目录。传 `--zip` 时另为每个目录生成一个同名压缩包。安装官方模组时放入整个 `UniversalSqueaker/`。嵌入时把 `UniversalSqueaker.Framework/` **里面的内容**合入宿主模组实际加载的目录。两个产物都直接使用根目录布局，无需再套一层 `1.7/`。若宿主自带加载表，以该表选中的目录为准。

```text
UniversalSqueaker.Framework/             # 供作者合入宿主
├─ Assemblies/                           # 游戏发现
│  ├─ UniversalSqueaker.Authoring.dll
│  ├─ UniversalSqueaker.Hosting.dll
│  └─ UniversalSqueaker.RimWorld.dll
└─ UsKernel/                             # 由 Hosting 核对并选择
   ├─ UniversalSqueaker.Core.dll
   ├─ UniversalSqueaker.Kernel.dll
   └─ UsKernelManifest.xml               # EmbeddedCarrier
```

**五个框架 DLL 来自同一次构建，清单各有用途。** `EmbeddedCarrier` 清单由所在宿主提供身份，保留宿主自己的 `About/About.xml`。[Worker 示例](voice-packs-zh.md#把框架嵌入自己的模组)展示如何补上宿主程序、声音声明与设置入口。不要把 `UsKernel/` 中的 DLL 移入 `Assemblies/`，也不要把不同批次的文件拼在一起。

## 官方管理端与声音来源

官方包保留相同的五个 DLL 和目录关系，使用含官方 `packageId` 的 `OfficialStandalone` 清单，另外包括下列文件。

| 官方包中的位置 | 作用 |
| --- | --- |
| `About/About.xml`、`LICENSE`、`version.txt` | 模组身份、许可、产品版本、构建类型、提交和源码地址。 |
| `Assemblies/UniversalSqueaker.dll` | 官方管理入口、菜单、共享设置、原版窗口，以及 VF1 最终回退表的类型、配置读写和编辑逻辑。 |
| [Defs/VF1_Ratkin_FallbackProfile.xml](../Defs/VF1_Ratkin_FallbackProfile.xml)、[Defs/VF1_Ratkin_Voices.xml](../Defs/VF1_Ratkin_Voices.xml) | 沿用 0.7 的鼠族动作映射和配套 `SoundDef`。声音定义只引用游戏本体的音频片段或目录（grain），不复制录音。 |
| `Languages/`、`Textures/` | 官方界面文案和美术资源。 |
| `UsUI/UniversalSqueaker.UI.Icespar.dll`、`Layouts/US_Settings.xml`、`Defs/US_SettingsStyles.xml`、`Icespar.Validation.json` | 提供 `--icespar-root` 构建时才带的适配器、布局、样式和验证信息。玩家另装兼容的 Icespar 才能使用侧栏。 |

**嵌入包不含官方 VF1 类型、配置、默认数据或编辑实现。** 两个包都不附带普通声音包或录音，也不自动分配声音包。游戏程序集、Harmony、Icespar 库、FerriteLib、`docs/`、Workshop 标识、调试符号和源码均不进入安装包。

- **最终回退表**由[官方管理端](../Source/UniversalSqueaker.RimWorld.Entry/OfficialProfiles.cs)按种族提供。只有实际加载了有效的 `Ratkin` 角色种族，才采用上面的默认表。它不需要分配，也不需要作者复制 XML。
- **包内备用音**由声音包的 `fallbacks` 声明，跟随该包的分配和目标。在**回退**模式下，先找常规音，再找匹配的包内备用音，最后才查种族表。
- **资源引用**只说明用哪个 `SoundDef`。`core/Pawn_Boomrat_Call` 限游戏本体，`self/Def` 限声明声音包的模组，`other.package/Def` 限指定模组；裸名如 `Pawn_Boomrat_Call` 不限提供方，仍须通过来源核验。见 [XML 简写](voice-packs-zh.md#给人类角色加一声选中回应)和[声音包示例](examples/ResourcePack/)。

## 仓库中的权威入口

同一源码目录可以供不同工程选择文件。核对编译归属时，查看项目中的 `Compile`、`Exclude` 与条件编译项。

| 要找的内容 | 入口 |
| --- | --- |
| XML 声明、C# 通知、设置请求 | [Authoring 工程](../Source/UniversalSqueaker.Authoring/UniversalSqueaker.Authoring.csproj)和[外部作者编译入口](../tools/UniversalSqueakerExternalAuthorTests/UniversalSqueakerExternalAuthorTests.csproj) |
| 宿主身份、选择内核、设置写权 | [UsHost](../Source/UniversalSqueaker.Hosting/UsHost.cs)、[UsLocatorEntry](../Source/UniversalSqueaker.Hosting/UsLocatorEntry.cs)、[KernelComposition](../Source/UniversalSqueaker.Kernel/KernelComposition.cs) |
| 游戏发现的框架 Def 和 Comp | [RimWorld 工程](../Source/UniversalSqueaker.RimWorld/UniversalSqueaker.RimWorld.csproj) |
| 决策、音频、实例会话与回执结算 | [Core 源码](../Source/UniversalSqueaker/Core/)及[独立工程](../Source/UniversalSqueaker.Core/) |
| 实例、配置、原生输出和本局结束 | [Kernel 工程](../Source/UniversalSqueaker.Kernel/UniversalSqueaker.Kernel.csproj)、[游戏适配](../Source/UniversalSqueaker/Game/)、[结束路径](../Source/UniversalSqueaker.Kernel/NativeSessionEnd.cs) |
| 官方管理和呈现 | [入口与原版窗口](../Source/UniversalSqueaker.RimWorld.Entry/)、[共享 UI](../Source/UniversalSqueaker.UI/)、[可选 Icespar 页面](../Source/UniversalSqueaker.UI.Icespar/) |
| 打包、检查与发布流程 | [构建指南](build-and-debug.md)、[本地检查](../scripts/verify-local.mjs)、[发布流程](release-runbook-zh.md) |

当前生产路径已移除 1.6、旧单体和 FerriteLib 依赖。保留的[历史输入检查](../scripts/verify-historical-inputs.ps1)用于离线回查。原生运行与验收范围见[待办](../TODO.md)。
