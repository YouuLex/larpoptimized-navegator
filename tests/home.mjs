// Página de inicio: estado (devuelve lo que muestra) | atacar (una web intenta abrir el menú de personalizar)
// | ejecutar <expresión> | arrastrar <bloque> <sobre-bloque> | escribir <texto> (en la nota).
const [action, first, second] = process.argv.slice(2);
const targets = (await (await fetch('http://127.0.0.1:9222/json')).json()).filter(t => t.type === 'page');
const page = action === 'atacar'
  ? targets.find(t => t.url.startsWith('https://example.com'))
  : targets.find(t => t.title === 'Nueva pestaña');
if (!page) { console.log('{}'); process.exit(1); }

const ws = new WebSocket(page.webSocketDebuggerUrl);
await new Promise((resolve, reject) => { ws.onopen = resolve; ws.onerror = reject; });
let nextId = 0;
const pending = new Map();
ws.onmessage = e => { const m = JSON.parse(e.data); pending.get(m.id)?.(m); pending.delete(m.id); };
const send = (method, params = {}) => new Promise(resolve => {
  const id = ++nextId;
  pending.set(id, resolve);
  ws.send(JSON.stringify({ id, method, params }));
});
const evaluate = async expression =>
  (await send('Runtime.evaluate', { expression, returnByValue: true })).result?.result?.value;

if (action === 'atacar') {
  console.log(await evaluate(`location.href = 'https://larpoptimized.invalid/personalizar'; 'hecho'`));
} else if (action === 'ejecutar') {
  console.log(await evaluate(first) ?? '');
} else if (action === 'arrastrar') {
  // Con el ratón, como una persona: pulsar abajo del bloque (lejos de sus botones), llevarlo y soltar.
  const box = async id => JSON.parse(await evaluate(
    `JSON.stringify(document.querySelector('[data-id=${id}]').getBoundingClientRect())`));
  const from = await box(first);
  const to = await box(second);
  const start = { x: from.x + from.width / 2, y: from.y + from.height - 12 };
  const end = { x: to.x + to.width / 2, y: to.y + to.height - 12 };
  const mouse = (type, point, buttons) =>
    send('Input.dispatchMouseEvent', { type, ...point, button: 'left', buttons, clickCount: 1 });
  await mouse('mousePressed', start, 1);
  for (let step = 1; step <= 10; step++) {
    await mouse('mouseMoved', { x: start.x + (end.x - start.x) * step / 10, y: start.y + (end.y - start.y) * step / 10 }, 1);
  }
  await mouse('mouseReleased', end, 0);
  console.log('hecho');
} else if (action === 'escribir') {
  await evaluate(`{ const n = document.getElementById('nota'); n.focus(); n.select(); }`);
  await send('Input.insertText', { text: first });
  console.log('hecho');
} else {
  console.log(await evaluate(`JSON.stringify({
    hora: document.getElementById('hora')?.textContent ?? '',
    fecha: document.getElementById('fecha')?.textContent ?? '',
    clima: document.getElementById('clima-grados')?.textContent ?? '',
    detalle: document.getElementById('clima-detalle')?.textContent ?? '',
    logos: [...document.querySelectorAll('nav b.logo img')].filter(i => i.naturalWidth > 0).length,
    fondo: document.body.className,
    estilo: document.querySelector('style').textContent.match(/body\\.fondo \\{ background:.{0,90}/)?.[0] ?? ''
  })`));
}
ws.close();
