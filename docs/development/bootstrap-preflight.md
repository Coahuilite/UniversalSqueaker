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

公开观察入口 `AddPackage` 仍接受游戏已解析的目录顺序及身份；它和离线调用一样不签发加载权。
`observed.Classification` 区分无载体、旧单体、混装、坏载体和可进一步检查的载体。仅内部
`UsLocatorEntry.AttachStandalone` 使用真实活动模组目录执行认证，再消费兼容选择。旧单体或混装会返回对应的不兼容原因。

## 离线与运行是两个入口

| 调用 | 目录序从哪来 | 包身份从哪来 | 会记录的离线缺件 | 能否成为准入凭据 |
| :--- | :--- | :--- | :--- | :--- |
| `AddOfflinePackageRoot(root)`／`UsModPackageProbe.ProbeOfflinePackageRoot` | 本装配按包自己的 `LoadFolders.xml` 推导 | 读 `About/About.xml` | `ConditionalLoadFolderSkipped`、`LoadFoldersAbsent` | **否**，只是对一个目录的版面观察 |
| `AddPackageRoot(root)`／`ProbePackageRoot(root, options)` | 同上 | 同上 | 同上 | 否。保留为原委托，行为与记录与新名完全相同，只为已写好的诊断调用兼容 |
| `AddPackage(root, foldersInPriorityOrder, packageId)` | 调用方传入的已解析顺序 | 调用方传入包 ID | 不读 `LoadFolders.xml`，因此不产生上两行那两条记录 | 否，公开观察形状 |
| 内部 `AddBindingPackage` | 真实活动模组已求出的顺序 | 游戏自己的 `PackageId` | 同上 | 仅固定可信配对可认证 |

两条离线入口记录缺件，而不是把它抹平：条件目录依赖当前启用包集（1.6 `Verse/LoadFolder.cs:17-32` 读
`ModLister`），离线调用没有真实启用包集，所以跳过该槽并报码。因此离线结果只是报告事实，不改变任何准入判断。目标由宿主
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

## 实物静态预检与运行期绑定

公开选择层只返回事实，没有任何布尔可以被调用方注入成「可生产绑定」：

- `UsBootstrapLayer.GrantsLoadOrBinding` 是编译期常量 `false`，`UsSelectionResult.IsBindingAuthorized` 只能等于它。
- `UsKernelOffer` 构造函数私有；公开工厂 `TryCreateDeclared` 不收摘要参数，成功即恒为 `DeclaredOnly` ＋
  `Declared` 来源。通往 `BytesVerified` 的只有同装配 internal 的 `TryCreateFromDisk`，由 `UsModPackageProbe`
  用自己的一次受限读取建立。
- `UsSelectionPolicy` 构造函数私有，只有 `Production`／`DigestPreview`／`DeclaredClaimPreview` 三档；`Production`
  要求 `StaticPreflightPassed`；公开观察没有提升该证据的路径。
- `scripts/pack-dev.mjs` 的无 FL 路径对待打包实物读取 PE 架构、简单名、版本、MVID、引用表、目标框架及确切
  `Attach` MethodDef，再把官方发布号和两份载荷摘要及 Contracts 身份嵌进 Bootstrap。
- 内部绑定入口只提升与这一固定可信名单完全相同的两份完整镜像；镜像就是随后交给 CLR 的字节。
  单一进程槽保一次调用，Attach 检查实际 Core 与 Contracts 对象；绑定失败不会重选另一内核。
  Native audio 和配置发布准备完成后才开放服务。未带名单的直接构建保持拒绝。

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

以上直接构建用于离线观察；要生成可信配对，请按[构建指南](../build-and-debug.md)使用无 FL 分体封包入口。
真实两版绑定、Pawn 输出及关闭保存需在匹配的游戏宿主验收；这一独立候选不签发多载体混装、完整 UI 或正式发布证据。
