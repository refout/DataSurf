using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Input;

namespace DataSurf.Desktop.Workspace;
/// <summary>往系统剪贴板写纯文本。</summary>
internal static class ClipboardText
{
    /// <summary>读取系统剪贴板中的纯文本；剪贴板不可用或不是文本时返回空。</summary>
    /// <param name="owner">用来定位顶层窗口的控件。</param>
    /// <returns>剪贴板文本；读不到返回 <see langword="null"/>。</returns>
    public static async Task<string?> TryGetAsync(Control owner)
    {
        var top = TopLevel.GetTopLevel(owner);
        if (top?.Clipboard is null)
        {
            return null;
        }

        try
        {
            var data = await top.Clipboard.TryGetDataAsync();
            return data is null ? null : await data.TryGetTextAsync();
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>把纯文本写入系统剪贴板。</summary>
    /// <param name="owner">用来定位顶层窗口的控件。</param>
    /// <param name="text">要写入的文本。</param>
    /// <returns>写入成功返回 <see langword="true"/>，剪贴板不可用返回 <see langword="false"/>。</returns>
    public static async Task<bool> SetAsync(Control owner, string text)
    {
        var top = TopLevel.GetTopLevel(owner);
        if (top?.Clipboard is null)
        {
            return false;
        }

        var transfer = new DataTransfer();
        transfer.Add(DataTransferItem.CreateText(text));
        try
        {
            await top.Clipboard.SetDataAsync(transfer);
            return true;
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException)
        {
            return false;
        }
    }
}
