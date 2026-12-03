# 先识别包，再决定能否使用它

Bootstrap 的开发入口读取真实模组目录，不执行被检查的 DLL。把一份旧版 US 目录交给它，应得到
`LegacyMonolithIncompatible`，不是「没有装 US」。独立的 1.6 包和带 UTF-8 BOM 的 1.7 r4 包都已从盘面读到正确的
`coahuilite.universalsqueaker`，结果均为旧单体、无候选、无绑定。两个目标的 Release 构建均通过。

## 真实用法

离线诊断直接在 pwsh 7 里加载 `net10.0` 那枚程序集调用公开入口，不需要任何工程或宿主：

```powershell
Add-Type -Path dist/build/bootstrap/Release/RimWorld17/UniversalSqueaker.Bootstrap.dll
$discovery = [UniversalSqueaker.Bootstrap.UsKernelDiscovery]::ForTarget(
    [UniversalSqueaker.Bootstrap.UsRuntimeTarget]::RimWorld17)
$observed = $discovery.AddOfflinePackageRoot($packageRoot)
$production = $discovery.Select([UniversalSqueaker.Bootstrap.UsSelectionPolicy]::Production)
$observed.PackageId; $observed.Classification; $observed.Notes
$production.Status; $production.IsBindingAuthorized; $production.Describe()
```

游戏内定位器的形状是同一个类的另一个入口：

```csharp
var observed = discovery.AddPackage(mod.RootDir, mod.foldersToLoadDescendingOrder, mod.PackageId);
```

`observed.Classification` 区分无载体、旧单体、混装、坏载体和可进一步检查的载体。`production.Status` 是本次选择的
结论。只有正式静态预检通过的报价才可能获生产准入；目前还没有能签发该证据的 PE 检查器，因此完整分体包也不能从
这一步取得加载权。旧单体或混装会直接返回对应的不兼容原因。

## 离线与运行是两个入口

| 调用 | 目录序从哪来 | 包身份从哪来 | 会记录的离线缺件 | 能否成为准入凭据 |
| :--- | :--- | :--- | :--- | :--- |
| `AddOfflinePackageRoot(root)`／`UsModPackageProbe.ProbeOfflinePackageRoot` | 本装配按包自己的 `LoadFolders.xml` 推导 | 读 `About/About.xml` | `ConditionalLoadFolderSkipped`、`LoadFoldersAbsent` | **否**，只是对一个目录的版面观察 |
| `AddPackageRoot(root)`／`ProbePackageRoot(root, options)` | 同上 | 同上 | 同上 | 否。保留为原委托，行为与记录与新名完全相同，只为已写好的诊断调用兼容 |
| `AddPackage(root, foldersInPriorityOrder, packageId)` | 游戏已经求出的有序目录 | 游戏自己的 `PackageId` | 不读 `LoadFolders.xml`，因此不产生上两行那两条记录 | 运行时的形状 |

两条离线入口记录缺件，而不是把它抹平：条件目录依赖当前启用包集（1.6 `Verse/LoadFolder.cs:17-32` 读
`ModLister`），本装配没有游戏引用，所以跳过该槽并报码。因此离线结果只是报告事实，不改变任何准入判断。目标由宿主
明确指定。About、LoadFolders 和载体清单共用按原始字节读 XML 的入口；接受 BOM、禁止 DTD 和外部解析。

## 读什么，信什么

- **真实需求。** 客户的需求独立于它是否附带可用载体，使用 `AddRequirement` 登记；无效或互相矛盾的需求不能靠重复
  声明变有效。当前的清单词表尚未作为作者发行合同。
- **证据等级。** `DigestPreview` 只排名已从盘面读取、且两份载荷摘要均与声明相符的报价；`DeclaredClaimPreview`
  可显示纯声明的假设排名。两者均为只读预览，`IsBindingAuthorized` 为 false。外部调用者不能自行签发「已验字节」。
  只有正式包 ID、实际 standalone 布局和已核实的盘面证据同时成立，才享有官方独立版身份。
- **选择顺序。** 同一包不能靠多次出现抬高排序；身份、载体类型、协议或摘要矛盾时，拒绝冲突报价。同一目标／纪元／
  内核版本发生摘要冲突，只采用该精确组中经核实的官方摘要，否则整组出局。跨纪元按兼容集合裁剪后，依次比较真实兼容
  客户数、内核版本、经核实的独立版身份，最后按规范化包 ID 的序数顺序打破平局。

## PE 实物之前的 fail-closed 界

这一层只返回只读事实，没有任何布尔可以被调用方注入成「可生产绑定」：

- `UsBootstrapLayer.GrantsLoadOrBinding` 是编译期常量 `false`，`UsSelectionResult.IsBindingAuthorized` 只能等于它。
- `UsKernelOffer` 构造函数私有；唯一的公开工厂 `TryCreateDeclared` 不收摘要参数，成功即恒为 `DeclaredOnly` ＋
  `Declared` 来源。通往 `BytesVerified` 的只有同装配 internal 的 `TryCreateFromDisk`，只能由 `UsModPackageProbe`
  用自己的一次受限读铸造。
- `UsSelectionPolicy` 构造函数私有，只有 `Production`／`DigestPreview`／`DeclaredClaimPreview` 三档；`Production`
  要求 `StaticPreflightPassed`，而本装配没有任何路径铸造它，所以今天的真实分体包也必然得到 `NoValidCarrier`。
- 未来的 PE 门接的是只读入口返回的事实（简单名、`AssemblyVersion`、MVID、`AssemblyRef` 表、`TargetFramework`
  属性），不是第三方递进来的「已通过」布尔；具体接口随首个真实载体接上。

## 符号

两个目标的 Release 在 `dist/build/bootstrap/Release/[RimWorld17/]` 同时产出 `UniversalSqueaker.Bootstrap.dll`
与同名 portable PDB，构建机绝对源码路径已净化为固定前缀（见 `UniversalSqueaker.Bootstrap.csproj` 的 Release 段）。
`*.pdb` 被忽略、`dist/` 不被跟踪、封包入口按显式文件名取载荷并跳过 `*.pdb`，公开 CI 的上传范围仍是那两份核过的
JSON：模组包与公开 release 收到的只有 DLL，DLL 里的调试目录项因此指向一枚不分发的文件。程序集身份（简单名、
`1.0.0.0`、`AssemblyInformationalVersion`、引用表）与无符号形态一致，仍不声称按目标冻结字节。

## 构建和下一位消费者

```text
dotnet build Source/UniversalSqueaker.Bootstrap/UniversalSqueaker.Bootstrap.csproj -c Release
dotnet build Source/UniversalSqueaker.Bootstrap/UniversalSqueaker.Bootstrap.csproj -c Release -p:UsRimWorldTarget=RimWorld17
```

输出不进入默认模组包。下一步先用真实的分体外壳和作者样本对齐清单，再核对 PE 架构、框架、程序集身份、允许引用以及
目标纪元的精确 `Kernel.Attach` 签名。之后才接游戏原生定位器、单次绑定与失败回退，最后按游戏目标冻结 Bootstrap／
Contracts 字节。完整进度见[变更任务](../openspec/changes/us06-unified-subject-and-embedded/tasks.md)。
