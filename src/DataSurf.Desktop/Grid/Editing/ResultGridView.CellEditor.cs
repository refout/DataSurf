using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using DataSurf.Core.Values;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Grid.View;

internal sealed partial class ResultGridView
{
    /// <summary>单元格编辑器。选中项与键入值都落到 Text，提交时按列类型再校验一次形状。</summary>
    private sealed class CellValueEditor : UserControl
    {
        private readonly TextBox? _box;
        private readonly ComboBox? _combo;
        private readonly CalendarDatePicker? _calendar;
        private readonly string? _typeName;

        public CellValueEditor(ResultGridView owner, DataRow row, int index, DataKind kind)
        {
            var cell = row.Cells[index];
            _typeName = owner._result is { } result && index < result.Columns.Count
                ? result.Columns[index].TypeName
                : null;
            var shape = ValueRules.Classify(_typeName);

            if (kind == DataKind.Bool)
            {
                _combo = new ComboBox
                {
                    ItemsSource = new[] { "true", "false", "NULL" },
                    SelectedItem = cell.Text,
                };
                Content = _combo;
                SyncCombo(cell);
                return;
            }

            if (shape == ValueShape.Date)
            {
                _calendar = new CalendarDatePicker();
                if (owner.SampleValue(index) is DateTime date)
                {
                    _calendar.SelectedDate = date;
                }

                Content = _calendar;
                return;
            }

            if (shape == ValueShape.TimeWithZone)
            {
                // 偏移与墙钟时间必须一起往返；单格文本框拆不出原始偏移，只读展示并标注原因，
                // 不用截断偏移的方式凑就地编辑。
                _box = new TextBox
                {
                    FontFamily = MonoFamily,
                    Text = cell.Text,
                    IsReadOnly = true,
                    PlaceholderText = Ui.T("Grid Time With Zone Readonly"),
                };
                ToolTip.SetTip(_box, Ui.T("Grid Time With Zone Readonly"));
                Content = _box;
                SyncBox(cell);
                return;
            }

            _box = new TextBox
            {
                FontFamily = MonoFamily,
                PlaceholderText = ValueRules.Example(shape),
                Text = cell.Text,
                VerticalAlignment = VerticalAlignment.Center,
            };
            _box.TextChanged += (_, _) =>
            {
                var problem = ValueRules.Validate(_typeName, _box.Text ?? string.Empty);
                _box.BorderBrush = problem is null ? Palette.Border : Palette.Error;
                ToolTip.SetTip(_box, problem ?? ValueRules.Example(shape));
            };

            var nullButton = new Button
            {
                Content = "NULL",
                Padding = new Thickness(8, 2),
                VerticalAlignment = VerticalAlignment.Center,
            };
            nullButton.Click += (_, _) => _box.Text = "NULL";
            var emptyButton = new Button
            {
                Content = Ui.T("Grid Empty String Button"),
                Padding = new Thickness(8, 2),
                VerticalAlignment = VerticalAlignment.Center,
            };
            emptyButton.Click += (_, _) => _box.Text = string.Empty;
            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                VerticalAlignment = VerticalAlignment.Center,
                Children = { nullButton, emptyButton },
            };

            var blob = row.Current(index) as byte[];
            if (shape == ValueShape.Binary && blob is not null)
            {
                var size = new TextBlock
                {
                    Text = Ui.T("Grid Bytes Suffix", blob.Length.ToString(CultureInfo.InvariantCulture)),
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = Palette.Muted,
                };
                var save = new Button
                {
                    Content = Ui.T("Save As…"),
                    Padding = new Thickness(8, 2),
                    VerticalAlignment = VerticalAlignment.Center,
                };
                save.Click += async (_, _) => await SaveBlobAsync(blob);
                actions.Children.Add(size);
                actions.Children.Add(save);
            }

            var root = new DockPanel();
            // 候选与编辑框同一行：候选贴右、编辑框填左侧剩余宽度；行高只有一格时上下不再叠压，
            // 不靠压低整体透明度遮重影。
            DockPanel.SetDock(actions, Dock.Right);
            root.Children.Add(actions);
            root.Children.Add(_box);
            Content = root;
            SyncBox(cell);
        }

        private async Task SaveBlobAsync(byte[] blob)
        {
            var topLevel = TopLevel.GetTopLevel(this);
            if (topLevel is null)
            {
                return;
            }

            var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = Ui.T("Grid Save Binary As"),
                SuggestedFileName = "blob.bin",
            });
            if (file is null)
            {
                return;
            }

            await using var stream = await file.OpenWriteAsync();
            await stream.WriteAsync(blob);
        }

        private void SyncCombo(Cell cell)
        {
            void Sync(object? sender, PropertyChangedEventArgs args)
            {
                if (args.PropertyName == nameof(Cell.Text) && _combo is not null)
                {
                    _combo.SelectedItem = cell.Text;
                }
            }

            cell.PropertyChanged += Sync;
            DetachedFromVisualTree += (_, _) => cell.PropertyChanged -= Sync;
        }

        private void SyncBox(Cell cell)
        {
            void Sync(object? sender, PropertyChangedEventArgs args)
            {
                if (args.PropertyName == nameof(Cell.Text) && _box is not null && _box.Text != cell.Text)
                {
                    _box.Text = cell.Text;
                }
            }

            cell.PropertyChanged += Sync;
            DetachedFromVisualTree += (_, _) => cell.PropertyChanged -= Sync;
        }

        public string Text
        {
            get
            {
                if (_box is not null)
                {
                    return _box.Text ?? string.Empty;
                }

                if (_combo is not null)
                {
                    return _combo.SelectedItem as string ?? "NULL";
                }

                return _calendar?.SelectedDate is { } picked
                    ? picked.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                    : "NULL";
            }
        }
    }
}
