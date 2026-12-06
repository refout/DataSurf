using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using AvaloniaGrid = Avalonia.Controls.Grid;


namespace DataSurf.Desktop.Schema.Editor.Database;

internal sealed partial class DatabaseEditorWindow
{
    private void RebuildGrants()
    {
        _grants.Children.Clear();
        if (_draft.Grants.Count == 0)
        {
            _grants.Children.Add(new TextBlock
            {
                Text = "Nothing to show",
                FontSize = 12,
                Foreground = Palette.Faint,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 36, 0, 0),
            });
            return;
        }

        var roles = (_owner.ItemsSource as IEnumerable<string>)?.ToArray() ?? Array.Empty<string>();
        for (var i = 0; i < _draft.Grants.Count; i++)
        {
            var index = i;
            var grant = _draft.Grants[index];
            var row = new AvaloniaGrid
            {
                ColumnDefinitions = new ColumnDefinitions("220,*"),
                Height = 28,
                Margin = new Thickness(2, 0, 2, 1),
            };
            var grantee = new ComboBox
            {
                ItemsSource = roles,
                SelectedItem = string.IsNullOrWhiteSpace(grant.Grantee) ? null : grant.Grantee,
                IsEditable = true,
                Text = grant.Grantee,
                FontSize = 12,
                Height = 26,
                MinHeight = 26,
                Margin = new Thickness(0, 1, 0, 1),
            };
            grantee.SelectionChanged += (_, _) =>
            {
                grant.Grantee = grantee.SelectedItem as string ?? grantee.Text ?? string.Empty;
                UpdatePreview();
            };
            grantee.LostFocus += (_, _) =>
            {
                grant.Grantee = grantee.Text ?? string.Empty;
                UpdatePreview();
            };

            var privileges = new TextBox
            {
                Text = grant.Privileges,
                FontSize = 12,
                Height = 26,
                MinHeight = 26,
                Padding = new Thickness(6, 0, 6, 0),
                VerticalContentAlignment = VerticalAlignment.Center,
            };
            privileges.TextChanged += (_, _) =>
            {
                grant.Privileges = privileges.Text ?? string.Empty;
                UpdatePreview();
            };

            row.Children.Add(grantee);
            row.Children.Add(privileges);
            AvaloniaGrid.SetColumn(privileges, 1);
            _grants.Children.Add(row);
        }
    }

    private void AddGrant()
    {
        var grantee = (_owner.ItemsSource as IEnumerable<string>)?.FirstOrDefault() ?? string.Empty;
        _draft.Grants.Add(new GrantDraft { Grantee = grantee, Privileges = "CONNECT" });
        RebuildGrants();
        UpdatePreview();
    }

    private void RemoveGrant()
    {
        if (_draft.Grants.Count > 0)
        {
            _draft.Grants.RemoveAt(_draft.Grants.Count - 1);
            RebuildGrants();
            UpdatePreview();
        }
    }
}
