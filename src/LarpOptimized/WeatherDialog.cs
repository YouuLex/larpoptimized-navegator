using System.Text.Json;

namespace LarpOptimized;

// Ventana para buscar y elegir la ciudad del clima.
internal sealed class WeatherDialog : Form
{
    private readonly TextBox _city = new()
    {
        Anchor = AnchorStyles.Left | AnchorStyles.Right,
        PlaceholderText = "Escribe tu ciudad…",
    };
    private readonly ListBox _results = new() { Dock = DockStyle.Fill, IntegralHeight = false };
    private readonly Label _note = new()
    {
        Dock = DockStyle.Bottom,
        Height = 48,
        TextAlign = ContentAlignment.MiddleLeft,
        Text = "La ciudad que elijas se envía a Open-Meteo.com para consultar el clima.",
    };
    private readonly Button _search;
    private readonly Button _use;
    private readonly CancellationTokenSource _closing = new();

    public Place? Selected => _results.SelectedItem as Place;

    public WeatherDialog(Theme theme)
    {
        BackColor = theme.Toolbar;
        ForeColor = theme.Text;
        _city.BackColor = _results.BackColor = theme.Field;
        _city.ForeColor = _results.ForeColor = theme.Text;
        _note.ForeColor = theme.Muted;
        HandleCreated += (_, _) => theme.ApplyTitleBar(Handle);

        SuspendLayout();
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "Ciudad del clima";
        ClientSize = new Size(440, 320);
        Padding = new Padding(10);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        MaximizeBox = false;

        Button Create(string text)
        {
            var button = new Button
            {
                Text = text,
                AutoSize = true,
                MinimumSize = new Size(96, 28),
                FlatStyle = FlatStyle.Flat,
                BackColor = theme.Field,
                ForeColor = theme.Text,
            };
            button.FlatAppearance.BorderColor = theme.Muted;
            return button;
        }

        _search = Create("Buscar");
        _use = Create("Usar esta ciudad");
        var cancel = Create("Cancelar");
        _use.Enabled = false;
        cancel.DialogResult = DialogResult.Cancel;
        CancelButton = cancel;
        AcceptButton = _search;

        var top = new TableLayoutPanel { Dock = DockStyle.Top, Height = 38, ColumnCount = 2 };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        top.Controls.Add(_city, 0, 0);
        top.Controls.Add(_search, 1, 0);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
        };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(_use);

        Controls.Add(_results);
        Controls.Add(top);
        Controls.Add(_note);
        Controls.Add(buttons);
        ResumeLayout(false);
        PerformLayout();

        _search.Click += async (_, _) => await SearchAsync();
        _use.Click += (_, _) => Accept();
        _results.DoubleClick += (_, _) => Accept();
        _results.SelectedIndexChanged += (_, _) =>
        {
            _use.Enabled = Selected is not null;
            if (Selected is not null) AcceptButton = _use;
        };
        _city.TextChanged += (_, _) => AcceptButton = _search;
        FormClosed += (_, _) => _closing.Cancel();
        Shown += (_, _) => _city.Focus();
    }

    private void Accept()
    {
        if (Selected is null) return;

        DialogResult = DialogResult.OK;
    }

    private async Task SearchAsync()
    {
        var text = _city.Text.Trim();
        if (text.Length < 2 || !_search.Enabled) return;

        _search.Enabled = false;
        _results.Items.Clear();
        _use.Enabled = false;
        _note.Text = "Buscando…";
        try
        {
            var places = await Weather.SearchAsync(text, _closing.Token);
            if (IsDisposed) return;

            foreach (var place in places) _results.Items.Add(place);
            _note.Text = places.Count > 0
                ? "Elige tu ciudad. Se envía a Open-Meteo.com para consultar el clima."
                : "No se encontró esa ciudad.";
            if (places.Count > 0)
            {
                _results.SelectedIndex = 0;
                _results.Focus();
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException
            or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            if (!IsDisposed) _note.Text = "No se pudo consultar. Revisa la conexión a internet.";
        }
        finally
        {
            if (!IsDisposed) _search.Enabled = true;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _closing.Dispose();
        base.Dispose(disposing);
    }
}
