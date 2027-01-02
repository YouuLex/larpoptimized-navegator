// Página de inicio: estado (devuelve lo que muestra) | ejecutar <expresión> | clic <selector>
// | arrastrar <selector> <columnas> <filas> | soltar <widget> <columna> <fila> | escribir <selector> <texto>
// | tecla <Delete|Escape> | atacar (una web intenta cambiar la página de inicio).
const [action, first, second, third] = process.argv.slice(2);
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
const measure = async body => JSON.parse(await evaluate(`JSON.stringify((() => { ${body} })())`) ?? 'null');
const element = selector => `document.querySelector(${JSON.stringify(selector)})`;

// Con el ratón, como una persona.
const mouse = (type, point, buttons) => send('Input.dispatchMouseEvent',
  { type, x: point.x, y: point.y, button: buttons || type !== 'mouseMoved' ? 'left' : 'none', buttons, clickCount: 1 });
const drag = async (from, to) => {
  await mouse('mouseMoved', from, 0);
  await mouse('mousePressed', from, 1);
  for (let step = 1; step <= 10; step++) {
    await mouse('mouseMoved', { x: from.x + (to.x - from.x) * step / 10, y: from.y + (to.y - from.y) * step / 10 }, 1);
  }
  await mouse('mouseReleased', to, 0);
};
const center = async selector => {
  const point = await measure(`const e = ${element(selector)}; if (!e) return null;
    e.scrollIntoView({ block: 'nearest' }); const r = e.getBoundingClientRect();
    return { x: r.x + r.width / 2, y: r.y + r.height / 2 };`);
  if (!point) { console.log(`no está: ${selector}`); process.exit(1); }
  return point;
};
// Ancho de una columna y alto de una fila de la cuadrícula, con su separación.
const column = () => evaluate(`(document.querySelector('.rejilla').getBoundingClientRect().width + 10) / 12`);
const row = 66;

if (action === 'atacar') {
  console.log(await evaluate(`for (const clave of [undefined, '', '0'.repeat(32)]) {
      for (const m of [{ op: 'quitar', id: 'buscador' }, { op: 'organizar' }]) {
        window.chrome.webview.postMessage({ larp: 'inicio', clave, ...m });
      }
    }
    'hecho'`));
} else if (action === 'ejecutar') {
  console.log(await evaluate(first) ?? '');
} else if (action === 'clic') {
  const point = await center(first);
  await drag(point, point);
  console.log('hecho');
} else if (action === 'arrastrar') {
  const from = await center(first);
  await drag(from, { x: from.x + Number(second) * await column(), y: from.y + Number(third) * row });
  console.log('hecho');
} else if (action === 'soltar') {
  await evaluate('scrollTo(0, 0)');
  const from = await center(`[data-nuevo=${first}]`);
  const grid = await measure(`const r = document.querySelector('.rejilla').getBoundingClientRect();
    return { left: r.left, top: r.top, w: Number(${element(`[data-nuevo=${first}]`)}.dataset.w) };`);
  await drag(from, { x: grid.left + (Number(second) + grid.w / 2) * await column(), y: grid.top + Number(third) * row + 20 });
  console.log('hecho');
} else if (action === 'escribir') {
  await evaluate(`{ const n = ${element(first)}; n.focus(); n.select(); }`);
  await send('Input.insertText', { text: second });
  console.log('hecho');
} else if (action === 'tecla') {
  const key = { key: first, code: first, windowsVirtualKeyCode: { Delete: 46, Escape: 27 }[first] };
  await send('Input.dispatchKeyEvent', { type: 'rawKeyDown', ...key });
  await send('Input.dispatchKeyEvent', { type: 'keyUp', ...key });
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
