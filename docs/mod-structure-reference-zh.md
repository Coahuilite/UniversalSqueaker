# Universal Squeaker 仓库与安装包结构

0.7 拆分版面向 RimWorld **1.6 / 1.7**，packageId **`coahuilite.universalsqueaker`**，许可 **MPL-2.0**。[Directory.Build.props](../Directory.Build.props) 定义产品版本与作者代际，`About/About.xml` 同步产品版本。

## 仓库中的权威入口

```text
UniversalSqueaker/
├─ About/About.xml
├─ LoadFolders.xml
├─ 1.6/
│  ├─ Assemblies/                 # 本地构建态，不是打包的载荷来源
│  ├─ Defs/                       # Ratkin 最终回退表 + Core 素材引用
│  ├─ Patches/
│  └─ Languages/
├─ Source/UniversalSqueaker/
│  ├─ Core/                       # 完整中立定义/配置/选音/决策/会话
│  ├─ Game/                       # 原生事实/输出接入/生命周期
│  └─ Catalog/ Runtime/ Models/ Settings/ Fallback/ UI/ ...
├─ tools/                        # Kernel、迁移、日志、UI 与 Host 等测试
├─ scripts/                      # 构建、载体选择、打包、验证、隐私
├─ .github/workflows/
├─ docs/README.md
└─ LICENSE
```

旧Kernel/Pure源码已迁入完整Core或实际adapter，不保第二条计划链。

拆分包要求 [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) 先加载。如果也装了 FerriteLib，游戏会将它排在 US 之前。原版音频由最终回退表引用，US 不附带录音。声音包迁移见[作者指南](voice-packs-zh.md)。

## 安装包由脚本构造

不传 FL 参数时，[pack-dev](../scripts/pack-dev.mjs) 在新目录生成拆分包。默认只有 1.6；显式提供 1.7 引用时，另建同样结构的 1.7 目录。

```text
UniversalSqueaker/
├─ About/About.xml
├─ LoadFolders.xml
├─ LICENSE
├─ version.txt
└─ 1.6/
   ├─ Assemblies/                 # 由游戏发现
   │  ├─ 00_UniversalSqueaker.Bootstrap.dll
   │  ├─ 01_UniversalSqueaker.Contracts.V07.dll
   │  └─ UniversalSqueaker.Standalone.dll
   ├─ UsKernel/                   # 由引导程序验证并加载
   │  ├─ UniversalSqueaker.Core.dll
   │  ├─ UniversalSqueaker.Kernel.dll
   │  └─ UsKernelManifest.xml
   └─ Defs/、Languages/ 等当前内容
```

- `About` 只复制 `About.xml`，不复制 Workshop 标识文件。
- `version.txt` 记录产品版本、构建类型、提交和源码地址。目标、代际、兼容范围及内核配对信息在 `UsKernelManifest.xml`。
- `*.pdb`、`*.gitkeep`、`PublishedFileId.txt`、`codemap.md`、`Extras/`、`1.6/Sounds/`、`0Harmony.dll` 和第二份 FerriteLib 载荷不应进入包。
- 单体工程另用 `stage-package`，它检查的是 `UniversalSqueaker.dll` 和配套 FL，不能用来验收拆分包。两条路径都不复制 `docs/` 或根 README。

更多操作见 [构建指南](build-and-debug.md) 与 [发布流程](release-runbook-zh.md)。
