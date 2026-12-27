namespace LarpOptimized;

// Ventana con buscador para el historial y los favoritos.
internal sealed class ListDialog : Form
{
    private readonly TextBox _filter = new() { Dock = DockStyle.Top, PlaceholderText = "Buscar…" };
    private readonly ListView _list = new()
    {
        Dock = DockStyle.Fill,
        View = View.Details,
        FullRowSelect = true,
        MultiSelect = false,
    };
    private readonly IReadOnlyList<Entry> _entries;

    public ListDialog(string title, IReadOnlyList<Entry> entries, Action<string> remove, Theme theme)
    {
        _entries = entries;
        BackColor = _list.BackColor = _filter.BackColor = theme.Toolbar;
        ForeColor = _list.ForeColor = _filter.ForeColor = theme.Text;
        HandleCreated += (_, _) => theme.ApplyTitleBar(Handle);

        SuspendLayout();
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = title + " (Enter abre, Supr borra)";
        ClientSize = new Size(720, 460);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        _list.Columns.Add("Título", 320);
        _list.Columns.Add("Dirección", 380);
        Controls.Add(_list);
        Controls.Add(_filter);
        ResumeLayout(false);
        PerformLayout();

        _filter.TextChanged += (_, _) => Fill();
        _list.ItemActivate += (_, _) => Accept();
        _list.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Delete || _list.SelectedItems.Count == 0) return;

            remove((string)_list.SelectedItems[0].Tag!);
            Fill();
        };

        Fill();
    }

    public string? SelectedUrl { get; private set; }

    private void Fill()
    {
        var text = _filter.Text.Trim();

        _list.BeginUpdate();
        _list.Items.Clear();
        _list.Items.AddRange(_entries
            .Reverse()
            .Where(e => e.Title.Contains(text, StringComparison.CurrentCultureIgnoreCase)
                || e.Url.Contains(text, StringComparison.OrdinalIgnoreCase))
            .Select(e => new ListViewItem(new[] { e.Title, e.Url }) { Tag = e.Url })
            .ToArray());
        _list.EndUpdate();
    }

    private void Accept()
    {
        if (_list.SelectedItems.Count == 0) return;

        SelectedUrl = (string)_list.SelectedItems[0].Tag!;
        DialogResult = DialogResult.OK;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            Close();
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }
}
