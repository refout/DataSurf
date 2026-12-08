using Avalonia.Controls;
using Avalonia.Input;
using DataSurf.Core.Editing;
using DataSurf.Core.Values;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Grid.View;

internal sealed partial class ResultGridView
{
    /// <summary>
    /// 布尔单元格快捷输入：Space 三态轮转；f/t/d/n 首字母置值。
    /// g/c 对应 generated / computed：列被目录标记为生成列时给只读原因，其余状态提示该键不适用；
    /// 两种情况都不改值。按键只在选中单元格、未进入编辑器时生效；编辑器打开后由下拉或文本框接管。
    /// </summary>
    private bool TryHandleBooleanQuickKey(KeyEventArgs e)
    {
        if (!Editable || _result is null)
        {
            return false;
        }

        var rowIndex = _grid.SelectedIndex;
        var column = CurrentColumnIndex;
        if (rowIndex < 0 || rowIndex >= _rows.Count || column < 0 || column >= _result.Columns.Count)
        {
            return false;
        }

        if (ValueRules.Classify(_result.Columns[column].TypeName) != ValueShape.Boolean)
        {
            return false;
        }

        // 编辑器打开时焦点落在下拉框或文本框里，直接改值会和编辑器状态打架。
        var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
        if (focused is ComboBox or TextBox or CalendarDatePicker)
        {
            return false;
        }

        if (e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            return false;
        }

        if (e.Key == Key.Space)
        {
            var current = BooleanInputRules.StateOf(_rows[rowIndex].Current(column));
            if (current is null)
            {
                return false;
            }

            var next = BooleanInputRules.CycleNext(current.Value);
            SetCellValue(rowIndex, column, CycleStateToPending(next));
            StatusRequested?.Invoke(CycleStateStatus(next));

            e.Handled = true;
            return true;
        }

        var keyName = e.Key.ToString();
        if (keyName.Length != 1)
        {
            return false;
        }

        var target = BooleanInputRules.ResolveLetter(keyName[0]);
        if (target is null)
        {
            return false;
        }

        if (target.Value == BooleanQuickTarget.Unsupported)
        {
            var isGenerated = _result is not null
                && column >= 0 && column < _result.Columns.Count
                && ColumnEditPolicy.IsReadOnlyGenerated(_result.Columns[column]);
            var reasonKey = isGenerated ? "Grid Generated Column Not Editable" : "Grid Boolean Unsupported";
            StatusRequested?.Invoke(Ui.T(reasonKey));
            e.Handled = true;
            return true;
        }

        SetCellValue(rowIndex, column, QuickTargetToPending(target.Value));
        StatusRequested?.Invoke(QuickTargetStatus(target.Value));
        e.Handled = true;
        return true;
    }

    /// <summary>把快捷置值目标转成待提交值；Unsupported 由调用方判空后不改值。</summary>
    internal static object? QuickTargetToPending(BooleanQuickTarget target) => target switch
    {
        BooleanQuickTarget.True => true,
        BooleanQuickTarget.False => false,
        BooleanQuickTarget.Null => null,
        BooleanQuickTarget.Default => DefaultCellValue.Instance,
        _ => null,
    };

    private static object? CycleStateToPending(BooleanCycleState state) => state switch
    {
        BooleanCycleState.True => true,
        BooleanCycleState.False => false,
        _ => null,
    };

    private string QuickTargetStatus(BooleanQuickTarget target) => target switch
    {
        BooleanQuickTarget.True => Ui.T("Grid Boolean True Pending"),
        BooleanQuickTarget.False => Ui.T("Grid Boolean False Pending"),
        BooleanQuickTarget.Null => Ui.T("Grid Set Null Pending"),
        BooleanQuickTarget.Default => Ui.T("Grid Set Default Pending"),
        _ => string.Empty,
    };

    private string CycleStateStatus(BooleanCycleState state) => state switch
    {
        BooleanCycleState.True => Ui.T("Grid Boolean True Pending"),
        BooleanCycleState.False => Ui.T("Grid Boolean False Pending"),
        _ => Ui.T("Grid Set Null Pending"),
    };
}
