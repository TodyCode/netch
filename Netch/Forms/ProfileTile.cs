namespace Netch.Forms;

internal sealed class ProfileTile : Panel
{
    public event EventHandler? ActivateRequested;
    public event EventHandler? DeleteRequested;
    public event EventHandler? RenameRequested;

    private readonly Button _button;
    private readonly Label _delete;
    private readonly CheckBox _selection;
    private bool _batchMode;
    private bool _updatingSelection;
    public event EventHandler? SelectionChanged;
    public bool IsSelected => _selection.Checked;

    public void SetBatchSelection(bool enabled, bool selected)
    {
        _batchMode = enabled;
        _updatingSelection = true;
        try
        {
            _selection.Checked = selected;
            _button.Visible = !enabled;
            _delete.Visible = false;
            _selection.Visible = enabled;
            if (enabled)
                _selection.BringToFront();
        }
        finally
        {
            _updatingSelection = false;
        }
    }

    public ProfileTile(string name)
    {
        Dock = DockStyle.Fill;
        Margin = new Padding(3);
        _button = new Button { Text = name, Dock = DockStyle.Fill, AutoEllipsis = true, Padding = new Padding(0, 0, 15, 0) };
        _delete = new Label
        {
            Text = "\u00d7", ForeColor = Color.Red, BackColor = SystemColors.Control,
            TextAlign = ContentAlignment.MiddleCenter, Cursor = Cursors.Hand,
            Size = new Size(18, 18), Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Visible = false, AccessibleName = Netch.Utils.i18N.Translate("Delete profile")
        };
        _selection = new CheckBox
        {
            Text = name, Dock = DockStyle.Fill, AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(6, 0, 3, 0),
            BackColor = SystemColors.ControlLight, Visible = false
        };
        _selection.CheckedChanged += (_, _) =>
        {
            if (_batchMode && !_updatingSelection)
                SelectionChanged?.Invoke(this, EventArgs.Empty);
        };
        Controls.Add(_button);
        Controls.Add(_selection);
        Controls.Add(_delete);
        _delete.BringToFront();
        _delete.Location = new Point(Math.Max(0, ClientSize.Width - _delete.Width - 2), 2);
        Resize += (_, _) => _delete.Location = new Point(Math.Max(0, ClientSize.Width - _delete.Width - 2), 2);
        _button.Click += (_, _) => { if (!_batchMode) ActivateRequested?.Invoke(this, EventArgs.Empty); };
        _button.MouseUp += (_, e) => { if (!_batchMode && e.Button == MouseButtons.Right) RenameRequested?.Invoke(this, EventArgs.Empty); };
        _delete.MouseUp += (_, e) =>
        {
            if (_batchMode)
                return;
            if (e.Button == MouseButtons.Left)
                DeleteRequested?.Invoke(this, EventArgs.Empty);
            else if (e.Button == MouseButtons.Right)
                RenameRequested?.Invoke(this, EventArgs.Empty);
        };
        foreach (Control control in new Control[] { this, _button, _delete })
        {
            control.MouseEnter += (_, _) => _delete.Visible = !_batchMode;
            control.MouseLeave += (_, _) =>
            {
                if (!ClientRectangle.Contains(PointToClient(Cursor.Position)))
                    _delete.Visible = false;
            };
        }
    }
}
