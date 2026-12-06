using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Input;

namespace DataSurf.Desktop.Workspace;
/// <summary>往系统剪贴板写纯文本。</summary>
internal static class ClipboardText
{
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
