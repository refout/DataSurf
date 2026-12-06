namespace DataSurf.Desktop.Workspace;

/// <summary>
/// 字母书签助记符：合法槽位为 A–Z，大小写归一为大写。
/// 纯字符校验，不依赖界面，便于单测。
/// </summary>
internal static class BookmarkMnemonic
{
    public const string Letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";

    public static bool IsLetter(char value) => Letters.Contains(char.ToUpperInvariant(value));

    public static char Normalize(char value) => char.ToUpperInvariant(value);
}
