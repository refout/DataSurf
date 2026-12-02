using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;
using DataSurf.Sql.Structure;

namespace DataSurf.Desktop;

/// <summary>
/// 编辑器的着色器：一次切词给整篇上色，诊断区间额外压一条下划线。
/// 不依赖 AvaloniaEdit 的 XSHD 语法定义（那是运行时反射加载的资源，
/// AOT 下能不能用没有保证），所以这里全程只吃自己的词法结果。
/// </summary>
internal sealed class SqlLineColorizer : DocumentColorizingTransformer
{
    private IReadOnlyList<SqlToken> _tokens = Array.Empty<SqlToken>();
    private IReadOnlyList<SqlDiagnostic> _diagnostics = Array.Empty<SqlDiagnostic>();
    private string _source = string.Empty;

    public void Refresh(string text)
    {
        _source = text ?? string.Empty;
        _tokens = SqlLexer.Tokenize(_source);
        _diagnostics = Array.Empty<SqlDiagnostic>();
    }

    public void SetDiagnostics(IReadOnlyList<SqlDiagnostic> diagnostics) => _diagnostics = diagnostics;

    protected override void ColorizeLine(DocumentLine line)
    {
        var lineStart = line.Offset;
        var lineEnd = line.EndOffset;

        foreach (var token in _tokens)
        {
            if (token.Start >= lineEnd)
            {
                break;
            }

            var start = Math.Max(token.Start, lineStart);
            var end = Math.Min(token.Start + token.Length, lineEnd);
            if (start >= end)
            {
                continue;
            }

            var brush = BrushFor(token.Kind, token.TextOf(_source));
            if (brush is not null)
            {
                ChangeLinePart(start, end, element => element.TextRunProperties.SetForegroundBrush(brush));
            }
        }

        foreach (var diagnostic in _diagnostics)
        {
            var start = Math.Max(diagnostic.Start, lineStart);
            var end = Math.Min(diagnostic.Start + diagnostic.Length, lineEnd);
            if (start >= end)
            {
                continue;
            }

            ChangeLinePart(start, end, element =>
            {
                element.TextRunProperties.SetForegroundBrush(Palette.Error);
                element.TextRunProperties.SetTextDecorations(Avalonia.Media.TextDecorations.Underline);
            });
        }
    }

    private static Avalonia.Media.IBrush? BrushFor(SqlTokenKind kind, string text) => kind switch
    {
        SqlTokenKind.Comment => Palette.Comment,
        SqlTokenKind.String => Palette.String,
        SqlTokenKind.Number => Palette.Number,
        SqlTokenKind.QuotedIdentifier => Palette.Identifier,
        SqlTokenKind.Word => Spelling.IsKeyword(text) ? Palette.Keyword : Palette.Code,
        _ => Palette.Code
    };
}
