using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;

namespace LarpOptimized;

// Contraseñas: aviso para guardar, relleno automático y botón de la llave.
internal sealed partial class MainForm
{
    private sealed record LoginMessage(string? Kind, string? User, string? Password, string? Previous);

    private readonly ContextMenuStrip _keyMenu = new();
    private readonly TableLayoutPanel _passwordBar = new()
    {
        Dock = DockStyle.Top,
        Height = 42,
        Padding = new Padding(10, 5, 6, 5),
        ColumnCount = 4,
        Visible = false,
    };
    private readonly Label _passwordText = new()
    {
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.MiddleLeft,
        AutoEllipsis = true,
        UseMnemonic = false,
    };
    private readonly Button _passwordSave = BarButton("Guardar");
    private readonly Button _passwordNever = BarButton("Nunca en este sitio");
    private readonly Button _passwordLater = BarButton("Ahora no");
    private PasswordVault? _vaultCache;

    // Se lee del disco la primera vez que hace falta.
    private PasswordVault Vault => _vaultCache ??= new PasswordVault(_folder);

    private static Button BarButton(string text) => new()
    {
        Text = text,
        AutoSize = true,
        MinimumSize = new Size(90, 30),
        Anchor = AnchorStyles.None,
        FlatStyle = FlatStyle.Flat,
        Margin = new Padding(3, 0, 3, 0),
    };

    private void BuildPasswordBar()
    {
        _passwordBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var i = 0; i < 3; i++) _passwordBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _passwordBar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _passwordBar.Controls.Add(_passwordText, 0, 0);
        _passwordBar.Controls.Add(_passwordSave, 1, 0);
        _passwordBar.Controls.Add(_passwordNever, 2, 0);
        _passwordBar.Controls.Add(_passwordLater, 3, 0);

        _passwordSave.Click += (_, _) => AnswerOffer(offer => Vault.Save(offer));
        _passwordNever.Click += (_, _) => AnswerOffer(offer => Vault.Never(offer.Site));
        _passwordLater.Click += (_, _) => AnswerOffer(null);
        _keyMenu.Closed += ReturnToPage;
    }

    private void ThemePasswordBar()
    {
        _passwordBar.BackColor = _theme.Field;
        _passwordText.ForeColor = _theme.Text;
        foreach (var button in new[] { _passwordSave, _passwordNever, _passwordLater })
        {
            button.BackColor = _theme.Toolbar;
            button.ForeColor = _theme.Text;
            button.FlatAppearance.BorderColor = _theme.Muted;
        }

        _passwordSave.BackColor = _theme.Logo;
        _passwordSave.ForeColor = _theme.Mark;
        _passwordSave.FlatAppearance.BorderColor = _theme.Logo;
    }

    private void UpdatePasswordBar()
    {
        var offer = _active?.Offer;
        _passwordBar.Visible = offer is not null && !_fullScreen;
        if (offer is null) return;

        var update = Vault.For(offer.Site).Any(l => l.User == offer.User);
        var account = offer.User.Length > 0 ? $" de {offer.User}" : "";
        var host = new Uri(offer.Site).Authority;
        _passwordText.Text = $"¿{(update ? "Actualizar" : "Guardar")} la contraseña{account} en {host}?";
        _passwordSave.Text = update ? "Actualizar" : "Guardar";
        _passwordNever.Visible = !update;
    }

    private void AnswerOffer(Func<Login, bool>? save)
    {
        if (_active is not { Offer: { } offer } tab) return;

        tab.Offer = null;
        if (save is not null && !save(offer))
        {
            MessageBox.Show(this, "No se pudo guardar. El detalle está en errores.log.", "LarpOptimized");
        }

        UpdateToolbar();
        tab.View.Focus();
    }

    // Al terminar de cargar: vigila el formulario y rellena la cuenta guardada.
    private async Task PreparePasswordsAsync(CoreWebView2 core)
    {
        if (PasswordVault.SiteOf(core.Source) is not { } site) return;

        try
        {
            if (_settings.SavePasswords) await core.ExecuteScriptAsync(PasswordScripts.Capture);
            if (Vault.For(site) is [var login, ..])
            {
                await core.ExecuteScriptAsync(PasswordScripts.Fill(login, replace: false));
            }
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException)
        {
            // La pestaña se cerró mientras tanto.
        }
    }

    private void OnLoginMessage(BrowserTab tab, CoreWebView2WebMessageReceivedEventArgs e)
    {
        // El sitio sale de la dirección del documento, nunca de lo que diga el mensaje.
        if (!_settings.SavePasswords || PasswordVault.SiteOf(e.Source) is not { } site) return;

        LoginMessage? message;
        try
        {
            message = JsonSerializer.Deserialize<LoginMessage>(e.WebMessageAsJson);
        }
        catch (JsonException)
        {
            return; // Un mensaje de la propia página que no es nuestro.
        }

        if (message is not { Kind: "larp-login", User: { Length: <= 256 } user, Password: { Length: > 0 and <= 1024 } password })
        {
            return;
        }

        if (!Vault.Available || Vault.IsNever(site)) return;

        // Muchas páginas de cambio de clave no muestran el usuario.
        if (user.Length == 0 && message.Previous is { Length: > 0 } previous)
        {
            user = Vault.Changing(site, previous)?.User ?? "";
        }

        var same = Vault.For(site).FirstOrDefault(l => l.Password == password && (user.Length == 0 || l.User == user));
        if (same is not null) Vault.Touch(same); // Ya estaba guardada: la próxima vez se rellena esta.
        tab.Offer = same is null ? new Login(site, user, password, DateTime.Now) : null;
        if (tab == _active) UpdatePasswordBar();
    }

    private void ShowKeyMenu()
    {
        if (Core is not { } core || PasswordVault.SiteOf(core.Source) is not { } site) return;

        while (_keyMenu.Items.Count > 0) _keyMenu.Items[0].Dispose();

        var items = _keyMenu.Items;
        foreach (var login in Vault.For(site))
        {
            var name = login.User.Length > 0 ? login.User : "contraseña guardada";
            AddItem(items, "Rellenar " + name.Replace("&", "&&"), "", () => Run(() => FillAsync(login)));
        }

        items.Add(new ToolStripSeparator());
        AddItem(items, "Administrar contraseñas…", "", ShowPasswords);

        if (_menuRenderer is not null) ThemeMenu(_keyMenu, _menuRenderer);
        ShowUnder(_keyMenu, _key);
    }

    private async Task FillAsync(Login login)
    {
        if (Core is not { } core) return;

        if (await core.ExecuteScriptAsync(PasswordScripts.Fill(login, replace: true)) != "true")
        {
            MessageBox.Show(this, "No hay un campo de contraseña para rellenar en esta página.", "LarpOptimized");
            return;
        }

        Vault.Touch(login);
        _active?.View.Focus();
    }

    private void ShowPasswords()
    {
        using var dialog = new PasswordDialog(Vault, _theme) { Icon = Icon };
        dialog.ShowDialog(this);
        UpdateToolbar();
    }

    private void ToggleSavePasswords()
    {
        _settings.SavePasswords = !_settings.SavePasswords;
        SaveSettings();
        if (!_settings.SavePasswords)
        {
            foreach (var tab in _tabs) tab.Offer = null;
            UpdatePasswordBar();
        }
    }
}
