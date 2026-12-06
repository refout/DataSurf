using System.Diagnostics;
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
            StatusRequested?.Invoke("先选中一个单元格");
            return;
        }

        if (!GridLinkMatcher.TryExtractUrl(text, out var url))
        {
            StatusRequested?.Invoke("当前单元格没有可打开的链接");
            return;
        }

        await LaunchAsync(url, "已在系统浏览器打开：" + url, "链接打开失败：");
    }

    /// <summary>右键“打开本地文件…”：把当前单元格里的本地路径交给系统默认程序。</summary>
    private async Task OpenCurrentLocalFileAsync()
    {
        if (!TryGetCurrentCellText(out _, out var text))
        {
            StatusRequested?.Invoke("先选中一个单元格");
            return;
        }

        if (!GridLinkMatcher.TryExtractLocalPath(text, out var path))
        {
            StatusRequested?.Invoke("当前单元格没有可打开的本地文件");
            return;
        }

        await LaunchAsync(path, "已在系统默认程序打开：" + path, "文件打开失败：");
    }

    private async Task LaunchAsync(string target, string okMessage, string failPrefix)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = target, UseShellExecute = true });
            StatusRequested?.Invoke(okMessage);
        }
        catch (Exception ex)
        {
            StatusRequested?.Invoke(failPrefix + ex.Message);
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
            Title = "载入文本到单元格",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("文本") { Patterns = new[] { "*.txt", "*.csv", "*.json", "*.sql", "*.log" } },
                new FilePickerFileType("全部文件") { Patterns = new[] { "*" } },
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

        LoadTextIntoCurrentCell(await File.ReadAllTextAsync(path), "已从文件载入，待提交");
    }

    /// <summary>自检/共用内核：把文本写进当前单元格的待提交改动；不可编辑时回落提示。</summary>
    internal bool LoadTextIntoCurrentCell(string text, string message)
    {
        if (!Editable)
        {
            StatusRequested?.Invoke("当前结果不可编辑");
            return false;
        }

        var row = _grid.SelectedIndex;
        var column = CurrentColumnIndex;
        if (row < 0 || row >= _rows.Count || column < 0)
        {
            StatusRequested?.Invoke("先选中一个单元格");
            return false;
        }

        SetCellValue(row, column, text);
        StatusRequested?.Invoke(message);
        return true;
    }
}
