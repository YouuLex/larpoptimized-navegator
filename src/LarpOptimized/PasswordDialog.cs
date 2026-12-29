using System.Runtime.InteropServices;

namespace LarpOptimized;

// Ventana para ver, copiar y eliminar las contraseñas guardadas.
internal sealed class PasswordDialog : Form
{
    private const string Hidden = "••••••••";
    private readonly TextBox _filter = new() { Dock = DockStyle.Top, PlaceholderText = "Buscar sitio o usuario…" };
    private readonly ListView _list = new()
    {
        Dock = DockStyle.Fill,
        View = View.Details,
        FullRowSelect = true,
        MultiSelect = false,
        HideSelection = false,
    };
    private readonly Label _note = new() { Dock = DockStyle.Bottom, Height = 44, TextAlign = ContentAlignment.MiddleLeft };
    private readonly Button _show;
    private readonly Button _copyUser;
    private readonly Button _copyPassword;
    private readonly Button _delete;
    private readonly PasswordVault _vault;

    public PasswordDialog(PasswordVault vault, Theme theme)
    {
        _vault = vault;
        BackColor = _list.BackColor = _filter.BackColor = theme.Toolbar;
        ForeColor = _list.ForeColor = _filter.ForeColor = theme.Text;
        _note.ForeColor = theme.Muted;
        HandleCreated += (_, _) => theme.ApplyTitleBar(Handle);

        SuspendLayout();
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "Contraseñas";
        ClientSize = new Size(720, 460);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        _list.Columns.Add("Sitio", 300);
        _list.Columns.Add("Usuario", 220);
        _list.Columns.Add("Contraseña", 170);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            Padding = new Padding(4),
        };
        Button Add(string text, Action click)
        {
            var button = new Button
            {
                Text = text,
                AutoSize = true,
                MinimumSize = new Size(100, 30),
                FlatStyle = FlatStyle.Flat,
                BackColor = theme.Field,
                ForeColor = theme.Text,
            };
            button.FlatAppearance.BorderColor = theme.Muted;
            button.Click += (_, _) => click();
            buttons.Controls.Add(button);
            return button;
        }

        _show = Add("Mostrar", ToggleShown);
        _copyUser = Add("Copiar usuario", () => Copy(Selected?.User, secret: false));
        _copyPassword = Add("Copiar contraseña", () => Copy(Selected?.Password, secret: true));
        _delete = Add("Eliminar", DeleteSelected);

        Controls.Add(_list);
        Controls.Add(_filter);
        Controls.Add(_note);
        Controls.Add(buttons);
        ResumeLayout(false);
        PerformLayout();

        _filter.TextChanged += (_, _) => Fill();
        _list.SelectedIndexChanged += (_, _) => UpdateButtons();
        _list.KeyDown += (_, e) => { if (e.KeyCode == Keys.Delete) DeleteSelected(); };
        Shown += (_, _) => UpdateButtons();

        Fill();
    }

    private object? Row => _list.SelectedItems.Count > 0 ? _list.SelectedItems[0].Tag : null;
    private Login? Selected => Row as Login;

    private void Fill(int select = 0)
    {
        var text = _filter.Text.Trim();
        bool Matches(string value) => value.Contains(text, StringComparison.CurrentCultureIgnoreCase);

        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var login in _vault.All.Where(l => Matches(l.Site) || Matches(l.User)).OrderBy(l => l.Site))
        {
            _list.Items.Add(new ListViewItem(new[] { login.Site, login.User, Hidden }) { Tag = login });
        }

        foreach (var site in _vault.NeverSites.Where(Matches).Order())
        {
            _list.Items.Add(new ListViewItem(new[] { site, "(nunca guardar)", "" }) { Tag = site });
        }

        _list.EndUpdate();

        _note.Text = !_vault.Available
            ? "No se pudo leer el archivo de contraseñas. No se ha modificado."
            : _vault.All.Count == 0 && _vault.NeverSites.Count == 0
                ? "Todavía no hay nada guardado. Al iniciar sesión en un sitio se te preguntará."
                : "Cifradas para tu cuenta de Windows. Quien use tu sesión puede verlas aquí.";

        if (_list.Items.Count > 0)
        {
            var row = _list.Items[Math.Min(select, _list.Items.Count - 1)];
            row.Selected = row.Focused = true;
            row.EnsureVisible();
        }

        UpdateButtons();
    }

    private void UpdateButtons()
    {
        _show.Enabled = _copyPassword.Enabled = Selected is not null;
        _copyUser.Enabled = Selected?.User.Length > 0;
        _delete.Enabled = Row is not null;
        _show.Text = Selected is { } login && _list.SelectedItems[0].SubItems[2].Text == login.Password
            ? "Ocultar"
            : "Mostrar";
    }

    private void ToggleShown()
    {
        if (Selected is not { } login) return;

        var cell = _list.SelectedItems[0].SubItems[2];
        cell.Text = cell.Text == Hidden ? login.Password : Hidden;
        UpdateButtons();
    }

    private void Copy(string? text, bool secret)
    {
        if (string.IsNullOrEmpty(text)) return;

        var data = new DataObject();
        data.SetData(DataFormats.UnicodeText, text);
        if (secret) // Que no quede en el historial del portapapeles ni se sincronice con otros equipos.
        {
            data.SetData("ExcludeClipboardContentFromMonitorProcessing", new MemoryStream(new byte[4]));
            data.SetData("CanIncludeInClipboardHistory", new MemoryStream(new byte[4]));
            data.SetData("CanUploadToCloudClipboard", new MemoryStream(new byte[4]));
        }

        try
        {
            Clipboard.SetDataObject(data, true);
        }
        catch (ExternalException ex)
        {
            Errors.Log(ex);
            MessageBox.Show(this, "El portapapeles está ocupado. Inténtalo otra vez.", "LarpOptimized");
        }
    }

    private void DeleteSelected()
    {
        if (Row is not { } row) return;

        var at = _list.SelectedIndices[0];
        var question = row is Login login
            ? $"¿Eliminar la contraseña de {(login.User.Length > 0 ? login.User + " en " : "")}{login.Site}?"
            : $"¿Volver a preguntar si guardar contraseñas en {row}?";
        var answer = MessageBox.Show(this, question, "LarpOptimized",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes) return;

        var done = row is Login chosen ? _vault.Remove(chosen) : _vault.Forget((string)row);
        if (!done) MessageBox.Show(this, "No se pudo guardar el cambio.", "LarpOptimized");
        Fill(at);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData != Keys.Escape) return base.ProcessCmdKey(ref msg, keyData);

        Close();
        return true;
    }
}
