// The Lil Ypsi multiplayer relay: a WebSocket server with nothing to install. Start it with
//   node relay.js            (port 8126, or the one in config.json)
// Settings are in config.json. The environment wins: LILYPSI_PORT and LILYPSI_ADMIN_PIN.
'use strict';
const http = require('http'), crypto = require('crypto'), fs = require('fs'), path = require('path');
const { World } = require('./world.js');

const MOST_BYTES = 8192, PING_EVERY = 15000, GONE_AFTER = 50000, MOST_WAITING = 256 * 1024;

function settings() {
  const read = name => { try { return JSON.parse(fs.readFileSync(path.join(__dirname, name), 'utf8')); } catch (e) { if (e.code !== 'ENOENT') throw e; return {}; } };
  const all = { port: 8126, adminPin: '1823', startHour: 16.5, secondsPerMinute: 6, ...read('config.json'), ...read('config.local.json') };
  if (process.env.LILYPSI_PORT) all.port = +process.env.LILYPSI_PORT;
  if (process.env.LILYPSI_ADMIN_PIN) all.adminPin = process.env.LILYPSI_ADMIN_PIN;
  all.adminPin = String(all.adminPin);
  if (!/^\d{4,8}$/.test(all.adminPin)) throw new Error('The admin PIN must be 4 to 8 digits');
  return all;
}

/** One message from the server, never split and never masked. */
function frame(opcode, data) {
  const body = Buffer.isBuffer(data) ? data : Buffer.from(data), n = body.length;
  const head = n < 126 ? Buffer.from([0x80 | opcode, n]) : n < 65536 ? Buffer.from([0x80 | opcode, 126, n >> 8, n & 255]) : Buffer.concat([Buffer.from([0x80 | opcode, 127, 0, 0, 0, 0]), Buffer.from([n >>> 24, (n >> 16) & 255, (n >> 8) & 255, n & 255])]);
  return Buffer.concat([head, body]);
}

/** Takes bytes as they arrive and calls back with whole messages. Throws when a browser would never send that. */
class Reader {
  constructor(onMessage, onControl) { Object.assign(this, { onMessage, onControl, rest: Buffer.alloc(0), parts: [], kind: 0, size: 0 }); }
  take(bytes) {
    this.rest = this.rest.length ? Buffer.concat([this.rest, bytes]) : bytes;
    while (this.rest.length >= 2) {
      const [a, b] = this.rest, opcode = a & 15, last = (a & 0x80) !== 0;
      let n = b & 127, at = 2;
      if (a & 0x70 || !(b & 0x80)) throw new Error('bad frame');
      if (n === 126) { if (this.rest.length < 4) return; n = this.rest.readUInt16BE(2); at = 4; }
      else if (n === 127) throw new Error('too big');
      if (n > MOST_BYTES) throw new Error('too big');
      if (this.rest.length < at + 4 + n) return;
      const mask = this.rest.subarray(at, at + 4), body = Buffer.from(this.rest.subarray(at + 4, at + 4 + n));
      for (let i = 0; i < n; i++) body[i] ^= mask[i & 3];
      this.rest = this.rest.subarray(at + 4 + n);
      if (opcode >= 8) { if (!last || n > 125) throw new Error('bad frame'); this.onControl(opcode, body); continue; }
      if (opcode ? this.parts.length : !this.parts.length) throw new Error('bad frame');
      if (opcode) this.kind = opcode;
      this.parts.push(body);
      if ((this.size += n) > MOST_BYTES) throw new Error('too big');
      if (!last) continue;
      const whole = Buffer.concat(this.parts);
      [this.parts, this.size] = [[], 0];
      if (this.kind === 1) this.onMessage(whole.toString('utf8'));
    }
  }
}

function attach(server, world) {
  const open = new Set();
  server.on('upgrade', (request, socket) => {
    const key = request.headers['sec-websocket-key'];
    socket.on('error', () => socket.destroy());
    if (!key || request.headers['sec-websocket-version'] !== '13' || (request.headers.upgrade || '').toLowerCase() !== 'websocket' || open.size >= 64) return socket.end('HTTP/1.1 400 Bad Request\r\nConnection: close\r\n\r\n');
    const accept = crypto.createHash('sha1').update(key + '258EAFA5-E914-47DA-95CA-C5AB0DC85B11').digest('base64');
    socket.write(`HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: ${accept}\r\n\r\n`);
    socket.setNoDelay(true);
    const link = { socket, heard: Date.now() };
    const player = world.connect({
      address: socket.remoteAddress,
      // Positions may be skipped for somebody with a slow connection. The next one is newer anyway.
      send: (text, canSkip) => { if (!socket.destroyed && !(canSkip && socket.writableLength > MOST_WAITING)) socket.write(frame(1, text)); },
      close: () => { if (!socket.destroyed) socket.end(frame(8, Buffer.from([0x0f, 0xa1]))); setTimeout(() => socket.destroy(), 1000).unref(); },
    });
    const reader = new Reader(text => world.message(player, text), (opcode, body) => {
      if (opcode === 8) { socket.end(frame(8, body.subarray(0, 2))); }
      else if (opcode === 9) socket.write(frame(10, body));
    });
    open.add(link);
    socket.on('data', bytes => { link.heard = Date.now(); try { reader.take(bytes); } catch { socket.destroy(); } });
    socket.on('close', () => { open.delete(link); world.leave(player); });
    socket.on('end', () => socket.end());
  });
  const beat = setInterval(() => {
    for (const { socket, heard } of open) if (Date.now() - heard > GONE_AFTER) socket.destroy(); else socket.write(frame(9, ''));
  }, PING_EVERY);
  const clock = setInterval(() => world.tell(world.clock()), 10000);
  server.on('close', () => { clearInterval(beat); clearInterval(clock); for (const { socket } of open) socket.destroy(); });
}

function start(options = settings()) {
  const world = new World({ pin: options.adminPin, startHour: options.startHour, secondsPerMinute: options.secondsPerMinute, log: words => console.log(new Date().toLocaleTimeString(), words) });
  const server = http.createServer((request, response) => {
    // Opening the address in a browser shows that it runs.
    response.writeHead(200, { 'Content-Type': 'text/plain; charset=utf-8', 'Cache-Control': 'no-store' });
    response.end(`Lil Ypsi relay. Players online: ${world.players.size}\n`);
  });
  attach(server, world);
  server.listen(options.port, '0.0.0.0', () => console.log(`Lil Ypsi relay on port ${server.address().port}`));
  return { server, world };
}

module.exports = { start, settings, attach, frame, Reader };
if (require.main === module) start();
