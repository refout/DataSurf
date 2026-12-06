using Avalonia.Input;


namespace DataSurf.Desktop.Schema.Editor.Database;

internal sealed partial class DatabaseEditorWindow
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

            _colorizer.Refresh(text);
            _preview.TextArea.Caret.Offset = 0;
            _preview.TextArea.TextView.Redraw();
        }
        catch (Exception ex)
        {
            var text = "-- " + ex.Message;
            _preview.Document.Text = text;
            _colorizer.Refresh(text);
            _preview.TextArea.TextView.Redraw();
        }
    }

    private IReadOnlyList<string> BuildStatements()
    {
        var statements = new List<string>();
        var name = _draft.Name.Trim();
        if (name.Length == 0)
        {
            return statements;
        }

        var currentName = name;
        if (_create)
        {
            var options = new List<string>();
            if (!string.IsNullOrWhiteSpace(_draft.Owner))
            {
                options.Add("owner " + TableDdlBuilder.Quote(_draft.Owner.Trim()));
            }

            if (_draft.Template)
            {
                options.Add("is_template true");
            }

            if (!_draft.AllowConnections)
            {
                options.Add("allow_connections false");
            }

            if (!string.IsNullOrWhiteSpace(_draft.Tablespace))
            {
                options.Add("tablespace " + TableDdlBuilder.Quote(_draft.Tablespace.Trim()));
            }

            var sql = "create database " + TableDdlBuilder.Quote(name);
            if (options.Count > 0)
            {
                sql += "\n    with " + string.Join("\n         ", options);
            }

            statements.Add(sql + ";");
            if (!string.IsNullOrWhiteSpace(_draft.Comment))
            {
                statements.Add("comment on database " + TableDdlBuilder.Quote(name) + " is "
                               + TableDdlBuilder.Literal(_draft.Comment.Trim()) + ";");
            }
        }
        else
        {
            if (!_draft.Name.Equals(_draft.OriginalName, StringComparison.Ordinal))
            {
                statements.Add("alter database " + TableDdlBuilder.Quote(_draft.OriginalName) + " rename to "
                               + TableDdlBuilder.Quote(_draft.Name) + ";");
                currentName = _draft.Name;
            }

            if (!string.IsNullOrWhiteSpace(_draft.Owner)
                && !_draft.Owner.Equals(_draft.OriginalOwner, StringComparison.Ordinal))
            {
                statements.Add("alter database " + TableDdlBuilder.Quote(currentName) + " owner to "
                               + TableDdlBuilder.Quote(_draft.Owner.Trim()) + ";");
            }

            if (_draft.Template != _draft.OriginalTemplate)
            {
                statements.Add("alter database " + TableDdlBuilder.Quote(currentName) + " with is_template "
                               + (_draft.Template ? "true" : "false") + ";");
            }

            if (_draft.AllowConnections != _draft.OriginalAllowConnections)
            {
                statements.Add("alter database " + TableDdlBuilder.Quote(currentName) + " with allow_connections "
                               + (_draft.AllowConnections ? "true" : "false") + ";");
            }

            if (!string.IsNullOrWhiteSpace(_draft.Tablespace)
                && !_draft.Tablespace.Equals(_draft.OriginalTablespace, StringComparison.Ordinal))
            {
                statements.Add("alter database " + TableDdlBuilder.Quote(currentName) + " set tablespace "
                               + TableDdlBuilder.Quote(_draft.Tablespace.Trim()) + ";");
            }

            if (!_draft.Comment.Equals(_draft.OriginalComment, StringComparison.Ordinal))
            {
                statements.Add("comment on database " + TableDdlBuilder.Quote(currentName) + " is "
                               + (string.IsNullOrWhiteSpace(_draft.Comment)
                                   ? "null"
                                   : TableDdlBuilder.Literal(_draft.Comment.Trim())) + ";");
            }
        }

        var current = _draft.Grants.ToDictionary(
            grant => grant.Grantee.Trim(),
            grant => NormalizePrivileges(grant.Privileges),
            StringComparer.OrdinalIgnoreCase);
        if (!_create)
        {
            var original = _draft.Grants
                .Where(grant => grant.OriginalPrivileges.Length > 0)
                .ToDictionary(
                    grant => grant.Grantee.Trim(),
                    grant => NormalizePrivileges(grant.OriginalPrivileges),
                    StringComparer.OrdinalIgnoreCase);
            foreach (var old in original)
            {
                if (!current.ContainsKey(old.Key))
                {
                    statements.Add("revoke all on database " + TableDdlBuilder.Quote(currentName)
                                   + " from " + TableDdlBuilder.Quote(old.Key) + ";");
                }
            }
        }

        foreach (var grant in current)
        {
            if (string.IsNullOrWhiteSpace(grant.Key) || string.IsNullOrWhiteSpace(grant.Value))
            {
                continue;
            }

            if (!_create
                && _draft.Grants.FirstOrDefault(item =>
                    item.Grantee.Equals(grant.Key, StringComparison.OrdinalIgnoreCase)) is { } existing
                && NormalizePrivileges(existing.OriginalPrivileges)
                    .Equals(grant.Value, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!_create)
            {
                statements.Add("revoke all on database " + TableDdlBuilder.Quote(currentName)
                               + " from " + TableDdlBuilder.Quote(grant.Key) + ";");
            }

            statements.Add("grant " + grant.Value + " on database " + TableDdlBuilder.Quote(currentName)
                           + " to " + TableDdlBuilder.Quote(grant.Key) + ";");
        }

        return statements;
    }

    private static string NormalizePrivileges(string value)
    {
        var parts = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part => part.ToUpperInvariant())
            .Where(part => AllowedPrivileges.Contains(part, StringComparer.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        return string.Join(", ", parts);
    }
}
