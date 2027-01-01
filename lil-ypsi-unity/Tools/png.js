// Reads PNG pictures, makes them smaller and writes them again. Nothing to install.
'use strict';
const zlib = require('zlib');

function decode(b) {
  let at = 8, w, h, bits, type, lace, pal, clear; const parts = [];
  while (at < b.length) {
    const len = b.readUInt32BE(at), name = b.toString('latin1', at + 4, at + 8), d = b.subarray(at + 8, at + 8 + len);
    if (name === 'IHDR') { w = d.readUInt32BE(0); h = d.readUInt32BE(4); bits = d[8]; type = d[9]; lace = d[12]; }
    else if (name === 'PLTE') pal = d; else if (name === 'tRNS') clear = d; else if (name === 'IDAT') parts.push(d); else if (name === 'IEND') break;
    at += 12 + len;
  }
  if (lace || (bits !== 8 && bits !== 16)) throw new Error(`PNG with ${bits} bits, interlace ${lace}`);
  const ch = { 0: 1, 2: 3, 3: 1, 4: 2, 6: 4 }[type], bpp = ch * bits / 8, row = w * bpp, raw = zlib.inflateSync(Buffer.concat(parts));
  const px = Buffer.alloc(row * h);
  for (let y = 0; y < h; y++) {
    const f = raw[y * (row + 1)], s = y * (row + 1) + 1, o = y * row, up = o - row;
    for (let x = 0; x < row; x++) {
      const a = x >= bpp ? px[o + x - bpp] : 0, u = y ? px[up + x] : 0;
      let p = 0;
      if (f === 1) p = a; else if (f === 2) p = u; else if (f === 3) p = (a + u) >> 1;
      else if (f === 4) { const c = y && x >= bpp ? px[up + x - bpp] : 0, e = a + u - c, pa = Math.abs(e - a), pb = Math.abs(e - u), pc = Math.abs(e - c); p = pa <= pb && pa <= pc ? a : pb <= pc ? u : c; }
      px[o + x] = raw[s + x] + p;
    }
  }
  const out = Buffer.alloc(w * h * 4, 255), step = bits / 8;
  for (let i = 0; i < w * h; i++) {
    const s = i * bpp, d = i * 4;
    if (type === 3) { const c = px[s]; out[d] = pal[c * 3]; out[d + 1] = pal[c * 3 + 1]; out[d + 2] = pal[c * 3 + 2]; if (clear && c < clear.length) out[d + 3] = clear[c]; }
    else if (ch < 3) { out[d] = out[d + 1] = out[d + 2] = px[s]; if (ch === 2) out[d + 3] = px[s + step]; }
    else { out[d] = px[s]; out[d + 1] = px[s + step]; out[d + 2] = px[s + 2 * step]; if (ch === 4) out[d + 3] = px[s + 3 * step]; }
  }
  return { w, h, px: out };
}

/** Averages blocks. Colour and see-through apart, so hair keeps its colour up to the edge. */
function shrink(img, most) {
  const k = Math.ceil(Math.max(img.w, img.h) / most);
  if (k <= 1) return img;
  const w = Math.floor(img.w / k), h = Math.floor(img.h / k), px = Buffer.alloc(w * h * 4), n = k * k;
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
    let r = 0, g = 0, b = 0, a = 0;
    for (let j = 0; j < k; j++) { let s = ((y * k + j) * img.w + x * k) * 4; for (let i = 0; i < k; i++, s += 4) { r += img.px[s]; g += img.px[s + 1]; b += img.px[s + 2]; a += img.px[s + 3]; } }
    const d = (y * w + x) * 4; px[d] = r / n + 0.5; px[d + 1] = g / n + 0.5; px[d + 2] = b / n + 0.5; px[d + 3] = a / n + 0.5;
  }
  return { w, h, px };
}

const crcs = new Uint32Array(256).map((_, n) => { for (let k = 0; k < 8; k++) n = n & 1 ? 0xedb88320 ^ (n >>> 1) : n >>> 1; return n; });
function chunk(name, d) {
  const b = Buffer.alloc(12 + d.length); b.writeUInt32BE(d.length, 0); b.write(name, 4, 'latin1'); d.copy(b, 8);
  let c = ~0; for (let i = 4; i < 8 + d.length; i++) c = crcs[(c ^ b[i]) & 255] ^ (c >>> 8);
  b.writeUInt32BE(~c >>> 0, 8 + d.length); return b;
}
function encode({ w, h, px }) {
  let solid = true; for (let i = 3; i < px.length; i += 4) if (px[i] !== 255) { solid = false; break; }
  const ch = solid ? 3 : 4, row = w * ch, raw = Buffer.alloc((row + 1) * h), line = Buffer.alloc(row), last = Buffer.alloc(row);
  for (let y = 0; y < h; y++) {
    for (let x = 0; x < w; x++) for (let c = 0; c < ch; c++) line[x * ch + c] = px[(y * w + x) * 4 + c];
    const o = y * (row + 1); raw[o] = 4;
    for (let x = 0; x < row; x++) {
      const a = x >= ch ? line[x - ch] : 0, u = last[x], c = x >= ch ? last[x - ch] : 0, e = a + u - c, pa = Math.abs(e - a), pb = Math.abs(e - u), pc = Math.abs(e - c);
      raw[o + 1 + x] = line[x] - (pa <= pb && pa <= pc ? a : pb <= pc ? u : c);
    }
    line.copy(last);
  }
  const head = Buffer.alloc(13); head.writeUInt32BE(w, 0); head.writeUInt32BE(h, 4); head[8] = 8; head[9] = solid ? 2 : 6;
  return Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', head), chunk('IDAT', zlib.deflateSync(raw, { level: 9 })), chunk('IEND', Buffer.alloc(0))]);
}
module.exports = { decode, shrink, encode };
