# Universal Squeaker 嵌入宿主指南

**本文对应 Framework 0.8.8（US 0.8.8）。** 适用于 RimWorld 1.7、.NET 10 和 Bootstrap 协议 1。独立宿主随自己的 Mod 分发引导器和候选镜像，用 RimWorld 原生 `ModSettings` 管理自己的偏好，或按需委托给官方 Universal Squeaker。玩家无需另装官方 Mod。游戏仍需加载 Harmony。

> **架构原则（死活分层）：** `UniversalSqueaker.Bootstrap.dll` 与随包源码 `SDK/` 是**死层**（一旦编入外部宿主便不可热更），只保留最薄接口与协议 DTO，不含文件 IO 或后台重试泵；胜选的 `UniversalSqueaker.Framework.dll` 是全进程唯一**活层**。

## 从交付包编译

解压 `UniversalSqueaker.Framework.zip`，保留 `SDK/` 与 `1.7/` 平级。将下列项目项合入宿主的 `net10.0`、x64 工程，`UsPayload` 指向解压后的 `UniversalSqueaker.Framework` 目录。宿主自己的入口和薄 SDK 源码（仅 `UsClient.cs`、`Configuration.cs`、`Observations.cs` 三份文件，约 200 行）编进同一个程序集。

```xml
<ItemGroup>
  <Reference Include="UniversalSqueaker.Bootstrap"
             HintPath="$(UsPayload)/1.7/Assemblies/UniversalSqueaker.Bootstrap.dll"
             Private="false" />
  <Compile Include="$(UsPayload)/SDK/*.cs" Link="SDK/%(Filename)%(Extension)" />
</ItemGroup>
```

引用同一游戏版本的 `Assembly-CSharp.dll`、`RimWorld.dll`、`UnityStubs.dll` 和 `Waylith.dll`。Worker 示例还引用 Harmony 2.4.2。宿主只静态引用 Bootstrap，程序集版本为 `1.0.0.0`。不要引用私有 Framework、官方管理端或另建共享 SDK DLL。

在仓库根目录，Gate 37 使用以下命令编译已有的 Worker 与 C# 通知示例（`$payload` 指向解压目录，`$rw17` 指向游戏引用目录）：

```powershell
$bootstrap = (Resolve-Path -LiteralPath "$payload/1.7/Assemblies/UniversalSqueaker.Bootstrap.dll" -ErrorAction Stop).Path
dotnet build tools/UniversalSqueakerExternalAuthorTests -c Release -f net10.0 --no-incremental "-p:RimWorld17Dir=$rw17" "-p:UniversalSqueakerArtifactPath=$bootstrap"
```

## 组装宿主

以 `example.worker` 为例，将源码中的 `docs/examples/Worker/` 复制为 Mod 根目录，合入交付包的 `1.7/`，再放入编出的 `Example.Worker.dll`。若使用 `LoadFolders.xml`，确保宿主入口、需求、候选和 Def 在实际加载目录中可见。

```text
Worker/
  About/About.xml
  Defs/WorkerVoice.xml
  1.7/Assemblies/Example.Worker.dll
  1.7/Assemblies/UniversalSqueaker.Bootstrap.dll
  1.7/UsFramework/Manifest.xml
  1.7/UsFramework/UniversalSqueaker.Framework.dll
```

交付的 `Manifest.xml` 包含候选镜像声明（含目标、协议、版本、UTC 构建时间与真实 `sha256`）。在其 `<UsFramework>` 根节点内插入宿主的 `<Requirement>`（每个宿主最多一份有效需求和一份候选）：

```xml
<Requirement packageId="example.worker" target="RimWorld17" protocol="1" min="0.8.4" maxExclusive="1.0.0"/>
```

`packageId` 与本产品的 `About/About.xml` 一致。按宿主实际依赖的功能填写下界 `min`（例如 Worker 用到 0.8.4 的 `defaultVolume` 与 `PackVolume`，因此填 `0.8.4`；Companion 只用 0.8.3 能力，可保留 `0.8.3`）。仅消费其他载体的服务时，保留 Bootstrap 和 `<Requirement>`、省略 `<Candidate>` 与镜像即可。

**透明完整性核对（无离线 PKI 验签）。** US 不做进程内加密签名担保。引导器逐份核对候选清单的 `target`、`protocol`、`version`、`buildTimeUtc`、最终 DLL 的真实 `SHA-256` 与 PE 元数据，按「覆盖兼容宿主数 → Framework 版本 → 构建时间」降序选出唯一镜像并从核验过的字节装载。同版同刻不同摘要的歧义组会被排除。官方交付的各 DLL 摘要公布在 GitHub Releases，游戏内版本窗口透明展示所有已加载组件的来源与 SHA-256。

## 在宿主构造期间接入

