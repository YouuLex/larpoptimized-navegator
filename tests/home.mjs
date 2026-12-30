// Página de inicio: estado (devuelve lo que muestra) | atacar (una web intenta abrir el menú de personalizar).
const [action] = process.argv.slice(2);
const targets = (await (await fetch('http://127.0.0.1:9222/json')).json()).filter(t => t.type === 'page');
const page = action === 'atacar'
  ? targets.find(t => t.url.startsWith('https://example.com'))
  : targets.find(t => t.title === 'Nueva pestaña');
if (!page) { console.log('{}'); process.exit(1); }

const ws = new WebSocket(page.webSocketDebuggerUrl);
await new Promise((resolve, reject) => { ws.onopen = resolve; ws.onerror = reject; });
const expression = action === 'atacar'
  ? `location.href = 'https://larpoptimized.invalid/personalizar'; 'hecho'`
  : `JSON.stringify({
      hora: document.getElementById('hora')?.textContent ?? '',
      fecha: document.getElementById('fecha')?.textContent ?? '',
      clima: document.getElementById('clima-grados')?.textContent ?? '',
      detalle: document.getElementById('clima-detalle')?.textContent ?? '',
      logos: [...document.querySelectorAll('nav b.logo img')].filter(i => i.naturalWidth > 0).length,
      fondo: document.body.className,
      estilo: document.querySelector('style').textContent.match(/body\\.fondo \\{ background:.{0,90}/)?.[0] ?? ''
    })`;
ws.onmessage = e => {
  const m = JSON.parse(e.data);
  if (m.id !== 1) return;
  console.log(m.result?.result?.value ?? '{}');
  ws.close();
};
ws.send(JSON.stringify({ id: 1, method: 'Runtime.evaluate', params: { expression, returnByValue: true } }));
