using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;

namespace DataSurf.Desktop;

/// <summary>连接对话框。M1 只收三样东西：provider、名字、连接串。</summary>
internal sealed class ConnectDialog : Window
{
    private readonly ComboBox _providers;
    private readonly TextBox _name;
    private readonly TextBox _connection;

    public ConnectDialog(IReadOnlyList<ProviderDescriptor> providers, string? defaultProvider = null)
    {
        Title = "连接到数据源";
        Width = 520;
        Height = 260;
        CanResize = false;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _providers = new ComboBox
        {
            ItemsSource = providers.Select(static p => p.Id + " · " + p.DisplayName).ToArray(),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            SelectedIndex = 0
        };

        if (defaultProvider is not null)
        {
            for (var i = 0; i < providers.Count; i++)
            {
                if (providers[i].Id.Equals(defaultProvider, StringComparison.OrdinalIgnoreCase))
                {
                    _providers.SelectedIndex = i;
                }
            }
        }

        _name = new TextBox { Text = "本地", PlaceholderText = "连接名", HorizontalAlignment = HorizontalAlignment.Stretch };
        _connection = new TextBox
        {
            PlaceholderText = "Host=10.0.0.10;Port=54321;Username=postgres;Password=…;Database=datasurf_probe",
            HorizontalAlignment = HorizontalAlignment.Stretch
        };

        var connect = new Button { Content = "连接", IsDefault = true, MinWidth = 88 };
        var cancel = new Button { Content = "取消", IsCancel = true, MinWidth = 88 };

        connect.Click += (_, _) => Close(BuildProfile(providers));
        cancel.Click += (_, _) => Close(null);

        Content = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 12,
            Children =
            {
                Row("数据源类型", _providers),
                Row("连接名", _name),
                Row("连接串", _connection),
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(0, 8, 0, 0),
                    Children = { cancel, connect }
                }
            }
        };
    }

    public static Task<ConnectionProfile?> ShowAsync(Window owner, IReadOnlyList<ProviderDescriptor> providers, string? defaultProvider)
        => new ConnectDialog(providers, defaultProvider).ShowDialog<ConnectionProfile?>(owner);

    private ConnectionProfile? BuildProfile(IReadOnlyList<ProviderDescriptor> providers)
    {
        var index = Math.Clamp(_providers.SelectedIndex, 0, providers.Count - 1);
        var connection = _connection.Text?.Trim();
        if (string.IsNullOrEmpty(connection))
        {
            return null;
        }

        var name = string.IsNullOrWhiteSpace(_name.Text) ? providers[index].DisplayName : _name.Text!.Trim();
        return new ConnectionProfile(providers[index].Id, name, connection);
    }

    private static Control Row(string label, Control field) => new StackPanel
    {
        Spacing = 4,
        Children =
        {
            new TextBlock { Text = label, FontSize = 12, Foreground = Palette.Muted },
            field
        }
    };
}
