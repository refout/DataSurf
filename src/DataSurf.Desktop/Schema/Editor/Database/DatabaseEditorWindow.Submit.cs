using Avalonia.Input;


namespace DataSurf.Desktop.Schema.Editor.Database;

internal sealed partial class DatabaseEditorWindow
{
    private string? Validate()
    {
        if (string.IsNullOrWhiteSpace(_draft.Name))
        {
            return "数据库名不能为空";
        }

        foreach (var grant in _draft.Grants)
        {
            if (string.IsNullOrWhiteSpace(grant.Grantee))
            {
                return "授权对象不能为空";
            }

            if (string.IsNullOrWhiteSpace(NormalizePrivileges(grant.Privileges)))
            {
                return "权限只能填 CONNECT、CREATE、TEMPORARY 或 ALL";
            }
        }

        return null;
    }

    private async Task ConfirmAsync()
    {
        if (_busy)
        {
            return;
        }

        var error = Validate();
        if (error is not null)
        {
            ShowError(error);
            return;
        }

        IReadOnlyList<string> statements;
        try
        {
            statements = BuildStatements();
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
            return;
        }

        if (statements.Count == 0)
        {
            Close(true);
            return;
        }

        _busy = true;
        _ok.IsEnabled = false;
        _error.IsVisible = false;
        try
        {
            foreach (var statement in statements)
            {
                await _session.ExecuteAsync(statement, CancellationToken.None);
            }

            Close(true);
        }
        catch (Exception ex)
        {
            ShowError("执行失败：" + ex.Message);
        }
        finally
        {
            _busy = false;
            _ok.IsEnabled = true;
        }
    }

    private void ShowError(string message)
    {
        _error.Text = message;
        _error.IsVisible = true;
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close(false);
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && (e.KeyModifiers & KeyModifiers.Control) != 0)
        {
            _ = ConfirmAsync();
            e.Handled = true;
        }
    }
}
