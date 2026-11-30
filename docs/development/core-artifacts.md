# 纯托管 Core 与私有无头 SDK 构建入口（RA-CORE）

两个入口编译同一份生产 Core，在 `net472` 和 `net10.0` 分别生成选举用 Core 与私用 Headless SDK。四个 Release 输出均已构建，PE 引用表只含 BCL；它们不互相引用，也未进入默认游戏包。作者可据此编译无头逻辑，发行用同目标字节尚未冻结。

## 两个入口

| 项目 | CLR 简单名 | 目标选择 | Release 输出槽 | 允许依赖 |
| :--- | :--- | :--- | :--- | :--- |
| `Source/UniversalSqueaker.Core/UniversalSqueaker.Core.csproj` | `UniversalSqueaker.Core` | 空 `UsRimWorldTarget` → `net472`；`RimWorld17` → `net10.0` | `dist/build/core/Release/`、`dist/build/core/Release/RimWorld17/` | 仅 BCL |
| `Source/UniversalSqueaker.Headless.V06/UniversalSqueaker.Headless.V06.csproj` | `UniversalSqueaker.Headless.V06` | 同上 | `dist/build/headless-v06/Release/`、`…/Release/RimWorld17/` | 仅 BCL |

两者共用一份导入 `Source/UniversalSqueaker.Core/PureBclArtifact.props`（目标选择、`0.6.0`／`0.6.0.0` 身份轴、
分槽输出、Core 树链接项）；程序集名各自固定写在自己的 csproj 里，不开放改名开关。

```powershell
dotnet build Source/UniversalSqueaker.Core/UniversalSqueaker.Core.csproj -c Release
dotnet build Source/UniversalSqueaker.Core/UniversalSqueaker.Core.csproj -c Release -p:UsRimWorldTarget=RimWorld17
dotnet build Source/UniversalSqueaker.Headless.V06/UniversalSqueaker.Headless.V06.csproj -c Release
dotnet build Source/UniversalSqueaker.Headless.V06/UniversalSqueaker.Headless.V06.csproj -c Release -p:UsRimWorldTarget=RimWorld17
```

一次一个明确目标，与主项目同一开关：不传属性时默认 `net472`（保持仓库原有默认形态），`RimWorld17` 走自己的
`obj/RimWorld17/` 还原图与独立输出目录（`AppendTargetFrameworkToOutputPath=false`，靠目录分槽）。版本轴取自
唯一 owner `Directory.Build.props`（`UsVersion=0.6.0` → `AssemblyVersion`／`FileVersion=0.6.0.0`）；Release 不产生
调试符号，两入口都不嵌资源、`IsPackable=false`、不注入 `AssemblyMetadata` 收据。

## 单一来源

编译集是 `Source/UniversalSqueaker/Core/**/*.cs` 的**全集**，以 `Link="Core/<相对目录>/<文件名>"` 原位链接，
与 neutral harness `tools/UniversalSqueakerRefactorCoreTests`（Gate 32）读取的是同一棵树、同一形状。既有 harness 仍直接编译原 Core 全集，不要求作者先安装 FL 或引用新 DLL。

## 两个身份的界

`UniversalSqueaker.Core.dll` 由选举出的内核拥有并住在 `<target>/UsKernel/`；`UniversalSqueaker.Headless.V06.dll`
归作者自己，不参与选举、不与任何模组共享对象。两枚编自同一份源，类型全名相同而 CLR 身份不同，界即落在这里：

1. **两 DLL 互不引用，也不跨作者边界传对象。** 同一消费者只能引用其中一枚：同时引用两枚会直接得到 `CS0433`
   同名类型歧义。
2. **不得与选举 Core 抢身份。** RW1.7 的 CoreCLR 绑定器对已绑定的同名程序集比较 MVID，同名异 MVID 的第二枚以
   `FileLoadException` 出局——Headless 换名正是为此，不是风格偏好。
3. **两枚都不得落进任何 `<load-folder>/Assemblies/`。** 游戏只自动装载该目录并据此建立类型宇宙；`UsKernel/` 与
   私用件留在其外，才能既被显式加载又不进入 `GenTypes` 的重名歧义面。本入口的输出槽本身不在包路径内，`IsPackable`
   为 false，封包入口也不认识这两枚产物。

跨模组词汇仍是 `Contracts.V06` 的中立 DTO：私用逻辑不把 `FallbackProfile`、`AudioDomain` 这类 Core 类型递出模组边界。

## 私用场景：作者自己的 VF1 后备表维修

一个已有真实 Core API 需求的形状：作者要在**没有安装独立版 US、也不依赖选举内核**的情况下，为自己包内的种族
离线合并玩家 VF1 增量——空串是玩家的显式删除标记、缺键继续继承源表、非内置键根本不进内置表。这套语义归 Core
持有，作者另写一份就是第二个 owner，Core 改判即分叉。

```csharp
using System;
using System.Collections.Generic;
using UniversalSqueaker.Kernel;   // 生产 Core 的命名空间；两入口共用同一套类型名

// 作者包内私有：只处理纯字符串事实，不带 Thing／Pawn／Def，也不带 Verse。
internal static class TerraFallbackRepair
{
    internal static string? ResolveAfterRepair(
        string raceDefName,
        int sourceVersion,
        IReadOnlyDictionary<string, string> sourceKeys,
        IReadOnlyDictionary<string, string> playerDelta,
        string actionKey)
    {
        if (!RaceKey.IsValid(raceDefName) || !BuiltInActionKeys.Contains(actionKey))
        {
            return null;
        }

        // 两个构造函数自己校验键清单与取值（非内置键、空源值一律抛 ArgumentException）：校验 owner 在 Core。
        FallbackProfile source = new FallbackProfile(new RaceKey(raceDefName), sourceVersion, sourceKeys);
        FallbackDelta delta = new FallbackDelta(playerDelta);

        // VF1 判定：增量里的空串删除源键，其余 present 键覆盖或新增。
        FallbackProfile merged = FallbackProfileOperations.Merge(source, delta);

        return merged.TryGetSoundKey(actionKey, out string? soundKey) ? soundKey : null;
    }
}
```

同一枚产物里可继续用其它纯 Core API（例如 `Modulation.ComposeModulation` 的 mood 显式优先→age 继承→恒等，
或 `BuiltInActionKeys.All` 的封闭键序）。判据始终是「该逻辑在 `Source/UniversalSqueaker/Core/**` 里，且只带 BCL
类型」。本地开发可引用此身份。作者要随模组分发时，只转发同游戏目标的官方冻结件，或者把源码内化为自己命名空间与程序集内的私有实现；不要把各自重编的不同字节都命名为 `UniversalSqueaker.Headless.V06` 分发。

## 接入游戏前

Core 和 Headless 的构建输出、[Bootstrap](bootstrap-preflight.md) 一致使用独立的 `dist/build/<slot>/Release/[RimWorld17/]`。现行主包仍是旧单体；不会从这些开发槽自动复制 DLL。按目标冻结、包内允许的程序集依赖和原生首次绑定应在接入正式封包时验收。
