// node fbx-materials.js file.fbx ... : which picture each material uses, and which mesh uses which material.
const { read, value, kid, clean } = require('./fbx');
for (const f of process.argv.slice(2)) {
  const d = read(f), by = new Map(), objs = d.top.find(k => k.name === 'Objects').kids;
  for (const o of objs) by.set(value(o.props[0]), o);
  const nm = o => clean(value(o.props[1])), out = {}, mesh = {};
  for (const c of d.top.find(k => k.name === 'Connections').kids) {
    const a = by.get(value(c.props[1])), b = by.get(value(c.props[2]));
    if (!a || !b) continue;
    if (a.name === 'Texture' && b.name === 'Material') (out[nm(b)] ||= []).push(value(c.props[3]).replace('Color', '') + '=' + clean(value(kid(a, 'RelativeFilename').props[0])).split(/[\\/]/).pop());
    if (a.name === 'Material' && b.name === 'Model') (mesh[nm(b)] ||= []).push(nm(a));
  }
  console.log('\n' + f.split('/').pop()); for (const m in out) console.log('  ', m, out[m].filter(x => !/Spec|Gloss|Shin/i.test(x)).join(' ')); console.log('  ', JSON.stringify(mesh));
}
