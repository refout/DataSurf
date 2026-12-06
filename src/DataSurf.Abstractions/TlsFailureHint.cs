namespace DataSurf.Abstractions;

/// <summary>
/// 完全校验失败的文案。界面不提供“忽略证书”，只指路换根证书或降级到要求加密。
/// </summary>
public static class TlsFailureHint
{
    /// <summary>
    /// 把 TLS 完全校验失败翻译成分类明确的异常文案；非完全校验模式或无法识别原因时返回 null。
    /// </summary>
    /// <param name="mode">当前 TLS 校验强度。</param>
    /// <param name="message">驱动原始错误消息。</param>
    /// <param name="inner">原始异常，可选。</param>
    /// <returns>面向调用方的异常；不构成证书链/TLS 问题时返回 null。</returns>
    public static ProviderException? Explain(TlsMode mode, string message, Exception? inner)
    {
        if (mode is not (TlsMode.VerifyCA or TlsMode.VerifyFull))
        {
            return null;
        }

        var text = message ?? string.Empty;
        var certificate = text.Contains("certificate", StringComparison.OrdinalIgnoreCase)
                          || text.Contains("cert", StringComparison.OrdinalIgnoreCase)
                          || text.Contains("证书", StringComparison.Ordinal)
                          || text.Contains("chain", StringComparison.OrdinalIgnoreCase)
                          || text.Contains("trust", StringComparison.OrdinalIgnoreCase);

        if (certificate)
        {
            var scope = mode == TlsMode.VerifyCA
                ? "证书链校验失败"
                : "证书链与主机名校验失败";
            return new ProviderException(
                ProviderErrorKind.Authentication,
                scope + "：缺少受信任的根证书，或服务端用的是自签证书。"
                + "请提供受信任的根证书文件，或把 TLS 模式改为「要求加密」（仍加密，但不校验证书链）。"
                + "原始错误：" + text,
                inner);
        }

        var noTls = text.Contains("SSL", StringComparison.OrdinalIgnoreCase)
                    || text.Contains("TLS", StringComparison.OrdinalIgnoreCase);
        if (noTls)
        {
            return new ProviderException(
                ProviderErrorKind.Authentication,
                "服务端未提供 TLS，无法做完全校验。请改用「要求加密」或「优先」模式，或联系管理员开启 TLS。"
                + "原始错误：" + text,
                inner);
        }

        return null;
    }
}


