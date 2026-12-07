using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using DataSurf.Abstractions;
using DataSurf.Core.Actions;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.Windows;
/// <summary>自定义动作管理：列出、编辑、保存、删除、导入导出，运行交给外壳的执行管道。</summary>
internal sealed class ActionsWindow : Window
{
    private readonly CustomActionStore _store;
    private readonly Func<CustomAction, Task> _run;
    private readonly ListBox _list = new() { Width = 220 };
    private readonly TextBox _name = new() { PlaceholderText = Ui.T("Action Name") };
    private readonly TextBox _description = new() { PlaceholderText = Ui.T("Description (optional)") };
    private readonly ComboBox _scope = new()
    {
        ItemsSource = new[] { Ui.T("Connection Scope"), Ui.T("Table Node Scope") },
        SelectedIndex = 0,
    };
    private readonly TextBox _schema = new() { PlaceholderText = Ui.T("Schema (Table Node Action)") };
    private readonly TextBox _table = new() { PlaceholderText = Ui.T("Table Name (Table Node Action)") };
    private readonly TextBox _sql = new()
    {
        AcceptsReturn = true,
        FontFamily = FontFamily.Parse(Palette.MonoFont),
        FontSize = 12,
        Height = 220,
        PlaceholderText = Ui.T("Action Sql Placeholder"),
    };
    private readonly TextBlock _status = new() { FontSize = 12, Foreground = Palette.Muted };
    private string _editingId = string.Empty;

    public ActionsWindow(CustomActionStore store, Func<CustomAction, Task> run)
    {
        _store = store;
        _run = run;
        Title = Ui.T("Custom Actions");
        Width = 760;
        Height = 620;
        MinHeight = 480;
        CanResize = true;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _list.SelectionChanged += (_, _) => LoadSelected();

        var add = new Button { Content = Ui.T("New"), MinWidth = 72 };
        add.Click += (_, _) => ClearEditor();
        var save = new Button { Content = Ui.T("Save"), MinWidth = 72 };
        save.Click += (_, _) => SaveCurrent();
        var remove = new Button { Content = Ui.T("Delete"), MinWidth = 72 };
        remove.Click += (_, _) => DeleteCurrent();
        var runButton = new Button { Content = Ui.T("Run"), MinWidth = 72 };
        runButton.Click += async (_, _) => await RunCurrentAsync();
        var export = new Button { Content = Ui.T("Export"), MinWidth = 72 };
        export.Click += async (_, _) => await ExportAsync();
        var import = new Button { Content = Ui.T("Import"), MinWidth = 72 };
        import.Click += async (_, _) => await ImportAsync();
        var close = new Button { Content = Ui.T("Close"), IsCancel = true, MinWidth = 72 };
        close.Click += (_, _) => Close();

        var editor = new StackPanel
        {
            Spacing = 10,
            Margin = new Thickness(0, 2, 4, 0),
            Children =
            {
                Field(Ui.T("Name"), _name),
                Field(Ui.T("Description"), _description),
                new StackPanel
                {
                    Spacing = 4,
                    Children =
                    {
                        Label(Ui.T("Scope and Binding")),
                        new StackPanel
                        {
                            Orientation = Orientation.Horizontal,
                            Spacing = 8,
                            Children = { _scope, _schema, _table },
                        },
                    },
                },
                Field("SQL", _sql),
                new TextBlock
                {
                    Text = Ui.T("Action Hint"),
                    FontSize = 11,
                    Foreground = Palette.Faint,
                    TextWrapping = TextWrapping.Wrap,
                },
            },
        };

        var content = new DockPanel { Margin = new Thickness(16), LastChildFill = true };
        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children = { add, save, remove, runButton, export, import, close },
        };
        var footer = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
        DockPanel.SetDock(actions, Dock.Right);
        footer.Children.Add(actions);
        footer.Children.Add(_status);
        DockPanel.SetDock(footer, Dock.Bottom);
        content.Children.Add(footer);
        var left = new Border
        {
            Width = 232,
            Margin = new Thickness(0, 0, 12, 0),
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Child = _list,
        };
        DockPanel.SetDock(left, Dock.Left);
        content.Children.Add(left);
        content.Children.Add(new ScrollViewer { Content = editor });

