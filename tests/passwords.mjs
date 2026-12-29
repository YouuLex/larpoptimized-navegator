// Maneja las páginas de prueba: escribir <usuario> <clave> | cambiar <anterior> <nueva> | enviar | valores
const [action, user, password] = process.argv.slice(2);
const targets = await (await fetch('http://127.0.0.1:9222/json')).json();
const page = targets.find(t => t.type === 'page' && t.url.includes(':8123'));
if (!page) { console.log('sin-pagina'); process.exit(1); }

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
const select = id => evaluate(`{ const i = document.getElementById('${id}'); i.focus(); i.select(); }`);

if (action === 'valores') {
  console.log(await evaluate(`document.getElementById('usuario').value + '|' + document.getElementById('clave').value`));
} else {
  const type = async (id, text) => { await select(id); await send('Input.insertText', { text }); };
  if (action === 'escribir') {
    await type('usuario', user);
    await type('clave', password);
  } else if (action === 'cambiar') {
    await type('actual', user);
    await type('nueva', password);
    await type('repetir', password);
  } else {
    await select('clave');
  }
  const enter = { key: 'Enter', code: 'Enter', windowsVirtualKeyCode: 13, nativeVirtualKeyCode: 13 };
  await send('Input.dispatchKeyEvent', { type: 'keyDown', text: '\r', unmodifiedText: '\r', ...enter });
  await send('Input.dispatchKeyEvent', { type: 'keyUp', ...enter });
}
ws.close();
