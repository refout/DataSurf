using System.Text.Json;
using DataSurf.Abstractions;

namespace DataSurf.Core.Tunneling;

/// <summary>
/// 已知主机指纹。首次连接必须确认后记录；指纹变化一律视为风险并拒绝。
/// 文件只存主机、端口与 SHA256 指纹，不含任何凭据。
/// </summary>
public sealed class KnownHosts
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _path;
    private readonly Dictionary<string, string> _entries;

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

    public static string Key(string host, int port) => host + ":" + port;

    public string? Get(string host, int port) => _entries.GetValueOrDefault(Key(host, port));

    public void Remember(string host, int port, string fingerprint)
    {
        _entries[Key(host, port)] = fingerprint;
        Save();
    }

    public bool Forget(string host, int port)
    {
        var removed = _entries.Remove(Key(host, port));
        if (removed)
        {
            Save();
        }

        return removed;
    }

    public IReadOnlyDictionary<string, string> Entries => _entries;

    /// <summary>
    /// 判定本次连接是否可以继续。未知主机只有在显式接受时才记录；已知主机指纹不符直接拒绝。
    /// </summary>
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

            var text = File.ReadAllText(path);
            var parsed = JsonSerializer.Deserialize<Dictionary<string, string>>(text);
            return new Dictionary<string, string>(parsed ?? new Dictionary<string, string>(), StringComparer.OrdinalIgnoreCase);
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

        File.WriteAllText(_path, JsonSerializer.Serialize(_entries, JsonOptions));
    }
}
