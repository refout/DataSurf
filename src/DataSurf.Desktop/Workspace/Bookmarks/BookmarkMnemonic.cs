namespace DataSurf.Desktop.Workspace.Bookmarks;

/// <summary>
/// 字母书签助记符：合法槽位为 A–Z，大小写归一为大写。
/// 纯字符校验，不依赖界面，便于单测。
/// </summary>
internal static class BookmarkMnemonic
{
    public const string Letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";

    /// <summary>判断字符是否落在 A–Z 槽位内，大小写不敏感。</summary>
    /// <param name="value">待判断字符。</param>
    /// <returns>是字母槽位返回 <see langword="true"/>，否则返回 <see langword="false"/>。</returns>
    public static bool IsLetter(char value) => Letters.Contains(char.ToUpperInvariant(value));

    /// <summary>把槽位字符归一为大写形式。</summary>
    /// <param name="value">待归一字符。</param>
    /// <returns>大写助记符。</returns>
    public static char Normalize(char value) => char.ToUpperInvariant(value);
}
