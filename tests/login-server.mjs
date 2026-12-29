// Página de inicio de sesión local para las pruebas de contraseñas.
import http from 'node:http';

const form = `<!doctype html><meta charset="utf-8"><title>Acceso de prueba</title>
<form method="post" action="/entrar">
  <input id="usuario" name="usuario" type="text" autocomplete="username">
  <input id="clave" name="clave" type="password">
  <button type="submit">Entrar</button>
</form>`;

const change = `<!doctype html><meta charset="utf-8"><title>Cambiar clave</title>
<form method="post" action="/entrar">
  <input id="actual" name="actual" type="password">
  <input id="nueva" name="nueva" type="password">
  <input id="repetir" name="repetir" type="password">
  <button type="submit">Cambiar</button>
</form>`;

http.createServer((request, response) => {
  if (request.method === 'POST') {
    response.writeHead(303, { Location: '/dentro' });
    response.end();
    return;
  }
  response.writeHead(200, { 'content-type': 'text/html; charset=utf-8' });
  const pages = { '/dentro': '<!doctype html><meta charset="utf-8"><title>Dentro</title>', '/cambiar': change };
  response.end(pages[request.url] ?? form);
}).listen(8123);
