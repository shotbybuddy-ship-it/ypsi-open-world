// A read-only web server for the built game, reachable on the home Wi-Fi: node web.js <folder with index.html> <port>
const http = require('http'), fs = require('fs'), path = require('path'), zlib = require('zlib');
const base = path.resolve(process.argv[2]) + path.sep, port = +process.argv[3];
const types = { '.html': 'text/html; charset=utf-8', '.js': 'application/javascript', '.css': 'text/css', '.png': 'image/png', '.ico': 'image/x-icon', '.json': 'application/json', '.wasm': 'application/wasm' };
const packed = /\.(unityweb|br|gz)$/i;

// Unity refuses plain http:// to anything but localhost, so on the Wi-Fi address it would never fetch
// the map. Give it a stand-in https address, and have the page turn that back into this server.
const patch = `<script>(() => {
  const fake = "https://lan-preview.invalid/", real = location.origin + "/";
  const fix = u => String(u).startsWith(fake) ? real + String(u).slice(fake.length) : u;
  const open = XMLHttpRequest.prototype.open, get = window.fetch;
  XMLHttpRequest.prototype.open = function (m, u, ...rest) { return open.call(this, m, fix(u), ...rest); };
  window.fetch = (u, o) => get.call(window, u instanceof Request ? (u.url.startsWith(fake) ? new Request(fix(u.url), u) : u) : fix(u), o);
})();</script>`;
function page(html) {
  const out = html.replace('<head>', '<head>' + patch).replace('streamingAssetsUrl: "StreamingAssets"', 'streamingAssetsUrl: "https://lan-preview.invalid/StreamingAssets"');
  if (!out.includes(patch) || !out.includes('invalid/StreamingAssets"')) throw new Error('index.html is not what this server expects');
  return Buffer.from(out);
}

// Brotli is never sent: packed files are unpacked once, then sent as gzip or plain.
const ready = new Map();
function unpack(f, stamp) {
  const old = ready.get(f);
  if (old && old.stamp === stamp) return old;
  const raw = fs.readFileSync(f);
  const gz = raw[0] === 0x1f && raw[1] === 0x8b;
  const plain = gz ? zlib.gunzipSync(raw) : zlib.brotliDecompressSync(raw);
  const made = { stamp, plain, gzip: gz ? raw : zlib.gzipSync(plain, { level: 6 }) };
  ready.set(f, made);
  return made;
}
const stampOf = s => s.size + ':' + s.mtimeMs;
for (const n of fs.readdirSync(path.join(base, 'Build'))) if (packed.test(n)) { const f = path.join(base, 'Build', n); unpack(f, stampOf(fs.statSync(f))); }

http.createServer((q, r) => {
  const no = c => { r.writeHead(c); r.end(); };
  if (q.method !== 'GET' && q.method !== 'HEAD') return no(405);
  let p;
  try { p = decodeURIComponent(q.url.split('?')[0]); } catch { return no(400); }
  if (p.includes('\0')) return no(400);
  const f = path.resolve(base, '.' + (p === '/' ? '/index.html' : p));
  if (!f.startsWith(base)) return no(404);
  r.on('finish', () => { if (!p.startsWith('/StreamingAssets')) console.log(new Date().toLocaleTimeString(), q.socket.remoteAddress, r.statusCode, p); });
  fs.stat(f, (e, s) => {
    if (e || !s.isFile()) return no(404);
    const h = { 'Content-Type': types[path.extname(f.replace(packed, '')).toLowerCase()] || 'application/octet-stream', 'Cache-Control': 'no-store' };
    const send = b => { h['Content-Length'] = b.length; r.writeHead(200, h); r.end(q.method === 'HEAD' ? undefined : b); };
    try {
      if (packed.test(f)) {
        const u = unpack(f, stampOf(s));
        h.Vary = 'Accept-Encoding';
        if (/\bgzip\b/.test(q.headers['accept-encoding'] || '')) { h['Content-Encoding'] = 'gzip'; return send(u.gzip); }
        return send(u.plain);
      }
      if (f === base + 'index.html') return send(page(fs.readFileSync(f, 'utf8')));
    } catch (x) { console.error(x); return no(500); }
    h['Content-Length'] = s.size;
    r.writeHead(200, h);
    if (q.method === 'HEAD') return r.end();
    fs.createReadStream(f).on('error', () => r.destroy()).pipe(r);
  });
}).listen(port, '0.0.0.0', () => console.log('serving ' + base + ' on 0.0.0.0:' + port));
