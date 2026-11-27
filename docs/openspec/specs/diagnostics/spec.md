# 诊断、生产日志与证据边界
状态：现行，US0.6.x。责任：诊断消费维护者。生产接入和证据层见[实现状态](../../../development/specification/open-issues.md#f01-日志出口与失败隔离)。

## Purpose
让拒绝／派发／保存和当前实例有可解释证据，不让可选日志、诊断读取或格式化改变音频、冷却、owner和持久结果。结果只覆盖实际观察层。

本文的玩家诊断工具是 US Kernel／Pawn 诊断，不是 UiKit 开发检查器。UiKit 工具归独立 Tools；0.8／1.6维护包仍保既有内嵌Dev入口，新1.7消费线已迁出。普通回应诊断与业务日志不依赖 Tools；具体分工见[同源预览 PREVIEW-04](../developer-preview/spec.md)。

K4正文缓存、US自有屏幕标记的规格适用于后续0.6开发；两条消费线实际实现／待移植状态见[开放项](../../../development/specification/open-issues.md)，不能以规格同步替代移植。

## Requirements
### Requirement: DIAG-01 读取本次保存事实
诊断 SHALL读同一owner保存的主体、完整动作／条目／AudioId／域、机会／时钟／root、字段来源、门、原因、四回执、确认与截止、W及槽状态，不重新采事实、随机或执行有副作用求值。历史派发参数不因后设配置改写。

最近决定、当前持续槽与最近维护 SHALL明确分层。ObservationSequence只标决定；维护不递增它，也不回填该决定的配置、Audio采用身份、回执或截止。Audio快照采用身份须独立于资源AudioId。实际复核所用配置／Audio与维护时点、最近槽结束的观察时点／原因分别保存；自然失活的检测时点不冒充原生结束时刻。已安排W、相位窗口／pattern及H抬期依据在原排程边界保存，不由读取时的配置或截止反推。

现有快照Response／Observation SHALL保持读取时的原owner当前槽和截止语义；冻结决定使用独立DecisionObservation／decision_*字段，不替换当前读面。历史ring保存捕获时的detached值，后续读取当前槽不得改写旧记录。可选证据扩展不成为旧快照caller的新前提。
#### Scenario: 请求已经派发后打开详情
- **WHEN** 当前配置与派发时不同
- **THEN** 历史请求与当前实例输出分开，无实例证据不伪称已应用／听到

### Requirement: DIAG-02 日志模式与必要故障
Disabled SHALL只禁详细追踪，不禁必要warning／error；Auto／Enabled沿已发布配置。详细格式化在modegate之后，必要信息不得依赖打开诊断或Dev；稳定身份／阶段／原因可定位。US 业务原生输出前缀为 `[UniversalSqueaker.Kernel]`，FL 框架事件由 FL 的原生出口拥有，US 不重复转发。US 必要故障去重保最近 1024 个完整 claim，满额淘汰最旧项；后续新故障带滚动淘汰／重复抑制摘要，不被旧满额永久吞掉。该账本沿 ResetSession 释放，与回应事实 ring 分开。共享、入库、文档、工件暂存或发布的诊断材料 SHALL遵守仓库隐私边界，不带私人本机路径、私人日志摘录或凭据。作者拒绝的身份、关联身份、动作及固定原因 SHALL从原生产者分别传递，不从自由错误文本推断。只有已加载Def／CLR类型及已注册动作owner的身份和代码固定原因可进入已确认字段；ExactKey／ActionId或结构参数名不提供信任依据。未确认的身份／引用只进入清洗详情或采用固定定位标识，公开字符串入口同样遵守此边界。自由详情沿原异常消息清洗；去重 SHALL在输出清洗／截断前保留完整字段及来源区别，必要的原输入区分键不得输出。已注册事件的异常消息与字段编码 SHALL保留既有协议清洗／编码；这不承诺任意运行时字段均由通用redactor脱敏。
采用的 UI Host SHALL 在构造前传 `consumer=universalsqueaker` 与原 source，Attach 仅取同 binding，详细模式变化实时 Configure，关详细时 Controls.Trace=null。FL 事实 native 输出与 subscription／业务事实保留分离；Host／Session 负责最后清理和输出摘要，借用 execution 不提前释放。logger不得暗启 fit、timing 或 geometry；独立旧调用不因新采用路径增加前置条件或丢自定义 Warning 观察。

Only the real settings window (`GameSettingsWindow → UsKernelSettingsHost.CreateWindow`) SHALL request the `Small/16` diagnostic output policy through the optional public writable `UiDiagnosticLogOptions.ExpectedEditorPresetFallback` property of type `UiTextFont?`. If the host framework does not expose that property with the compatible public setter, silently retain the ordinary diagnostic policy. Other callers retain their existing policy; this output option does not alter font resolution or business behavior. See [UsUiDiagnostics](../../../../Source/UniversalSqueaker/UI/Kernel/UsUiDiagnostics.cs).

#### Scenario: 关闭详细追踪发生必要保存错误
- **WHEN** 必要warning／error有实际故障
- **THEN** 仍按必要故障合同报告，不因Disabled静默；详细trace不格式化

### Requirement: DIAG-03 出口故障隔离
sink／格式化／日志关闭 SHALL不影响音频调用、机会／截止、owner、保存或后续内存RecordOutcome。已完成派发后日志异常不撤销Dispatched；不得在RecordKernelOutcome入口总return跳过内存诊断。Core不依赖原生Log或全局queue。
#### Scenario: 日志sink抛错
- **WHEN** 本次业务已结算而可选出口失败
- **THEN** 保业务结果和内存诊断，不重放输出或磁盘提交

### Requirement: DIAG-04 有界观察不代替验收

详细取证 SHALL 保各自预算／去重／reset 生命周期，不每 tick 刷日志、不重抽或加第二业务时钟。回应记录与可选日志 SHALL 分开：显式录制只跟踪点名的一个稳定主体，保最近 64 条已结算结果，超额覆盖最旧并计覆盖数；达到保留边界不停止观察。记录范围、保留首尾、捕获失败及字段／报告截断 SHALL 可见，不以有界前缀伪称完整历史。

已有可选回应 trace SHALL 保留不打开诊断窗口也能按有效日志模式使用的入口，将每 Comp 的永久 64 条前缀改为每 Comp 每 60 个真实秒最多 64 次输出尝试。到额后计抑制，下一时间窗的第一个真实结果自动恢复输出并带前窗抑制摘要，不回放已略过的日志；详细关闭期间发生结果重开该 Comp 的下次详细预算。单调时间仅用于诊断限流，不控制回应机会。窗口关闭、清空或录制起止不重置业务 owner／冷却，也不借此重置独立日志额度。

UI 成本 SHALL 保持 Enabled 开窗有界 32 Host pass，非 FPS、非固定 samples 数。ptrace／ltrace、必要故障去重及几何工具继续各自现行的预算和释放条件，不与回应 ring／限流合并。

已保存回应证据的技术正文 SHALL 仅在实际请求 `Text()` 时格式化，并在该证据对象内复用单份文本；新增字段、截断计数／字段名等实质变更 SHALL 使缓存失效。缓存随原证据对象由覆盖、清空及原 owner 生命周期释放，不增加全局字典或第二份记录 ring。录制状态头与当前读取／复制状态仍由原 owner 每次组合，历史最新优先、时间显示和反馈白名单／UTF-8 上限不变。

同一录制owner可保一份可替换的最近复核／槽转换／停止快照，标为维护观察而非决定历史；它不增加已结算observed／retained／overwritten计数，不改写64条历史记录。未录制不保该detached快照；停止保留、新录制／清空／Game更换沿原生命周期释放。维护捕获失败仍进入原capture_failed／截断统计，不影响业务或停止清理。

工具舞台的目标调用、布局／绘制、文档事务、合成／导出与通信 SHALL按各自实际同步elapsed及输入身份解释；名称含Cpu不自动构成独立CPU测量，bake等待不当GPU执行时间。K4只支持消除同一证据正文的重复格式化；K5、普通游戏增量、捕获分配／GC／GPU／音频／FPS等未测量项保持未知，本地已核与用户待验分列。

#### Scenario: 提前关闭成本窗口
- **WHEN** 采样不足32pass而关闭
- **THEN** 先drain已完成样本再释放，给partial与真实计数；零样本不称低成本，重叠统计不相加为帧总耗时

#### Scenario: 反复读取同一技术正文
- **WHEN** 保存事实未变且再次请求Text()
- **THEN** 复用该证据对象的文本；新增字段或截断事实后失效，反馈白名单与上限保持

#### Scenario: 录制超过保留容量
- **GIVEN** 正在录制同一个稳定主体且已保留 64 条结果
- **WHEN** 原 owner 正常结算下一条结果
- **THEN** 保留最新结果、覆盖最旧并增加覆盖数，状态仍为 Recording
- **AND** 不重抽、不补回应、不重建 owner，也不把被覆盖部分称为完整记录

#### Scenario: 日志已达到本窗配额
- **WHEN** 详细模式有效且同一 Comp 的本 60 秒窗已尝试输出 64 条
- **THEN** 后续结果累计为限流抑制，相应内存观察继续
- **AND** 下一时间窗有真实结果时恢复有界输出；不要求玩家关日志后等一次回应或重开窗口来恢复

### Requirement: DIAG-05 证据按身份与层使用
源码／引用编译／中立核心／生产源平台double／Scribe替身文件／Host绘制／原生运行／玩家听感 SHALL分开。2026-10-28对US ea610fa／FL833c14f4的RC级总体接受按原身份保留；缺逐包记录不得补记逐项PASS或FAIL，也不得据此撤销总体接受、增加本次文档／RC准备前置门或要求重跑已接受性能／十五矩阵。未来实际受改行为仍按其具体影响取得必要证据。文档Scenario不是新增执行case或已经运行证据。
#### Scenario: Host或原生调用返回成功
- **WHEN** 只有对应层的实际记录
- **THEN** 不外推真实Config／原生输入／听见；历史性能接受保持原配对身份且不因本次文档重验

### Requirement: DIAG-06 玩家入口与显式录制

US SHALL 从现有“诊断与依赖”页提供回应诊断入口，在有当前地图、正常前置依赖可用的 Release／Dev 中可读，不要求 DevMode 或详细日志；无地图时准确说明不可观察。原 Debug Action 与既有合法诊断 source／Host 用途 SHALL 保留原条件，不新增录制采用门槛。

打开窗口 SHALL 只开始阅读。面板内搜索与点击持有独立 browsing Pawn，不依赖原版选中，也不调用 Select 作为副作用；没有成功快照仍可显式 Start 合法对象。显式开始记录固定此刻浏览的一个合法目标，展示稳定身份和正在录制状态；浏览 B 时可继续录制 A，Stop 明确作用于 A，浏览／镜头／搜索／折叠不暗中切换录制目标。停止 SHALL 冻结当前证据并释放目标引用，清空仅清非活动的诊断数据；新开始明确替换上次记录。上述动作 SHALL 不改变原版选择、不生成业务机会、不重新采事实／随机、不调用输出、清冷却、重建业务 owner 或写入玩家配置／存档。

窄屏 SHALL 按对象列表→对象详情→技术全文阅读；每视图一个主要正文滚动区，返回保适用位置。宽屏有足够宽度时并列列表与详情。详情先展示已知结论、真实已保存事件与原因，再提供完整技术入口；字段来源与 PreviousEvaluation／PreviousDispatch／Unknown 分开，不漏 Rules/PreviousEvaluation。技术正文是正常可选取的只读多行文本，不用小内嵌框或固定两行高度；完整已捕获字段、缺失／截断和单目标最近64条均可读，复制反馈仍沿 DIAG-07 的白名单与上限。底部固定紧凑 Start／Stop、复制反馈及次要清空；独立锁定窗没有假列表返回。模拟 tick 或按60 tick换算的秒贴相应时间值，交互真实秒历史截止另标。

主窗关闭 SHALL 结束阅读、级联关闭详情并停止录制；同一 Game 内保一份有界 detached 证据，重开可复制而不自动录制。对象失效／换地图 SHALL 停止并给原因，保留下来的数据标原对象／原地图。退回主菜单或 Game 重建 SHALL 清除保留数据；无活动窗口／录制时不保 native 对象或继续采集。

头顶标记 SHALL 是 US 自有只读屏幕控件：原诊断 owner 供应已缓存 glyph／状态色，游戏适配仅将原世界锚点／描边偏移投影到逻辑 GUI，游戏与工作台样例共用同一控件实现及作者定义。绘制保合法 AfterMainTabs、当前 map／tracked-map 门、逐 Pawn 失败隔离和有界日志，不放回 Comp.PostDraw，不新增点击选择／锁定／录制。session关闭释放共用绘制资源；不为每 Pawn 建 Host，不新增每帧业务 snapshot、第二 Pawn 索引或全图业务扫描。

#### Scenario: 不启开发模式开始排查
- **GIVEN** 玩家在地图内，未启 DevMode，详细日志关闭
- **WHEN** 从诊断页打开窗口、查看一个对象并开始记录
- **THEN** 普通窗口可用，明确显示录制对象与状态，不更改日志设置或产生一次额外回应

#### Scenario: 复现中切选另一对象
- **WHEN** A 正在录制而玩家在面板浏览 B 或移动镜头
- **THEN** 阅读可跟随 B，录制仍为 A，状态持续说明目标；必须停止并明确开始新记录才能换目标

#### Scenario: 关窗后取得已记录证据
- **WHEN** 玩家关闭主窗后在同一 Game 中重新打开
- **THEN** 上次记录为 Stopped(PanelClosed)，有界证据仍可复制，详情引用已释放，不自动恢复录制

#### Scenario: 只绘制已缓存屏幕标记
- **WHEN** 合法屏幕绘制回调投影当前诊断对象
- **THEN** 同一US控件消费缓存glyph／状态色及逻辑GUI锚点，不新建每Pawn Host或触发选择／录制；会话关闭释放绘制资源

#### Scenario: 上次地图与新游戏不能混用
- **WHEN** 换地图或载入另一游戏
- **THEN** 换图停止的数据标原 map；Game 重建清除旧证据，不把重复 Pawn 数字 ID 合并为同一段记录

### Requirement: DIAG-07 有界反馈复制

US SHALL 提供显式“复制反馈”，从同一已保存观察修订生成 `usdiag-feedback/1`，不读取原始日志或重新触发业务。报告 SHALL 携实际载入 US／FL 身份、可用的运行版本／数据阶段、稳定主体与观察范围、原请求／无请求和四回执、实际计数／限流／缺失／读取失败／旧值状态。尚未评估、NotCaptured、Unavailable、Redacted 与空的成功结果 SHALL 分开；未获得的运行版本不得用目标引用版本冒充。

报告 SHALL 仅导出白名单、受界限字段，UTF-8 最大 64 KiB；每字段最多 256 字符、集合最多 16 项、每条可选详细文本最多 4096 字符，超限明确标字段截断或省略记录数。必需头部与缺失说明先保，正文优先最新完整记录。默认不含自定义姓名、私人路径、异常 message／stack、凭据、完整配置或原始玩家日志；已有字段编码不冒充通用脱敏。

复制 SHALL 仅在显式点击时写剪贴板，不自动写文件、上传或发送。只有 native 写调用正常返回才反馈已复制；失败保记录、给阶段和可解释失败，不显示已发送或成功。详细日志关闭、几何能力不可用、未录制或暂时没有回应 SHALL 不阻止生成如实状态摘要。

#### Scenario: 首次评估前复制状态
- **WHEN** 目标尚未评估且玩家复制反馈
- **THEN** 报告准确标尚未评估／无本次历史，动作截止与回执不可用；不把缺失当作 0、NotRequested 的一次决定或 Rejected

#### Scenario: 有读失败或覆盖发生
- **WHEN** 最后成功快照已旧、部分记录已覆盖或捕获失败
- **THEN** 报告携成功时间、失败／覆盖数和当前观察状态；旧值与截断仍可交付，但不能称完整当前结果

#### Scenario: 日志或复制出口失败
- **WHEN** 详细日志关闭／sink 失败，或本次剪贴板调用失败
- **THEN** 已结算回应与内存记录保留；日志失败不阻断报告准备，复制失败不撤销记录或重放业务

