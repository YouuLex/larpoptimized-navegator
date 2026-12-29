// Página de inicio de sesión local para las pruebas de contraseñas.
import http from 'node:http';

const form = `<!doctype html><meta charset="utf-8"><title>Acceso de prueba</title>
<form method="post" action="/entrar">
  <input id="usuario" name="usuario" type="text" autocomplete="username">
  <input id="clave" name="clave" type="password">
  <button type="submit">Entrar</button>
</form>`;

http.createServer((request, response) => {
  if (request.method === 'POST') {
    response.writeHead(303, { Location: '/dentro' });
    response.end();
    return;
  }
  response.writeHead(200, { 'content-type': 'text/html; charset=utf-8' });
  response.end(request.url === '/dentro' ? '<!doctype html><meta charset="utf-8"><title>Dentro</title>' : form);
}).listen(8123);
