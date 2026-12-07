using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Connections.Wizard;

/// <summary>
/// 新建数据源向导：选驱动类型 → 复用既有连接表单（<see cref="ConnectDialog"/>）填参数并测试连接 →
/// 命名保存到既有设置存储 → 完成后出现在左侧连接列表。表单控件全部复用，不另起一套。
/// </summary>
internal sealed class NewDataSourceWizard : Window
{
    private readonly IReadOnlyList<ProviderDescriptor> _providers;
    private readonly IReadOnlyList<string> _existingNames;
    private readonly Action<SavedConnection>? _onSaved;
    private readonly ListBox _picker = new();
    private readonly TextBlock _status = new();
    private readonly StackPanel _body = new() { Spacing = 10 };
    private ProviderDescriptor? _selected;
    private SavedConnection? _saved;

    private NewDataSourceWizard(
        IReadOnlyList<ProviderDescriptor> providers,
        IReadOnlyList<string> existingNames,
        Action<SavedConnection>? onSaved)
    {
        _providers = providers;
        _existingNames = existingNames;
        _onSaved = onSaved;

        Title = "新建数据源";
        Width = 640;
        Height = 520;
        MinWidth = 480;
        MinHeight = 380;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        BuildPicker();
        BuildLayout();
    }

    /// <summary>打开向导模态窗；保存成功后回调回传落盘记录。</summary>
    public static Task ShowAsync(
        Window owner,
        IReadOnlyList<ProviderDescriptor> providers,
        IReadOnlyList<string> existingNames,
        Action<SavedConnection>? onSaved)
    {
        var wizard = new NewDataSourceWizard(providers, existingNames, onSaved);
        return wizard.ShowDialog(owner);
    }

    /// <summary>自检用构造：不挂保存回调，只回读驱动列表与选中项。</summary>
    internal static NewDataSourceWizard ForTest(IReadOnlyList<ProviderDescriptor> providers, IReadOnlyList<string> existingNames) =>
        new(providers, existingNames, null);

    internal ProviderDescriptor? SelectedForTest => _selected;

    internal SavedConnection? SavedForTest => _saved;

    internal IReadOnlyList<ProviderDescriptor> ProvidersForTest => NewDataSourceWizardModel.OrderProviders(_providers);

    /// <summary>自检用：按 id 选中一个驱动。</summary>
    internal bool SelectForTest(string providerId)
    {
        foreach (var provider in ProvidersForTest)
        {
            if (provider.Id.Equals(providerId, StringComparison.OrdinalIgnoreCase))
            {
                _selected = provider;
                _picker.SelectedItem = provider;
                return true;
            }
        }

        return false;
    }

    private void BuildPicker()
    {
        var ordered = ProvidersForTest;
        _picker.ItemsSource = ordered;
        _picker.Background = Brushes.Transparent;
        _picker.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<ProviderDescriptor>((provider, _) =>
        {
            var name = new TextBlock
            {
                Text = provider.DisplayName,
                FontSize = 13,
                Foreground = Palette.TextStrong,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var description = new TextBlock
            {
                Text = NewDataSourceWizardModel.Description(provider.Id),
                FontSize = 11,
                Foreground = Palette.Muted,
                VerticalAlignment = VerticalAlignment.Center,
            };
            return new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 10,
                Margin = new Thickness(8, 6),
                Children =
                {
                    ProviderBrand.View(provider.Id, 16),
                    new StackPanel { Spacing = 1, Children = { name, description } },
                },
            };
        });
        _picker.SelectionChanged += (_, _) => _selected = _picker.SelectedItem as ProviderDescriptor;
        _picker.DoubleTapped += async (_, _) => await ContinueAsync();
    }

    private void BuildLayout()
    {
        var header = new StackPanel
        {
            Spacing = 2,
            Margin = new Thickness(18, 16, 18, 8),
            Children =
            {
                new TextBlock { Text = "选择数据库类型", FontSize = 15, FontWeight = FontWeight.SemiBold },
                new TextBlock
                {
                    Text = "选好类型后在连接表单里填主机、库名、账号；可先测试连接，再命名保存。",
                    FontSize = 11,
                    Foreground = Palette.Muted,
                    TextWrapping = TextWrapping.Wrap,
                },
            },
        };

        _status.FontSize = 11;
        _status.Foreground = Palette.Error;
        _status.TextWrapping = TextWrapping.Wrap;

        var continueButton = new Button { Content = "继续", IsDefault = true, MinWidth = 96 };
        continueButton.Click += async (_, _) => await ContinueAsync();
        var cancelButton = new Button { Content = "取消", IsCancel = true, MinWidth = 88 };
        cancelButton.Click += (_, _) => Close();

        var footer = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(18, 8, 18, 14),
            Children = { cancelButton, continueButton },
        };

        var root = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(header);
        root.Children.Add(footer);
        root.Children.Add(_body);
        _body.Children.Add(_picker);
        Content = root;
    }

    private async Task ContinueAsync()
    {
        if (_selected is not { } provider)
        {
            _status.Text = "先选一种数据库类型";
            return;
        }

        var host = App.Host;
        if (host is null)
        {
            _status.Text = "会话宿主未就绪，无法测试连接";
            return;
        }

        var dialog = new ConnectDialog(
            _providers,
            provider.Id,
            null,
            _existingNames,
            "新建数据源 · " + provider.DisplayName,
            "保存并完成",
            null,
            null,
            true,
            null,
            null,
            null,
            null,
            profile => host.OpenAsync(profile, CancellationToken.None));

        var result = await dialog.ShowDialog<ConnectDialog.ConnectionEditResult?>(this);
        if (result?.Profile is not { } profile)
        {
            Close();
            return;
        }

        var duplicate = NewDataSourceWizardModel.ValidateName(profile.Name, _existingNames);
        if (duplicate is not null)
        {
            _status.Text = duplicate;
            return;
        }

        SavedConnection saved;
        try
        {
            saved = DataSourceWizardPersistence.Save(
                profile,
                existingId: null,
                sshPassword: profile.Tunnel?.Password,
                proxyPassword: profile.Proxy?.Password,
                saveDatabasePassword: result.SavePassword);
        }
        catch (Exception ex)
        {
            _status.Text = "保存数据源失败：" + ex.Message;
            return;
        }

        _saved = saved;
        _onSaved?.Invoke(saved);
        ShowCompletion(saved);
    }

    private void ShowCompletion(SavedConnection saved)
    {
        _body.Children.Clear();
        var summary = new TextBlock
        {
            Text = "数据源已保存：" + saved.Name + "（" + saved.ProviderId + "）\n"
                   + "已写入本地设置，重启后仍在；左侧连接列表里可以直接连接。",
            FontSize = 13,
            Foreground = Palette.Text,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(4, 12),
        };
        var finish = new Button { Content = "完成", IsDefault = true, MinWidth = 96, HorizontalAlignment = HorizontalAlignment.Left };
        finish.Click += (_, _) => Close();
        _body.Children.Add(summary);
        _body.Children.Add(finish);
    }
}
