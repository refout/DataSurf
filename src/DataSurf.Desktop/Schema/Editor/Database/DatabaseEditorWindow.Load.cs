namespace DataSurf.Desktop.Schema.Editor.Database;

internal sealed partial class DatabaseEditorWindow
{
    private async Task InitializeAsync()
    {
        try
        {
            await LoadRolesAsync();
            await LoadTablespacesAsync();
            if (_provider.Equals("postgres", StringComparison.OrdinalIgnoreCase))
            {
                if (_create)
                {
                    var current = await _session.ExecuteAsync("select current_user", CancellationToken.None);
                    if (current.Rows.Count > 0)
                    {
                        SetOwner(Convert.ToString(current.Rows[0][0]) ?? string.Empty);
                    }
                }
                else
                {
                    await LoadDatabaseAsync();
                    await LoadGrantsAsync();
                }
            }

            _name.Text = _draft.Name;
            _comment.Text = _draft.Comment;
            _template.IsChecked = _draft.Template;
            _allowConnections.IsChecked = _draft.AllowConnections;
            _owner.Text = _draft.Owner;
            _owner.SelectedItem = string.IsNullOrWhiteSpace(_draft.Owner) ? null : _draft.Owner;
            _tablespace.Text = _draft.Tablespace;
            _tablespace.SelectedItem = string.IsNullOrWhiteSpace(_draft.Tablespace) ? null : _draft.Tablespace;
            _loaded = true;
            RebuildGrants();
            UpdatePreview();
            if (_create)
            {
                _name.Focus();
            }
        }
        catch (Exception ex)
        {
            _error.Text = "读取数据库属性失败：" + ex.Message;
            _error.IsVisible = true;
            _ok.IsEnabled = false;
        }
    }

    private async Task LoadRolesAsync()
    {
        var roles = new List<string>();
        try
        {
            var result = await _session.ExecuteAsync(
                "select rolname from pg_roles order by rolname",
                CancellationToken.None);
            roles.AddRange(result.Rows
                .Select(row => Convert.ToString(row[0]))
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Select(name => name!));
        }
        catch (Exception)
        {
            // 非 PostgreSQL 也没有这个对话框要用的字段；保持空列表，仍允许手输。
        }

        _owner.ItemsSource = roles;
    }

    private async Task LoadTablespacesAsync()
    {
        var tablespaces = new List<string>();
        try
        {
            var result = await _session.ExecuteAsync(
                "select spcname from pg_tablespace order by spcname",
                CancellationToken.None);
            tablespaces.AddRange(result.Rows
                .Select(row => Convert.ToString(row[0]))
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Select(name => name!));
        }
        catch (Exception)
        {
            // 非 PostgreSQL 也没有这个对话框要用的字段；保持空列表，仍允许手输。
        }

        _tablespace.ItemsSource = tablespaces;
    }

    private async Task LoadDatabaseAsync()
    {
        var sql = "select d.datname, shobj_description(d.oid, 'pg_database'), "
                  + "pg_get_userbyid(d.datdba), d.datistemplate, d.datallowconn, "
                  + "coalesce(ts.spcname, '') "
                  + "from pg_database d left join pg_tablespace ts on ts.oid = d.dattablespace "
                  + "where d.datname = " + TableDdlBuilder.Literal(_draft.OriginalName);
        var result = await _session.ExecuteAsync(sql, CancellationToken.None);
        if (result.Rows.Count == 0)
        {
            throw new InvalidOperationException("找不到数据库 " + _draft.OriginalName);
        }

        var row = result.Rows[0];
        _draft.Name = Convert.ToString(row[0]) ?? _draft.OriginalName;
        _draft.OriginalName = _draft.Name;
        _draft.Comment = row[1] is DBNull ? string.Empty : Convert.ToString(row[1]) ?? string.Empty;
        _draft.OriginalComment = _draft.Comment;
        _draft.Owner = row[2] is DBNull ? string.Empty : Convert.ToString(row[2]) ?? string.Empty;
        _draft.OriginalOwner = _draft.Owner;
        _draft.Template = row[3] is not DBNull && Convert.ToBoolean(row[3]);
        _draft.OriginalTemplate = _draft.Template;
        _draft.AllowConnections = row[4] is DBNull || Convert.ToBoolean(row[4]);
        _draft.OriginalAllowConnections = _draft.AllowConnections;
        _draft.Tablespace = row[5] is DBNull ? string.Empty : Convert.ToString(row[5]) ?? string.Empty;
        _draft.OriginalTablespace = _draft.Tablespace;
    }

    private async Task LoadGrantsAsync()
    {
        _draft.Grants.Clear();
        var sql = "select pg_get_userbyid(a.grantee), "
                  + "string_agg(a.privilege_type, ', ' order by a.privilege_type) "
                  + "from pg_database d cross join lateral aclexplode(d.datacl) a "
                  + "where d.datname = " + TableDdlBuilder.Literal(_draft.OriginalName)
                  + " and a.grantee <> 0 group by 1 order by 1";
        try
        {
            var result = await _session.ExecuteAsync(sql, CancellationToken.None);
            foreach (var row in result.Rows)
            {
                _draft.Grants.Add(new GrantDraft
                {
                    Grantee = Convert.ToString(row[0]) ?? string.Empty,
                    Privileges = Convert.ToString(row[1]) ?? string.Empty,
                    OriginalPrivileges = Convert.ToString(row[1]) ?? string.Empty,
                });
            }
        }
        catch (Exception)
        {
            // 没有 ACL 权限时不让整个对话框打不开。
        }
    }

    private void SetOwner(string? value)
    {
        _draft.Owner = value?.Trim() ?? string.Empty;
        UpdatePreview();
    }

    private void SetTablespace(string? value)
    {
        _draft.Tablespace = value?.Trim() ?? string.Empty;
        UpdatePreview();
    }
}
