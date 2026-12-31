// Consulta la pestaña cuya dirección contiene <parte>: node tests/pagina.mjs <parte> <expresión>
const [part, expression] = process.argv.slice(2);
const targets = await (await fetch('http://127.0.0.1:9222/json')).json();
const page = targets.find(t => t.type === 'page' && t.url.includes(part));
if (!page) { console.log('sin-pagina'); process.exit(0); }

const ws = new WebSocket(page.webSocketDebuggerUrl);
await new Promise((resolve, reject) => { ws.onopen = resolve; ws.onerror = reject; });
ws.onmessage = e => {
  const m = JSON.parse(e.data);
  if (m.id !== 1) return;
  console.log(m.result?.result?.value ?? '');
  ws.close();
};
ws.send(JSON.stringify({ id: 1, method: 'Runtime.evaluate', params: { expression, returnByValue: true } }));