        Content = content;
        Reload();
    }

    private static TextBlock Label(string text) => new()
    {
        Text = text,
        FontSize = 11,
        Foreground = Palette.Muted,
    };

    private static Control Field(string label, Control field) => new StackPanel
    {
        Spacing = 4,
        Children = { Label(label), field },
    };

    private void Reload()
    {
        var actions = _store.List();
        _list.ItemsSource = actions
            .Select(action => action.Name + (action.Scope == "node" ? " · " + action.Schema + "." + action.Table : " · " + Ui.T("Action Scope Connection")))
            .ToArray();
        _actions = actions;
        _status.Text = Ui.T("Actions Count", actions.Count);
    }

    private IReadOnlyList<CustomAction> _actions = Array.Empty<CustomAction>();

    private void LoadSelected()
    {
        var index = _list.SelectedIndex;
        if (index < 0 || index >= _actions.Count)
        {
            return;
        }

        var action = _actions[index];
        _editingId = action.Id;
        _name.Text = action.Name;
        _description.Text = action.Description ?? string.Empty;
        _scope.SelectedIndex = action.Scope == "node" ? 1 : 0;
        _schema.Text = action.Schema ?? string.Empty;
        _table.Text = action.Table ?? string.Empty;
        _sql.Text = action.Sql;
    }

    private void ClearEditor()
    {
        _editingId = string.Empty;
        _list.SelectedIndex = -1;
        _name.Text = string.Empty;
        _description.Text = string.Empty;
        _scope.SelectedIndex = 0;
        _schema.Text = string.Empty;
        _table.Text = string.Empty;
        _sql.Text = string.Empty;
        _name.Focus();
    }

    private void SaveCurrent()
    {
        if (string.IsNullOrWhiteSpace(_name.Text) || string.IsNullOrWhiteSpace(_sql.Text))
        {
            _status.Text = Ui.T("Action Needs Name and Statement");
            return;
        }

        var scope = _scope.SelectedIndex == 1 ? "node" : "connection";
        if (scope == "node" && (string.IsNullOrWhiteSpace(_schema.Text) || string.IsNullOrWhiteSpace(_table.Text)))
        {
            _status.Text = Ui.T("Node Action Needs Schema and Table");
            return;
        }

        _store.Save(new CustomAction(
            _editingId,
            _name.Text.Trim(),
            string.IsNullOrWhiteSpace(_description.Text) ? null : _description.Text.Trim(),
            scope,
            null,
            scope == "node" ? _schema.Text!.Trim() : null,
            scope == "node" ? _table.Text!.Trim() : null,
            _sql.Text!));
        _status.Text = Ui.T("Saved");
        Reload();
    }

    private void DeleteCurrent()
    {
        if (_editingId.Length == 0)
        {
            return;
        }

        _store.Remove(_editingId);
        ClearEditor();
        Reload();
        _status.Text = Ui.T("Deleted");
    }

    private async Task RunCurrentAsync()
    {
        if (_editingId.Length == 0)
        {
            return;
        }

        var action = _store.List().FirstOrDefault(item => item.Id == _editingId);
        if (action is null)
        {
            _status.Text = Ui.T("Action No Longer Exists");
            return;
        }

        try
        {
            await _run(action);
            _status.Text = Ui.T("Sent to Pipeline", action.Name);
        }
        catch (ProviderException ex)
        {
            _status.Text = ex.Message;
        }
    }

    private async Task ExportAsync()
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = Ui.T("Export Actions"),
            SuggestedFileName = "datasurf-actions.json",
            DefaultExtension = "json",
            FileTypeChoices = new[]
            {
                new FilePickerFileType("JSON") { Patterns = new[] { "*.json" } },
            },
        });
        if (file?.TryGetLocalPath() is { } path)
        {
            _store.Export(path);
            _status.Text = Ui.T("Exported Actions", path);
        }
    }

    private async Task ImportAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Ui.T("Import Actions"),
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("JSON") { Patterns = new[] { "*.json" } },
            },
        });
        if (files.Count == 0 || files[0].TryGetLocalPath() is not { } path)
        {
            return;
        }

        try
        {
            var added = _store.Import(path);
            Reload();
            _status.Text = added == 0 ? Ui.T("No New Actions") : Ui.T("Imported Actions", added);
        }
        catch (ProviderException ex)
        {
            _status.Text = ex.Message;
        }
    }
}

