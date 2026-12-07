namespace DataSurf.Desktop.Shell.Settings.Models;

/// <summary>一组冲突：同一快捷键被多个动作占用；<paramref name="Suggestion"/> 为未占用的替代组合，无空闲候选时为空串。</summary>
internal sealed record KeymapConflict(string Shortcut, IReadOnlyList<string> ActionIds, string Suggestion);
