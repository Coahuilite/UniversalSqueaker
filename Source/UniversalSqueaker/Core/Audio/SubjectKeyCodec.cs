using System.Collections.Generic;
using System.Text;

namespace UniversalSqueaker.Kernel;

// The wire spelling also covers old AudioDomain components with unpaired surrogates.
// Keep the byte rules identical in the BCL Core, Authoring and offline readers.
internal static class SubjectKeyCodec
{
    private static bool IsUnreserved(char c)
        => (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')
            || c == '-' || c == '.' || c == '_' || c == '~';

    private const string HexUpper = "0123456789ABCDEF";

    /// <summary>UTF-8 形式编码（扩展至孤立代理项的三字节序列，等价 WTF-8）：
    /// 代理对 → 四字节（补充平面）；孤立高/低代理项 → 三字节；其余 BMP → 1/2/3 字节。
    /// 码点与码元序列一一对应 → 不同分量值（含孤立代理项 vs 真实 U+FFFD）永不产生同一规范键。</summary>
    internal static void AppendSegment(StringBuilder builder, string value)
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
    internal static bool TryDecodeSegment(string value, int start, int end, out string result)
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
