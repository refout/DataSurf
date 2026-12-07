using System.Security.Cryptography;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace DataSurf.Desktop.Schema.Windows;
/// <summary>
/// 大对象查看器：文本按块加载、二进制给十六进制，常见图片给缩略图。
/// 只读，只有整体替换入口（交给外层），不做局部编辑。
/// </summary>
internal sealed class LargeObjectWindow : Window
{
    private const int ChunkSize = 64 * 1024;
    private const long WarnSize = 256L * 1024 * 1024;

    private readonly byte[] _bytes;
    private readonly TextBox _text = new();
    private readonly TextBox _hex = new();
    private readonly Image _image = new();
    private readonly TextBlock _info = new();
    private readonly Button _more = new();
    private int _loaded;

    public LargeObjectWindow(string column, byte[] bytes, bool isText)
    {
        _bytes = bytes;
        Title = "大对象 · " + column;
        Width = 820;
        Height = 620;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Palette.Background;

        _info.FontSize = 11;
        _info.Foreground = Palette.Muted;
        _info.TextWrapping = TextWrapping.Wrap;

        _text.IsReadOnly = true;
        _text.AcceptsReturn = true;
        _text.FontFamily = new FontFamily("Cascadia Mono, Consolas, monospace");
        _text.FontSize = 12;

        _hex.IsReadOnly = true;
        _hex.AcceptsReturn = true;
        _hex.FontFamily = new FontFamily("Cascadia Mono, Consolas, monospace");
        _hex.FontSize = 12;

        _image.Stretch = Stretch.Uniform;

        _more.Content = "加载下一块";
        _more.Click += (_, _) =>
        {
            LoadChunk();
            Refresh();
        };

        var close = new Button { Content = "关闭", MinWidth = 80 };
        close.Click += (_, _) => Close();

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 8, 0, 0),
            Children = { _more, close },
        };

        var tabs = new TabControl
        {
            Items =
            {
                new TabItem { Header = "文本", Content = _text },
                new TabItem { Header = "十六进制", Content = _hex },
                new TabItem { Header = "图片", Content = _image },
            },
        };

        _kind = isText ? 0 : 1;
        _hasImage = TryLoadImage();
        tabs.SelectedIndex = _kind;

        var body = new DockPanel { Margin = new Thickness(16, 14, 16, 14) };
        DockPanel.SetDock(actions, Dock.Bottom);
        body.Children.Add(actions);
        DockPanel.SetDock(_info, Dock.Top);
        body.Children.Add(_info);
        body.Children.Add(tabs);

        Content = body;

        LoadChunk();
        Refresh();
    }

    private readonly int _kind;
    private readonly bool _hasImage;

    private static readonly byte[] PngMagic = { 0x89, 0x50, 0x4E, 0x47 };
    private static readonly byte[] JpegMagic = { 0xFF, 0xD8, 0xFF };
    private static readonly byte[] GifMagic = { 0x47, 0x49, 0x46, 0x38 };
    private static readonly byte[] BmpMagic = { 0x42, 0x4D };

    /// <summary>只认魔数，认不出就不猜。</summary>
    private static string? Magic(byte[] bytes)
    {
        if (StartsWith(bytes, PngMagic))
        {
            return "PNG";
        }

        if (StartsWith(bytes, JpegMagic))
        {
            return "JPEG";
        }

        if (StartsWith(bytes, GifMagic))
        {
            return "GIF";
        }

        if (StartsWith(bytes, BmpMagic))
        {
            return "BMP";
        }

        if (bytes.Length > 11 && bytes[8] == 'W' && bytes[9] == 'E' && bytes[10] == 'B' && bytes[11] == 'P')
        {
            return "WebP";
        }

        return null;
    }

    private static bool StartsWith(byte[] bytes, byte[] magic) =>
        bytes.Length >= magic.Length && bytes.AsSpan(0, magic.Length).SequenceEqual(magic);

    private void LoadChunk()
    {
        if (_loaded >= _bytes.Length)
        {
            return;
        }

        var size = Math.Min(ChunkSize, _bytes.Length - _loaded);
        var slice = new byte[size];
        Array.Copy(_bytes, _loaded, slice, 0, size);
        _text.Text = (_text.Text ?? string.Empty) + Encoding.UTF8.GetString(slice);
        _hex.Text = (_hex.Text ?? string.Empty) + Hex(slice, _loaded);
        _loaded += size;
    }

    private void Refresh()
    {
        var magic = Magic(_bytes);
        var encoding = magic is null ? "文本按 UTF-8 猜测" : "二进制（" + magic + "）";
        _info.Text = "大小 " + Describe(_bytes.Length)
                     + " · 已加载 " + Describe(_loaded) + " / 偏移 " + _loaded
                     + " · 编码 " + encoding;

        if (_bytes.Length > WarnSize)
        {
            _info.Text += "\n超过 256 MB 上限，只显示前若干字节，不保证完整。";
        }

        if (magic is not null && !_hasImage)
        {
            _info.Text += "\n图片无法解码，改用十六进制查看。";
        }

        _more.IsEnabled = _loaded < _bytes.Length;
        _more.Content = _more.IsEnabled ? "加载下一块（每块 64 KB）" : "已全部加载";
    }

    private bool TryLoadImage()
    {
        if (Magic(_bytes) is null || _bytes.Length > 32 * 1024 * 1024)
        {
            return false;
        }

        try
        {
            using var stream = new MemoryStream(_bytes);
            _image.Source = new Bitmap(stream);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static string Hex(byte[] bytes, int offset)
    {
        var builder = new StringBuilder(bytes.Length * 3);
        for (var i = 0; i < bytes.Length; i += 16)
        {
            builder.Append((offset + i).ToString("X8")).Append("  ");
            for (var j = 0; j < 16 && i + j < bytes.Length; j++)
            {
                builder.Append(bytes[i + j].ToString("X2")).Append(' ');
            }

            builder.Append(' ').Append(Ascii(bytes, i));
            builder.AppendLine();
        }

        return builder.ToString();
    }

    private static string Ascii(byte[] bytes, int start)
    {
        var builder = new StringBuilder(16);
        for (var i = start; i < start + 16 && i < bytes.Length; i++)
        {
            var value = bytes[i];
            builder.Append(value is >= 32 and < 127 ? (char)value : '.');
        }

        return builder.ToString();
    }

    private static string Describe(long bytes) => bytes switch
    {
        < 1024 => bytes + " B",
        < 1024 * 1024 => (bytes / 1024.0).ToString("F1") + " KB",
        _ => (bytes / 1024.0 / 1024.0).ToString("F1") + " MB",
    };

    /// <summary>自检：回读大对象字节长度（未截断）。</summary>
    internal int SizeForTest => _bytes.Length;

    /// <summary>自检：回读大对象原始字节（查看器分块加载不影响这份全量引用）。</summary>
    internal byte[] BytesForTest => _bytes;

    /// <summary>自检：大对象字节的 SHA256，大写十六进制。</summary>
    internal string Sha256ForTest() => Convert.ToHexString(SHA256.HashData(_bytes));

    /// <summary>自检：大对象字节的纯十六进制（大写、无偏移与 ASCII 列），供往返比对。</summary>
    internal string HexForTest() => Convert.ToHexString(_bytes);
}
