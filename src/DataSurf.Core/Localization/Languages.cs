namespace DataSurf.Core.Localization;

/// <summary>
/// 界面语言口径：简体中文（默认）、英语、伪本地化（自检用）。
/// 配置落盘值必须是这三项之一；读取时归一化，无法识别回退简体中文。
/// </summary>
public static class Languages
{
    /// <summary>英语（en-US）：canonical key 即 DataGrip 英文原词。</summary>
    public const string EnUs = "en-US";

    /// <summary>简体中文（zh-CN）：默认界面语言。</summary>
    public const string ZhCn = "zh-CN";

    /// <summary>伪本地化（qps-ploc）：仅自检使用，拉长文案并加重音以暴露截断。</summary>
    public const string Pseudo = "qps-ploc";

    /// <summary>把配置里的语言口径归一到受支持的三项；无法识别时回退简体中文。</summary>
    public static string Normalize(string? language) => (language?.Trim().ToLowerInvariant()) switch
    {
        "en" or "en-us" or "en_us" => EnUs,
        "zh" or "zh-cn" or "zh_cn" or "zh-hans" => ZhCn,
        "qps-ploc" or "qps" or "pseudo" => Pseudo,
        _ => ZhCn,
    };

    /// <summary>受支持语言清单，设置页下拉按此顺序排列。</summary>
    public static IReadOnlyList<string> Supported { get; } = [ZhCn, EnUs, Pseudo];
}
