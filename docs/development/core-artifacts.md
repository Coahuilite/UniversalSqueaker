# 纯托管 Core 构建入口（RA-CORE）

US 0.8.x 研发候选只面向 RimWorld 1.7 / `net10.0`。Core 维护者可以独立编译领域逻辑。需要可供游戏加载的开发候选时，走[统一打包入口](../build-and-debug.md#build-the-official-mod-and-the-embedded-payload)。模组作者从[交付的 Authoring 与 Hosting](../build-and-debug.md#compile-against-the-dll-the-author-receives)接入。

## 入口

在仓库根目录用 .NET 10 SDK 执行以下命令。此项目只用 BCL，无需游戏目录、Harmony 或 UI SDK。

```powershell
dotnet build Source/UniversalSqueaker.Core/UniversalSqueaker.Core.csproj -c Release -p:UsRimWorldTarget=RimWorld17
```

[工程](../../Source/UniversalSqueaker.Core/UniversalSqueaker.Core.csproj)指定简单名 `UniversalSqueaker.Core`，将内部成员开放给 Kernel。[构建属性](../../Source/UniversalSqueaker.Core/PureBclArtifact.props)将 Release 输出放入 `dist/build/core/Release/RimWorld17/`，其中包含 `UniversalSqueaker.Core.dll` 与同名 portable PDB。显式传入 `RimWorld17` 与打包器一致，也让工程在导入 SDK 前选用 `obj/RimWorld17/`。

[仓库属性](../../Directory.Build.props)中的 `UsVersion` 决定 Core 的 `Version`、`VersionPrefix` 与四段程序集和文件版本。`UsApiEpoch` 单独决定 Authoring 的程序集代际。Hosting 的版本另按定位协议管理。核对载荷时应按各自身份读取。

## 单一来源

Core 使用 `Link` 原位编译 `Source/UniversalSqueaker/Core/**/*.cs` 全集。该树不引入游戏对象、平台替身、模组专属种子或全局可变状态。响应规则、音频选择和回执结算在这里维护。原生输出由适配器执行，回执交回发起会话。

[Gate 32](../../tools/UniversalSqueakerRefactorCoreTests/UniversalSqueakerRefactorCoreTests.csproj)直接编译同一源码树，在 `net8.0` 上离线运行。它能检查领域决策，无法证明本次 `net10.0` 文件身份、游戏绑定或实际发声。改动后按[受影响检查](../build-and-debug.md#select-the-checks-affected-by-a-local-change)选择工具，核对交付时重新打包。

## 符号与源码路径

Release 启用 `Deterministic`、`DeterministicSourcePaths` 和 `PathMap`，仓库路径映射以 `/_/UniversalSqueaker/` 兜底。PDB 用于本地调试，打包器只从该输出槽取 DLL。保留符号时要匹配对应构建。相同版本号无法保证 MVID 或文件摘要相同。

## 一枚产物的三条界

1. **加载位置。** [打包器](../../scripts/pack-dev.mjs)把同一份 Core 和 Kernel 放进官方包与嵌入载荷各自根下的 `UsKernel/`，并生成各自的清单。保留这个目录层级，避免将内核放入自动发现的 `Assemblies/`。
2. **程序集身份。** Hosting 记录本次配对的摘要和 MVID。[绑定入口](bootstrap-preflight.md)会拒绝进程中预先加载的同名 Core 或 Kernel。不要在已有候选中单换 DLL，也不要让独立模组预加载另一份 Core。
3. **跨模组调用。** 声音包使用 XML，通知与设置覆盖示例引用 Authoring，承载框架时另用 Hosting。Core 的内部类型留给内核。当前构建没有单独分发的 Core SDK。

## 私用场景的语义归属

例如，离线合并 VF1 增量需要区分显式删除、缺键继承和非内置键过滤。维护这类需求时先定位实际调用方和现有领域判定，避免复制一套容易分叉的规则。单独构建成功不能据此推定已有受支持的私用查询接口。
