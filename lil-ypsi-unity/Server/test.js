// Checks the relay. Run it with: node test.js
'use strict';
const assert = require('assert'), net = require('net');
const { World, cleanName, cleanText, cleanLook, SHUT_FOR, QUIET_FOR } = require('./world.js');
const { start, Reader } = require('./relay.js');

let time = 1e6;
const made = () => new World({ pin: '4455', now: () => time });
function join(world, name, address = name) {
  const got = [], p = world.connect({ send: t => got.push('scfz'.includes(t[0]) ? t : JSON.parse(t)), close: why => { p.closed = why; }, address });
  world.message(p, JSON.stringify({ t: 'hello', v: 2, look: { name, frame: 1, fit: 10, colourway: 4, hat: 1, hatColour: 9, shades: 2, chain: 1, bag: 2 } }));
  p.got = got;
  p.last = kind => got.filter(m => m.t === kind).pop();
  p.say = m => world.message(p, typeof m === 'string' ? m : JSON.stringify(m));
  return p;
}
const AT = 's|1000|0|10.5|2|-30.25|90|0|0|1|0|0|1|0.5';

const tests = {
  'names and words are cleaned'() {
    assert.equal(cleanName('  <b>Big   Mo</b>!! '), 'bBig Mob');
    assert.equal(cleanName('x'), 'Ypsi Local');
    assert.equal(cleanName('A'.repeat(50)).length, 16);
    assert.equal(cleanText(' <color=red>hi</color>\n\u202e there\u0000 '), 'color=redhi/color there');
    assert.equal(cleanText('y'.repeat(500)).length, 160);
    assert.deepEqual([cleanLook({ fit: 11 }).fit, cleanLook({ chain: -1 }).chain, cleanLook({ hat: 1.5 }).hat, cleanLook(null).name], [0, 0, 0, 'Ypsi Local']);
  },
  'players see each other come, look, move and go'() {
    const w = made(), a = join(w, 'Ann');
    a.say(AT);
    const b = join(w, 'Bo');
    assert.deepEqual(b.last('welcome').players.map(p => p.look), [{ version: 2, name: 'Ann', frame: 1, fit: 10, colourway: 4, hat: 1, hatColour: 9, shades: 2, chain: 1, bag: 2 }], 'the whole look gets across');
    assert.ok(b.got.includes('s|1|' + AT.slice(2)), 'a new player hears at once where the others are');
    assert.equal(a.last('join').player.look.name, 'Bo');
    b.say(AT);
    assert.ok(a.got.includes('s|2|' + AT.slice(2)));
    assert.ok(!b.got.includes('s|2|' + AT.slice(2)), 'nobody gets an echo');
    b.say({ t: 'look', look: { name: 'Bobby', bag: 2 } });
    assert.deepEqual([a.last('look').look.name, a.last('look').look.bag], ['Bobby', 2]);
    w.leave(b);
    assert.equal(a.last('left').id, 2);
  },
  'nonsense is not passed on'() {
    const w = made(), a = join(w, 'Ann'), b = join(w, 'Bo'), before = b.got.length;
    for (const bad of ['s', 's|1|0|1|2', AT + '|5', AT.replace('10.5', 'NaN'), AT.replace('10.5', '1e9'), AT + '\n', '{', 'null', '[]', '{"t":"nope"}', 'x'.repeat(5000)]) a.say(bad);
    assert.equal(b.got.length, before);
    for (let i = 0; i < 500; i++) a.say(AT);
    assert.ok(b.got.length - before < 90, 'a flood is cut off');
  },
  'the police after somebody are shown to the others'() {
    const w = made(), a = join(w, 'Ann'), b = join(w, 'Bo');
    const one = '|0|3|0|10.5|2|-30.25|90|0|0|12|0|0|0.5|0|0|0|0|0', chase = 'c|1000' + one + one.replace('|0|3', '|1|9');
    a.say(chase);
    assert.ok(b.got.includes('c|1|' + chase.slice(2)) && !a.got.some(t => t[0] === 'c'));
    const late = join(w, 'Cy');
    assert.ok(late.got.includes('c|1|' + chase.slice(2)), 'also to somebody who comes later');
    const before = b.got.length;
    for (const bad of ['c', 'c|', 'c|1000|1', chase + '|1', 'c|1000' + one.repeat(4), chase.replace('10.5', 'NaN'), chase + '\n']) a.say(bad);
    assert.equal(b.got.length, before);
    a.say('c|1200');
    assert.ok(b.got.includes('c|1|1200'), 'the chase is over');
    assert.ok(!join(w, 'Di').got.some(t => t[0] === 'c'));
  },
  'a fight is seen by everybody, and a hit only reaches who was hit'() {
    const w = made(), a = join(w, 'Ann'), b = join(w, 'Bo'), c = join(w, 'Cy'), heard = p => p.got.filter(m => m[0] === 'f');
    const foot = (x, flags = 0) => `s|1000|0|${x}|2|0|90|0|0|0|0|0|${flags}|0|50|2|50|0`;
    a.say('f|p|0');
    assert.equal(heard(b).length, 0, 'not before it knows where');
    a.say(foot(0)); b.say(foot(1.5)); c.say(foot(40));
    a.say('f|p|2');
    assert.deepEqual([heard(a), heard(b), heard(c)], [[], ['f|1|p|2'], ['f|1|p|2']]);
    time += 1000;
    a.say('f|h|2|0|1|0|0.6');
    assert.deepEqual([heard(b).pop(), heard(c).length], ['f|1|h|0|1|0|0.6', 1]);
    b.say('f|w|0|1|0');
    assert.deepEqual([heard(a).pop(), heard(c).pop()], ['f|2|w|0|1|0', 'f|2|w|0|1|0']);
    const before = heard(b).length + heard(c).length;
    a.say('f|h|2|0|1|0|1'); // too fast
    time += 1000;
    for (const bad of ['f|h|3|1|1|0|1', 'f|h|1|0|1|0|1', 'f|h|99|0|1|0|1', 'f|h|2|4|1|0|1', 'f|h|2|0|1|0|9', 'f|h|2|3|1|0|1', 'f|s|0|3|0|30|3|0', 'f|p|3', 'f|x', 'f|r|1', 'f|p|0\n']) a.say(bad);
    assert.equal(heard(b).length + heard(c).length, before, 'too far, nobody, no pistol, or nonsense');
  },
  'the pistol, knocked out, and the shots of officers'() {
    const w = made(), a = join(w, 'Ann'), b = join(w, 'Bo'), heard = p => p.got.filter(m => m[0] === 'f');
    const foot = (x, flags = 0) => `s|1000|0|${x}|2|0|90|0|0|0|0|0|${flags}|0|50|2|50|0`;
    a.say(foot(0, 8)); b.say(foot(30));
    assert.ok(b.got.includes('s|1|' + foot(0, 8).slice(2)), 'the others see the pistol');
    time += 2000;
    a.say('f|h|2|3|1|0|1');
    assert.equal(heard(b).length, 0, 'no hit without a shot');
    a.say('f|s|0.5|3.4|0|30|3.2|0'); a.say('f|h|2|3|1|0|1');
    assert.deepEqual(heard(b), ['f|1|s|0.5|3.4|0|30|3.2|0', 'f|1|h|3|1|0|1']);
    b.say(foot(30, 16)); // knocked out
    time += 1000;
    a.say('f|s|0.5|3.4|0|30|3.2|0'); a.say('f|h|2|3|1|0|1');
    assert.equal(heard(b).length, 3, 'nobody is hit on the ground');
    b.say('f|p|0');
    assert.equal(heard(a).length, 0);
    b.say(foot(200)); // woke up somewhere else
    b.say('f|c|1|210|3|0|200|3|0');
    assert.deepEqual(heard(a), ['f|2|c|1|210|3|0|200|3|0']);
    a.say(foot(0, 8).replace('|0|0|2', '|1|0|2').split('|').slice(0, 14).join('|')); // in a car
    a.say('f|s|0.5|3.4|0|30|3.2|0');
    assert.equal(heard(b).length, 3);
  },
  'chat'() {
    const w = made(), a = join(w, 'Ann'), b = join(w, 'Bo');
    a.say({ t: 'chat', text: 'yo <size=90>YPSI</size>' });
    assert.deepEqual([b.last('chat').name, b.last('chat').text], ['Ann', 'yo size=90YPSI/size']);
    assert.equal(a.last('chat').id, 1);
    for (let i = 0; i < 9; i++) a.say({ t: 'chat', text: 'spam ' + i });
    assert.equal(b.got.filter(m => m.t === 'chat').length, 5);
    assert.match(a.last('say').text, /Slow/);
  },
  'one clock for everybody'() {
    const w = made(), a = join(w, 'Ann');
    time += 60 * 6 * 1000; // an hour in the city
    const b = join(w, 'Bo');
    assert.ok(Math.abs(b.last('welcome').hour - 17.5) < 1e-3);
    a.say({ t: 'login', pin: '4455' });
    a.say({ t: 'admin', action: 'time', hour: 6.5 });
    assert.deepEqual([b.last('clock').hour, b.last('clock').day], [6.5, 1]);
    a.say({ t: 'admin', action: 'time', hour: 30 });
    assert.equal(a.last('admin').ok, false);
  },
  'the PIN'() {
    const w = made(), a = join(w, 'Ann');
    a.say({ t: 'admin', action: 'announce', text: 'hi' });
    assert.deepEqual([a.last('admin').ok, a.last('announce')], [false, undefined]);
    for (const wrong of ['0000', '', '44555', null, { a: 1 }]) a.say({ t: 'login', pin: wrong });
    assert.equal(a.last('login').ok, false);
    a.say({ t: 'login', pin: '4455' });
    assert.match(a.last('login').reason, /Too many/);
    const again = join(w, 'Ann', 'Ann');
    again.say({ t: 'login', pin: '4455' });
    assert.equal(again.last('login').ok, false, 'a new connection gives no new tries');
    time += 61000;
    again.say({ t: 'login', pin: '4455' });
    assert.equal(again.last('login').ok, true);
    assert.equal(a.last('staff').id, again.id);
  },
  'kick, bring and announce'() {
    const w = made(), boss = join(w, 'Boss'), b = join(w, 'Bo'), c = join(w, 'Cy');
    b.say({ t: 'admin', action: 'kick', target: 3 });
    assert.equal(w.players.size, 3, 'a player cannot kick');
    boss.say({ t: 'login', pin: '4455' });
    boss.say({ t: 'admin', action: 'bring', target: 2 });
    assert.equal(boss.last('admin').ok, false, 'not before it knows where');
    boss.say(AT);
    boss.say({ t: 'admin', action: 'bring', target: 2 });
    assert.deepEqual([b.last('bring').x, b.last('bring').z, b.last('bring').yaw], [10.5, -30.25, 90]);
    boss.say({ t: 'admin', action: 'announce', text: 'Car meet at the Water Tower' });
    assert.equal(c.last('announce').text, 'Car meet at the Water Tower');
    for (const target of [1, 99, 'x', undefined]) { boss.say({ t: 'admin', action: 'kick', target }); assert.equal(boss.last('admin').ok, false); }
    boss.say({ t: 'admin', action: 'kick', target: 2 });
    assert.deepEqual([b.last('kicked') != null, b.closed, c.last('left').id, w.players.size], [true, 'kicked', 2, 2]);
  },
  'robbed houses are the same for everybody'() {
    const w = made(), a = join(w, 'Ann'), b = join(w, 'Bo'), c = join(w, 'Cy');
    const act = (p, act, house = 7, loot = 0) => p.say({ t: 'house', act, house, loot }), news = p => { const h = p.last('house'); return h && [h.id, h.act, h.house, h.taken, h.alarm, h.wait]; };
    act(c, 'grab');
    act(c, 'alarm');
    assert.equal(news(a), undefined, 'nobody robs a house from the street');
    act(a, 'in');
    assert.deepEqual([news(a), news(c)], [[0, 'state', 7, 0, false, 0], undefined]);
    act(b, 'in');
    act(a, 'grab', 7, 2);
    for (const p of [a, b, c]) assert.deepEqual([news(p), p.last('house').loot], [[1, 'grab', 7, 4, false, 0], 2]);
    act(b, 'grab', 7, 2);
    assert.deepEqual([news(b), news(a)], [[0, 'state', 7, 4, false, 0], [1, 'grab', 7, 4, false, 0]], 'the second one gets nothing');
    act(b, 'alarm');
    const heard = c.got.length;
    act(a, 'alarm');
    assert.deepEqual([news(c), c.got.length], [[2, 'alarm', 7, 4, true, 0], heard], 'one alarm, once');
    act(a, 'out');
    assert.equal(c.got.length, heard, 'somebody is still in there');
    w.leave(b); // the line broke
    assert.deepEqual(news(c), [2, 'out', 7, 4, false, SHUT_FOR / 1000]);
    time += 100000;
    const late = join(w, 'Di');
    assert.deepEqual(news(late), [0, 'state', 7, 4, false, SHUT_FOR / 1000 - 100], 'also somebody who comes later knows');
    act(late, 'in');
    assert.equal(news(late)[3], 31, 'nothing left in there');
    act(late, 'out');
    time += SHUT_FOR;
    assert.equal(join(w, 'Ed').last('house'), undefined, 'open again');
    act(c, 'in', 9);
    act(c, 'out', 9);
    assert.equal(w.houses.size, 0, 'just looking does not shut it');
    const before = a.got.length;
    for (const bad of [-1, 64, 1.5, '7', null]) act(c, 'in', bad);
    act(c, 'in', 9);
    for (const bad of [-1, 5, '1', null]) act(c, 'grab', 9, bad);
    assert.equal(a.got.length, before);
    time = 1e6;
  },
  'one game moves the crew of a red zone, and everybody close sees it'() {
    const w = made(), a = join(w, 'Ann'), b = join(w, 'Bo'), c = join(w, 'Cy'), crew = p => p.got.filter(m => m[0] === 'z');
    const act = (p, act, more = {}) => p.say({ t: 'zone', act, zone: 1, rival: 0, to: 0, cash: 0, kind: 0, x: 0, y: 0, z: 1, strength: 1, ...more });
    const foot = (x, flags = 0) => `s|1000|0|${x}|2|0|90|0|0|0|0|0|${flags}|0|50|2|50|0`, clear = () => [a, b, c].forEach(p => { p.got.length = 0; });
    assert.equal(a.got.filter(m => m.t === 'zone').length, 3, 'the welcome tells about all of them');
    a.say(foot(0)); b.say(foot(2)); c.say(foot(900));
    act(a, 'in'); act(b, 'in');
    assert.deepEqual([b.last('zone').owner, c.last('zone').owner], [1, 1], 'the first one moves it');
    const text = 'z|1000|1|0|1|5|2|5|90|0|0.5|6|3|6|1|0|7|2|7|90|0|0|0|0|0';
    a.say(text); b.say(text); c.say(text);
    assert.deepEqual([crew(a), crew(b), crew(c)], [[], ['z|1|' + text.slice(2)], []], 'only from the one, and only to who is close');
    clear();
    for (const bad of ['z', 'z|1|9', text + '|1', text.replace('|5|2|5|', '|NaN|2|5|'), text.replace('|1|0|1', '|2|0|1')]) a.say(bad);
    for (const more of [{ rival: 3 }, { rival: -1 }, { zone: 3 }, { zone: 0 }, { x: 'a' }, { x: null }]) act(a, 'shot', more);
    assert.deepEqual([b.got, c.got], [[], []], 'nonsense');
    act(a, 'shot', { rival: 2, x: 9 });
    assert.deepEqual([b.last('zone').act, b.last('zone').x, c.got.length], ['shot', 9, 0]);
    time += 1000;
    act(b, 'strike', { kind: 2, strength: 7 });
    assert.deepEqual([a.last('zone').act, a.last('zone').id, a.last('zone').kind, a.last('zone').strength], ['strike', 2, 2, 1]);
    clear();
    act(b, 'strike'); // too quick
    time += 1000;
    act(b, 'strike', { kind: 3 }); // no pistol
    assert.equal(a.got.length, 0);
    act(a, 'hit', { to: 2 }); act(a, 'hit', { to: 3 });
    assert.deepEqual([b.last('zone').act, b.last('zone').to, c.got.length], ['hit', 2, 0]);
    clear();
    b.say(foot(2, 16));
    act(a, 'hit', { to: 2 });
    act(b, 'hit', { to: 1 });
    assert.ok(!b.got.some(m => m.act === 'hit') && !a.got.some(m => m.act === 'hit'), 'not on the ground, and not by somebody who does not move them');
    w.leave(a);
    assert.equal(c.last('zone').owner, 2, 'the next one takes over');
    act(c, 'in', { zone: 1 });
    time += 7000;
    c.say(foot(5));
    assert.equal(b.last('zone').owner, 3, 'whoever has gone quiet is taken over too');
    act(c, 'out'); act(b, 'out');
    assert.equal(c.last('zone').owner, 0);
  },
  'the first one at the stash gets it, and the crew comes back'() {
    const w = made(), a = join(w, 'Ann'), b = join(w, 'Bo'), c = join(w, 'Cy');
    const act = (p, act, more = {}) => p.say({ t: 'zone', act, zone: 2, rival: 0, to: 0, cash: 0, kind: 0, x: 0, y: 0, z: 1, strength: 1, ...more });
    const foot = 's|1000|0|0|2|0|90|0|0|0|0|0|0|0|50|2|50|0';
    a.say(foot); b.say(foot);
    act(a, 'in'); act(b, 'in');
    for (const rival of [0, 1]) act(a, 'down', { rival, to: 2 });
    assert.deepEqual([c.last('zone').act, c.last('zone').beaten, c.last('zone').to, c.last('zone').wait], ['down', 3, 2, QUIET_FOR / 1000]);
    act(b, 'down', { rival: 2, to: 2 });
    act(a, 'take');
    assert.deepEqual([c.last('zone').beaten, a.last('zone').taken], [3, 0], 'not while one of them stands');
    act(a, 'down', { rival: 2, to: 1 });
    act(b, 'take'); act(a, 'take');
    for (const p of [a, b, c]) assert.deepEqual(p.got.filter(m => m.act === 'take').map(m => m.id), [2], 'only the first');
    time += QUIET_FOR - 1000;
    assert.deepEqual([join(w, 'Di').got.filter(m => m.zone === 2)[0].taken, join(w, 'Ed').got.filter(m => m.zone === 2)[0].wait], [1, 1]);
    time += 1001;
    const late = join(w, 'Fay').got.filter(m => m.zone === 2)[0];
    assert.deepEqual([late.beaten, late.taken, late.wait], [0, 0, 0], 'all new');
  },
  'money that was carried goes to who knocked them out'() {
    const w = made(), a = join(w, 'Ann'), b = join(w, 'Bo'), foot = 's|1000|0|0|2|0|90|0|0|0|0|0|0|0|50|2|50|0';
    const drop = (cash, to = 2) => a.say({ t: 'zone', act: 'drop', zone: 0, to, cash }), got = () => b.got.filter(m => m.act === 'drop').map(m => m.cash);
    a.say(foot); b.say(foot);
    drop(500);
    time += 1000;
    b.say('f|h|1|0|1|0|1');
    for (const bad of [0, -5, 3001, 2.5, 'a']) drop(bad);
    drop(500, 1); drop(500, 9);
    assert.deepEqual(got(), []);
    drop(500); drop(500);
    assert.deepEqual(got(), [500], 'once');
  },
  'nobody is hit through the floor'() {
    const w = made(), a = join(w, 'Ann'), b = join(w, 'Bo');
    const at = (y, flags) => `s|1000|0|10|${y}|-30|90|0|0|0|0|0|${flags}|0|5|2|-30|0`;
    a.say(at(2, 8));
    b.say(at(-70, 256));
    a.say('f|s|10|3|-30|10|-70|-30');
    a.say('f|h|2|3|0|1|1');
    assert.ok(!b.got.some(t => typeof t === 'string' && t.startsWith('f|1|h')));
    a.say(at(-70, 264));
    time += 500;
    a.say('f|s|10|-69|-30|10|-70|-30');
    a.say('f|h|2|3|0|1|1');
    assert.ok(b.got.some(t => typeof t === 'string' && t.startsWith('f|1|h')), 'in the same room it counts');
  },
  'messages in pieces'() {
    const got = [], r = new Reader(t => got.push(t), () => {});
    const mask = (first, words) => { const body = Buffer.from(words), key = Buffer.from([1, 2, 3, 4]); return Buffer.concat([Buffer.from([first, 0x80 | body.length]), key, body.map((x, i) => x ^ key[i & 3])]); };
    const all = Buffer.concat([mask(0x01, 'Hel'), mask(0x89, 'ping'), mask(0x80, 'lo'), mask(0x81, 'you')]);
    for (const byte of all) r.take(Buffer.from([byte]));
    assert.deepEqual(got, ['Hello', 'you']);
    assert.throws(() => r.take(Buffer.from([0x81, 3, 1, 2, 3])), 'a browser always masks');
    assert.throws(() => new Reader(() => {}, () => {}).take(Buffer.from([0x81, 0xff, 0, 0])));
  },
  async 'over a real connection'() {
    const { server } = start({ port: 0, adminPin: '4455', startHour: 12, secondsPerMinute: 6 });
    await new Promise(done => server.on('listening', done));
    const url = `ws://127.0.0.1:${server.address().port}`;
    const open = name => new Promise((done, fail) => {
      const s = new WebSocket(url), got = [];
      s.onopen = () => s.send(JSON.stringify({ t: 'hello', v: 2, look: { name } }));
      s.onerror = fail;
      s.onmessage = e => { got.push(e.data); if (e.data.includes('welcome')) done({ s, got }); };
      s.onclose = () => got.push('closed');
    });
    const a = await open('Ann'), b = await open('Bo');
    a.s.send(AT);
    a.s.send(JSON.stringify({ t: 'chat', text: 'h\u00e9y '.repeat(30) }));
    a.s.send(JSON.stringify({ t: 'login', pin: '4455' }));
    a.s.send(JSON.stringify({ t: 'admin', action: 'kick', target: 2 }));
    const rude = net.connect(server.address().port, '127.0.0.1', () => rude.write('GET / HTTP/1.1\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n\r\n'));
    const answer = await new Promise(done => rude.once('data', d => done(String(d))));
    await new Promise(done => setTimeout(done, 400));
    assert.ok(b.got.includes('s|1|' + AT.slice(2)) && b.got.some(m => m.includes('h\u00e9y')));
    assert.ok(b.got.some(m => m.includes('"kicked"')) && b.got.includes('closed'));
    assert.match(answer, /400/);
    a.s.close();
    server.close();
  },
};

(async () => {
  console.log = (log => (...words) => { if (!String(words[0]).match(/^\d+:/)) log(...words); })(console.log);
  let bad = 0;
  for (const [name, test] of Object.entries(tests)) {
    try { await test(); console.log('ok   ' + name); } catch (e) { bad++; console.log('FAIL ' + name + '\n' + e.stack); }
  }
  console.log(bad ? `${bad} failed` : 'all passed');
  process.exit(bad ? 1 : 0);
})();
