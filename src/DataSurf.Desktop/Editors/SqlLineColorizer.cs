using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;
using DataSurf.Sql.Structure;

namespace DataSurf.Desktop.Editors;
/// <summary>
/// 编辑器的着色器：一次切词给整篇上色。诊断不在这里画，交给 SqlDiagnosticOverlay。
/// 不依赖 AvaloniaEdit 的 XSHD 语法定义（那是运行时反射加载的资源，
/// AOT 下能不能用没有保证），所以这里全程只吃自己的词法结果。
/// </summary>
internal sealed class SqlLineColorizer : DocumentColorizingTransformer
{
    private IReadOnlyList<SqlToken> _tokens = Array.Empty<SqlToken>();

    private string _source = string.Empty;

    /// <summary>重新切词并缓存源码与令牌，供逐行着色使用。</summary>
    /// <param name="text">当前编辑器正文。</param>
    public void Refresh(string text)
    {
        _source = text ?? string.Empty;
        _tokens = SqlLexer.Tokenize(_source);
    }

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
