using System.Diagnostics;
using DataSurf.Desktop.Localization;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace DataSurf.Desktop.Grid.View;

internal sealed partial class ResultGridView
{
    /// <summary>自检：委托给纯口径链接提取器。</summary>
    internal static bool DebugTryExtractUrl(string? text, out string url) =>
        GridLinkMatcher.TryExtractUrl(text, out url);

    /// <summary>自检：委托给纯口径本地路径提取器。</summary>
    internal static bool DebugTryExtractLocalPath(string? text, out string path) =>
        GridLinkMatcher.TryExtractLocalPath(text, out path);

    /// <summary>右键“打开链接…”：把当前单元格里的 http(s) 地址交给系统浏览器。</summary>
    private async Task OpenCurrentLinkAsync()
    {
        if (!TryGetCurrentCellText(out _, out var text))
        {
            StatusRequested?.Invoke(Ui.T("Grid Select Cell First"));
            return;
        }

        if (!GridLinkMatcher.TryExtractUrl(text, out var url))
        {
            StatusRequested?.Invoke(Ui.T("Grid No Openable Link"));
            return;
        }

        // URL 点击设置：对应协议开关未勾选时不交给系统浏览器；未带协议按开关补全后再判定。
        if (!ResultGridView.LinkPolicy.CanOpenUrl(url, out var resolvedUrl))
        {
            StatusRequested?.Invoke(Ui.T("Grid Link Blocked By Settings"));
            return;
        }

        await LaunchAsync(resolvedUrl, Ui.T("Grid Link Opened In Browser", resolvedUrl), "Grid Link Open Failed Prefix");
    }

    /// <summary>右键“打开本地文件…”：把当前单元格里的本地路径交给系统默认程序。</summary>
    private async Task OpenCurrentLocalFileAsync()
    {
        if (!TryGetCurrentCellText(out _, out var text))
        {
            StatusRequested?.Invoke(Ui.T("Grid Select Cell First"));
            return;
        }

        if (!GridLinkMatcher.TryExtractLocalPath(text, out var path))
        {
            StatusRequested?.Invoke(Ui.T("Grid No Openable Local File"));
            return;
        }

        // URL 点击设置：本地文件链接开关未勾选时不交给系统默认程序。
        if (!ResultGridView.LinkPolicy.CanOpenLocalFile(path))
        {
            StatusRequested?.Invoke(Ui.T("Grid Link Blocked By Settings"));
            return;
        }

        await LaunchAsync(path, Ui.T("Grid File Opened In System", path), "Grid File Open Failed Prefix");
    }

    private async Task LaunchAsync(string target, string okMessage, string failKey)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = target, UseShellExecute = true });
            StatusRequested?.Invoke(okMessage);
        }
        catch (Exception ex)
        {
            StatusRequested?.Invoke(Ui.T(failKey, ex.Message));
        }

        await Task.CompletedTask;
    }

    /// <summary>自检：读选择器选中的文本文件内容到当前可编辑单元格。</summary>
    internal async Task DebugLoadFileIntoCurrentCellAsync()
    {
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null)
        {
            return;
        }

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Ui.T("Grid Load Text To Cell"),
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType(Ui.T("Grid File Type Text")) { Patterns = new[] { "*.txt", "*.csv", "*.json", "*.sql", "*.log" } },
                new FilePickerFileType(Ui.T("Grid All Files")) { Patterns = new[] { "*" } },
            },
        });

        if (files.Count == 0)
        {
            return;
        }

        var path = files[0].TryGetLocalPath();
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        LoadTextIntoCurrentCell(await File.ReadAllTextAsync(path), Ui.T("Grid Text Loaded Pending"));
    }

    /// <summary>自检/共用内核：把文本写进当前单元格的待提交改动；不可编辑时回落提示。</summary>
    internal bool LoadTextIntoCurrentCell(string text, string message)
    {
        if (!Editable)
        {
            StatusRequested?.Invoke(Ui.T("Grid Result Not Editable"));
            return false;
        }

        var row = _grid.SelectedIndex;
        var column = CurrentColumnIndex;
        if (row < 0 || row >= _rows.Count || column < 0)
        {
            StatusRequested?.Invoke(Ui.T("Grid Select Cell First"));
            return false;
        }

        SetCellValue(row, column, text);
        StatusRequested?.Invoke(message);
        return true;
    }
}
