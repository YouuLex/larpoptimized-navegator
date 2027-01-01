// Páginas locales para las pruebas: inicio de sesión y traducción. Con LARP_CERT y LARP_KEY
// sirve además por https en el puerto 8443 con un certificado que no es de confianza.
import fs from 'node:fs';
import http from 'node:http';
import https from 'node:https';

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

const english = `<!doctype html><meta charset="utf-8"><title>English page</title>
<body style="font:20px sans-serif">
<h1>Good morning, my friends</h1>
<p id="gato">The <b>black cat</b> is sleeping on the <a href="/ingles2">old wooden chair</a>.</p>
<p id="simbolos">It's true that 1 &lt; 2 &amp; "three" is more than two.</p>
<textarea id="nota">Do not translate this</textarea>`;

const second = `<!doctype html><meta charset="utf-8"><title>Second page</title>
<p id="perro">The dog is running in the garden.</p>`;

const serve = (request, response) => {
  if (request.method === 'POST') {
    response.writeHead(303, { Location: '/dentro' });
    response.end();
    return;
  }
  response.writeHead(200, { 'content-type': 'text/html; charset=utf-8' });
  const pages = {
    '/dentro': '<!doctype html><meta charset="utf-8"><title>Dentro</title>',
    '/cambiar': change, '/ingles': english, '/ingles2': second,
  };
  response.end(pages[request.url] ?? form);
};

http.createServer(serve).listen(8123);
if (process.env.LARP_CERT) {
  const options = { cert: fs.readFileSync(process.env.LARP_CERT), key: fs.readFileSync(process.env.LARP_KEY) };
  https.createServer(options, serve).listen(8443);
}
