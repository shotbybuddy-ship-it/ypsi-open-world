// Makes a recorded siren loop punchier: no rumble, more bite where ears are sharpest, driven like a horn speaker, and a
// short echo off the houses. Everything goes round the loop, so there is still no click where it starts again.
//   node Tools/siren-punch.js in.wav out.wav
// The files in Assets/Audio/Real are done already. Start from the untouched ones (in Git before January 1, 2027), never from these.
'use strict';
const fs = require('fs');
const [, , from, to] = process.argv;
const file = fs.readFileSync(from);
let at = 12, rate = 0, data = null;
while (at < file.length - 8) {
  const id = file.toString('ascii', at, at + 4), size = file.readUInt32LE(at + 4);
  if (id === 'fmt ') {
    rate = file.readUInt32LE(at + 12);
    if (file.readUInt16LE(at + 8) !== 1 || file.readUInt16LE(at + 10) !== 1 || file.readUInt16LE(at + 22) !== 16) throw new Error('Only mono 16 bit');
  }
  if (id === 'data') data = file.subarray(at + 8, at + 8 + size);
  at += 8 + size + (size & 1);
}
let s = Float64Array.from({ length: data.length >> 1 }, (_, i) => data.readInt16LE(i * 2) / 32768);

// A filter (RBJ cookbook). The first round only warms it up.
function filter(x, b0, b1, b2, a0, a1, a2) {
  const y = new Float64Array(x.length);
  let x1 = 0, x2 = 0, y1 = 0, y2 = 0;
  for (let round = 0; round < 2; round++)
    for (let i = 0; i < x.length; i++) {
      const v = (b0 * x[i] + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2) / a0;
      [x2, x1, y2, y1] = [x1, x[i], y1, v];
      y[i] = v;
    }
  return y;
}
function highPass(x, hertz) {
  const w = 2 * Math.PI * hertz / rate, c = Math.cos(w), a = Math.sin(w) / (2 * 0.707);
  return filter(x, (1 + c) / 2, -(1 + c), (1 + c) / 2, 1 + a, -2 * c, 1 - a);
}
function lift(x, hertz, decibel, q) {
  const w = 2 * Math.PI * hertz / rate, c = Math.cos(w), a = Math.sin(w) / (2 * q), g = Math.pow(10, decibel / 40);
  return filter(x, 1 + a * g, -2 * c, 1 - a * g, 1 + a / g, -2 * c, 1 - a / g);
}
const peak = x => x.reduce((m, v) => Math.max(m, Math.abs(v)), 0), strength = x => Math.sqrt(x.reduce((m, v) => m + v * v, 0) / x.length);

s = lift(highPass(highPass(s, 480), 480), 2700, 6, 0.8);
const drive = 1.5 / (strength(s) * Math.SQRT2);
s = s.map(v => Math.tanh(v * drive));
s = lift(s, 1300, 2, 0.9);
const dry = s, echo = (ms, i) => dry[(i - Math.round(ms * rate / 1000) + dry.length * 4) % dry.length];
s = s.map((v, i) => v + 0.16 * echo(83, i) - 0.10 * echo(147, i) + 0.06 * echo(231, i));
const loud = 0.9 / peak(s);
s = s.map(v => v * loud);

const out = Buffer.alloc(44 + s.length * 2);
out.write('RIFF', 0); out.writeUInt32LE(36 + s.length * 2, 4); out.write('WAVEfmt ', 8); out.writeUInt32LE(16, 16);
out.writeUInt16LE(1, 20); out.writeUInt16LE(1, 22); out.writeUInt32LE(rate, 24); out.writeUInt32LE(rate * 2, 28); out.writeUInt16LE(2, 32); out.writeUInt16LE(16, 34);
out.write('data', 36); out.writeUInt32LE(s.length * 2, 40);
s.forEach((v, i) => out.writeInt16LE(Math.round(v * 32767), 44 + i * 2));
fs.writeFileSync(to, out);
console.log(`${to}: ${(s.length / rate).toFixed(2)} s, peak ${peak(s).toFixed(2)}, strength ${strength(s).toFixed(3)}, step at the loop ${Math.abs(s[0] - s[s.length - 1]).toFixed(3)}, largest step ${s.reduce((m, v, i) => i ? Math.max(m, Math.abs(v - s[i - 1])) : m, 0).toFixed(3)}`);
