using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;
using DataSurf.Core.Connections;

namespace DataSurf.Desktop.Connections.Dialog;

/// <summary>
/// 新增自定义驱动：名称、驱动类名、默认 URL 模板与对应内置方言；
/// 保存进 <see cref="CustomDriverStore"/>，可被数据源选用。列表项用显式模板，不用反射绑定。
/// </summary>
internal sealed class CustomDriverDialog : Window
{
    private readonly IReadOnlyList<ProviderDescriptor> _providers;
    private readonly TextBox _name = new TextBox { PlaceholderText = "例如 Oracle 19c 驱动" };
    private readonly TextBox _driverClass = new TextBox { PlaceholderText = "例如 oracle.jdbc.OracleDriver" };
    private readonly TextBox _urlTemplate = new TextBox { PlaceholderText = "例如 jdbc:oracle:thin:@//{host}:{port}/{database}" };
    private readonly ComboBox _providerBox;
    private readonly TextBlock _status = new TextBlock { FontSize = 11, Foreground = Palette.Error, TextWrapping = TextWrapping.Wrap };

    internal CustomDriver? SavedDriverForTest { get; private set; }

    private CustomDriverDialog(IReadOnlyList<ProviderDescriptor> providers)
    {
        _providers = providers;
        _providerBox = new ComboBox
        {
            ItemsSource = providers,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemTemplate = new FuncDataTemplate<ProviderDescriptor>((provider, _) =>
                new TextBlock { Text = provider.DisplayName, VerticalAlignment = VerticalAlignment.Center }),
        };
        if (providers.Count > 0)
        {
            _providerBox.SelectedIndex = 0;
        }

        Title = "新增自定义驱动";
        Width = 560;
        Height = 380;
        CanResize = false;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var confirm = new Button { Content = "保存驱动", IsDefault = true, MinWidth = 96 };
        var cancel = new Button { Content = "取消", IsCancel = true, MinWidth = 88 };
        confirm.Click += (_, _) => _ = SaveAsync();
        cancel.Click += (_, _) => Close();

        Content = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 10,
            Children =
            {
                Row("驱动名称", _name),
                Row("驱动类名", _driverClass),
                Row("默认 URL 模板", _urlTemplate),
                Row("对应方言", _providerBox),
                _status,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Children = { cancel, confirm },
                },
            },
        };
    }

    /// <summary>打开新增驱动窗；保存成功后回调回传落盘条目。</summary>
    public static Task ShowAsync(Window owner, IReadOnlyList<ProviderDescriptor> providers, Action<CustomDriver>? onSaved)
    {
        var dialog = new CustomDriverDialog(providers);
        dialog.Closed += (_, _) =>
        {
            if (dialog.SavedDriverForTest is { } saved)
            {
                onSaved?.Invoke(saved);
            }
        };
        return dialog.ShowDialog(owner);
    }

    /// <summary>自检用构造：不挂保存回调。</summary>
    internal static CustomDriverDialog ForTest(IReadOnlyList<ProviderDescriptor> providers) => new(providers);

    /// <summary>自检钩子：按文本框内容保存驱动到存储。</summary>
    internal CustomDriver? SaveForTest() => SaveDriver();

    private static StackPanel Row(string label, Control control) => new()
    {
        Spacing = 2,
        Children =
        {
            new TextBlock { Text = label, FontSize = 11, Foreground = Palette.Muted },
            control,
        },
    };

    private async Task SaveAsync()
    {
        var saved = SaveDriver();
        if (saved is null)
        {
            return;
        }

        await Task.CompletedTask;
        Close();
    }

    private CustomDriver? SaveDriver()
    {
        var name = _name.Text?.Trim() ?? string.Empty;
        var driverClass = _driverClass.Text?.Trim() ?? string.Empty;
        var urlTemplate = _urlTemplate.Text?.Trim() ?? string.Empty;
        if (name.Length == 0)
        {
            _status.Text = "给驱动起个名称";
            return null;
        }

        if (driverClass.Length == 0)
        {
            _status.Text = "填驱动类名";
            return null;
        }

        var providerId = (_providerBox.SelectedItem as ProviderDescriptor)?.Id ?? "postgres";
        var existing = CustomDriverStore.Default.Find(name);
        var driver = CustomDriverStore.Default.Save(
            new CustomDriver(existing?.Id ?? string.Empty, name, driverClass, urlTemplate, providerId));
        SavedDriverForTest = driver;
        return driver;
    }
}
