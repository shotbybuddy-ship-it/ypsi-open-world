// The rules of a shared Lil Ypsi session, without any sockets: who is here, what they may send, the clock of the
// city, chat, and what staff can do. relay.js gives it real connections, test.js gives it pretend ones.
'use strict';
const crypto = require('crypto');

const VERSION = 2, MOST_PLAYERS = 32, LONGEST_CHAT = 160, LONGEST_NAME = 16, USUAL_NAME = 'Ypsi Local';
// How many there are of everything in Wardrobe.cs. A new fit or hat: make the number here bigger too.
const LOOKS = { frame: 2, fit: 11, colourway: 7, hat: 3, hatColour: 10, shades: 3, chain: 3, bag: 3 };
// s|time|mode|x|y|z|yaw|pitch|roll|vx|vy|vz|flags|steer, and on foot also where the parked car is: |x|y|z|yaw
const STATE = /^s\|(\d{1,13})\|([01])((?:\|-?\d{1,6}(?:\.\d{1,4})?){11}|(?:\|-?\d{1,6}(?:\.\d{1,4})?){15})$/;
// The police after a player: c|time, and for each of at most 3 cruisers |slot|flags|uniform|x|y|z|yaw|pitch|roll|vx|vy|vz|steer, and the officer |x|y|z|yaw|speed
const COPS = /^c\|(\d{1,13})((?:\|-?\d{1,6}(?:\.\d{1,4})?){18}){0,3}$/;

// A fight: f|p|stage a punch, f|s|from|to a shot, f|c|cruiser|from|to an officer's shot, f|r a reload, f|w|kind|x|z was hit, f|h|player|kind|x|z|strength hit somebody
const N = '\\|-?\\d{1,6}(?:\\.\\d{1,4})?';
const FIGHT = new RegExp(`^f\\|(?:p\\|[0-2]|r|s(?:${N}){6}|c\\|[0-2](?:${N}){6}|w\\|[0-3](?:${N}){2}|h\\|\\d{1,6}\\|[0-3](?:${N}){2}\\|[01](?:\\.\\d{1,2})?)$`);
// The crew of a red zone, from the player whose game moves it: z|time|zone, and for each of at most 4
// |number|flags|x|y|z|yaw|speed|aim|x|y|z. As in CrewState.cs
const CREW = /^z\|(\d{1,13})\|(\d)((?:\|-?\d{1,6}(?:\.\d{1,4})?){11}){0,4}$/;
// The flags of a player in STATE, as in PlayerState.Flag
const PISTOL = 8, DOWN = 16, INSIDE = 256;
// Robberies: as many houses and things in one house as there can be, and the milliseconds a robbed house stays shut. As in Burglaries.cs
const HOUSES = 64, MOST_LOOT = 5, SHUT_FOR = 480000;
// For fists and for the pistol: metres (with room for a slow connection), and the least milliseconds between two hits
const REACH = { fist: 5, bullet: 100 }, GAP = { fist: 250, bullet: 180 }, BULLET = 3;

// The red zones: how many there are in the crew of each, as in YpsiRedZones.asset. The milliseconds a crew stays away after
// the last thing that happened, the most money somebody can drop, as in ZoneRules.cs. Who moves a crew and is not heard for
// the last one, in milliseconds, has it taken away.
const CREWS = [4, 3, 3], QUIET_FOR = 300000, MOST_DROPPED = 3000, SILENT = 6000;

