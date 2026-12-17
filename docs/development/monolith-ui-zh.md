# 0.6 单体：诊断、性能与离线工作台

这里保留 **FL 0.8** 的使用方法和未完成验收。0.6 后续双目标用[单体构建入口](../build-and-debug.md#monolith-with-ferritelib-separate-16-and-17-inputs)；0.7 不装这一套窗口，见[拆分版诊断](specification/implementation.md#拆分版诊断接入检查)。

| 目的 | 选择的输入 | 证据边界 |
| --- | --- | --- |
| 1.6 游戏开发面板 | `vc-us-a002-r2`，配套 US Dev 和 FL A002 Dev。`c3-dev` 和 `delivery-r6-dev` 留作整对回退 | O5 的 32 项断言和 manifest 的 479 项通过，不能代替连续 32 个 Host pass。旧 `us-a002-r1` 和已撤回的 r5 不作验收输入。 |
| 1.6 性能 | 名册优化工程对（US `3fcdb88c` / FL `6d8bea0f`，均为 MVID 前缀）。对照 `a001-native-r3`（US `361206a0` / FL `ece40178`） | 只接受已覆盖的工程改动和隔离场景。`a001-r3`、`a001-native-r3` 和发布版 rc2 不是同一对。 |
| 独立预览 | `tools-native5000-c4`、`producer-p5-native5000`、行为页 u3 和标记 m2 | 需要 1.7.5000 rev1275 资源。黑画布没有游戏窗口底色、外框或窗口栈，不是 1.6 实机。 |

保留成对的编译引用、构建配置和源码身份，只用对应的模组根进入游戏。Harmony 和声音包另装。维护者可以从[历史索引](../history/README.md)查回完整配对、原始数列和操作记录；仓库不附带这些制品。

## 跟踪一个角色

正常诊断、录制和技术全文不要求 Dev 或详细日志。选 A 并开始录制，查看 B 时确认底栏仍指向 A，原版选择不变。复现后停止录制，检查已结算事件、原因、技术全文和按需复制。重开或目标失效后检查保留记录；新录制会替换上次已停止的记录。

[诊断读取链](specification/implementation.md#玩家诊断的真实采用链)区分冻结决定、当前槽和最近维护。一次 `RefreshIfDue` 只尝试读取每个目标一次，结束即清引用，不跨帧复用。`SqueakResponseEvidence.Text()` [只缓存本条正文](../../Source/UniversalSqueaker/Diagnostics/SqueakResponseEvidence.cs)，新增字段或截断时失效；不缓存动态状态头、时间或整份反馈。

### 屏幕标记

`Root.Update` 按原节拍更新缓存；`AfterMainTabs` 在当前受追踪地图遍历已生成 Pawn。`TryGetMark` 只读缓存字符与颜色。会话持有的绘制器（`8509779:Source/UniversalSqueaker/UI/Diagnostics/UsDiagnosticsMarkScreen.cs`）把头顶 `DrawPos.z + 1.15` 和四个方向的 0.05 世界偏移分别投影，再交给同一个控件（`8509779:Source/UniversalSqueaker/UI/Diagnostics/UsDiagnosticsMarkWidget.cs`）。不要把世界偏移当像素，也不要在绘制时重采样。

预览用 `previews/open` 打开 `coahuilite.universalsqueaker/diagnostics-mark/ready`（另有 `blocked`、`pending`），`previews/show` 后以 `ReadOnly` 连接。它不能选人、锁定或录制。调 Layout.DiagnosticsMark.Schema2.xml（`8509779:Source/UniversalSqueaker/UI/Layout.DiagnosticsMark.Schema2.xml`） 的 `GlyphOffsetX/Y`、`OutlineScale`、`OutlineInk` 和字体；根布局尺寸不代表字形。描述读取最后一次绘制的字体、字形框和描边范围，不是像素扫描。

## 分开测几何与耗时

在原版开发者模式下，沿“US 设置 → 系统 → 诊断 → 开发工具”打开开发面板。原 Debug Action 还要求设置窗口已存在、日志未禁用。选择目标不会新建确认框。开发版仍以普通策略启动。

- **几何**：在 Dev 配对中选设置页或已打开的确认窗。Outline 只描边，Capture 采集下一次实际绘制。先开同一目标的 Capture，再点 Report，等更新的 pass，核对目标、session、快照和同次 dump。关闭目标应取消请求并释放引用。诊断主窗另用 `Diagnostics: toggle panel UI outline`。
- **稳定成本**：关闭几何工具。日志显式设为 Enabled，等开窗或切模式引起的自动样本结束。保持同一设置 Host、负载、域、动作、展开状态、草稿、滚动、语言、字号、主题和尺寸，点一次“采样当前设置页”。下一次 BeforeDraw 开始，按 sample、session 和 first_pass 对照 32 个 Host pass。不能重入，模式关闭、失败或关窗时应记录 partial 并清理。此时详细日志和 fit 仍可能产生成本。
- **输入和尾段**：在带此能力的 Release 工程对选同一设置页，点“开始20秒操作采样”。一次只做一种动作，停下后留几秒，再点“结束并保全采样”。上限 20 秒或 4096 个 Host pass，关窗记 partial。核对 `UI.cost` 的按键、写请求、实际变值、同步 setter、视图重建与 Arrange/Draw。它不要求详细日志。KeyDown 不代表操作系统或 IME 已完成输入。

报告生成不等于日志写出。Dev 的 Auto 默认开启详细日志，Release 的 Auto 默认关闭。`ltrace` 的 512 行和 `ptrace` 的 512 个不同键属于会话预算；不是每次 Report 重置，也不是 FL 单 pass 的 512 节点和 128 输入容量。不要把 Host 计时换算成游戏 FPS。

### 仍待验证的 1.6 行为

- **生命周期和输入**：真实 Config/Scribe、重启、物理键鼠与 IME、字体、UI 缩放与遮挡，查看 B 时录制 A、目标离图与切换游戏、持续音复核和最终听感。保留连续 Report、原位 32-pass、重入和 partial 检查。来源列表的查选与长名称需用实际控件；旧作者弹出框没有对应合同。旧 Packs 夹具在点击前失败，不能跳过或记为通过。
- **F06–F09**：保留同一实例先连续关闭重开 20 次、再输入并开合高级行的顺序。旧配对残留 20 个非当前 Host 登记；native-r2/r3 结束后为零。F07 的合法变值与 F08 的上限草稿分开测。`100↔1009` 在 r3 产生 240 次请求、0 次变值，未复现约 10 FPS。复查低帧区间必须先分清请求数和变值数。F09 快速段 P95 未改善；首次展开、再次展开和展开后静止分别判断。
- **名册**：仅 `b-roster-plate` 对完全裁剪的部分内建内容延期读取展示值，操作与资格仍逐 pass 处理。已核滚动和捕获释放，未证明稳定 60 FPS 或真实殖民地表现。独立预览、不同载体、带仪器的总时长不能替代同一负载下的对照。

## 使用离线工作台

在旧工作台包根用 PowerShell 7 和 .NET 10 启动。`state` 必须是新目录，两个可写目录均在游戏目录之外。历史启动脚本（`8509779:scripts/start-offline-workbench.ps1`）另需显式指定 `-PackageRoot`。工具、预览提供者和输入目录不放入游戏。

```powershell
$package = $PWD.Path
$run = Join-Path $package 'us-workbench-01'
./Start-UsWorkbench.ps1 -GameRoot '<1.7.5000 rev1275 游戏根>' `
  -StateDirectory "$run/state" -AuthorDirectory "$run/author"
```

默认可见，后台另加 `-Background`。失败先检查 `state/native-stderr.log` 和 `launch.json`。现有实跑覆盖后台模式；默认可见只核过参数链。

1. 在真实行为页展开参数，点“读取树”，选节点查看父约束、实际尺寸、滚动与裁剪。“来源…”指向作者文件或模板。只编辑 `author/Layout.Schema2.xml` 的副本，点“重载作者”。坏稿保留上次可用画面，不回写磁盘。注册时存在的 `Styles.xml` 或 `Styles.DiagnosticsMark.xml` 优先；新增或移除样式文件、改变 C#、绑定或翻译时重启。
2. 隔离数据源（`8509779:Source/UniversalSqueaker/UI/UsOfflineBehaviorSource.cs`）使用真实 Core，但修改只留在实例内存。它不写玩家 Config、Saves，不启动游戏或发布音频。`Disabled` 和继承的 `null` 分开读。p5/c4 曾读到 Label Small/16，Editor 使用允许的 preset 回退。
3. 需要协作时，附着到同一进程。先确认 session 和 Host，写入只用自己取得的租约。下例选择第一个实际动作名节点；若未显示，先在页面展开相应区域。

```powershell
Import-Module "$package/Tools/UiKitTools.Client.psm1"
Find-UiKitTools -StateDirectory "$run/state"
$c = Connect-UiKitTools (Get-ChildItem "$run/state/*.session.json").FullName -Writable
Invoke-UiKitTools $c tools/info
Invoke-UiKitTools $c hosts/list
Invoke-UiKitTools $c workspace/read
$h = (Invoke-UiKitTools $c workspace/state).result.selectedHost
Invoke-UiKitTools $c targets/connect @{host=$h;access='Operate'}
$cap = Invoke-UiKitTools $c targets/capture @{maximumNodes=512;maximumDepth=24;maximumItems=128}
$node = $cap.result.observation.nodes | Where-Object path -match 'b-action-name#' | Select-Object -First 1
Invoke-UiKitTools $c workspace/node @{node=$node.key}
Invoke-UiKitTools $c documents/location @{host=$h;element='b-action-name'}
```

`documents/watch` 不提供焦点或 IME 屏障。重连、重载、切域或换行后重新 capture。`requests/queue` 用唯一请求号；超时先接收并查 `requests/result`，不要重放。`Handled` 只表示请求被处理，仍须核对草稿、模型和生效值。

```powershell
Invoke-UiKitTools $c frame/export @{path="$run/view-01.png"}
Invoke-UiKitTools $c frame/state
```

等 `Completed` 并确认 PNG 与来源文件落盘，不重复排队。结束自己的描边和 watch。`Stop-UiKitTools $c` 只解除连接；仅在自己创建的会话上用 `tools/disconnect` 退出，或由窗口使用者关闭。
