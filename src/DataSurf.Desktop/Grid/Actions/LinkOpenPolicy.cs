namespace DataSurf.Desktop.Grid.Actions;

/// <summary>
/// 单元格链接点击放行口径：四类链接默认全部关闭，勾选对应开关后才允许打开；
/// 判定只做字符串与 URI 解析，不触发放大器或反射，便于离屏单测。
/// </summary>
internal sealed record LinkOpenPolicy(
    bool OpenSecureLinks,
    bool OpenHttpLinks,
    bool OpenLocalFileLinks,
    bool AssumeHttpWhenProtocolMissing)
{
    /// <summary>出厂默认：安全链接、HTTP 链接、本地文件链接与协议补全全部关闭。</summary>
    public static LinkOpenPolicy Default { get; } = new(false, false, false, false);

    /// <summary>
    /// 判定 http(s) 链接能否打开；已带协议的按协议分别走 HTTPS / HTTP 开关，
    /// 未带协议时仅在「假定 HTTP」开关打开时补 http:// 后再走 HTTP 口径。
    /// </summary>
    public bool CanOpenUrl(string? target, out string resolved)
    {
        resolved = target ?? string.Empty;
        if (string.IsNullOrWhiteSpace(target))
        {
            return false;
        }

        if (Uri.TryCreate(target, UriKind.Absolute, out var absolute))
        {
            return absolute.Scheme.ToLowerInvariant() switch
            {
                "https" => OpenSecureLinks,
                "http" => OpenHttpLinks,
                "file" => OpenLocalFileLinks,
                _ => false,
            };
        }

        if (!AssumeHttpWhenProtocolMissing)
        {
            return false;
        }

        if (Uri.TryCreate("http://" + target.Trim(), UriKind.Absolute, out var assumed))
        {
            resolved = assumed.ToString();
            return OpenHttpLinks;
        }

        return false;
    }

    /// <summary>本地文件链接能否打开；与 http(s) 口径分开判定。</summary>
    public bool CanOpenLocalFile(string? path) =>
        !string.IsNullOrWhiteSpace(path) && OpenLocalFileLinks;
}
