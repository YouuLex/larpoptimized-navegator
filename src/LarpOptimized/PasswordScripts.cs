using System.Text.Json;

namespace LarpOptimized;

// Código que se ejecuta dentro de la página para leer y rellenar formularios de inicio de sesión.
internal static class PasswordScripts
{
    // Al enviar un formulario avisa al navegador, que decide el sitio y pregunta antes de guardar.
    public const string Capture = """
        (() => {
          const known = new WeakSet();
          const isPassword = i => i.type === 'password' || known.has(i);
          const visible = i => i.getClientRects().length > 0;
          const isText = i => ['text', 'email', 'tel'].includes(i.type);
          const userFor = password => {
            const inputs = [...(password.form || document).querySelectorAll('input')];
            const before = inputs.slice(0, inputs.indexOf(password)).reverse();
            // En los accesos de dos pasos el usuario queda en un campo oculto.
            return before.find(i => isText(i) && visible(i) && i.value)
              || inputs.find(i => (i.type === 'email' || (i.getAttribute('autocomplete') || '').includes('username')) && i.value);
          };
          const capture = () => {
            const filled = [...document.querySelectorAll('input')].filter(i => isPassword(i) && i.value && visible(i));
            if (!filled.length) return;
            // Al registrarse o cambiar la clave hay varios campos: la nueva es la última.
            chrome.webview.postMessage({
              Kind: 'larp-login',
              User: userFor(filled[0])?.value ?? '',
              Password: filled[filled.length - 1].value,
              Previous: filled.length > 1 ? filled[0].value : ''
            });
          };
          // Se recuerda el campo aunque luego se pulse "mostrar contraseña".
          addEventListener('input', e => { if (e.target?.type === 'password') known.add(e.target); }, true);
          addEventListener('submit', capture, true);
          addEventListener('keydown', e => { if (e.key === 'Enter' && e.target && isPassword(e.target)) capture(); }, true);
          addEventListener('click', e => {
            if (e.target.closest?.('button, input[type=submit], input[type=button], [role=button]')) capture();
          }, true);
        })()
        """;

    // replace = el usuario eligió la cuenta en el menú; si no, nunca se pisa lo que ya esté escrito.
    public static string Fill(Login login, bool replace)
    {
        // El serializador escapa comillas y símbolos: los datos no pueden convertirse en código.
        var data = JsonSerializer.Serialize(new { site = login.Site, user = login.User, password = login.Password, replace });
        return $$"""
            (login => {
              if (location.origin !== login.site) return false;
              const usable = i => i.getClientRects().length > 0 && !i.disabled && !i.readOnly;
              const set = (input, value) => {
                Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set.call(input, value);
                input.dispatchEvent(new Event('input', { bubbles: true }));
                input.dispatchEvent(new Event('change', { bubbles: true }));
              };
              const fill = () => {
                const passwords = [...document.querySelectorAll('input[type=password]')].filter(usable);
                // Con varios campos es un registro o un cambio de clave: ahí no se rellena.
                if (passwords.length !== 1) return false;
                const password = passwords[0];
                const inputs = [...(password.form || document).querySelectorAll('input')];
                const user = inputs.slice(0, inputs.indexOf(password)).reverse()
                  .find(i => ['text', 'email', 'tel'].includes(i.type) && usable(i));
                if (!login.replace && (password.value || (user?.value && user.value !== login.user))) return false;
                if (user && login.user) set(user, login.user);
                set(password, login.password);
                return true;
              };
              if (fill()) return true;
              if (login.replace) return false;
              // Formularios que aparecen después de cargar la página.
              let waiting = false;
              const observer = new MutationObserver(() => {
                if (waiting) return;
                waiting = true;
                setTimeout(() => { waiting = false; if (fill()) observer.disconnect(); }, 300);
              });
              observer.observe(document.documentElement, { childList: true, subtree: true, attributes: true });
              addEventListener('input', e => { if (e.isTrusted) observer.disconnect(); }, true);
              setTimeout(() => observer.disconnect(), 15000);
              return false;
            })({{data}})
            """;
    }
}
