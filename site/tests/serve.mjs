// Serves the static export the way GitHub Pages does, under the repository's base path, for the smoke test (ADR 18).
//
//   node site/tests/serve.mjs <export folder> <port>
//
// A folder answers with its index.html; a path that matches no file answers 404 with the export's 404.html.
import { createReadStream, existsSync, statSync } from 'node:fs';
import { createServer } from 'node:http';
import { extname, join, normalize, resolve } from 'node:path';

const [folderArgument, portArgument] = process.argv.slice(2);
const root = resolve(folderArgument ?? 'artifacts/site');
const port = Number(portArgument ?? 5310);
const basePath = '/Iodine.Headless.Blazor/';

const types = new Map([
  ['.html', 'text/html; charset=utf-8'],
  ['.css', 'text/css; charset=utf-8'],
  ['.js', 'text/javascript; charset=utf-8'],
  ['.mjs', 'text/javascript; charset=utf-8'],
  ['.json', 'application/json'],
  ['.wasm', 'application/wasm'],
  ['.svg', 'image/svg+xml'],
  ['.woff2', 'font/woff2'],
  ['.txt', 'text/plain; charset=utf-8'],
  ['.dat', 'application/octet-stream'],
]);

/** @param {string} path @returns {string | undefined} the file a request path maps to */
function fileFor(path) {
  const relative = normalize(decodeURIComponent(path.slice(basePath.length))).replace(/^(\.\.(\/|\\|$))+/, '');
  const candidate = join(root, relative);
  if (!candidate.startsWith(root)) return undefined;
  if (existsSync(candidate) && statSync(candidate).isFile()) return candidate;
  const index = join(candidate, 'index.html');
  return existsSync(index) ? index : undefined;
}

createServer((request, response) => {
  const path = new URL(request.url ?? '/', 'http://localhost').pathname;
  if (path === '/' || path === basePath.slice(0, -1)) {
    response.writeHead(302, { location: basePath }).end();
    return;
  }
  const file = path.startsWith(basePath) ? fileFor(path) : undefined;
  if (file === undefined) {
    response.writeHead(404, { 'content-type': 'text/html; charset=utf-8' });
    createReadStream(join(root, '404.html')).pipe(response);
    return;
  }
  response.writeHead(200, { 'content-type': types.get(extname(file)) ?? 'application/octet-stream' });
  createReadStream(file).pipe(response);
}).listen(port, '127.0.0.1');
