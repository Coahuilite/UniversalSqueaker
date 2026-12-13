using System;
using System.Collections.Generic;
using System.Text;

namespace UniversalSqueaker.Kernel;

/// <summary>
/// L0 统一主体域身份（UNIFIED-SUBJECT-DESIGN §3.1）：类别身份 <c>(Host, Target, SubTarget)</c>，
/// 纯 BCL 值、序数身份（StringComparer.Ordinal 相等/哈希/排序）、有界无歧义规范编码
/// （自实现百分号编码器：有效 Unicode 含补充平面全分量转义，'/'、':'、'%' 与非 ASCII 一律 %XX，
/// 不经 <c>Uri.EscapeDataString</c>——无 net472 32766 字符异常——双目标逐字一致）。
/// <para>不替代实例 token：采集事实的实例身份（如 SubjectKey）与本值正交；本值绝不进入 Scribe，
/// HostProfile 永不进入音频池。</para>
/// <para><c>default(SubjectDomain)</c> 是非法态：<see cref="IsValid"/> == false；
/// <see cref="TargetRoot"/> 对非法态与 HostProfile 在求值期抛 <see cref="InvalidOperationException"/>。</para>
/// <para>与旧 <see cref="AudioDomain"/> 的桥接单射：Pawn 家族 → Host 恰为 <c>"Pawn"</c>；
/// NonPawn → Host 为 <c>LegacyNonPawnHostPrefix + namespace</c>。该前缀按历史语义保留——作者工厂
/// 仅拒绝以它开头的 Host（<c>':'</c> 字符本身合法，如 <c>mod:world</c> 可正常声明），因此旧
/// Pawn/NonPawn 两空间（含与 Pawn 同名的 namespace）不被挤成同一身份，且规范编码不合并任何
/// 两种可达旧键（孤立代理项按三字节序列编码，与真实 U+FFFD 不同码）。旧键桥接逐字保留组件，
/// 不反向收紧旧键；作者工厂对<b>新</b>键拒绝孤立代理项。代理项保全编码只在<b>既有桥接键</b>这一面生效
/// （旧 <see cref="AudioDomain.ToString"/> 的 <c>Uri.EscapeDataString</c> 字节面是池键/entryKey/tools
/// 锚点的 ABI，本批逐字未改，也不承担代理项单射）。</para>
/// <para>路由身份（PR #2 返审裁定 1/6）：本值只有类别三段，<b>原生 Def 的 packageId 永不拼入键</b>——
/// 来源（Core／官方 DLC／第三方／未知与包名、包 ID）只作为 <c>UsRaceIdentity</c>／<c>UsXenotypeIdentity</c>
/// 的独立事实由目录发布，Target 与 SubTarget 各取自己的元数据，不从标签反推包，也不另建第二套路由表或
/// 第二个 origin。回桥有两个形：<see cref="ToAudioDomain"/> 保留原抛出错形的语义，
/// <see cref="TryToAudioDomain"/> 是非抛出形，供需要旧域入参的调用点按形态跳过。</para>
/// </summary>
public readonly struct SubjectDomain : IEquatable<SubjectDomain>
{
    /// <summary>Pawn 家族的保留统一 Host 身份（对齐 SqueakerRuntime 现有 "Pawn" 宿主名）。</summary>
    public const string PawnHost = "Pawn";
    /// <summary>旧 NonPawn 域的精确历史前缀：仅此字面前缀具有桥接语义并在作者工厂中被拒；
    /// Host 其余位置的 ':' 合法。</summary>
    public const string LegacyNonPawnHostPrefix = "NonPawn:";
    /// <summary>作者工厂单段长度上限（UTF-16 字符）。旧键桥接不受此限（不反向收紧旧键）。</summary>
    public const int MaxComponentLength = 256;

    private readonly string? host;
    private readonly string? target;
    private readonly string? subTarget;

    // 桥接/解析专用：逐字保留组件（历史合法键可含空串 xeno、未 trim 的 raw 构造值）。
    // 尾参仅作重载消歧：null 可空性与严格构造函数同形，C# 重载解析不区分标注。
    private SubjectDomain(string? host, string? target, string? subTarget, byte rawBridge)
    {
        this.host = host;
        this.target = target;
        this.subTarget = subTarget;
    }

    /// <summary>作者构造：严格校验三段（非空、已 trim、无控制字符、无孤立代理项、
    /// ≤ <see cref="MaxComponentLength"/>；Host 另拒以历史桥接前缀 <c>"NonPawn:"</c> 开头）。
    /// subTarget 传 null 表示无子域。</summary>
    public SubjectDomain(string host, string target, string? subTarget = null)
    {
        this.host = CheckAuthoringComponent(host, nameof(host), rejectLegacyBridgePrefix: true);
        this.target = CheckAuthoringComponent(target, nameof(target), rejectLegacyBridgePrefix: false);
        this.subTarget = subTarget == null ? null : CheckAuthoringComponent(subTarget, nameof(subTarget), rejectLegacyBridgePrefix: false);
    }

    // 桥接/解析与 HostProfile 工厂共用的同程序集入口（作者面只有严格构造函数）。
    internal static SubjectDomain Raw(string? host, string? target, string? subTarget) => new(host, target, subTarget, 0);

    internal static string CheckAuthoringComponent(string value, string name, bool rejectLegacyBridgePrefix)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("SubjectDomain component must not be null, empty or whitespace: " + name, name);
        if (value != value.Trim())
            throw new ArgumentException("SubjectDomain component must not have leading or trailing whitespace: " + name, name);
        if (value.Length > MaxComponentLength)
            throw new ArgumentException("SubjectDomain component exceeds " + MaxComponentLength + " UTF-16 characters: " + name, name);
        if (rejectLegacyBridgePrefix && value.StartsWith(LegacyNonPawnHostPrefix, StringComparison.Ordinal))
            throw new ArgumentException("SubjectDomain host must not start with the reserved historical NonPawn bridge prefix: " + name, name);
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            if (char.IsControl(c))
                throw new ArgumentException("SubjectDomain component must not contain control characters: " + name, name);
            if (char.IsSurrogate(c))
            {
                // 新键要求良构 Unicode：代理对允许（含补充平面），孤立代理项拒绝。旧桥接不受此限。
                if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1])) i++;
                else throw new ArgumentException("SubjectDomain component must not contain lone surrogates: " + name, name);
            }
        }
        return value;
    }

    public bool IsValid => host != null && target != null;
    public string Host => host ?? "";
    public string Target => target ?? "";
    public string? SubTarget => subTarget;

    public bool IsHostProfile => IsValid && target!.Length == 0 && subTarget == null;
    public bool IsTargetOnly => IsValid && target!.Length > 0 && subTarget == null;
    public bool HasSubTarget => IsValid && subTarget != null;

    /// <summary><see cref="TargetRoot"/> 的非抛出形：非法态与 HostProfile 返回 false 并给 default，
    /// 其余返回真目标根（无子域时即自身）。供音链与持续复核在事件入口做一次可复用的
    /// typed 域映射（配合 typed 相等判定 <c>root != exact</c> 决定是否另有精确层），
    /// 不让退化的非法旧域在直调用法中抛错。</summary>
    public bool TryTargetRoot(out SubjectDomain root)
    {
        if (!IsValid || IsHostProfile) { root = default; return false; }
        root = subTarget == null ? this : Raw(host, target, null);
        return true;
    }

    /// <summary>精确域即自身；与 <see cref="TargetRoot"/> 成对使用以显式区分求值层级（P0-2）。</summary>
    public SubjectDomain ExactDomain => this;

    /// <summary>音频常规后备 / 模块末级回退 / 能力查表的锚点，对 Target-only 幂等；
    /// 非法态与 HostProfile 无目标根，求值期抛错（P0-2 守卫）。</summary>
    public SubjectDomain TargetRoot
    {
        get
        {
            if (!IsValid || IsHostProfile)
                throw new InvalidOperationException("HostProfile or default SubjectDomain has no TargetRoot.");
            return subTarget == null ? this : Raw(host, target, null);
        }
    }

    /// <summary>仅配置继承的一层祖先（绝不进入音频池）：SubTarget → Target；Target → HostProfile；
    /// HostProfile 与非法态无祖先。</summary>
    public SubjectDomain? ConfigAncestor
    {
        get
        {
            if (!IsValid || IsHostProfile) return null;
            return subTarget != null
                ? Raw(host, target, null)
                : Raw(host, "", null);
        }
    }

    /// <summary>旧音频域 → 统一类别身份（单射、无损，见类型注释）。
    /// null/空 race 的退化旧构造（含 default(AudioDomain)）投影为非法态：不虚构身份，
    /// 也不冒充合法的 HostProfile。组件值逐字保留（历史 raw 键不反向收紧）。</summary>
    public static SubjectDomain FromAudioDomain(AudioDomain legacy)
    {
        if (legacy.Family is AudioDomainFamily.Thing or AudioDomainFamily.WorldObject)
            return Raw(legacy.Host, legacy.ObjectTarget!, null);
        if (legacy.IsNonPawn)
            return Raw(LegacyNonPawnHostPrefix + legacy.ObjectNamespace!, legacy.ObjectTarget!, null);
        if (string.IsNullOrEmpty(legacy.Race.DefName)) return default;
        string? sub = legacy.Xenotype is { } xenotype ? xenotype.DefName ?? "" : null;
        return Raw(PawnHost, legacy.Race.DefName, sub);
    }

    /// <summary>统一类别身份 → 旧音频域：桥接形态无损往返；Host 无旧域形态
    /// （新作者宿主如 "WorldObject"/第三方 id）、HostProfile 或带子域的桥接宿主（旧 NonPawn 无 child，
    /// 静默丢弃会合并键）一律抛错，绝不静默折叠身份。非法态返回 default(AudioDomain)。
    /// 与 <see cref="TryToAudioDomain"/> 共用同一处旧形构造（<see cref="LegacyPawnForm"/> 与
    /// <see cref="AudioDomain.HasLegacyNonPawnForm"/>），因此不存在第二套桥接判据。</summary>
    public AudioDomain ToAudioDomain()
    {
        if (!IsValid) return default;
        if (IsHostProfile)
            throw new InvalidOperationException("HostProfile has no legacy AudioDomain equivalent and never enters audio pools.");
        if (host == PawnHost)
            return LegacyPawnForm(target!, subTarget);
        if (host!.StartsWith(LegacyNonPawnHostPrefix, StringComparison.Ordinal))
        {
            if (host.Length == LegacyNonPawnHostPrefix.Length || subTarget != null)
                throw new InvalidOperationException("SubjectDomain host carries the historical NonPawn prefix without a legacy NonPawn form: " + host);
            return AudioDomain.NonPawn(host.Substring(LegacyNonPawnHostPrefix.Length), target!);
        }
        throw new InvalidOperationException("SubjectDomain host has no legacy AudioDomain equivalent: " + host);
    }

    /// <summary><see cref="ToAudioDomain"/> 的非抛出形（PR #2 返审裁定 1/6）：需要旧 <see cref="AudioDomain"/>
    /// 入参的调用点（旧池查询、<c>Func&lt;AudioDomain,string,bool&gt;</c> 选择回调、旧配置行）用本形取值，
    /// 从而按形态跳过而非捕获异常。返回 false 且 <paramref name="legacy"/> 为 <c>default(AudioDomain)</c>
    /// 的形态：非法态（含 <c>default(SubjectDomain)</c> 与旧退化空 race 的投影）、HostProfile（永不入音频池）、
    /// 无旧域形态的宿主（未来 Thing/WorldObject 或第三方作者宿主）、只剩历史前缀的桥接宿主、
    /// 带子域的旧 NonPawn 宿主（旧对象域无 child），以及旧构造本身不接受的分量形态
    /// （空白或未 trim 的命名空间/目标）。返回 true 时值与 <see cref="ToAudioDomain"/> 逐字相同，
    /// 故旧可表示键的 <c>FromAudioDomain → TryToAudioDomain</c> 往返与旧池键/序列化字节全部不变；
    /// 本形既不抛错也不静默折叠身份，更不反向收紧历史 raw 分量。</summary>
    public bool TryToAudioDomain(out AudioDomain legacy)
    {
        legacy = default;
        if (!IsValid || IsHostProfile) return false;
        if (host == PawnHost)
        {
            legacy = LegacyPawnForm(target!, subTarget);
            return true;
        }
        if (!host!.StartsWith(LegacyNonPawnHostPrefix, StringComparison.Ordinal)) return false;
        if (host.Length == LegacyNonPawnHostPrefix.Length || subTarget != null) return false;
        string bridgeNamespace = host.Substring(LegacyNonPawnHostPrefix.Length);
        if (!AudioDomain.HasLegacyNonPawnForm(bridgeNamespace, target!)) return false;
        legacy = AudioDomain.NonPawn(bridgeNamespace, target!);
        return true;
    }

    /// <summary>Pawn 家族的旧键构造（To/Try 两形共用的唯一出处，直接落到
    /// <see cref="AudioDomain.LegacyRaceForm"/>）：目标即 raceDefName，子域即 xenotypeDefName，
    /// 两维度各自取值、互不派生。空串子域是历史 raw xeno 键的形态，保留为"有子域"（root ≠ exact），
    /// 不得当成无子域（见 <see cref="FromAudioDomain"/>）。</summary>
    private static AudioDomain LegacyPawnForm(string target, string? subTarget)
        => AudioDomain.LegacyRaceForm(target, subTarget);

    /// <summary>有界无歧义规范编码：<c>enc(host)/enc(target)[/enc(sub)]</c>。
    /// 分量仅由作者工厂保证 ≤256 与良构 Unicode；桥接值长度不设上限且编码永不抛错。
    /// 不同分量值 → 不同规范键：'/'、'%'、':'、控制字符、非 ASCII、孤立代理项全部转义且互不同码
    /// （孤立代理项按三字节序列，真实 U+FFFD 按自身三字节，不再碰撞；补充平面按四字节）。
    /// "H/T"（无子域）、"H/T/"（空串子域，仅旧 raw xeno 桥接可达）、"H/"（HostProfile）三形态可区分。
    /// 这是内核规范身份；FL 安全 UI 行键编码器属 UI 席位（CE-13），非本值职责。</summary>
    public string CanonicalKey
    {
        get
        {
            if (!IsValid) throw new InvalidOperationException("Invalid SubjectDomain has no canonical key.");
            var builder = new StringBuilder(host!.Length + target!.Length + (subTarget?.Length ?? 0) + 2);
            AppendPercentEncoded(builder, host);
            builder.Append('/');
            if (target.Length > 0 || subTarget != null)
            {
                AppendPercentEncoded(builder, target);
                if (subTarget != null)
                {
                    builder.Append('/');
                    AppendPercentEncoded(builder, subTarget);
                }
            }
            return builder.ToString();
        }
    }

    /// <summary>严格规范解析：仅接受 <see cref="CanonicalKey"/> 文法——至多两个裸 '/'（1 个 = Host/Target，
    /// 2 个 = 含子域），段内仅允许未保留字符与完整 <c>%XX</c> 三元组，字节流必须是本编码器的有效序列
    /// （含三字节孤立代理项序列；拒绝 C0/C1/F5+/F4 越界、过长形式与残缺转义）。
    /// 主机段解码后非空；"H//S"、超两段裸分隔符、任何坏 '%' 或坏字节序列拒绝。
    /// 往返律：<c>TryParse(v.CanonicalKey) == v</c> 对全部合法值（含旧桥接值）成立。</summary>
    public static bool TryParse(string? value, out SubjectDomain domain)
    {
        domain = default;
        // 显式 null/Length 判定：net472 的 IsNullOrEmpty 无 NotNullWhen 标注，不可用于流收窄。
        if (value == null || value.Length == 0) return false;
        int first = value.IndexOf('/');
        if (first < 0) return false;
        int second = value.IndexOf('/', first + 1);
        if (!TryDecodeSegment(value, 0, first, out string hostPart) || hostPart.Length == 0) return false;
        if (second < 0)
        {
            if (!TryDecodeSegment(value, first + 1, value.Length, out string targetPart)) return false;
            domain = Raw(hostPart, targetPart, null); // targetPart 可为空串：即 HostProfile。
            return true;
        }
        if (!TryDecodeSegment(value, first + 1, second, out string targetPart2) || targetPart2.Length == 0) return false;
        if (value.IndexOf('/', second + 1) >= 0) return false;
        if (!TryDecodeSegment(value, second + 1, value.Length, out string subPart)) return false;
        domain = Raw(hostPart, targetPart2, subPart);
        return true;
    }

    /// <summary>序数排序：非法态最先（null 分量在前），随后 Host、Target、SubTarget 逐段 Ordinal。
    /// 与 <see cref="AudioDomains.Compare"/> 同族，供后续 roster/持久化窗口稳定枚举使用。</summary>
    public static int Compare(SubjectDomain left, SubjectDomain right)
    {
        int byHost = CompareNullFirst(left.host, right.host);
        if (byHost != 0) return byHost;
        int byTarget = CompareNullFirst(left.target, right.target);
        if (byTarget != 0) return byTarget;
        return CompareNullFirst(left.subTarget, right.subTarget);
    }

    private static int CompareNullFirst(string? left, string? right)
    {
        if (left == null) return right == null ? 0 : -1;
        if (right == null) return 1;
        return string.CompareOrdinal(left, right);
    }

    public bool Equals(SubjectDomain other)
        => ComponentEquals(host, other.host) && ComponentEquals(target, other.target) && ComponentEquals(subTarget, other.subTarget);
    public override bool Equals(object? obj) => obj is SubjectDomain other && Equals(other);
    public override int GetHashCode()
    {
        unchecked
        {
            int hash = host == null ? 0 : StringComparer.Ordinal.GetHashCode(host);
            hash = (hash * 397) ^ (target == null ? 0 : StringComparer.Ordinal.GetHashCode(target));
            hash = (hash * 397) ^ (subTarget == null ? 0 : StringComparer.Ordinal.GetHashCode(subTarget));
            return hash;
        }
    }
    private static bool ComponentEquals(string? left, string? right)
        => left == right || (left != null && right != null && string.Equals(left, right, StringComparison.Ordinal));
    public static bool operator ==(SubjectDomain left, SubjectDomain right) => left.Equals(right);
    public static bool operator !=(SubjectDomain left, SubjectDomain right) => !left.Equals(right);

    /// <summary>非法态渲染为空串（诊断安全：绝不在 ToString 抛错）；合法态即规范键。</summary>
    public override string ToString() => IsValid ? CanonicalKey : "";

    // ---- 有界百分号编解码器（纯手写位运算，无任何 Encoding/Uri API 依赖，双目标逐字一致） ----

    private static bool IsUnreserved(char c)
        => (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')
            || c == '-' || c == '.' || c == '_' || c == '~';

    private const string HexUpper = "0123456789ABCDEF";

    /// <summary>UTF-8 形式编码（扩展至孤立代理项的三字节序列，等价 WTF-8）：
    /// 代理对 → 四字节（补充平面）；孤立高/低代理项 → 三字节；其余 BMP → 1/2/3 字节。
    /// 码点与码元序列一一对应 → 不同分量值（含孤立代理项 vs 真实 U+FFFD）永不产生同一规范键。</summary>
    private static void AppendPercentEncoded(StringBuilder builder, string value)
    {
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            if (IsUnreserved(c))
            {
                builder.Append(c);
                continue;
            }
            if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
            {
                int cp = 0x10000 + ((c - 0xD800) << 10) + (value[i + 1] - 0xDC00);
                AppendByte(builder, (byte)(0xF0 | (cp >> 18)));
                AppendByte(builder, (byte)(0x80 | ((cp >> 12) & 0x3F)));
                AppendByte(builder, (byte)(0x80 | ((cp >> 6) & 0x3F)));
                AppendByte(builder, (byte)(0x80 | (cp & 0x3F)));
                i++;
                continue;
            }
            if (c < 0x80) AppendByte(builder, (byte)c);
            else if (c < 0x800)
            {
                AppendByte(builder, (byte)(0xC0 | (c >> 6)));
                AppendByte(builder, (byte)(0x80 | (c & 0x3F)));
            }
            else
            {
                AppendByte(builder, (byte)(0xE0 | (c >> 12)));
                AppendByte(builder, (byte)(0x80 | ((c >> 6) & 0x3F)));
                AppendByte(builder, (byte)(0x80 | (c & 0x3F)));
            }
        }
    }

    private static void AppendByte(StringBuilder builder, byte value)
    {
        builder.Append('%').Append(HexUpper[value >> 4]).Append(HexUpper[value & 0x0F]);
    }

    /// <summary>严格段解码：仅未保留字符与完整 %XX 三元组；其余（裸空格、裸控制字符、残缺或坏十六进制
    /// 转义、非本编码器的字节序列）一律拒绝。</summary>
    private static bool TryDecodeSegment(string value, int start, int end, out string result)
    {
        result = "";
        var bytes = new List<byte>();
        for (int i = start; i < end; i++)
        {
            char c = value[i];
            if (c == '%')
            {
                if (i + 2 >= end || !TryHexDigit(value[i + 1], out int hi) || !TryHexDigit(value[i + 2], out int lo)) return false;
                bytes.Add((byte)((hi << 4) | lo));
                i += 2;
                continue;
            }
            if (!IsUnreserved(c)) return false;
            bytes.Add((byte)c);
        }
        return TryDecodeEncodedBytes(bytes, out result);
    }

    /// <summary>严格解码本编码器字节文法：1 字节 ASCII；2 字节 C2–DF（拒过长）；
    /// 3 字节 E0–EF（E0 拒过长，ED 全段允许以还原孤立代理项）；4 字节 F0–F4（F0 拒 <U+10000，
    /// F4 拒 >U+10FFFF）。C0/C1/F5–FF 作首字节拒绝。四字节序列还原为代理对，三字节 ED 序列
    /// 还原为孤立代理项码元，两者与彼此及与 U+FFFD 均不同码。</summary>
    private static bool TryDecodeEncodedBytes(List<byte> bytes, out string result)
    {
        result = "";
        var builder = new StringBuilder(bytes.Count);
        for (int i = 0; i < bytes.Count; i++)
        {
            byte b = bytes[i];
            if (b < 0x80) { builder.Append((char)b); continue; }
            if (b >= 0xC2 && b <= 0xDF)
            {
                if (i + 1 >= bytes.Count || !IsContinuation(bytes[i + 1])) return false;
                builder.Append((char)(((b & 0x1F) << 6) | (bytes[i + 1] & 0x3F)));
                i++;
                continue;
            }
            if (b >= 0xE0 && b <= 0xEF)
            {
                if (i + 2 >= bytes.Count) return false;
                byte b2 = bytes[i + 1], b3 = bytes[i + 2];
                int low = b == 0xE0 ? 0xA0 : 0x80;
                if (b2 < low || b2 > 0xBF || !IsContinuation(b3)) return false;
                builder.Append((char)(((b & 0x0F) << 12) | ((b2 & 0x3F) << 6) | (b3 & 0x3F)));
                i += 2;
                continue;
            }
            if (b >= 0xF0 && b <= 0xF4)
            {
                if (i + 3 >= bytes.Count) return false;
                byte b2 = bytes[i + 1];
                int low2 = b == 0xF0 ? 0x90 : 0x80;
                int high2 = b == 0xF4 ? 0x8F : 0xBF;
                if (b2 < low2 || b2 > high2 || !IsContinuation(bytes[i + 2]) || !IsContinuation(bytes[i + 3])) return false;
                int cp = ((b & 0x07) << 18) | ((b2 & 0x3F) << 12) | ((bytes[i + 2] & 0x3F) << 6) | (bytes[i + 3] & 0x3F);
                cp -= 0x10000;
                builder.Append((char)(0xD800 + (cp >> 10)));
                builder.Append((char)(0xDC00 + (cp & 0x3FF)));
                i += 3;
                continue;
            }
            return false; // C0/C1 过长、F5+/FE/FF 非法首字节、裸 continuation。
        }
        result = builder.ToString();
        return true;
    }

    private static bool IsContinuation(byte value) => value >= 0x80 && value <= 0xBF;

    private static bool TryHexDigit(char value, out int digit)
    {
        if (value >= '0' && value <= '9') { digit = value - '0'; return true; }
        if (value >= 'a' && value <= 'f') { digit = value - 'a' + 10; return true; }
        if (value >= 'A' && value <= 'F') { digit = value - 'A' + 10; return true; }
        digit = 0;
        return false;
    }
}

/// <summary>
/// 统一域身份工厂（§3.1 的 HostProfile/Target/SubTarget 语义命名；C# 不允许静态方法与同名
/// 属性共存于一个类型，故工厂落本静态类，属性面在 <see cref="SubjectDomain"/> 上）。
/// 作者可用 Target 与 SubTarget 两种形态；HostProfile 是隐藏配置层（§3.3 第 4 步），
/// 仅供内核配置路径使用。
/// </summary>
public static class SubjectDomains
{
    /// <summary>宿主默认配置层（隐藏能力；0.6.x 玩家 UI 不暴露，永不入音频池）。</summary>
    public static SubjectDomain HostProfile(string host)
        => SubjectDomain.Raw(SubjectDomain.CheckAuthoringComponent(host, "host", rejectLegacyBridgePrefix: true), "", null);

    /// <summary>目标根形态（Target 作者层绑定）。</summary>
    public static SubjectDomain Target(string host, string target) => new SubjectDomain(host, target);

    /// <summary>精确子目标形态（Exact SubTarget 作者层绑定）。</summary>
    public static SubjectDomain SubTarget(string host, string target, string subTarget) => new SubjectDomain(host, target, subTarget);
}
