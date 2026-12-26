# Universal Squeaker 嵌入宿主指南

**本文对应未发布的 Framework 0.8.4 开发候选。** 适用于 RimWorld 1.7、.NET 10 和 Bootstrap 协议 1。独立宿主随自己的 Mod 分发引导器和候选镜像，自己管理设置。玩家无需另装官方 Universal Squeaker。游戏仍需加载 Harmony。

## 从交付包编译

解压 `UniversalSqueaker.Framework.zip`，保留 `SDK/` 与 `1.7/` 平级。将下列项目项合入宿主的 `net10.0`、x64 工程，`UsPayload` 指向解压后的 `UniversalSqueaker.Framework` 目录。宿主自己的入口和 SDK 源码要编进同一个程序集。将 SDK 放在工程默认编译目录之外，避免重复包含。

```xml
<ItemGroup>
  <Reference Include="UniversalSqueaker.Bootstrap"
             HintPath="$(UsPayload)/1.7/Assemblies/UniversalSqueaker.Bootstrap.dll"
             Private="false" />
  <Compile Include="$(UsPayload)/SDK/*.cs" Link="SDK/%(Filename)%(Extension)" />
</ItemGroup>
```

引用同一游戏版本的 `Assembly-CSharp.dll`、`RimWorld.dll`、`UnityStubs.dll` 和 `Waylith.dll`。Worker 示例还引用 Harmony 2.4.2。SDK 包含 `UsConfigFormat.cs` 和 `UsAtomicConfigFile.cs`，请整组使用。宿主只静态引用 Bootstrap，程序集版本为 `1.0.0.0`。不要引用私有 Framework、官方管理端或另建共享 SDK DLL。

下文的 `docs/examples/` 路径相对于 US 源码仓库。示例代码独立于交付包。在仓库根目录，Gate 37 使用以下命令编译已有的 Worker、C# 通知和设置覆盖示例。将 `$payload` 指向上述解压目录，`$rw17` 指向游戏引用目录。作者自己的项目只需要交付包和游戏依赖。

```powershell
$bootstrap = (Resolve-Path -LiteralPath "$payload/1.7/Assemblies/UniversalSqueaker.Bootstrap.dll" -ErrorAction Stop).Path
dotnet build tools/UniversalSqueakerExternalAuthorTests -c Release -f net10.0 --no-incremental "-p:RimWorld17Dir=$rw17" "-p:UniversalSqueakerArtifactPath=$bootstrap"
```

## 组装宿主

以 `example.worker` 为例，将源码中的 `docs/examples/Worker/` 复制为 Mod 根目录。把交付包的 `1.7/` 合入该目录，再从外部工程的 `bin/Release/net10.0/` 复制 `Example.Worker.dll`。自有宿主采用自己的包 ID、入口程序集和内容。若使用 `LoadFolders.xml`，确保宿主入口、需求、候选和 Def 在实际加载目录中可见。

```text
Worker/
  About/About.xml
  Defs/WorkerVoice.xml
  1.7/Assemblies/Example.Worker.dll
  1.7/Assemblies/UniversalSqueaker.Bootstrap.dll
  1.7/UsFramework/Manifest.xml
  1.7/UsFramework/UniversalSqueaker.Framework.dll
```

交付的 `Manifest.xml` 只有已签 `Candidate`。在其 `<UsFramework>` 根节点内插入以下同级元素。每个宿主最多一份有效需求和一份候选，大小写须一致。

```xml
<Requirement packageId="example.worker" target="RimWorld17" protocol="1" min="0.8.4" maxExclusive="1.0.0"/>
```

`packageId` 与本产品的 `About/About.xml` 一致。按宿主已验证的兼容范围填写版本下界和不含端点的上界。仅消费其他载体的服务时保留 Bootstrap 和需求，省去候选及其镜像。此时需要另一个启用的包提供兼容镜像。只有声明或候选不会启动服务，必须有合格宿主调用接入入口。

