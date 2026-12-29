namespace LarpOptimized;

// Ventana con buscador para el historial, los favoritos y las pestañas abiertas.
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

    public ListDialog(string title, IReadOnlyList<Entry> entries, Action<Entry> remove, Theme theme, string removes = "borra")
    {
        _entries = entries;
        BackColor = _list.BackColor = _filter.BackColor = theme.Toolbar;
        ForeColor = _list.ForeColor = _filter.ForeColor = theme.Text;
        HandleCreated += (_, _) => theme.ApplyTitleBar(Handle);

        SuspendLayout();
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = $"{title} (Enter abre, Supr {removes})";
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

            var at = _list.SelectedIndices[0];
            remove((Entry)_list.SelectedItems[0].Tag!);
            Fill(at);
        };

        Fill();
    }

    public Entry? Selected { get; private set; }

    // Deja marcada una fila para que Enter funcione sin tocar el ratón.
    private void Fill(int select = 0)
    {
        var text = _filter.Text.Trim();

        _list.BeginUpdate();
        _list.Items.Clear();
        _list.Items.AddRange(_entries
            .Reverse()
            .Where(e => e.Title.Contains(text, StringComparison.CurrentCultureIgnoreCase)
                || e.Url.Contains(text, StringComparison.OrdinalIgnoreCase))
            .Select(e => new ListViewItem(new[] { e.Title, e.Url }) { Tag = e })
            .ToArray());
        _list.EndUpdate();

        if (_list.Items.Count == 0) return;

        var row = _list.Items[Math.Min(select, _list.Items.Count - 1)];
        row.Selected = row.Focused = true;
        row.EnsureVisible();
    }

    private void Accept()
    {
        if (_list.SelectedItems.Count == 0) return;

        Selected = (Entry)_list.SelectedItems[0].Tag!;
        DialogResult = DialogResult.OK;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            Close();
            return true;
        }

        if (keyData == Keys.Enter && _filter.Focused)
        {
            Accept();
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }
}
