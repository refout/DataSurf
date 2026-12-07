using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using DataSurf.Abstractions;
using DataSurf.Core.Diagnostics;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.Windows;
/// <summary>
/// 状态页。每张卡片对应一条指标查询：成功就写值并记采集时间，失败只黑这一张，
/// 卡片上留重试。关闭窗口即停掉定时器，不再向服务器发任何周期查询。
/// </summary>
internal sealed class StatusWindow : Window
{
    private readonly IDbSession _session;
    private readonly ProviderDescriptor _descriptor;
    private readonly MetricSet _metrics;
    private readonly Dictionary<string, MetricCard> _cards = new();
    private readonly ResultGridView _topTables = new();
    private readonly TextBlock _summary = new();
    private readonly Button _pause = new();
    private readonly ComboBox _interval = new();
    private readonly DispatcherTimer _timer = new();
    private bool _paused;

    private StatusWindow(IDbSession session, ProviderDescriptor descriptor)
    {
        _session = session;
        _descriptor = descriptor;
        _metrics = ServerMetrics.For(descriptor.Id);

        Title = Ui.T("Status") + " · " + descriptor.DisplayName;
        Width = 880;
        Height = 640;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _summary.FontSize = 11;
        _summary.Foreground = Palette.Muted;
        _summary.VerticalAlignment = VerticalAlignment.Center;

        _pause.Content = Ui.T("Pause");
        _pause.Click += (_, _) =>
        {
            _paused = !_paused;
            _pause.Content = _paused ? Ui.T("Resume") : Ui.T("Pause");
            if (!_paused)
            {
                _ = RefreshAsync();
            }
        };

        _interval.ItemsSource = new[] { Ui.T("Seconds 5"), Ui.T("Seconds 15"), Ui.T("Seconds 60") };
        _interval.SelectedIndex = 1;
        _interval.MinWidth = 90;
        _interval.SelectionChanged += (_, _) =>
        {
            _timer.Interval = TimeSpan.FromSeconds(_interval.SelectedIndex switch
            {
                0 => 5,
                2 => 60,
                _ => 15,
            });
        };

        _timer.Interval = TimeSpan.FromSeconds(15);
        _timer.Tick += async (_, _) =>
        {
            if (!_paused)
            {
                await RefreshAsync();
            }
        };

        Content = BuildLayout();
        Opened += async (_, _) =>
        {
            await RefreshAsync();
            if (_metrics.Supported)
            {
                _timer.Start();
            }
        };
        Closed += (_, _) => _timer.Stop();
    }

    /// <summary>按会话与提供程序描述创建状态窗。</summary>
    /// <param name="session">当前会话。</param>
    /// <param name="descriptor">提供程序描述。</param>
    /// <returns>新建的状态窗实例。</returns>
    public static StatusWindow For(IDbSession session, ProviderDescriptor descriptor) =>
        new(session, descriptor);

