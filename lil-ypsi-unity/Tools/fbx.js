// Reads and writes binary FBX files. Used to take the huge pictures out of Mixamo characters. Nothing to install.
'use strict';
const fs = require('fs'), zlib = require('zlib');

const SIZE = { Y: 2, C: 1, B: 1, I: 4, F: 4, D: 8, L: 8 };

function read(path) {
  const b = fs.readFileSync(path);
  if (b.toString('latin1', 0, 18) !== 'Kaydara FBX Binary') throw new Error('not a binary FBX: ' + path);
  const version = b.readUInt32LE(23), wide = version >= 7500, num = wide ? 8 : 4, nul = num * 3 + 1;
  const n = at => wide ? Number(b.readBigUInt64LE(at)) : b.readUInt32LE(at);
  function node(at) {
    const end = n(at), count = n(at + num), len = n(at + num * 2), nameLen = b[at + num * 3];
    if (end === 0) return null;
    let p = at + nul;
    const name = b.toString('latin1', p, p + nameLen); p += nameLen;
    const props = []; let q = p;
    for (let i = 0; i < count; i++) {
      const from = q, type = String.fromCharCode(b[q++]);
      if (SIZE[type]) q += SIZE[type];
      else if (type === 'S' || type === 'R') q += 4 + b.readUInt32LE(q);
      else if ('fdlibc'.includes(type)) q += 12 + b.readUInt32LE(q + 8);
      else throw new Error('unknown property ' + type);
      props.push({ type, raw: b.subarray(from, q) });
    }
    if (q !== p + len) throw new Error('bad property length in ' + name);
    const kids = []; let ended = false;
    while (q < end) { const k = node(q); if (!k) { q += nul; ended = true; break; } kids.push(k.node); q = k.end; }
    return { node: { name, props, kids, ended }, end };
  }
  const top = []; let at = 27;
  for (;;) { const k = node(at); if (!k) { at += nul; break; } top.push(k.node); at = k.end; }
  return { version, head: b.subarray(0, 27), top, foot: b.subarray(at) };
}

function write(doc, path) {
  const wide = doc.version >= 7500, num = wide ? 8 : 4, nul = num * 3 + 1, out = [doc.head]; let at = 27;
  const put = x => { out.push(x); at += x.length; };
  function size(k) {
    const own = nul + k.name.length + k.props.reduce((s, p) => s + p.raw.length, 0);
    return k.size = own + k.kids.reduce((s, c) => s + size(c), 0) + (k.ended ? nul : 0);
  }
  function node(k) {
    const h = Buffer.alloc(nul), w = (v, i) => wide ? h.writeBigUInt64LE(BigInt(v), i * 8) : h.writeUInt32LE(v, i * 4);
    w(at + k.size, 0); w(k.props.length, 1); w(k.props.reduce((s, p) => s + p.raw.length, 0), 2); h[num * 3] = k.name.length;
    put(h); put(Buffer.from(k.name, 'latin1')); k.props.forEach(p => put(p.raw)); k.kids.forEach(node);
    if (k.ended) put(Buffer.alloc(nul));
  }
  doc.top.forEach(k => { size(k); node(k); });
  put(Buffer.alloc(nul));
  // The end: 16 signs, zeros up to a multiple of 16, and the last 144 bytes as they were.
  put(doc.foot.subarray(0, 16));
  put(Buffer.alloc(16 - at % 16 || 16));
  put(doc.foot.subarray(doc.foot.length - 144));
  fs.writeFileSync(path, Buffer.concat(out));
}

function value(p) {
  const r = p.raw;
  switch (p.type) {
    case 'Y': return r.readInt16LE(1); case 'C': case 'B': return r[1]; case 'I': return r.readInt32LE(1);
    case 'F': return r.readFloatLE(1); case 'D': return r.readDoubleLE(1); case 'L': return r.readBigInt64LE(1).toString();
    case 'S': return r.toString('utf8', 5); case 'R': return r.subarray(5);
  }
  const n = r.readUInt32LE(1), packed = r.readUInt32LE(5), d = packed ? zlib.inflateSync(r.subarray(13)) : r.subarray(13);
  const one = { f: [4, 'readFloatLE'], d: [8, 'readDoubleLE'], i: [4, 'readInt32LE'], l: [8, 'readBigInt64LE'], b: [1, 'readUInt8'], c: [1, 'readUInt8'] }[p.type];
  return Array.from({ length: n }, (_, i) => d[one[1]](i * one[0]));
}
const kid = (k, name) => k.kids.find(c => c.name === name);
const clean = s => String(s).split('\0')[0];
module.exports = { read, write, value, kid, clean };
