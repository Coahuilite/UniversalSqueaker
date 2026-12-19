# 从候选包到可用服务

US 0.8.x 研发候选的定位与预检在 **Hosting** 内部。目标只有 RimWorld 1.7 / `net10.0`。从[打包入口](../build-and-debug.md#build-the-official-mod-and-the-embedded-payload)生成配对文件，宿主在自己的 `Mod` 构造函数内调用 [`UsHost.Attach(content)`](../../Source/UniversalSqueaker.Hosting/UsHost.cs)。旧版 Bootstrap 的 PowerShell 调用不再适用。以下按源码说明排查顺序，原生覆盖见[待办](../../TODO.md)。

## 先确认装入了哪份包

| 交付目录 | 游戏发现的入口 | 清单与设置 |
| --- | --- | --- |
| `UniversalSqueaker/` | [官方管理入口](../../Source/UniversalSqueaker.RimWorld.Entry/UniversalSqueakerMod.cs)在 `Assemblies/UniversalSqueaker.dll` 中 | `OfficialStandalone`，包 ID 为 `coahuilite.universalsqueaker`。管理获权后使用 `Mod_<folder>_UniversalSqueakerMod.xml`。 |
| `UniversalSqueaker.Framework/` | 将内容并入宿主的有效加载目录，由[宿主自己的入口](../examples/EmbeddedHost.cs)调用 Hosting | `EmbeddedCarrier`，包 ID 取自宿主。载荷本身没有 About、管理入口或 UI。 |

两份交付都在根下 `Assemblies/` 放 Authoring、Hosting 和 RimWorld，在 `UsKernel/` 放 [Core](core-artifacts.md)、Kernel 和 `UsKernelManifest.xml`。五枚框架 DLL 应一一相同，清单按角色生成。不要混用两份清单或把内核移入 `Assemblies/`。若宿主使用 `LoadFolders.xml`，检查游戏实际选中的目录。

[打包器](../../scripts/pack-dev.mjs)核对 PE 架构、目标框架、程序集身份、引用、管理入口和 `KernelComposition.Attach` 的确切签名。它把产品版本、API 代际、Core、Kernel、Authoring 与 RimWorld 的 SHA-256 和 MVID 写入 Hosting 的元数据，复制后复核交付 DLL 的摘要。直接构建 Hosting 缺少这组可信值。可选 Icespar 适配器由管理入口单独校验。

## 多个宿主如何升级

按[选举与信任决议](../openspec/changes/us08-embedded-framework/decisions.md)，同一进程使用同一批次的发现程序集和它认可的 Core、Kernel 配对。升级时关闭游戏，给所有携带框架的包换成同批次的完整交付，保留各自的清单角色和实际版本需求。不要只换某个 DLL。研发包 `0312ea6` 与 `18aa5ed` 都声明 `0.8.0.0`，但五个同名 DLL 的摘要逐一不同。不能从版本号推断两套完整框架可混用。

RimWorld 1.7.5028 rev893 的 `LoadedModManager.LoadModContent` 按启用顺序逐包调用 `ModAssemblyHandler.ReloadAll`。它在默认加载上下文中执行 `Assembly.LoadFrom`，检查类型，最后才由 `CreateModClasses` 构造各个 Mod。加载异常可中断该包余下 DLL 的发现。若先装入旧 Hosting，执行的也是旧引导逻辑。新引导无法追溯修复这两个问题。

在隔离的实际宿主里验证旧调用者时，保留原来的 `Example.Worker.dll`、About 和声明，记录 DLL 摘要。若只有旧 SDK，可用[已有作者工程](../build-and-debug.md#compile-against-the-dll-the-author-receives)对旧交付编译一次，注明来源。换成新框架后不要重编调用者。分别单装、与官方端交换顺序、移除官方端重启。核对调用者摘要不变、每次启动只有一次绑定、一次落地通知只有一次响应，以及管理和私有偏好的恢复。第二个宿主应有自己的包和调用程序集身份，重复放置同一个 Worker 无法证明两位调用者各自获权。当前实测范围见[宿主记录](specification/kernel-evolution.md#嵌入宿主与通知)。

## 离线与运行是两个入口

[发现逻辑](../../Source/UniversalSqueaker.Hosting/UsKernelDiscovery.cs)和[目录读取](../../Source/UniversalSqueaker.Hosting/UsModPackageProbe.cs)均为内部实现。以下方法名供源码定位。外部作者只需接入宿主 API。

| 路径 | 身份和目录顺序 | 证据范围 |
| --- | --- | --- |
| `AddOfflinePackageRoot` | 读取 `About/About.xml`，从包内 `LoadFolders.xml` 推导。缺文件时记录 `LoadFoldersAbsent` 并使用默认顺序，跳过的条件目录记 `ConditionalLoadFolderSkipped`。 | 单个目录的布局与文件摘要，无法判断模组是否启用。 |
| `AddPackage` | 调用方提供包 ID 和已解析的目录优先级。 | 观察指定目录序，不能用于绑定。 |
| `AddBindingPackage` | [UsLocatorEntry.Bind](../../Source/UniversalSqueaker.Hosting/UsLocatorEntry.cs)遍历活动模组，使用游戏的 `PackageId` 和 `foldersToLoadDescendingOrder`。 | 以本次打包写入的可信值检查实际镜像，才可参与生产选择。 |

[XML 读取器](../../Source/UniversalSqueaker.Hosting/UsKernelManifestReader.cs)从受限字节读取，支持 BOM，禁用 DTD 和外部解析。检查优先目录里的清单是否可读。首份清单损坏时，后面的副本无法替它通过。旧单体和新管理端可能使用相同文件名，读取器检查管理类型和 Hosting 引用来区分。`LegacyMonolithIncompatible` 或 `MixedLegacyAndSplitIncompatible` 会终止选择。

## 读什么，信什么

- **需求和载荷分开检查。** 清单可带本包的版本需求，另有 `UsKernel/UsKernelRequirement.xml` 时需一致。`RequirementRejected` 与 `OfferRejected` 分别追查。即使另一个宿主能提供有效内核，也要检查当前调用者是否被接纳。
- **[选择策略](../../Source/UniversalSqueaker.Hosting/UsKernelSelector.cs)。** `DeclaredClaimPreview` 可纳入纯声明，`DigestPreview` 至少要求已验证字节。两者只做预览。生产选择要求 `StaticPreflightPassed`。相同包 ID 不能重复计数。同目标、代际和版本发生摘要冲突时，优先保留该组已核实的官方候选，否则整组排除。处理代际冲突后，依次比较兼容客户数、内核版本、已核实的官方身份和规范化包 ID。
- **发现冲突。** `Bind` 检查默认加载上下文中 Hosting、Authoring 与 RimWorld 的唯一性和实际归属，用 Hosting 封入的 MVID 与摘要核对后两者。它还按原生 `GetAllFilesForModPreserveOrder` 核对载体和已发现框架包提供的同名文件。若副本与实际装入的文件不同，`DiscoveryBuildConflict:<packageId>:<文件名>` 停止本次绑定。仅私有载荷不符时，`OfferRejected OfficialPairRejected` 淘汰该报价，合法需求仍可使用另一份可信载荷。
- **绑定。** `IsBindingAuthorized` 始终为 `false`，选择结果只提供候选。核实 Harmony 可用后，引导从已检查的字节加载 Core 与 Kernel，复核模块身份和返回服务。进程槽一旦占用，失败也不会改绑第二名。

## 从宿主读回状态

1. 查看 `UsHostBinding.IsAccepted` 与 `Failure`。`HostNotDiscovered` 先查调用程序集是否属于传入的活动包。`HostNotAdmitted` 先查需求、调用归属和宿主实例。`KernelBindingFailed` 再查候选、冲突和实际依赖。
2. 查看 `CarrierPackageId`、`IsReady` 与 `IsManaged`。提供字节、服务就绪和设置管理分别判定。`AttachCompleted` 只表示装配步骤结束。
3. [Kernel 的 StartSettings](../../Source/UniversalSqueaker.Kernel/KernelComposition.cs)根据核实的宿主和管理资格定位配置。官方管理可用时，嵌入宿主应让出管理入口，保留自己的偏好。官方管理缺席或配置无法安全采用时，检查获准宿主各自的 `Mod_<folder>_UniversalSqueaker.xml` 及文件冲突。重新单装并重启后应读回原本地偏好。旧 `Mod_<folder>_SqueakerMod.xml` 留在原处。
4. 用 `CanWriteSettings`、`SavePending`、`PhysicalSaveCount`、`PublicationPending` 和 `SaveFailure` 区分写入权、落盘和发布。再从实际动作核对运行时采用和输出。单装、两种同装顺序及回到单装的检查见[游戏调试](../build-and-debug.md#focused-game-verification)。