    private Control BuildLayout()
    {
        var header = new DockPanel { Margin = new Thickness(12, 12, 12, 0) };
        var refresh = new Button { Content = Ui.T("Refresh") };
        refresh.Click += async (_, _) => await RefreshAsync();
        var right = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock
                {
                    Text = Ui.T("Refresh Interval"),
                    Foreground = Palette.Muted,
                    FontSize = 11,
                    VerticalAlignment = VerticalAlignment.Center,
                },
                _interval,
                refresh,
                _pause,
            },
        };
        DockPanel.SetDock(right, Dock.Right);
        header.Children.Add(right);
        header.Children.Add(new TextBlock
        {
            Text = _descriptor.DisplayName + " · " + (_metrics.Supported ? Ui.T("Server Metrics") : Ui.T("No Metrics")),
            Foreground = Palette.TextStrong,
            FontSize = 13,
            VerticalAlignment = VerticalAlignment.Center,
        });

        var body = new StackPanel { Spacing = 8, Margin = new Thickness(12, 10, 12, 12) };
        if (!_metrics.Supported)
        {
            body.Children.Add(new Border
            {
                Background = Palette.Surface,
                BorderBrush = Palette.Border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(12),
                Child = new TextBlock
                {
                    Text = _metrics.UnsupportedReason ?? Ui.T("No Metrics Reason"),
                    Foreground = Palette.Text,
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap,
                },
            });
        }
        else
        {
            var cards = new WrapPanel { Orientation = Orientation.Horizontal, ItemWidth = 276, ItemHeight = 104 };
            foreach (var metric in _metrics.Metrics)
            {
                var card = new MetricCard(metric);
                card.RetryRequested += async (_, _) => await CollectAsync(metric, card);
                _cards[metric.Key] = card;
                cards.Children.Add(card);
            }
            body.Children.Add(cards);

            var tablesHeader = new TextBlock
            {
                Text = Ui.T("Top Tables Heading"),
                Foreground = Palette.Muted,
                FontSize = 11,
                Margin = new Thickness(0, 4, 0, 0),
            };
            body.Children.Add(tablesHeader);
            _topTables.Height = 220;
            body.Children.Add(_topTables);
        }

        body.Children.Add(_summary);

        var root = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);
        root.Children.Add(new ScrollViewer { Content = body });
        return root;
    }

    private async Task RefreshAsync()
    {
        if (!_metrics.Supported)
        {
            _summary.Text = Ui.T("Not Collected", _metrics.UnsupportedReason ?? "provider has no Metrics declared");
            return;
        }

        await Task.WhenAll(_metrics.Metrics.Select(metric => CollectAsync(metric, _cards[metric.Key])));
        if (_descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var result = await _session.ExecuteAsync(ServerMetrics.PostgresTopTables, CancellationToken.None);
                _topTables.SetResult(result);
            }
            catch (ProviderException error)
            {
                _topTables.SetResult(QueryResult.Empty(TimeSpan.Zero, Ui.T("Table Size Failed", error.Message)));
            }
        }
    }

    private async Task CollectAsync(MetricDefinition metric, MetricCard card)
    {
        try
        {
            var result = await _session.ExecuteAsync(metric.Sql, CancellationToken.None);
            card.ShowValue(Format(result), DateTime.Now);
            _summary.Text = Ui.T("Collected At", DateTime.Now.ToString("HH:mm:ss"));
        }
        catch (ProviderException error)
        {
            card.ShowError(error.Kind == ProviderErrorKind.Permission
                ? Ui.T("Permission Denied", error.Message)
                : Ui.T("Collection Failed", error.Message));
        }
        catch (Exception error)
        {
            card.ShowError(Ui.T("Collection Failed", error.Message));
        }
    }

    /// <summary>单值指标取第一格；连接数这类一行多列按“标签 值”拼起来。</summary>
    private static string Format(QueryResult result)
    {
        if (result.Rows.Count == 0)
        {
            return Ui.T("No Data");
        }

        var row = result.Rows[0];
        if (result.Columns.Count == 1)
        {
            return S(row[0]);
        }

        if (result.Columns.Count == 3
            && result.Columns[0].Name.Equals("active", StringComparison.OrdinalIgnoreCase))
        {
            return Ui.T("Activity Summary", S(row[0]), S(row[1]), S(row[2]));
        }

        if (result.Columns.Count == 2 && result.Columns[0].Name.Equals("xact_commit", StringComparison.OrdinalIgnoreCase))
        {
            return Ui.T("Xact Summary", S(row[0]), S(row[1]));
        }

        return string.Join(" · ", result.Columns.Select((column, index) => column.Name + " " + S(row[index])));
    }

    private static string S(object? value) => value switch
    {
        null => "—",
        string text => text,
        _ => Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? "—",
    };
}

/// <summary>一张指标卡片：标题、值、来源、采集时间；失败时显示原因和重试。</summary>
internal sealed class MetricCard : Border
{
    private readonly TextBlock _value = new();
    private readonly TextBlock _meta = new();
    private readonly Button _retry = new();
    private readonly string _source;

    public event EventHandler? RetryRequested;

    public MetricCard(MetricDefinition metric)
    {
        Background = Palette.Surface;
        BorderBrush = Palette.Border;
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(4);
        Padding = new Thickness(10, 8, 10, 8);
        Margin = new Thickness(0, 0, 8, 8);

        _value.FontSize = 15;
        _value.Foreground = Palette.TextStrong;
        _value.Text = "…";
        _value.TextTrimming = TextTrimming.CharacterEllipsis;

        _meta.FontSize = 10;
        _meta.Foreground = Palette.Faint;
        _meta.TextWrapping = TextWrapping.Wrap;
        _source = metric.Source;
        _meta.Text = _source;

        _retry.Content = Ui.T("Retry");
        _retry.IsVisible = false;
        _retry.FontSize = 11;
        _retry.Click += (_, _) =>
        {
            RetryRequested?.Invoke(this, EventArgs.Empty);
        };

        var title = new TextBlock
        {
            Text = metric.Label,
            FontSize = 11,
            Foreground = Palette.Muted,
        };
        Child = new StackPanel
        {
            Spacing = 2,
            Children = { title, _value, _meta, _retry },
        };
    }

    /// <summary>展示采集到的正常取值，并记录采集时间。</summary>
    /// <param name="value">要展示的取值。</param>
    /// <param name="at">采集时间。</param>
    public void ShowValue(string value, DateTime at)
    {
        _value.Text = value;
        ToolTip.SetTip(_value, value);
        _value.Foreground = Palette.TextStrong;
        _retry.IsVisible = false;
        _meta.Text = Ui.T("Card Meta", _source, at.ToString("HH:mm:ss"));
    }

    /// <summary>展示采集失败信息，并露出重试入口。</summary>
    /// <param name="message">错误说明。</param>
    public void ShowError(string message)
    {
        _value.Text = message;
        _value.Foreground = Palette.Error;
        _retry.IsVisible = true;
    }
}





