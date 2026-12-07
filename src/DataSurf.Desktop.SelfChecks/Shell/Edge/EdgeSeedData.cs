using System.Security.Cryptography;
using System.Text;

namespace DataSurf.Desktop.SelfChecks.Shell.Edge;

/// <summary>
/// CORE-EDGE UI 取证的确定性种子数据与哈希/十六进制辅助。
/// 文本 1,000,000 字符、二进制 8,000,000 字节均由固定种子生成，
/// 同一轮内“源 → 库 → 网格/查看器”按这份内存源逐字节比对。
/// </summary>
internal static class EdgeSeedData
{
    public const int LobTextLength = 1_000_000;
    public const int BlobByteLength = 8_000_000;

    private static readonly char[] Alphabet = "abcdefghijklmnopqrstuvwxyz".ToCharArray();

    private static string? _lobText;
    private static byte[]? _blob;

    /// <summary>1 MB 确定性长文本：前缀“中文-”后循环字母，总长 1,000,000 字符。</summary>
    public static string LobText => _lobText ??= BuildLobText();

    /// <summary>8 MB 确定性随机字节（固定种子，非密码学用途）。</summary>
    public static byte[] Blob => _blob ??= BuildBlob();

    /// <summary>矩阵基准控制字节：NUL、换行、UTF-8 BOM、ASCII、NUL、非 ASCII。</summary>
    public static byte[] ControlBytes { get; } =
    [
        0x00, 0x0A, 0xEF, 0xBB, 0xBF, 0x41, 0x00, 0x42, 0xC4, 0xE3, 0xBA, 0xC3,
    ];

    /// <summary>字节数组的 SHA256，大写十六进制。</summary>
    public static string Sha256Hex(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    /// <summary>字节数组的纯十六进制，大写、无分隔符。</summary>
    public static string Hex(byte[] bytes) => Convert.ToHexString(bytes);

    private static string BuildLobText()
    {
        const string prefix = "中文-";
        var builder = new StringBuilder(LobTextLength);
        builder.Append(prefix);
        var index = 0;
        while (builder.Length < LobTextLength)
        {
            builder.Append(Alphabet[index % Alphabet.Length]);
            index += 1;
        }

        return builder.ToString(0, LobTextLength);
    }

    private static byte[] BuildBlob()
    {
        var random = new Random(20261207);
        var bytes = new byte[BlobByteLength];
        random.NextBytes(bytes);
        return bytes;
    }
}