function cleanName(typed) {
  let name = '';
  for (const c of String(typed == null ? '' : typed)) {
    if (c === ' ' ? name === '' || name.endsWith(' ') : !/^[A-Za-z0-9_\-.']$/.test(c)) continue;
    name += c;
    if (name.length === LONGEST_NAME) break;
  }
  name = name.trim();
  return name.length < 2 ? USUAL_NAME : name;
}

/** Plain words on one line: no colour tags, no control signs, nothing that turns the text around. */
function cleanText(typed, most = LONGEST_CHAT) {
  return Array.from(String(typed == null ? '' : typed)
    .replace(/[\u0000-\u001f\u007f-\u009f\u2028\u2029]/g, ' ')
    .replace(/[<>\u200b-\u200f\u202a-\u202e\u2060-\u206f\ufeff]/g, '')
    .replace(/\s+/g, ' ').trim()).slice(0, most).join('').trim();
}

function cleanLook(look) {
  const clean = { version: VERSION, name: cleanName(look && look.name) };
  for (const [part, count] of Object.entries(LOOKS)) {
    const n = look ? look[part] : 0;
    clean[part] = Number.isInteger(n) && n >= 0 && n < count ? n : 0;
  }
  return clean;
}

const samePin = (a, b) => {
  const hash = s => crypto.createHash('sha256').update(String(s)).digest();
  return crypto.timingSafeEqual(hash(a), hash(b));
};

class World {
  /** @param options pin, startHour, secondsPerMinute (real seconds for one minute in the city), now (milliseconds) */
  constructor({ pin, startHour = 16.5, secondsPerMinute = 6, now = Date.now, log = () => {} }) {
    Object.assign(this, { pin: String(pin), rate: secondsPerMinute, now, log });
    this.players = new Map();
    this.nextId = 1;
    this.setClock(startHour, 0);
    this.wrongPins = new Map(); // by address, so a new connection does not give new tries
    this.houses = new Map(); // by number: only the ones with somebody in them, or robbed a while ago
    this.zones = CREWS.map(crew => ({ crew, beaten: 0, taken: false, backAt: 0, owner: 0, heardAt: 0, near: new Set() }));
  }

  // ---- The clock ----

  setClock(hour, day) { [this.clockHour, this.clockDay, this.clockAt] = [hour, day, this.now()]; }
  clock() {
    const hours = this.clockHour + (this.now() - this.clockAt) / 1000 / this.rate / 60, days = Math.floor(hours / 24);
    return { t: 'clock', hour: +(hours - days * 24).toFixed(5), day: this.clockDay + days, rate: this.rate };
  }

  // ---- Coming and going ----

  /** send(text, canSkip) and close(reason) belong to the connection. */
  connect({ send, close, address = '' }) {
    return { id: 0, send, close, address, staff: false, look: null, state: null, cops: null, tokens: 80, tokensAt: this.now(), chats: [], dropped: 0, hitAt: 0, shotAt: 0, house: -1, zone: -1, struckBy: 0, struckAt: 0 };
  }

  leave(p) {
    if (!p.id || !this.players.delete(p.id)) return;
    this.goOut(p);
    this.leaveZone(p);
    this.tell({ t: 'left', id: p.id });
    this.log(`${p.look.name} (${p.id}) left, ${this.players.size} here`);
    p.id = 0;
  }

  tell(message, except) {
    const text = JSON.stringify(message);
    for (const p of this.players.values()) if (p !== except) p.send(text);
  }
  static to(p, message) { p.send(JSON.stringify(message)); }

  // ---- What a player sends ----

  message(p, text) {
    if (typeof text !== 'string' || text.length > 2048 || !this.mayTalk(p)) return;
    if (text[0] === 's') return this.state(p, text);
    if (text[0] === 'c') return this.cops(p, text);
    if (text[0] === 'f') return this.fight(p, text);
    if (text[0] === 'z') return this.crew(p, text);
    let m;
    try { m = JSON.parse(text); } catch { return; }
    if (!m || typeof m !== 'object') return;
    if (m.t === 'hello') return this.hello(p, m);
    if (!p.id) return;
    if (m.t === 'look') {
      p.look = cleanLook(m.look);
      this.tell({ t: 'look', id: p.id, look: p.look }, p);
    }
    else if (m.t === 'house') this.house(p, m);
    else if (m.t === 'zone') this.zone(p, m);
    else if (m.t === 'chat') this.chat(p, m.text);
    else if (m.t === 'login') this.login(p, m.pin);
    else if (m.t === 'admin') this.admin(p, m);
  }

  // About 40 messages a second, with room for a short burst.
  mayTalk(p) {
    const now = this.now();
    p.tokens = Math.min(80, p.tokens + (now - p.tokensAt) * 0.04);
    p.tokensAt = now;
    if (p.tokens >= 1) { p.tokens--; return true; }
    if (++p.dropped > 2000) p.close('Too many messages');
    return false;
  }

  hello(p, m) {
    if (p.id) return;
    if (m.v !== VERSION) { World.to(p, { t: 'kicked', reason: 'This page is an older version of the game. Please refresh.' }); return p.close('version'); }
    if (this.players.size >= MOST_PLAYERS) { World.to(p, { t: 'kicked', reason: 'The city is full right now.' }); return p.close('full'); }
    p.id = this.nextId++;
    p.look = cleanLook(m.look);
    const others = [...this.players.values()];
    this.players.set(p.id, p);
    World.to(p, { ...this.clock(), t: 'welcome', id: p.id, players: others.map(o => ({ id: o.id, staff: o.staff, look: o.look })) });
    for (const o of others) {
      if (o.state) p.send(`s|${o.id}|${o.state}`);
      if (o.cops) p.send(`c|${o.id}|${o.cops}`);
    }
    for (const n of [...this.houses.keys()]) if (this.houseAt(n)) World.to(p, this.houseNews(n, 'state'));
    for (let n = 0; n < CREWS.length; n++) World.to(p, this.zoneNews(n, 'state')); // also tells that we know them
    this.tell({ t: 'join', player: { id: p.id, staff: false, look: p.look } }, p);
    this.log(`${p.look.name} (${p.id}) joined, ${this.players.size} here`);
  }

  state(p, text) {
    const parts = p.id ? STATE.exec(text) : null;
    if (!parts) return;
    p.state = text.slice(2);
    const on = `s|${p.id}|${p.state}`;
    for (const o of this.players.values()) if (o !== p) o.send(on, true);
    this.wake(p);
  }

  // Somebody who sees the chase from the sidewalk gets the cruisers and officers too.
  cops(p, text) {
    if (!p.id || !COPS.test(text)) return;
    const over = text.split('|').length === 2, on = `c|${p.id}|${text.slice(2)}`;
    p.cops = over ? null : text.slice(2);
    for (const o of this.players.values()) if (o !== p) o.send(on, !over); // the end of a chase must always arrive
  }

  // ---- Houses ----

  /** A house with something going on, or undefined. One that is open again is forgotten. */
  houseAt(n) {
    const h = this.houses.get(n);
    if (h && !h.inside.size && h.shutUntil <= this.now()) { this.houses.delete(n); return undefined; }
    return h;
  }

  /** The whole state of a house, so a lost message does no harm. id and act say what just happened. */
  houseNews(n, act, id = 0, loot = 0) {
    const h = this.houseAt(n);
    return { t: 'house', id, act, house: n, loot, taken: h ? h.taken : 0, alarm: !!(h && h.alarm), wait: h ? Math.max(0, +((h.shutUntil - this.now()) / 1000).toFixed(1)) : 0 };
  }

  // Everybody works out their own pay. What counts here: who was first at a thing, and that a robbed house is shut for all.
  house(p, m) {
    const n = m.house;
    if (!Number.isInteger(n) || n < 0 || n >= HOUSES) return;
    if (m.act === 'in') {
      if (p.house !== n) this.goOut(p);
      let h = this.houseAt(n);
      if (!h) this.houses.set(n, h = { taken: 0, alarm: false, shutUntil: 0, inside: new Set() });
      // Somebody who was still on the way in when it was robbed finds it empty.
      if (h.shutUntil > this.now()) h.taken = (1 << MOST_LOOT) - 1;
      h.inside.add(p.id);
      p.house = n;
      return World.to(p, this.houseNews(n, 'state'));
    }
    if (p.house !== n) return;
    const h = this.houses.get(n);
    if (m.act === 'out') return this.goOut(p);
    if (m.act === 'grab') {
      if (!Number.isInteger(m.loot) || m.loot < 0 || m.loot >= MOST_LOOT) return;
      if (h.taken & 1 << m.loot) return World.to(p, this.houseNews(n, 'state'));
      h.taken |= 1 << m.loot;
      return this.tell(this.houseNews(n, 'grab', p.id, m.loot));
    }
    if (m.act === 'alarm' && !h.alarm) {
      h.alarm = true;
      this.tell(this.houseNews(n, 'alarm', p.id));
    }
  }

  // Out of the door, to jail, or gone from the session. The last one out shuts a house that was robbed.
  goOut(p) {
    const n = p.house, h = this.houses.get(n);
    p.house = -1;
    if (!h || !h.inside.delete(p.id) || h.inside.size) return;
    if (!h.taken && !h.alarm) return void this.houses.delete(n);
    if (h.shutUntil <= this.now()) h.shutUntil = this.now() + SHUT_FOR;
    h.alarm = false;
    this.tell(this.houseNews(n, 'out', p.id));
  }

  // ---- Red zones ----

  /** The crew is back with a full crate once the time is over. */
  zoneAt(n) {
    const z = this.zones[n];
    if (z.backAt && z.backAt <= this.now()) [z.beaten, z.taken, z.backAt] = [0, false, 0];
    return z;
  }

  /** The whole state of a zone, so a lost message does no harm. */
  zoneNews(n, act, more = {}) {
    const z = this.zoneAt(n);
    return { t: 'zone', id: 0, act, zone: n, beaten: z.beaten, taken: z.taken ? 1 : 0, wait: z.backAt ? +((z.backAt - this.now()) / 1000).toFixed(1) : 0, owner: z.owner, ...more };
  }

  // One game moves the crew, and that is the one of whoever came first.
  zone(p, m) {
    const n = m.zone;
    if (!Number.isInteger(n) || n < 0 || n >= CREWS.length) return;
    const z = this.zoneAt(n), now = this.now(), whole = (v, below) => Number.isInteger(v) && v >= 0 && v < below;
    if (m.act === 'in') {
      if (p.zone !== n) this.leaveZone(p);
      p.zone = n;
      z.near.add(p.id);
      if (z.owner) return World.to(p, this.zoneNews(n, 'state'));
      return this.give(n, p.id);
    }
    // What somebody carried goes to the one who knocked them out. That can be anywhere on the way out.
    if (m.act === 'drop') {
      const to = this.players.get(m.to);
      if (!to || to === p || p.struckBy !== to.id || now - p.struckAt > 10000 || !whole(m.cash, MOST_DROPPED + 1) || !m.cash) return;
      p.struckBy = 0; // once
      return World.to(to, { t: 'zone', id: p.id, act: 'drop', zone: n, to: to.id, cash: m.cash });
    }
    if (p.zone !== n) return;
    if (m.act === 'out') return this.leaveZone(p);
    const me = World.onFoot(p);
    if (m.act === 'take') {
      if (!me || me.flags & (DOWN | INSIDE) || z.taken || z.beaten !== (1 << z.crew) - 1) return World.to(p, this.zoneNews(n, 'state'));
      [z.taken, z.backAt] = [true, now + QUIET_FOR];
      return this.tell(this.zoneNews(n, 'take', { id: p.id }));
    }
    // The rest is about one of the crew who still stands.
    if (!whole(m.rival, z.crew)) return;
    if (z.beaten & 1 << m.rival) return World.to(p, this.zoneNews(n, 'state'));
    const number = v => typeof v === 'number' && Math.abs(v) < 1e6, kind = whole(m.kind, 4) ? m.kind : 0;
    if (![m.x, m.y, m.z, m.strength].every(number)) return;
    const on = { t: 'zone', id: p.id, act: m.act, zone: n, rival: m.rival, kind, x: m.x, y: m.y, z: m.z, strength: Math.min(1, Math.max(0, m.strength)) };
    if (m.act === 'strike') {
      const owner = this.players.get(z.owner), bullet = kind === BULLET;
      if (!owner || owner === p || !me || me.flags & (DOWN | INSIDE) || now - p.hitAt < GAP[bullet ? 'bullet' : 'fist']) return;
      if (bullet && (!(me.flags & PISTOL) || now - p.shotAt > 1000)) return;
      p.hitAt = now;
      return World.to(owner, on);
    }
    if (z.owner !== p.id) return World.to(p, this.zoneNews(n, 'state')); // it has not heard yet that somebody else does it now
    const to = z.near.has(m.to) ? this.players.get(m.to) : null;
    if (m.act === 'down') {
      [z.beaten, z.backAt] = [z.beaten | 1 << m.rival, now + QUIET_FOR];
      return this.tell(this.zoneNews(n, 'down', { rival: m.rival, to: to ? to.id : 0 }));
    }
    if (m.act === 'hit') {
      const you = to && to !== p ? World.onFoot(to) : null;
      if (you && !(you.flags & (DOWN | INSIDE))) World.to(to, { ...on, to: to.id });
    }
    else if (m.act === 'alert') { if (to && to !== p) World.to(to, { ...on, to: to.id }); }
    else if (['swing', 'shot', 'ouch'].includes(m.act)) for (const id of z.near) if (id !== p.id) World.to(this.players.get(id), on);
  }

  // Where the crew is. Only from the one who moves it, and only to who is close.
  crew(p, text) {
    const parts = p.id ? CREW.exec(text) : null, n = parts ? +parts[2] : -1;
    if (n < 0 || n >= CREWS.length || this.zones[n].owner !== p.id) return;
    this.zones[n].heardAt = this.now();
    for (const id of this.zones[n].near) if (id !== p.id) this.players.get(id).send(`z|${p.id}|${text.slice(2)}`, true);
  }

  give(n, id) {
    [this.zones[n].owner, this.zones[n].heardAt] = [id, this.now()];
    this.tell(this.zoneNews(n, 'state'));
  }

  // Somebody close to a crew is playing. When the game that moves it has stopped (a phone in a pocket), theirs does it now.
  wake(p) {
    const z = this.zones[p.zone];
    if (z && z.owner !== p.id && this.now() - z.heardAt > SILENT) this.give(p.zone, p.id);
  }

  leaveZone(p) {
    const n = p.zone, z = this.zones[n];
    p.zone = -1;
    if (!z || !z.near.delete(p.id) || z.owner !== p.id) return;
    this.give(n, z.near.size ? [...z.near][0] : 0);
  }

  // Where somebody is on foot, or null: in a car, or not known yet.
  static onFoot(p) {
    const s = p.state ? p.state.split('|') : null; // time|mode|x|y|z|yaw|pitch|roll|vx|vy|vz|flags|steer...
    return s && s[1] === '0' ? { at: s.slice(2, 5).map(Number), flags: +s[11] } : null;
  }

  // Everybody sees the punches and shots. A hit goes only to the one who is hit, and only when it can be true.
  fight(p, text) {
    if (!p.id || !FIGHT.test(text)) return;
    const parts = text.split('|'), me = World.onFoot(p), now = this.now();
    const away = (a, b) => Math.hypot(a[0] - b[0], a[1] - b[1], a[2] - b[2]);
    if (!me) return;
    if (parts[1] !== 'h') {
      if (me.flags & DOWN && parts[1] !== 'w' && parts[1] !== 'c') return;
      if (parts[1] === 's') {
        if (!(me.flags & PISTOL) || away(me.at, parts.slice(2, 5).map(Number)) > 8) return;
        p.shotAt = now;
      }
      const on = `f|${p.id}|${text.slice(2)}`;
      for (const o of this.players.values()) if (o !== p) o.send(on, true);
      return;
    }
    const target = this.players.get(+parts[2]), you = target && target !== p ? World.onFoot(target) : null, how = +parts[3] === BULLET ? 'bullet' : 'fist';
    if (!you || (me.flags ^ you.flags) & INSIDE) return; // not through the floor of a house
    if ((me.flags | you.flags) & DOWN || away(me.at, you.at) > REACH[how] || now - p.hitAt < GAP[how]) return;
    if (how === 'bullet' && (!(me.flags & PISTOL) || now - p.shotAt > 1000)) return;
    p.hitAt = now;
    [target.struckBy, target.struckAt] = [p.id, now];
    target.send(`f|${p.id}|h|${parts.slice(3).join('|')}`);
  }

  chat(p, typed) {
    const text = cleanText(typed), now = this.now();
    if (!text) return;
    p.chats = p.chats.filter(at => now - at < 6000);
    if (p.chats.length >= 5) return World.to(p, { t: 'say', text: 'Slow down a little.' });
    p.chats.push(now);
    this.tell({ t: 'chat', id: p.id, name: p.look.name, staff: p.staff, text });
  }

  // ---- Staff ----

  login(p, pin) {
    const now = this.now(), tries = (this.wrongPins.get(p.address) || []).filter(at => now - at < 60000);
    if (tries.length >= 5) return World.to(p, { t: 'login', ok: false, reason: 'Too many wrong tries. Wait a minute.' });
    if (!/^\d{4,8}$/.test(String(pin)) || !samePin(pin, this.pin)) {
      this.wrongPins.set(p.address, [...tries, now]);
      this.log(`wrong admin PIN from ${p.look.name} (${p.id})`);
      return World.to(p, { t: 'login', ok: false, reason: 'Wrong PIN' });
    }
    this.wrongPins.delete(p.address);
    p.staff = true;
    World.to(p, { t: 'login', ok: true });
    this.tell({ t: 'staff', id: p.id }, p);
    this.log(`${p.look.name} (${p.id}) is staff now`);
  }

  admin(p, m) {
    const answer = (ok, reason) => World.to(p, { t: 'admin', ok, action: String(m.action).slice(0, 16), reason });
    if (!p.staff) return answer(false, 'Staff only');
    const target = this.players.get(m.target);
    switch (m.action) {
      case 'time': {
        if (typeof m.hour !== 'number' || !(m.hour >= 0 && m.hour < 24)) return answer(false, 'That is no time of day');
        const now = this.clock();
        this.setClock(m.hour, now.day + (m.hour < now.hour ? 1 : 0)); // time only goes forward
        this.tell(this.clock());
        return answer(true, 'The time changed for everybody');
      }
      case 'announce': {
        const text = cleanText(m.text, 140);
        if (!text) return answer(false, 'Nothing to say');
        this.tell({ t: 'announce', name: p.look.name, text });
        return answer(true, 'Everybody sees it');
      }
      case 'bring': {
        if (!target || target === p) return answer(false, 'That player is gone');
        const at = p.state && p.state.split('|').slice(2, 6).map(Number);
        if (!at) return answer(false, 'The server does not know where you are yet');
        World.to(target, { t: 'bring', x: at[0], y: at[1], z: at[2], yaw: at[3], name: p.look.name });
        return answer(true, `${target.look.name} is on the way`);
      }
      case 'kick': {
        if (!target) return answer(false, 'That player is gone');
        if (target === p) return answer(false, 'You cannot kick yourself');
        if (target.staff) return answer(false, 'You cannot kick staff');
        World.to(target, { t: 'kicked', reason: 'Staff removed you from the session.' });
        const name = target.look.name;
        this.leave(target);
        target.close('kicked');
        this.tell({ t: 'say', text: `${name} was removed by staff` });
        return answer(true, `${name} was kicked`);
      }
      default: return answer(false, 'Unknown command');
    }
  }
}

module.exports = { World, SHUT_FOR, QUIET_FOR, cleanName, cleanText, cleanLook, STATE, COPS, FIGHT, CREW, VERSION, MOST_PLAYERS };
