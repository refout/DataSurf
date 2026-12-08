using System.Text.Json;
using DataSurf.Abstractions;

namespace DataSurf.Core.Tunneling;

/// <summary>
/// 已知主机指纹。首次连接必须确认后记录；指纹变化一律视为风险并拒绝。
/// 文件只存主机、端口与 SHA256 指纹，不含任何凭据。
/// </summary>
public sealed class KnownHosts
{
    private readonly string _path;
    private readonly Dictionary<string, string> _entries;

    /// <summary>从指定文件加载已知主机指纹；文件缺失或损坏时按空表处理。</summary>
    /// <param name="path">指纹记录文件的路径。</param>
    public KnownHosts(string path)
    {
        _path = path;
        _entries = Load(path);
    }

    /// <summary>默认位置：%APPDATA%/DataSurf/known_hosts.json（非 Windows 走 $HOME/.config/DataSurf）。</summary>
    public static KnownHosts Default { get; } = new(DefaultPath());

    private static string DefaultPath()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrEmpty(appData))
        {
            appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");
        }

        return Path.Combine(appData, "DataSurf", "known_hosts.json");
    }

    /// <summary>生成主机与端口对应的指纹字典键，形式为 host:port。</summary>
    /// <param name="host">主机名或地址。</param>
    /// <param name="port">端口。</param>
    /// <returns>组合后的字典键。</returns>
    public static string Key(string host, int port) => host + ":" + port;

    /// <summary>取已记录的主机指纹；该主机尚未记录时返回 <see langword="null"/>。</summary>
    /// <param name="host">主机名或地址。</param>
    /// <param name="port">端口。</param>
    /// <returns>记录的指纹；未记录为 <see langword="null"/>。</returns>
    public string? Get(string host, int port) => _entries.GetValueOrDefault(Key(host, port));

    /// <summary>记录主机指纹并立即落盘。</summary>
    /// <param name="host">主机名或地址。</param>
    /// <param name="port">端口。</param>
    /// <param name="fingerprint">本次确认的主机指纹。</param>
    public void Remember(string host, int port, string fingerprint)
    {
        _entries[Key(host, port)] = fingerprint;
        Save();
    }

    /// <summary>删除指定主机的指纹记录；存在并成功删除时返回 <see langword="true"/>。</summary>
    /// <param name="host">主机名或地址。</param>
    /// <param name="port">端口。</param>
    /// <returns>原记录存在并已删除为 <see langword="true"/>；原本不存在为 <see langword="false"/>。</returns>
    public bool Forget(string host, int port)
    {
        var removed = _entries.Remove(Key(host, port));
        if (removed)
        {
            Save();
        }

        return removed;
    }

    /// <summary>当前全部已记录指纹的只读视图，键为 host:port。</summary>
    public IReadOnlyDictionary<string, string> Entries => _entries;

    /// <summary>
    /// 判定当前连接是否可以继续。未知主机只有在显式接受时才记录；已知主机指纹不符直接拒绝。
    /// </summary>
    /// <param name="host">待校验的主机名或地址。</param>
    /// <param name="port">待校验的端口。</param>
    /// <param name="fingerprint">本次连接提供的主机指纹。</param>
    /// <param name="acceptUnknown">是否显式接受尚未记录的未知主机。</param>
    /// <exception cref="ProviderException">未知主机未被接受，或记录指纹与本次不符。</exception>
    public void Verify(string host, int port, string fingerprint, bool acceptUnknown)
    {
        var known = Get(host, port);
        if (known is null)
        {
            if (!acceptUnknown)
            {
                throw new ProviderException(
                    ProviderErrorKind.Authentication,
                    "首次连接 " + Key(host, port) + "，主机指纹 " + fingerprint + " 未确认；确认无误后用 --ssh-fingerprint-ok 重新连接以记录");
            }

            Remember(host, port, fingerprint);
            return;
        }

        if (!string.Equals(known, fingerprint, StringComparison.OrdinalIgnoreCase))
        {
            throw new ProviderException(
                ProviderErrorKind.Authentication,
                "主机指纹与记录不符，连接已拒绝：" + Key(host, port) + " 记录 " + known + "，本次 " + fingerprint);
        }
    }

    private static Dictionary<string, string> Load(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            }

            // 用 JsonDocument 而不是泛型反序列化：NativeAOT 下不需要源生成上下文
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (document.RootElement.ValueKind == JsonValueKind.Object)
            {
                foreach (var property in document.RootElement.EnumerateObject())
                {
                    if (property.Value.ValueKind == JsonValueKind.String)
                    {
                        map[property.Name] = property.Value.GetString() ?? string.Empty;
                    }
                }
            }

            return map;
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private void Save()
    {
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using var stream = File.Create(_path);
        using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
        writer.WriteStartObject();
        foreach (var (key, value) in _entries)
        {
            writer.WriteString(key, value);
        }

        writer.WriteEndObject();
        writer.Flush();
    }
}
