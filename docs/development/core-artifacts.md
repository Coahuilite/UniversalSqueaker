# 纯托管 Core 构建入口（RA-CORE）

本入口把选举用的生产 Core 编成一枚独立纯托管程序集：`net472` 与 `net10.0` 各出一份 `0.6.0.0` Release，编译输入
只有 BCL，不引用任何其它产物，也不进入默认游戏包。发行用同目标字节尚未冻结。

面向作者的私用无头身份不属于本树，也没有可交付程序集；本文件只列选举 Core 一枚入口。今天可运行的作者路径是主 US
产物加[随库示例](../examples/0.6/DeclaredNotification.cs)（`tools/UniversalSqueakerExternalAuthorTests`），以及
直接编译 Core 全集的中立 harness。

## 入口

| 项目 | CLR 简单名 | 目标选择 | Release 输出槽 | 允许依赖 |
| :--- | :--- | :--- | :--- | :--- |
| `Source/UniversalSqueaker.Core/UniversalSqueaker.Core.csproj` | `UniversalSqueaker.Core` | 空 `UsRimWorldTarget` → `net472`；`RimWorld17` → `net10.0` | `dist/build/core/Release/`、`dist/build/core/Release/RimWorld17/` | 仅 BCL |

```powershell
dotnet build Source/UniversalSqueaker.Core/UniversalSqueaker.Core.csproj -c Release
dotnet build Source/UniversalSqueaker.Core/UniversalSqueaker.Core.csproj -c Release -p:UsRimWorldTarget=RimWorld17
```

一次一个明确目标，与主项目同一开关：不传属性时默认 `net472`（保持仓库原有默认形态），`RimWorld17` 走自己的
`obj/RimWorld17/` 还原图与独立输出目录（`AppendTargetFrameworkToOutputPath=false`，靠目录分槽）。版本轴取自唯一
owner `Directory.Build.props`（`UsVersion=0.6.0` → `AssemblyVersion`／`FileVersion=0.6.0.0`）；程序集名写死在
csproj，不开放改名开关。项目不嵌资源、`IsPackable=false`、不注入 `AssemblyMetadata` 收据。

## 单一来源

编译集是 `Source/UniversalSqueaker/Core/**/*.cs` 的**全集**，以 `Link="Core/<相对目录>/<文件名>"` 原位链接，
与 neutral harness `tools/UniversalSqueakerRefactorCoreTests`（Gate 32）读取的是同一棵树、同一形状。既有 harness
仍直接编译原 Core 全集，不要求作者先安装 FL 或引用新 DLL。Core 树增删文件由该 glob 自动跟随，因此这枚产物始终是
当时源形状的一次读数：集成后要用同两条命令重编再核身份，不能沿用别处的字节。

## 符号与源码路径

Release 段在 `Source/UniversalSqueaker.Core/PureBclArtifact.props` 里设定 `DebugType=portable` ＋
`Deterministic` ＋ `DeterministicSourcePaths` ＋ 一条 `PathMap` 兜底：同槽产出一枚 portable PDB，而构建机的绝对
源码路径不出现在任何产出物中——PDB 内的文档名、DLL 调试目录里的 CodeView PDB 路径、PDB 内的 SourceLink 条目都
落在固定前缀 `/_/` 下。

程序集身份不受影响：简单名、`0.6.0.0`、`AssemblyInformationalVersion` 与两目标的引用表（`mscorlib`／
`System.Core`／`System`／`System.Xml` 与 `System.Runtime`／`System.Collections`／`System.Linq`／
`System.Xml.ReaderWriter`／`System.Memory`）保持原样；DLL 多出 CodeView ＋ PDB 校验目录项，MVID 随编译输入变化，
本入口仍不声称冻结字节或固定 MVID。

PDB 只作工程符号：`*.pdb` 被忽略、`dist/` 不被跟踪、封包入口按显式文件名复制每目标一枚载荷 DLL 并在内容遍历时跳过
`*.pdb`（包内文件集合还要求逐项精确），公开 CI 的上传范围仍是那两份核过的 JSON。所以模组包与公开 release 收到的
只有 DLL，符号留存另有受控决定。

## 一枚产物的三条界

`UniversalSqueaker.Core.dll` 由选举出的内核拥有，将来住在 `<target>/UsKernel/`：

1. **不得落进任何 `<load-folder>/Assemblies/`。** 游戏只自动装载该目录并据此建立类型宇宙；`UsKernel/` 留在其外，
   才能既被显式加载又不进入 `GenTypes` 的重名歧义面。本入口的输出槽本身不在包路径内，`IsPackable` 为 false，封包
   入口不认识这枚产物。
2. **不得与已绑定的同名产物抢身份。** RW1.7 的 CoreCLR 绑定器对已绑定的同名程序集比较 MVID，同名异 MVID 的第二枚
   以 `FileLoadException` 出局。任何要进同一进程的第二枚纯托管件都必须自带不同的 CLR 名——这是独立作者产物的前置
   事实，不是风格偏好。
3. **不跨模组边界递 Core 类型。** 跨模组词汇仍是 `Contracts.V06` 的中立 DTO。

## 私用场景的语义归属

一个已有真实 Core API 需求的形状：作者要在**没有安装独立版 US、也不依赖选举内核**的情况下，为自己包内的种族离线
合并玩家 VF1 增量——空串是玩家的显式删除标记、缺键继续继承源表、非内置键根本不进内置表。这套判定归 Core 持有：
作者另写一份就是第二个 owner，Core 改判即分叉。可判据的形态是「该逻辑在 `Source/UniversalSqueaker/Core/**` 里，
且只带 BCL 类型」（例如 `Modulation.ComposeModulation` 的 mood 显式优先→age 继承→恒等，或 `BuiltInActionKeys.All`
的封闭键序）。这些判定由现有 harness（`tools/UniversalSqueakerKernelTests`、
`tools/UniversalSqueakerRefactorCoreTests`）在原 Core 全集上直接运行。

本树不提供该场景的私用编译载体。真要独立交付一枚作者产物时，先有真实查询调用方，再定门面（自己的只读值、快照与
查询），按真实需要才引入 builder 或宿主回调；随模组分发时只转发同游戏目标的官方冻结件，或把源码内化为作者自己
命名空间与程序集内的私有实现。

## 接入游戏前

Core 的输出与 [Bootstrap](bootstrap-preflight.md) 一致使用独立的 `dist/build/<slot>/Release/[RimWorld17/]`。现行
主包仍是旧单体；不会从这些开发槽自动复制 DLL。按目标冻结、包内允许的程序集依赖和原生首次绑定应在接入正式封包时
验收。
