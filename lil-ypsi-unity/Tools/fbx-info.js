// node fbx-info.js file.fbx ... : says what is inside.
const { read, value, kid, clean } = require('./fbx');
for (const f of process.argv.slice(2)) {
  const d = read(f), objs = d.top.find(k => k.name === 'Objects').kids;
  console.log('\n== ' + f.split(/[\\/]/).pop(), 'v' + d.version);
  const bones = [];
  for (const o of objs) {
    const name = clean(value(o.props[1])), kind = value(o.props[2]);
    if (o.name === 'Geometry' && kind === 'Mesh') console.log('  mesh', name, kid(o, 'Vertices').props[0].raw.readUInt32LE(1) / 3, 'points');
    if (o.name === 'Geometry' && kind === 'Shape') bones.shape = (bones.shape || 0) + 1;
    if (o.name === 'Model') kind === 'LimbNode' ? bones.push(name) : console.log('  model', kind, name);
    if (o.name === 'Material') console.log('  material', name);
    if (o.name === 'Video') { const c = kid(o, 'Content'), s = c && c.props.length ? value(c.props[0]).length : 0; console.log('  picture', clean(value((kid(o, 'RelativeFilename') || kid(o, 'Filename')).props[0])).split(/[\\/]/).pop(), (s / 1e6).toFixed(1) + ' MB'); }
    if (o.name === 'AnimationStack') console.log('  clip', name);
  }
  console.log('  bones', bones.length, bones[0], 'shapes', bones.shape || 0);
}
