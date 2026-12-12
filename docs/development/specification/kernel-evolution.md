# 继续开发 US 内核，从哪一版开始？

修现行行为，从 `0.6.x` 的[生产调用链](implementation.md#kernel-与-core)开始。做[服务对象与嵌入版](../../openspec/changes/us06-unified-subject-and-embedded/design.md)，优先用拆分候选里已有的选举器。**眼下缺的是让没有独立版的模组也能启动服务，并让选举结果真正约束作者注册。**

## 三个版本，三种证据

| US 版本 | 值得保留的结果 | 不能从中推断什么 |
| --- | --- | --- |
| `bb2b9f0` · 现行线的核对点 | 已包含 `bbce3ad` 的内核修复、定义目录冷构建修复及后续维护规则。独立版 [SqueakerMod](../../../Source/UniversalSqueaker/UniversalSqueaker.cs) 启动游戏适配层，运行时仍需要外置 FL 0.9.x。 | [现有检查](open-issues.md#内核检查覆盖)能区分通知、选择和派发，不能证明原生离图时机或多份 US 同时安装的行为。 |
| `03d4366` · 首轮拆分 | 已有主体域、独立 Core、只读选举和设置写入保护。旧单体能被识别并拒绝。只改名复制 Core 的私用 SDK 已撤回。 | 拒绝旧包不代表新包能启动。旧文档里的“写盘必须低于 1 ms”已撤销；同步提交成功仍表示写完。 |
| `9fe20e6` · 后续拆分候选 | 包含前两条历史。独立版已经能走固定配对的加载路径，声音内核与 FL 分开。 | 未合入上述现行线。这个候选不能证明仅安装嵌入包就可运行，也不能用来取消现行版前置。 |

**为什么不直接照搬早期方案？** 统一服务对象 v2.1 和嵌入模式 v3.1 确定了实例、配置和选举的分工。2026-12-04 批准的拆分方案保留既有作者入口，把 FL 依赖限于可选的完整界面，首版只信任指定的官方配对。这个决定解释了候选为什么这样改；[现行版](../../specification.md)的依赖和旧调用条件仍按原规格执行。

下文文件名指 `9fe20e6`。`Core/` 和 `Game/` 在 `Source/UniversalSqueaker/` 下，各拆分项目在 `Source/` 下。本地有该版本时，可用 `git show 9fe20e6:Source/UniversalSqueaker.Bootstrap/UsLocatorEntry.cs` 对照，不用切换分支。

## 看一个对象，不要只看它的配置键

- **实例。** `Game/SqueakerRuntime.cs` 的 `SessionFor` 仍按当前 Game 内的 `thingIDNumber` 查 Pawn 会话。换 Game 要释放旧会话，即使新世界复用了这个数字。不要把种族、包 ID 或播放位置传给作者当作实例。
- **作者。** `IUsDefinitionProvider.Collect(ProviderBatch)` 收集事实和规则。一次采样的 `IUsFactSource.Capture(string subject)` 与 `IUsResponseRule.Evaluate(ResponseContext)` 都应看到同一 `Pawn/<thingIDNumber>`。拆分后由 `UniversalSqueaker.Kernel/ContractAdapter.cs` 转换契约类型。不能把同名的 Core 类型直接当作 Contracts 类型，也不能给[旧通知入口](../../us-kernel-0.6-authoring-zh.md)增加宿主注册前提。
- **设置。** `Core/Audio/SubjectDomain.cs` 中的 `Host / Target / SubTarget` 表示类别。`ConfigAncestor` 能表达配置继承。要确认一项设置是否生效，还得查 `BehaviorConfiguration.Resolve` 和 `BehaviorSources.cs` 实际合并了哪些层。合法旧键逐项保留，旧 NonPawn 的命名空间不会变成 Pawn 的种族。
- **声音。** `SqueakPoolRegistry.Select` 与 `Authorizes` 共同区分精确域和目标根。旧的音频接口遇到 `TryToAudioDomain` 返回 false，要跳过该路径，不能造一个 Race。能表示 WorldObject 的配置键，不等于能让它在游戏里发声。

接入新对象时，让组件报告事实、位置和实际退出，由原会话决定和结算。没有落地或 `TickerType.Never` 的物品，不能假定它会定期更新，也不为它更改游戏的更新频率。统计当前可服务对象时，不创建会话、不抽取随机数。

若将来支持作者直接写在定义中的声音（`inlineSounds`），只在 Fallback 或 Remix 的原有各层均无候选时采用。不多占一次抽签，不绕过静音，也不因此自动挂组件。第一次播放和持续播放的复核都用同一条资格规则。

## 多份 US 缺的不是排序器

顺着[选举设计](../../openspec/changes/us06-unified-subject-and-embedded/election.md)看三个断点：

**一、没有独立版，谁来启动？** 目前只有 `UniversalSqueaker.Standalone/SqueakerMod.cs:20` 调用 `UsLocatorEntry.AttachStandalone`。它登记独立版的需求，遍历实际启用包，最后把独立版目录名和设置标识传给 `Attach`。合作模组需要一个不依赖独立版构造函数的共同入口。不能伪造一个独立版目录来凑齐参数。

**二、能排出名次，是否有权加载？** `UsKernelDiscovery.Record` 分别收下清单里的需求和可用文件。它能保留文件损坏但声明仍有效的客户。公开的 `AddPackage` 与 `AddOfflinePackageRoot` 只供观察，`IsBindingAuthorized` 恒为 false。生产调用从 `AddBindingPackage` 进入，按 `OfficialPair.Accepts` 确认目标和固定文件，再让 `UsKernelSelector` 排序。直接编译出来的空信任表不能用于生产。需求完全独立于载荷时，还要核实谁提供需求、何时收齐。

**三、落选的文件与不兼容的客户有没有被混为一谈？** `UsKernelCompatibility.Accept` 判断客户能否使用获选服务。文件落选的模组仍可能兼容。反过来，`IncompatibleClientPackageIds` 列出了不兼容的包，但 `SqueakerRuntime.Initialize` 仍然遍历全部 `UsProviderDef` 并创建提供器。源码中没有看到这份名单在此处起作用。应在实例化前核对来源，沿通知、声明、提供器和宿主注册逐个查到实际使用处；不要阻止游戏正常读取其他模组的 XML。

### 绑定之后还要看什么

1. **真实文件。** `scripts/pack-dev.mjs` 生成分目标的 `Assemblies/` 与 `UsKernel/`。前者放引导、`Contracts.V06` 及独立版外壳；后者放配套的 Core、Kernel 和 `UsKernelManifest.xml`。作者 DLL 保持原生发现，不随包捆绑 Harmony 或 FL。
2. **真实服务。** `KernelComposition.Attach` 核对实际程序集并读取设置。等 `GameBootstrap` 准备好定义、音频和配置，`ReadyToServe` 才让通知通过。进程槽避免重复绑定；绑定完成不等于已经就绪。失败时核对补丁、委托和资源的实际退出。
3. **真实写入。** `SqueakerBehaviorOverrides` 区分 `KernelUnavailable`、`Rejected`、`Queued`、`Committed`。保存过的设置要重启读回，再看下一次合法选音是否采用。扫描范围外的类型曾在设置读完后、读取 VF1 时再次解析失败。`9fe20e6` 将受限解析延长到内核寿命，只补本内核的匹配类型。仍需核对 VF1、存档和失败退出；若再出现，先查类型归属和整个加载周期。

### 手头的证据，和下一次该看哪里

本地对 `9fe20e6` 的 Release 产物核过引用表：net472 和 net10.0 的 Core 只引用基础类库；1.6 Kernel 不引用 FL；1.6 作者示例直接引用 `Contracts.V06` 可以编译，不引用 Core 或 Kernel。本次未编译 1.7 原生 Kernel。这些结果不覆盖游戏内的实际加载。

**先选对作者示例。** 在 `9fe20e6` 里，Gate 37 把单体交给了只认拆分契约的项目。反过来，把 `bb2b9f0` 的设置示例交给只有 Contracts 的作者项目，编译器找不到 `SqueakerMod` 和 `GameSettings`（`CS0246`）。[现在的入口](../../build-and-debug.md#compile-against-the-dll-the-author-receives)按指定 DLL 的程序集身份选择设置示例：两个完整验证脚本的 Gate 37 仍验证单体，拆分版另用包内 Contracts 直接编译。两条路径共用同一个通知示例。

**再让真实模组使用它。** 先看一个合作模组在没有独立版时能否找到服务，再引入第二个，交换加载顺序。分别核对 1.6 和 1.7 的实际程序集、作者回调、派发次数和设置归属。依赖独立版的旧声音包不能证明嵌入启动成功。完整的判据见[怎样确认真的只有一份 US](../../openspec/changes/us06-unified-subject-and-embedded/election.md#怎样确认真的只有一份-us)。
