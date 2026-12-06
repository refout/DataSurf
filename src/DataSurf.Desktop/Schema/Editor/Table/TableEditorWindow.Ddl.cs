namespace DataSurf.Desktop.Schema.Editor.Table;

internal sealed partial class TableEditorWindow
{

    private void UpdatePreview()
    {
        if (!_loaded)
        {
            return;
        }

        try
        {
            var statements = BuildStatements();
            var text = statements.Count == 0 ? "-- 没有变更" : string.Join("\n\n", statements);
            if (!string.Equals(_preview.Text, text, StringComparison.Ordinal))
            {
                _preview.Document.Text = text;
            }

            _previewColorizer.Refresh(text);
            _preview.TextArea.Caret.Offset = 0;
            _preview.TextArea.TextView.Redraw();
        }
        catch (Exception ex)
        {
            var text = "-- " + ex.Message;
            _preview.Document.Text = text;
            _previewColorizer.Refresh(text);
            _preview.TextArea.TextView.Redraw();
        }
    }

    private IReadOnlyList<string> BuildStatements()
    {
        EnsureGeneratedNames();
        if (_create)
        {
            return TableDdlBuilder.BuildCreate(_draft, _provider);
        }

        return TableDdlBuilder.BuildAlter(
            _draft,
            _currentColumns,
            _currentIndexes,
            _currentKeys,
            _currentForeignKeys,
            _currentChecks,
            _provider);
    }

    private void EnsureGeneratedNames()
    {
        foreach (var key in _draft.Keys.Where(key => string.IsNullOrWhiteSpace(key.Name)))
        {
            key.Name = TableDdlBuilder.AutoName(_draft.Name, key.Columns, key.Primary ? "pkey" : "key");
        }

        foreach (var index in _draft.Indexes.Where(index => string.IsNullOrWhiteSpace(index.Name)))
        {
            index.Name = TableDdlBuilder.AutoName(_draft.Name, index.Columns, "idx");
        }

        foreach (var foreignKey in _draft.ForeignKeys.Where(key => string.IsNullOrWhiteSpace(key.Name)))
        {
            foreignKey.Name = TableDdlBuilder.AutoName(
                _draft.Name,
                foreignKey.Pairs.Select(pair => pair.Column).ToArray(),
                "fkey");
        }

        foreach (var check in _draft.Checks.Where(check => string.IsNullOrWhiteSpace(check.Name)))
        {
            check.Name = TableDdlBuilder.AutoName(_draft.Name, Array.Empty<string>(), "check");
        }
    }
}
