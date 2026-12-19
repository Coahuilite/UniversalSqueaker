# 现行保证与开放实现偏差
对照[0.6 规格](../../specification.md)和[0.8 原生实现](implementation.md#kernel-与-core)时，先核对候选版本。0.7 设置与对象的实机结果见[版本对照](kernel-evolution.md)，下一步见 [TODO](../../../TODO.md)。

## 普通调用者与宿主写权

在 `18aa5ed`，普通作者的覆盖路径缺少宿主目标检查。0.8 开发线已将[调用方准入](../../../Source/UniversalSqueaker.Hosting/UsHost.cs)和[覆盖写入](../../../Source/UniversalSqueaker.Kernel/KernelComposition.cs)分开。可参与声明和通知的作者不因此获得设置写权。独立宿主可以分配自己声明的包，只能替自己拥有的目标提交行为覆盖。官方端取得管理权后经玩家入口写入。观察排队入场、实际落盘和失权拒绝时，分别记录原调用者和被改动的文件。

`QueueRaceOverride` 按完整稀疏行替换，不是字段增量命令。若提供单字段命令，须覆盖窗口撤销重放的交错情形：窗口临时改音高，外部只改音量，窗口放弃后只保留外部调整。

## 退回主菜单时结束本局

0.7 只靠地图释放和下次进入游戏时重置，世界对象可能继续留在旧会话。0.8 候选在[原生生命周期](../../../Source/UniversalSqueaker.Kernel/NativeSessionEnd.cs)接入实际销毁和清空完成点，按游戏身份撤销旧局，主线程负责释放。使用原生回调，避免新增随存档序列化的组件。旧档中只有完全空白的原 US 组件标记会从读档时的内存视图跳过。

**图形客户端已核对的边界。** `18aa5ed` 在取消退局时保留历史，直接读档或确认退到菜单后清空历史，另存的新档可停用 US 读取。承诺模式存档成功，随后返回菜单出现的 `WorldSelector` 空引用在只启用 Core 的新局也能复现。见[存档和菜单对照](kernel-evolution.md#保存与返回菜单)。

**P0 补证。** [本轮对照](kernel-evolution.md#p0-实机对照)观察到取消退局后仍有会话和持续音，持有中的物品与世界对象可以发声，重载同档后同一编号可再次响应。退菜单后采样未见旧局会话或持续句柄。取样不能证明原生结束回调次数、迟到调用的去向或长时间资源占用。第三方取消 `DeSpawn` 与玩家取消退局属于不同事件。后续有相应调用者时，再对照[生命周期边界](../../openspec/changes/us08-embedded-framework/design.md#结束本局不等于结束内核)。

## 内核检查覆盖

以下是历史修订记录。`22d51a6` 上 Gate 34 在旧归属断言处先退出，不能沿用下表的通过数。现行范围见[离线结果](kernel-evolution.md#离线结果和未覆盖范围)。

US `bb2b9f0` 的[四个现有入口](../../build-and-debug.md#select-the-checks-affected-by-a-local-change)已在本地 Release 运行（2026-12-12）。最能区分结果的是 [Gate 34 的通知链](../../../tools/UniversalSqueakerAudioBindingTests/RefactorThroughTests.cs)：同样是 `TryProcess=true`，缺映射时为 `NoBoundAudio` 且没有回执，输出预检拒绝时有 `Rejected` 回执。换 Race 与显示 ID 后，原会话和硬截止仍在；配置撤权后，原持续音只结束一次。

| 证据 | 实际结果 | 本次未覆盖 |
| --- | --- | --- |
| Gate 1／32 · 纯 Core | 冻结语料逐字节一致，重复生成一致；中立检查 134 项通过，含四回执、同步重入和官方动作 | NonPawn 高层 `Respond`／`Review`、原生宿主 |
| Gate 33 · 域适配 | 9 项通过，同名非原对象、另一 Race 的配置域被拒绝 | 游戏启动时从已加载 Def 收集规范身份 |
| Gate 34 · `--refactor-through` | 67 项通过，含上述生产通知与结算路径 | 真实音频、VF1 写盘到下次选音、原生离图清理 |

## DeSpawn 被取消时的会话寿命

**拆分候选已把清理推迟到确认离图之后，仍需实机对照。** 设想另一模组在 US 的前置补丁之后取消了 `Pawn.DeSpawn`。在 `bb2b9f0` 和 `9fe20e6`，摄食记录会保留，会话却已提前释放。下一次更新可以把这只 Pawn 重新计入人口，补不回原有的冷却、已经消费的交互或仍在播放的声音。这是源码判断。

现在的顺序是：

1. [离图补丁](../../../Source/UniversalSqueaker/Patches/Patch_Pawn_DeSpawn_PeriodicPopulation.cs)先记住 Game、原地图和组件。后置确认原方法执行、对象已不在场、仍是同一局游戏。喂食者即使没有组件，也要解除摄食关系。
2. [NotifyPeriodicDespawn](../../../Source/UniversalSqueaker/CompSqueaker.cs)注销原地图成员。若必须等主线程再释放，先复查这只 Pawn 是否已经回来。
3. [ReleasePawn](../../../Source/UniversalSqueaker/Game/SqueakerRuntime.cs)核对当前游戏、编号和对象本身，先从会话表移除，再结束声音。结束回调即使让这只 Pawn 重新进场，也不会把新登记当作旧会话清掉。

**为什么现有检查发现不了：** MSBuild 的 `Compile` 清单显示 [Gate 34](../../../tools/UniversalSqueakerAudioBindingTests/UniversalSqueakerAudioBindingTests.csproj) 包含 `SqueakerRuntime` 和 `CompSqueaker.EntryPoints`，却没有编译这份离图补丁或生产 `CompSqueaker.cs`。[替身](../../../tools/UniversalSqueakerAudioBindingTests/RuntimeDoubles.cs#L78) 的成员同步只增加计数，记录结果只保存请求。

**验收依据：** [CORE-02](../../openspec/specs/core-contracts/spec.md)、[RESP-04／08](../../openspec/specs/response-opportunities/spec.md)、[OUT-08](../../openspec/specs/audio-output/spec.md)。获准实机核验时，由原生适配维护者在对应目标对照同一主体的取消和真实离图：前者保留原会话、截止、成员及仍合法的持续音；后者按原 Map 注销，资源只结束一次。

## 0.6 单体仍缺哪些证据

以下范围保留原候选与实际输入。完整历史用 `git show 29a06fc:docs/development/specification/open-issues.md`。旧版总体 RC 接受和分项未验可以同时成立；不能将后续版本的结果补记到旧版。

### 维护、保存与界面

- **无界面也要保存。** [A001 r2](../../build-and-debug.md#us06-kernel-maintenance-candidate) 的 `Verse.Root.Update` 维护逻辑有 1.6.4871 引用、1.6.4850 方法体及平台替身证据。仍需在准确目标核对 Harmony 挂接、暂停和无地图时的 0.35 真实秒防抖、长事件与 Scribe 忙碌、转场、退出，以及写入和发布失败各自的恢复路径。
- **UI 与原生输入。** [单体操作指南](../monolith-ui-zh.md)区分旧 FL 0.8 游戏窗口、Dev 仪器、屏幕标记与独立预览。FL 0.9 的 US r6／FL v3 经 Tools r13 技术核收，不是 0.8 游戏或玩家验收。K5 的 Root.Update／Pawn 扫描改造仍缺热点证据，未采用。

## F01 日志出口与失败隔离

[日志协议与读取方](implementation.md#当前日志协议与读取方)先保留内存事实，再经受保护的格式化和唯一输出口记录。旧 LogTests 的 Release、Dev 检查覆盖模式、编码、必要日常上下文和去重。VF1 在 Disabled 下的精确异常组合、原生日志出口抛错，以及关闭日志时真实 Comp 记录、音频和退出的组合仍缺实机证据。

作者拒绝原因须分清已核身份与自由文本。旧 `AuthoringRejected(string)` 和公开五参签名都保留；调用方提供的字段不自动成为可信身份。`AuthoringRejectedKnown` 只用已核来源，未确认输入进入清洗详情。截断前的完整字段参与去重。长详情、碰撞和信任边界的精确组合只有源码依据。

## D06 玩家诊断状态、录制与反馈

[单体诊断](implementation.md#玩家诊断的真实采用链)区分最近决定、当前槽和最近维护。曾撤回的 A001 r1 把历史决定当成当前状态；r2 恢复实际槽和截止。只读观察不重采业务事实。没有 owner 时标为 `NotCaptured`。

在关闭 Dev 和详细日志时，从打开、录制 A、浏览 B、复现、停止、复制走到关窗重开。仍缺真实 Comp 初次评估前、64 条录满后的继续记录、60 秒日志续期、异常组合、剪贴板、字体、离图和完整退出链的动态证据。Host 的模拟来源不能证明这些结果。0.7 暂未提供这套录制器。

## F02 VF1音频发布缺失

[保存、恢复和删除](implementation.md#改了设置下一次读什么)先完成文件事务，再通过已绑定的发布者替换音频目录。`WrittenRuntimeNotAdopted` 表示文件已提交、运行仍用上次可用目录，不应重写成功文件。未绑定原生发布者的独立 Store 只承诺持久化。

已有 ConfigCopy、SettingsMigration、Reset 和 Core 结果不覆盖完整的文件提交 → 新目录 → 下一次选音，也不覆盖提交后发布抛错的组合。对已准入的种族应排除上层包干扰再核下一次合法机会。仅靠新回退表取得准入时要完整重启。

## F03 canonical异种被音频目录过滤

`CollectCanonical` 从加载的定义采集身份和重名歧义，不能从声音包推断。域适配检查给定了快照；仍缺 Race A 的 X 仅有配置或来源、增删 Race B 的 X 包时的原生对照。此前独立 DefinitionDirectory 夹具因旧几何与私有接缝编译失败，未进入此路径；后来的冷构建修复不等于完成上述实机对照。

## 条件风险与证据盲区

- **非 Pawn。** 旧 OneShot 的 932 项覆盖低层 `DecisionInput` 与音频域，Gate 34 的 67 项通过 Pawn 路径。两者都未覆盖非 Pawn 的 `RuntimeView`／`ResponseFrame` 高层 `Respond` 和 `Review` 组合。旧公开重载仍保留 Pawn 语义。
- **1.7 音频。** `1.7.4990 rev1069` 的 API 与 IL 核对发现 Waylith 不再提供原 `AudioClip.loadState`。旧共享载荷的 net472 编译、字体兼容与 Host 结果不等于 1.7 原生绑定、播放、持续音释放或实际听感。后续双目标按[各自输入](../../build-and-debug.md#monolith-with-ferritelib-separate-16-and-17-inputs)验证。
- **原生事实。** `GotoAndBeSociallyActive` 在 1.6.4871 指定内容中未找到，仍标为 4850 继承依据。不要按名称推断。真实配置、逐动作听感和其他记录缺口按[原证据粒度](evidence.md)判断；2026-10-28 的总体接受不自动扩展，也不因此重跑整套矩阵。
