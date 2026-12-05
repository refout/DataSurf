using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Input;

namespace DataSurf.Desktop;

/// <summary>往系统剪贴板写纯文本。</summary>
internal static class ClipboardText
{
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
