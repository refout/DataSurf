using DataSurf.Abstractions;

namespace DataSurf.Core.Editing;

/// <summary>
/// 列能否就地写入的统一判定：提交链路（<see cref="UpdatePlanner"/>）与界面启用判定共用同一口径，
/// 避免只在某一处界面拦截、绕过路径仍能把生成列写进 SET。
/// </summary>
public static class ColumnEditPolicy
{
    /// <summary>
    /// 生成/计算列由数据库表达式维护，客户端不能就地写入。
    /// 只有目录明确标记为生成列（<see cref="ColumnInfo.IsGenerated"/> 为 <c>true</c>）才拦；
    /// 状态未知（<c>null</c>）或确定不是生成列（<c>false</c>）不按生成列处理。
    /// </summary>
    /// <param name="column">待判定的列元数据。</param>
    /// <returns>确定为生成/计算列返回 <see langword="true"/>，否则返回 <see langword="false"/>。</returns>
    public static bool IsReadOnlyGenerated(ColumnInfo column) => column.IsGenerated == true;
}
