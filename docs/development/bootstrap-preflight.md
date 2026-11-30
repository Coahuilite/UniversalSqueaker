# 先识别包，再决定能否使用它

Bootstrap 的开发入口读取真实模组目录，不执行被检查的 DLL。把一份旧版 US 目录交给它，应得到 `LegacyMonolithIncompatible`，不是“没有装 US”。独立的 1.6 包和带 UTF-8 BOM 的 1.7 r4 包都已从盘面读到正确的 `coahuilite.universalsqueaker`，结果均为旧单体、无候选、无绑定。两个目标的 Release 构建均通过。

```csharp
var discovery = UsKernelDiscovery.ForTarget(UsRuntimeTarget.RimWorld17);
var observed = discovery.AddPackageRoot(packageRoot);
var production = discovery.Select(UsSelectionPolicy.Production);
```

`observed.Classification` 区分无载体、旧单体、混装、坏载体和可进一步检查的载体。`production.Status` 是本次选择的结论。只有正式静态预检通过的报价才可能获生产准入；目前还没有能签发该证据的 PE 检查器，因此完整分体包也不能从这一步取得加载权。旧单体或混装会直接返回对应的不兼容原因。

## 读什么，信什么

- **实际目录。** 离线用 `AddPackageRoot`。游戏定位器应调用 `AddPackage(root, foldersInPriorityOrder, packageId)`，传游戏已经求出的有序目录和身份；离线分析不能代替游戏对条件目录的判定。目标由宿主明确指定。About、LoadFolders 和载体清单共用按原始字节读 XML 的入口；接受 BOM、禁止 DTD 和外部解析。
- **真实需求。** 客户的需求独立于它是否附带可用载体，使用 `AddRequirement` 登记；无效或互相矛盾的需求不能靠重复声明变有效。当前的清单词表尚未作为作者发行合同。
- **证据等级。** `DigestPreview` 只排名已从盘面读取、且两份载荷摘要均与声明相符的报价；`DeclaredClaimPreview` 可显示纯声明的假设排名。两者均为只读预览，`IsBindingAuthorized` 为 false。外部调用者不能自行签发“已验字节”。只有正式包 ID、实际 standalone 布局和已核实的盘面证据同时成立，才享有官方独立版身份。
- **选择顺序。** 同一包不能靠多次出现抬高排序；身份、载体类型、协议或摘要矛盾时，拒绝冲突报价。同一目标／纪元／内核版本发生摘要冲突，只采用该精确组中经核实的官方摘要，否则整组出局。跨纪元按兼容集合裁剪后，依次比较真实兼容客户数、内核版本、经核实的独立版身份，最后按规范化包 ID 的序数顺序打破平局。

## 构建和下一位消费者

```text
dotnet build Source/UniversalSqueaker.Bootstrap/UniversalSqueaker.Bootstrap.csproj -c Release
dotnet build Source/UniversalSqueaker.Bootstrap/UniversalSqueaker.Bootstrap.csproj -c Release -p:UsRimWorldTarget=RimWorld17
```

输出在 `dist/build/bootstrap/Release/` 及其 `RimWorld17/` 子目录，不进入默认模组包。下一步先用真实的分体外壳和作者样本对齐清单，再核对 PE 架构、框架、程序集身份、允许引用以及目标纪元的精确 `Kernel.Attach` 签名。之后才接游戏原生定位器、单次绑定与失败回退，最后按游戏目标冻结 Bootstrap／Contracts 字节。完整进度见[变更任务](../openspec/changes/us06-unified-subject-and-embedded/tasks.md)。
