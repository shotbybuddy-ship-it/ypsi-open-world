// node fbx-slim.js in.fbx out.fbx [picture folder]
//   With a folder: saves the pictures that are inside the file there, 1024 dots at most, and takes them out of the FBX.
//   Without one: keeps only bones and animation (for a clip that came "with skin").
'use strict';
const fs = require('fs'), path = require('path');
const { read, write, value, kid, clean } = require('./fbx'), { decode, shrink, encode } = require('./png');
const MOST = 1024, WANTED = /diffuse|normal|opacity|emissive/i; // shine is set by hand, matte

const [from, to, folder] = process.argv.slice(2), doc = read(from), objects = doc.top.find(k => k.name === 'Objects');
const said = [];
if (folder) {
  fs.mkdirSync(folder, { recursive: true });
  for (const v of objects.kids.filter(k => k.name === 'Video')) {
    const c = kid(v, 'Content');
    if (!c || !c.props.length) continue;
    const data = value(c.props[0]), name = clean(value(kid(v, 'RelativeFilename').props[0])).split(/[\\/]/).pop();
    v.kids = v.kids.filter(k => k !== c);
    if (!data.length || !WANTED.test(name)) continue;
    const big = decode(data), small = shrink(big, MOST), out = encode(small);
    fs.writeFileSync(path.join(folder, name), out);
    said.push(`${name} ${big.w}>${small.w} ${(out.length / 1e6).toFixed(1)}MB`);
  }
} else {
  const drop = new Set(), isSkin = k => ['Geometry', 'Material', 'Texture', 'Video', 'Deformer'].includes(k.name) || k.name === 'Model' && value(k.props[2]) === 'Mesh';
  for (const k of objects.kids) if (isSkin(k)) drop.add(value(k.props[0]));
  objects.kids = objects.kids.filter(k => !drop.has(value(k.props[0])));
  for (const pose of objects.kids.filter(k => k.name === 'Pose')) pose.kids = pose.kids.filter(k => k.name !== 'PoseNode' || !drop.has(value(kid(k, 'Node').props[0])));
  const links = doc.top.find(k => k.name === 'Connections');
  links.kids = links.kids.filter(k => !drop.has(value(k.props[1])) && !drop.has(value(k.props[2])));
  said.push(`${drop.size} parts of the body taken out`);
}
write(doc, to);
read(to); // must still be readable
console.log(`${path.basename(from)}: ${(fs.statSync(from).size / 1e6).toFixed(1)} > ${(fs.statSync(to).size / 1e6).toFixed(1)} MB; ${said.join(', ')}`);