**按实际用到的功能定下界。** 当前 Worker 使用 Framework 0.8.4 新增的 `defaultVolume` 和 `UsClient.PackVolume`，请用这一代的 SDK、兼容镜像和上面的需求。只更新镜像而不提高 Worker 的 `min`，仍有可能选出不理解新 XML 的服务。新语法不改变 Bootstrap 协议或 XML 的 `formatVersion`。

`docs/examples/Companion/Companion.csproj` 只需要 0.8.3 的功能，可保留 `min="0.8.3"`。若要核对同代升级，可保留先前编译的 Companion 完整目录，只替换 Worker。两者使用相同信任根且都允许 0.8.4 时，检查两种加载顺序下的 `FrameworkVersion`、Companion 的回调和 Worker 的包默认音量。不要为此统一提高全部宿主的最低版本。

**原样保留签名和镜像。** 目标、协议、版本、UTC 构建时间、密钥标识及最终 DLL 的 SHA-256 共同受签名保护。Framework 位于自动扫描目录之外。引导器逐份验签，优先满足更多宿主，再选较高版本和较新的已签时间。同版本同时间却有不同摘要的歧义组会被排除。落选载体仍可按自己的版本要求接入。开发包只适用于信任同一组开发公钥的环境。公开分发时使用正式交付包，勿混装开发副本。

## 在宿主构造期间接入

1. 在宿主自己的 `Verse.Mod` 构造函数中直接调用 `UniversalSqueaker.Hosting.UsHost.Attach(content)`，保留返回的 `UsHostBinding`。引导器核对真实调用程序集和活动包的唯一归属。不要让其他程序集代调。
2. 检查 `IsAccepted`。拒绝时显示 `Failure`，跳过本产品的声音注册和补丁，其余功能照常运行。获准后可读取 `PackageId`、`CarrierPackageId` 和 `FrameworkVersion`。
3. 在获准的构造函数中、定义收集开始前调用 `SqueakerNotifications.Declare(contract)`。Worker 的 `FinishedNotification.Register()` 在接入成功后立即执行。对象通知复用原始 `NotificationContract` 实例，XML 通知使用如 `example.worker/ColonyReady` 的完整动作 ID。
4. 用 `new UniversalSqueaker.Sdk.UsClient(binding)` 接入能力。先决定是否申请委托，再创建并保留 `new EmbeddedSettings(client, content)`。它只在自治目录回调中打开设置、验证并发布首次快照。委托目标也许还未执行构造函数。若最终没有接入，Framework 会在分域时恢复自治。委托成功则不触发本地目录回调。此阶段等待 `IsReady` 会错过注册时机。
5. 运行时查看 `IsReady` 和 `Failure`。由声明通知的模组在游戏主线程向 `SqueakerNotifications.TryProcess` 传入实际主体。返回 `true` 表示输入已处理，播放资格、供音、派发结果和实际听感仍需分别判断。

**把后注册的条件放进动作。** 纯 XML 声音包无需接入。C# 登记、事件上报、提供者回调和能力调用都要求所属模组已通过 `Attach`。通知的登记窗口只开一次，进入主菜单、读档或退局都不会重开。创建 `NotificationContract` 时，`restriction` 只能使用声明时已经登记的事实，不能引用稍后才由 `UsProviderDef` 提供的事实。

例如 `docs/examples/Companion/CompanionMod.cs` 在构造期间声明 `example.companion/Arrived`。收集定义时，`docs/examples/Companion/Defs/CompanionSounds.xml` 指定的提供者登记 `example.companion/ViewingHome`。后置动作 `example.companion/HomeArrival` 用 `all` 同时要求 `example.companion/Arrived/Notification` 和 `example.companion/ViewingHome`。把声音映射到该动作。游戏中成功完成移动指令时，只需用原对象上报一次 `Arrived`。

## 能力与独立管理

