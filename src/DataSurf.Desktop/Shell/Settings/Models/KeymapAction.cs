namespace DataSurf.Desktop.Shell.Settings.Models;

/// <summary>键位动作目录条目：动作 id、显示名、分组资源键与三套方案的默认快捷键。</summary>
internal sealed record KeymapAction(string Id, string Title, string Group, string[] SchemeDefaults);
