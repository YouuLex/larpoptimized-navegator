// Pruebas de la primera pestaña usando el protocolo de depuración del motor.
const sleep = ms => new Promise(r => setTimeout(r, ms));
let failed = false;
const check = (name, ok, detail = '') => { console.log(`E2E ${ok ? 'OK' : 'FALLO'}: ${name} ${detail}`); if (!ok) failed = true; };
const note = (name, detail) => console.log(`E2E AVISO: ${name} ${detail}`);

let page;
for (let attempt = 0; attempt < 15 && !page; attempt++) {
  try { page = (await (await fetch('http://127.0.0.1:9222/json')).json()).find(t => t.type === 'page'); }
  catch { /* El motor todavía no escucha. */ }
  if (!page) await sleep(2000);
}
if (!page) { console.log('E2E FALLO: no se pudo conectar con la pestaña'); process.exit(1); }

const ws = new WebSocket(page.webSocketDebuggerUrl);
await new Promise((resolve, reject) => { ws.onopen = resolve; ws.onerror = reject; });
let nextId = 0;
const pending = new Map();
const responses = [];
ws.onmessage = e => {
  const m = JSON.parse(e.data);
  if (m.id) { pending.get(m.id)?.(m); pending.delete(m.id); }
  else if (m.method === 'Network.responseReceived') responses.push(m.params.response);
};
const send = (method, params = {}) => new Promise(resolve => {
  const id = ++nextId;
  pending.set(id, resolve);
  ws.send(JSON.stringify({ id, method, params }));
});
const evaluate = async expression =>
  (await send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true })).result?.result?.value;
const goto = async url => { await send('Page.navigate', { url }); await sleep(7000); };

await send('Network.enable');
await send('Page.enable');

check('página de inicio', await evaluate('document.title') === 'Nueva pestaña');
await evaluate(`document.querySelector('input[name=q]').value='hola mundo'; document.querySelector('form').requestSubmit(); 1`);
await sleep(8000);
const search = await evaluate('location.href');
check('buscador de inicio', /google\./.test(search ?? ''), search);

await goto('https://example.com/');
const load = src => evaluate(`new Promise(resolve => {
  const s = document.createElement('script');
  s.onload = () => resolve('cargado');
  s.onerror = () => resolve('bloqueado');
  s.src = '${src}';
  document.head.appendChild(s);
})`);
check('anuncio bloqueado', await load('https://securepubads.g.doubleclick.net/tag/js/gpt.js') === 'bloqueado');
await sleep(1000);
note('respuesta 403 del bloqueador', String(responses.some(r => r.status === 403 && r.url.includes('doubleclick'))));
check('un script normal sí carga', await load('https://cdn.jsdelivr.net/npm/jquery@3.7.1/dist/jquery.min.js') === 'cargado');

// Descarga de un archivo; e2e.ps1 comprueba que llegó a la carpeta Descargas.
await evaluate(`const a = document.createElement('a');
  a.href = URL.createObjectURL(new Blob(['hola'])); a.download = 'larp-prueba.txt';
  document.body.appendChild(a); a.click(); 1`);
await sleep(3000);

await goto('https://translate.google.com/translate?sl=auto&tl=es&u=https%3A%2F%2Fexample.com%2F');
const host = await evaluate('location.hostname');
const text = await evaluate('(document.body?.innerText ?? "").replace(/\\s+/g, " ").slice(0, 160)');
if (host?.endsWith('.translate.goog')) check('dirección de traducción', true, host);
else note('traducción', `host=${host}`);
note('texto de la página traducida', JSON.stringify(text));

const history = (await send('Page.getNavigationHistory')).result;
const home = history.entries.find(e => e.url.startsWith('data:'));
if (home) {
  await send('Page.navigateToHistoryEntry', { entryId: home.id });
  await sleep(4000);
  check('volver atrás hasta el inicio', await evaluate('document.title') === 'Nueva pestaña');
} else {
  note('historial', history.entries.map(e => e.url.slice(0, 60)).join(' | '));
}

ws.close();
process.exit(failed ? 1 : 0);
