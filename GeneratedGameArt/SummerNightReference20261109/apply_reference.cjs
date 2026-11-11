// Edit only the requested prefab's visual fields, preserving its hierarchy and user settings.
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
const root = path.resolve(__dirname, '../..');
const out = __dirname;
const prefab = path.join(root, 'Assets/Resources/VNovelizerRes/VNPrefabs/Transitions/SummerNightTransition.prefab');
const art = path.join(root, 'Assets/ArtResources/UI/SummerNightTransition');
const generated = 'C:/Users/Administrator.DESKTOP-DSV4CTL/.codex/generated_images/01a1bf55-2c4b-7953-90f2-b435966043ce';
const read = p => fs.readFileSync(p, 'utf8').replace(/\r\n/g, '\n');
const hash = p => crypto.createHash('sha256').update(fs.readFileSync(p)).digest('hex');
function safe(p) {
  p = path.resolve(p);
  if (!p.toLowerCase().startsWith((root + path.sep).toLowerCase())) throw Error('Outside project: ' + p);
  for (let q = p; ; q = path.dirname(q)) {
    if (fs.existsSync(q) && (fs.lstatSync(q).isSymbolicLink() || fs.realpathSync.native(q).toLowerCase() !== q.toLowerCase())) throw Error('Linked path: ' + q);
    if (path.dirname(q) === q) break;
  }
}
function once(text, pattern, replacement) {
  const matches = [...text.matchAll(pattern)];
  if (matches.length !== 1) throw Error(`Expected 1 match, found ${matches.length}: ${pattern}`);
  return text.replace(pattern, replacement);
}
safe(prefab); safe(prefab + '.meta');
if (fs.existsSync(path.join(out, 'before.prefab.txt'))) throw Error('Already applied; backup exists.');
const assets = [
  ['ReferenceLake20261109', 'exec-3ffacf29-c623-4bdc-9ec5-4b2d5f8f6536.png'],
  ['ReferenceTitle20261109', 'exec-7bb1c32c-4384-4f09-b339-8446e4cba614.png']
];
for (const [name, filename] of assets) {
  for (const target of [path.join(art, name + '.png'), path.join(art, name + '.png.meta'), path.join(out, name + '.png')]) {
    safe(target); if (fs.existsSync(target)) throw Error('Existing new asset: ' + target);
  }
  if (!fs.existsSync(path.join(generated, filename))) throw Error('Missing image: ' + filename);
}
const before = read(prefab);
const prefabHash = hash(prefab);
const metaHash = hash(prefab + '.meta');
const template = read(path.join(art, 'WheelRotor.png.meta'));
fs.writeFileSync(path.join(out, 'before.prefab.txt'), before);
const guids = {};
const manifest = {route: 'built-in image_gen', reference: 'user attached codex-clipboard-57f2cc22-5a97-4ea1-bf23-a7be15bc27ea.png', assets: []};
for (const [name, filename] of assets) {
  const target = path.join(art, name + '.png');
  fs.copyFileSync(path.join(generated, filename), target, fs.constants.COPYFILE_EXCL);
  fs.copyFileSync(target, path.join(out, name + '.png'), fs.constants.COPYFILE_EXCL);
  const guid = crypto.randomUUID().replace(/-/g, ''); guids[name] = guid;
  let meta = once(template, /^guid: [a-f0-9]+$/gm, 'guid: ' + guid);
  meta = once(meta, /^    spriteID: [a-f0-9]+$/gm, '    spriteID: ' + crypto.randomUUID().replace(/-/g, ''));
  meta = meta.replace('spriteMeshType: 1', 'spriteMeshType: 0');
  fs.writeFileSync(target + '.meta', meta, {flag: 'wx'});
  manifest.assets.push({path: path.relative(root, target), guid, sha256: hash(target), generatedSource: filename});
}
const starts = [...before.matchAll(/^--- !u!(\d+) &(\d+)\n/gm)];
const blocks = new Map(starts.map((m, i) => [m[2], {kind: +m[1], text: before.slice(m.index, starts[i + 1]?.index ?? before.length)}]));
const names = {};
for (const [id, b] of blocks) if (b.kind === 1) names[b.text.match(/^  m_Name: (.+)$/m)[1]] = id;
function component(name, kind, contains) {
  const matches = [...blocks].filter(([id, b]) => b.kind === kind && b.text.includes(`  m_GameObject: {fileID: ${names[name]}}\n`) && (!contains || b.text.includes(contains)));
  if (matches.length !== 1) throw Error('Ambiguous component: ' + name + '/' + kind);
  return matches[0][0];
}
function edit(id, pattern, replacement) { const b = blocks.get(id); b.text = once(b.text, pattern, replacement); }
function rect(name, x, y, w, h) {
  const id = component(name, 224);
  edit(id, /^  m_AnchoredPosition: .+$/gm, `  m_AnchoredPosition: {x: ${x.toFixed(6)}, y: ${y.toFixed(6)}}`);
  edit(id, /^  m_SizeDelta: .+$/gm, `  m_SizeDelta: {x: ${w.toFixed(6)}, y: ${h.toFixed(6)}}`);
}
function color(name, r, g, b, a) { edit(component(name, 114, '  m_Sprite:'), /^  m_Color: .+$/gm, `  m_Color: {r: ${r}, g: ${g}, b: ${b}, a: ${a}}`); }
rect('Horizon', 0, 0, 1920, 1080);
edit(component('Horizon', 114, '  m_Sprite:'), /^  m_Sprite: .+$/gm, `  m_Sprite: {fileID: 21300000, guid: ${guids.ReferenceLake20261109}, type: 3}`);
rect('Title', -145, 102, 840, 438);
edit(component('Title', 114, '  m_Sprite:'), /^  m_Sprite: .+$/gm, `  m_Sprite: {fileID: 21300000, guid: ${guids.ReferenceTitle20261109}, type: 3}`);
color('Title', 1, 1, 1, 1);
for (const name of ['Sunset', 'Cloud']) edit(component(name, 114, '  m_Sprite:'), /^  m_Enabled: 1$/gm, '  m_Enabled: 0');
rect('Glow', -585, -230, 700, 520); color('Glow', 1, .72, .42, .12);
rect('WheelRotor', 506, -7, 550, 550); rect('WheelSupport', 506, -127, 370, 310);
color('WheelRotor', 1, .86, .67, 1); color('WheelSupport', 1, .86, .67, 1);
for (let i = 0; i < 12; i++) {
  rect(`Cabin${String(i).padStart(2, '0')}`, Math.cos(i * Math.PI * 2 / 12) * 230.645161, Math.sin(i * Math.PI * 2 / 12) * 230.645161, 44.354839, 57.661290);
  color(`Cabin${String(i).padStart(2, '0')}`, 1, .86, .67, 1);
}
for (let i = 0; i < 18; i++) edit(component(`Particle${String(i).padStart(2, '0')}`, 224), /^  m_SizeDelta: .+$/gm, `  m_SizeDelta: {x: ${4 + i % 3}, y: ${4 + i % 3}}`);
const children = ['Horizon', 'Glow', 'Sunset', 'Cloud', 'WheelSupport', 'WheelRotor', 'Particles', 'Title'];
edit(component('SummerNightTransition', 224), /  m_Children:\n(?:  - \{fileID: \d+\}\n)+/gm,
  '  m_Children:\n' + children.map(name => `  - {fileID: ${component(name, 224)}}\n`).join(''));
const after = before.slice(0, starts[0].index) + [...blocks.values()].map(b => b.text).join('');
if ([...after.matchAll(/^--- !u!\d+ &(\d+)/gm)].map(m => m[1]).join() !== starts.map(m => m[2]).join()) throw Error('Hierarchy ID changed');
for (const field of ['fadeDuration', 'holdDuration', 'defaultSoundName', 'degreesPerSecond']) {
  const regex = new RegExp(`^  ${field}:.*$`, 'm');
  if (before.match(regex)[0] !== after.match(regex)[0]) throw Error('User setting changed: ' + field);
}
if (hash(prefab) !== prefabHash || hash(prefab + '.meta') !== metaHash) throw Error('Concurrent change; refuse to write.');
fs.writeFileSync(prefab, after);
manifest.prefab = path.relative(root, prefab);
manifest.prefabBeforeSha256 = prefabHash; manifest.prefabAfterSha256 = hash(prefab);
manifest.prefabMetaSha256 = metaHash;
manifest.verification = 'Same object/component IDs; all animation references and timing/audio settings preserved. Unity rendering pending.';
fs.writeFileSync(path.join(out, 'provenance.json'), JSON.stringify(manifest, null, 2));
console.log(JSON.stringify(manifest, null, 2));