1. 在宿主的 `Verse.Mod` 构造函数中直接调用 `UniversalSqueaker.Hosting.UsHost.Attach(content)` 并保留 `UsHostBinding`。
2. 检查 `IsAccepted`。拒绝时显示 `Failure`，跳过本产品的声音注册和补丁，其余功能照常运行。获准后可读取 `PackageId`、`CarrierPackageId`、`FrameworkVersion`、`FrameworkSha256`、`BootstrapCarrierPackageId` 和 `BootstrapSha256`。
3. 在获准的构造函数中、定义收集开始前调用 `SqueakerNotifications.Declare(contract)` 注册 C# 通知。
4. 用 `new UniversalSqueaker.Sdk.UsClient(binding)` 接入能力，并用标准 RimWorld `GetSettings<MySettings>()` 读取宿主自己的原生 `ModSettings`：
   - **自愿委托模式（典型如 SR）**：如果玩家选择交由官方 US 管理，在注册 `OnCatalog` 之前调用 `client.DelegateTo("coahuilite.universalsqueaker")`。委托生效时，该宿主内容进入官方 US 调音台，本宿主不再触发 `OnCatalog`；卸载官方 US 或取消委托后，重启自动恢复独立设置。
   - **自治模式**：通过 `client.OnCatalog(catalog => { ... Publish(); })` 接收本域目录，根据原生 `ModSettings` 构造 `UsSnapshot` 并调用 `client.Publish(snapshot)`。无需维护自定义 XML 合并器或挂载 `Root.Update` 重试泵；在 `WriteSettings()` 中加一句 `if (Scribe.mode == LoadSaveMode.Inactive) base.WriteSettings();` 即可安全落盘。
5. 运行时查看 `IsReady` 与 `Failure`，在游戏主线程向 `SqueakerNotifications.TryProcess` 上报事件主体。
6. **调用者程序集边界（.NET 10 Tier-1 PGO）**：`UsHost.Attach`、`UsHostBinding.Resolve`、`SqueakerNotifications.Declare` 与 `SqueakerNotifications.TryProcess*` 通过 `Assembly.GetCallingAssembly()` 核验宿主程序集身份。随包 `UsClient.Resolve` 已统一收口并标记 `[MethodImpl(MethodImplOptions.NoInlining)]`，防止 `SettingsCategory()` / `DoSettingsWindowContents()` 等虚方法被 .NET 10 Dynamic PGO 守卫去虚化内联进 `Assembly-CSharp.dll`。若宿主绕过 `UsClient` 直接调用 `UsHostBinding.Resolve`，或在 Harmony 补丁（`DynamicMethod`）与跨程序集虚重写中调用 `SqueakerNotifications.Declare` / `TryProcess*`，必须经由宿主程序集内带 `[MethodImpl(MethodImplOptions.NoInlining)]` 的包装方法调用。

完整代码见 `docs/examples/EmbeddedHost.cs`（Worker，含原生 `ModSettings` 与 `DelegateTo`）和 `docs/examples/Companion/CompanionMod.cs`（纯自治示例）。

## 能力与版本扩展

通过 `binding.Resolve(id, major)` 或薄 `UsClient` 调用活层 Framework 能力（当前主版本 `1`，未知能力返回 `null`）：

| 能力 ID | SDK 入口 | 用途 |
| --- | --- | --- |
| `us.audio.packVolume` | `PackVolume(defName)` | 0.8.4+，只读查询本模组声明的包默认音量（无则返回 `null`，勿当 `0`） |
| `us.configuration.owner` | `CanWrite` | 核实当前产品的写权 |
| `us.configuration.delegate` | `DelegateTo` | 注册目录回调前申请委托给另一已接入宿主 |
| `us.configuration.catalog` | `OnCatalog` | 接收本域的包、动作和来源目录 |
| `us.configuration.sources` | `Sources` | 0.8.5+，由胜选 Framework 解释行为来源目录或准备候选 |
| `us.configuration.validate` / `us.configuration.publish` | `Validate` / `Publish` | 验证或发布完整 `UsSnapshot`，空字符串表示成功 |
| `us.configuration.explain` | `Explain` | 查询目标的动作状态、父动作（`BaseAction`）与字段来源 |
| `us.diagnostics.history` | `Observe` | 查询已就绪域的历史判定记录 |

### 行为来源与动作提示（0.8.6 / 0.8.7）

- Framework 0.8.6 的 `UsBehaviorSourceDef` 支持点名动作的 `chance`、`checkSharedCooldown`、`writeSharedCooldown`（依赖此行为时声明 `min="0.8.6"`）。
- Framework 0.8.7 的读模型增加可空的 `UsPack.RecommendedBehaviorSource` 与 `UsExplanation.BaseAction`，旧服务省略时自动兼容。

### 主菜单切换语言

RimWorld 1.7 切换语言时会重建原生模组和定义对象。Bootstrap 与 Framework 会在主菜单重新核对同一批模组、载入顺序、路径、程序集和清单，等原生音频就绪后原位重绑，既有选举、委托关系与运行快照继续生效。宿主沿用原 `UsHostBinding` 和原生 `ModSettings`，无需重调 `Attach` 或重编 SDK。若较早加载的旧引导器报告 `HostInactive:ReloadRequiresRestart`，保持所选语言并重启游戏即可。

## 故障定位

接入失败先核对包 ID、加载目录、版本区间与 `Manifest.xml` 中的 `sha256`，再用 `usdiag` 日志核对选中的镜像、提供者与拒绝原因。已获准但未就绪时检查 `OnCatalog` 回调与 `Publish(snapshot)` 返回的诊断字符串。装入游戏后核对两种加载顺序、重启读回、实际派发和退局清理。
