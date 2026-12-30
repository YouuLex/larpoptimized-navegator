namespace LarpOptimized;

// Sugerencias mientras se escribe en la barra de direcciones.
internal sealed partial class MainForm
{
    private readonly SuggestionList _suggestions = new();

    private void BuildSuggestions()
    {
        _suggestions.Chosen += OpenSuggestion;
        _address.TextChanged += (_, _) => UpdateSuggestions();
        _address.LostFocus += (_, _) => _suggestions.Hide();
        Move += (_, _) => _suggestions.Hide();
        SizeChanged += (_, _) => _suggestions.Hide();
    }

    private void UpdateSuggestions()
    {
        // Solo mientras escribe la persona, no cuando la barra cambia porque cambió la página.
        var found = _store is { } store && _address.Focused && _address.Modified
            ? Suggestions.Find(_address.Text, store.Favorites, store.History)
            : [];

        if (found.Count == 0) _suggestions.Hide();
        else _suggestions.Present(found, _addressBox.RectangleToScreen(_addressBox.ClientRectangle), _theme, this);
    }

    private void OpenSuggestion(Suggestion suggestion)
    {
        _suggestions.Hide();
        _address.Modified = false;
        Navigate(suggestion.Url);
    }
}
