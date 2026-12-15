namespace WebSdrCatSync;

internal sealed class FavoriteEditorForm : Form
{
    private readonly MainForm.BrowserPanelText _text;
    private readonly ListBox _favoritesList = new() { Dock = DockStyle.Fill, IntegralHeight = false };
    private readonly TextBox _addressBox = new() { Dock = DockStyle.Fill };

    public FavoriteEditorForm(IEnumerable<string> favorites, MainForm.BrowserPanelText text)
    {
        _text = text;
        Text = text.FavoriteEditorTitle;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(560, 330);

        foreach (var favorite in favorites) _favoritesList.Items.Add(favorite);
        Controls.Add(CreateLayout());
    }

    public List<string> Favorites => _favoritesList.Items.Cast<string>().ToList();

    // Builds a compact editor for changing only the local favorite URL list.
    private Control CreateLayout()
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 2, RowCount = 3 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var actions = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        actions.Controls.Add(CreateButton(_text.MoveFavoriteUp, (_, _) => MoveSelectedFavorite(-1)));
        actions.Controls.Add(CreateButton(_text.MoveFavoriteDown, (_, _) => MoveSelectedFavorite(1)));
        actions.Controls.Add(CreateButton(_text.RemoveFavorite, (_, _) => RemoveSelectedFavorite()));
        layout.Controls.Add(_favoritesList, 0, 0);
        layout.Controls.Add(actions, 1, 0);

        var address = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Top, ColumnCount = 3 };
        address.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        address.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        address.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        address.Controls.Add(new Label { Text = _text.FavoriteAddress, AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        address.Controls.Add(_addressBox, 1, 0);
        address.Controls.Add(CreateButton(_text.AddFavorite, (_, _) => AddFavorite()), 2, 0);
        layout.Controls.Add(address, 0, 1);
        layout.SetColumnSpan(address, 2);

        var confirmation = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Right, FlowDirection = FlowDirection.LeftToRight };
        var confirmButton = CreateButton(_text.Confirm, (_, _) => DialogResult = DialogResult.OK);
        confirmButton.DialogResult = DialogResult.OK;
        var cancelButton = CreateButton(_text.Cancel, (_, _) => DialogResult = DialogResult.Cancel);
        cancelButton.DialogResult = DialogResult.Cancel;
        confirmation.Controls.Add(confirmButton);
        confirmation.Controls.Add(cancelButton);
        layout.Controls.Add(confirmation, 1, 2);
        AcceptButton = confirmButton;
        CancelButton = cancelButton;
        return layout;
    }

    private static Button CreateButton(string caption, EventHandler handler)
    {
        var button = new Button { Text = caption, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        button.Click += handler;
        return button;
    }

    // Adds only absolute HTTP(S) URLs and keeps each favorite unique.
    private void AddFavorite()
    {
        var address = _addressBox.Text.Trim();
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") || Favorites.Contains(address)) return;
        _favoritesList.Items.Add(address);
        _favoritesList.SelectedIndex = _favoritesList.Items.Count - 1;
        _addressBox.Clear();
    }

    private void RemoveSelectedFavorite()
    {
        var index = _favoritesList.SelectedIndex;
        if (index < 0) return;
        _favoritesList.Items.RemoveAt(index);
        if (_favoritesList.Items.Count > 0) _favoritesList.SelectedIndex = Math.Min(index, _favoritesList.Items.Count - 1);
    }

    private void MoveSelectedFavorite(int direction)
    {
        var index = _favoritesList.SelectedIndex;
        var targetIndex = index + direction;
        if (index < 0 || targetIndex < 0 || targetIndex >= _favoritesList.Items.Count) return;
        var favorite = _favoritesList.Items[index];
        _favoritesList.Items.RemoveAt(index);
        _favoritesList.Items.Insert(targetIndex, favorite);
        _favoritesList.SelectedIndex = targetIndex;
    }
}
