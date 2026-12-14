namespace DataSurf.Core.Settings;

/// <summary>偏好文件路径与落盘错误状态；拆出主文件避开 1000 行门槛。</summary>
public sealed partial class UiSettings
{
    /// <summary>最近一次偏好文件落盘失败的原因；成功写入后清空。</summary>
    public string? LastError { get; private set; }

    /// <summary>偏好文件落盘路径；自检与诊断包回读用。</summary>
    public string FilePath => _path;
}