从原调用程序集使用 `binding.Resolve(id, major)`。当前主要版本为 `1`。未知能力或不支持的版本返回 `null`。先确认委托类型，缺少必需能力时停止对应操作并提示用户。优先使用随包 `UsClient`，SDK 类型保留在调用方，跨界数据由 SDK 编解码。

| 能力 ID | SDK 入口 | 用途 |
| --- | --- | --- |
| `us.audio.packVolume` | `PackVolume(defName)` | 从 Framework 0.8.4 起，只读查询本模组声明的包默认音量 |
| `us.configuration.owner` | `CanWrite` | 核实当前产品的写权 |
| `us.configuration.delegate` | `DelegateTo` | 注册目录回调前申请委托 |
| `us.configuration.catalog` | `OnCatalog` | 接收本域的包、动作和来源 |
| `us.configuration.validate` / `us.configuration.publish` | `Validate` / `Publish` | 验证或提交快照，空字符串表示成功 |
| `us.configuration.explain` | `Explain` | 查询目标的动作状态和字段来源 |
| `us.diagnostics.history` | `Observe` | 查询已就绪域的历史记录 |

**读取包默认音量。** 在声音包的 `declaration` 中，与 `subject` 并列填写 `<defaultVolume>0.65</defaultVolume>`。省略时为 `1`。简写变体或完整条目的显式 `volume` 直接覆盖默认值，零也有效。两者不相乘。使用有限非负数，最大为 `float.MaxValue`。

`docs/examples/EmbeddedHost.cs` 在游戏主线程调用 `client.PackVolume("WorkerVoice")`。能力主版本为 `1`，委托类型为 `Func<string, double?>`。它读取本模组已收录包的声明值，即使委托管理后也能读取。条目覆盖、玩家设置、实际混音与是否派发都不会改变这个值。无此能力、查询过早、包不存在或不属于调用方时可能返回 `null`，应显示不可用。按 `0` 处理会误报静音。

**自治模式。** 每个产品管理自己的播放开关、分配和覆盖。相同主体和动作可在不同域各自派发。使用 `EmbeddedSettings.Writable` 决定控件能否编辑，通过 `SetEnabled`、`ReadPack` 和 `SetPack` 操作本产品。包参数为本包的 Def 名，例如 `WorkerVoice`。`ReadPack` 返回 `null` 时无法取得该包的选择状态。启用后仍需有匹配的常规映射。旧备用音和 VF1 表不会补音。

在宿主主线程更新时调用 `Tick()`，关窗或写设置时调用 `Flush()`，显式重试调用 `Retry()`。普通编辑先发布再排队保存。`QueueOverride` 与 `CommitOverride` 都替换指定目标和动作的完整覆盖行，后者先提交文件。分别显示 `SavePending`、`SaveFailure`、`PublicationPending` 和 `PublicationFailure`。已落盘但发布失败时只需修复发布，不能用重复写盘冒充生效。

**自愿委托。** Worker 将偏好另存于自身的 `ModSettings`，重启后尝试 `client.DelegateTo("coahuilite.universalsqueaker")`。成功时由接收方管理，本次会话不打开或覆盖 Worker 的私有声音文件。未能委托或重启撤回后，恢复独立设置。替换同一产品的管理界面则沿用该产品原有写入者和文件，不另建运行域。

## 升级与故障定位

退出游戏，备份 Config。旧宿主需重编并整套替换旧 Hosting、Authoring、Kernel 和清单，保留 Mod 身份和原设置路径。自治 SDK 在游戏 Config 下使用经游戏清理的 `Mod_<FolderName>_UniversalSqueaker.xml`。首次获权保存 v1 文件时先保留原始字节，再写 v2。遇到不支持的格式、文件已变或写权丢失时，保留原件并先解决冲突。

接入失败先核对包 ID、加载目录、版本区间和签名来源，再用 `usdiag` 日志核对选中镜像与拒绝原因。已获准但未就绪时检查目录注册、配置验证和发布结果。装入游戏后复查两种加载顺序、重启读回、实际派发和退局清理。外部编译通过只证明这一批接口可供编译。
