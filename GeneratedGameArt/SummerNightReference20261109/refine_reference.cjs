const fs = require('fs'), path = require('path'), crypto = require('crypto');
const root = path.resolve(__dirname, '../..');
const prefab = path.join(root, 'Assets/Resources/VNovelizerRes/VNPrefabs/Transitions/SummerNightTransition.prefab');
const png = path.join(root, 'Assets/ArtResources/UI/SummerNightTransition/ReferenceTitleClean20261109.png');
for (const p of [prefab, png, png + '.meta']) {
  for (let q = path.resolve(p); ; q = path.dirname(q)) {
    if (fs.existsSync(q) && (fs.lstatSync(q).isSymbolicLink() || fs.realpathSync.native(q).toLowerCase() !== q.toLowerCase())) throw Error('Linked path: ' + q);
    if (path.dirname(q) === q) break;
  }
}
if (fs.existsSync(png) || fs.existsSync(png + '.meta')) throw Error('Refinement already exists.');
const before = fs.readFileSync(prefab, 'utf8').replace(/\r\n/g, '\n');
const guid = crypto.randomUUID().replace(/-/g, '');
let after = before.replace('guid: 11b7a28146f14cc8904bf81bf3217433, type: 3', `guid: ${guid}, type: 3`);
if (after === before) throw Error('Expected previous title sprite reference not found.');
const changes = [
  ['5970896998885295079', 'm_AnchoredPosition', '{x: 506.000000, y: 21.000000}'],
  ['7692052707535379198', 'm_AnchoredPosition', '{x: 506.000000, y: -111.000000}'],
  ['7692052707535379198', 'm_SizeDelta', '{x: 410.000000, y: 344.000000}']
];
for (const [id, field, value] of changes) {
  const pattern = new RegExp(`(^--- !u!224 &${id}\\n[\\s\\S]*?^  ${field}: ).+$`, 'm');
  if (!pattern.test(after)) throw Error('Missing target field: ' + id + '/' + field);
  after = after.replace(pattern, '$1' + value);
}
const source = 'C:/Users/Administrator.DESKTOP-DSV4CTL/.codex/generated_images/01a1bf55-2c4b-7953-90f2-b435966043ce/exec-893fe856-c7e7-4352-822d-50be765ecc19.png';
let meta = fs.readFileSync(path.join(root, 'Assets/ArtResources/UI/SummerNightTransition/ReferenceTitle20261109.png.meta'), 'utf8');
meta = meta.replace(/^guid: [a-f0-9]+$/m, 'guid: ' + guid).replace(/    spriteID: [a-f0-9]+/, '    spriteID: ' + crypto.randomUUID().replace(/-/g, ''));
fs.copyFileSync(source, png, fs.constants.COPYFILE_EXCL);
fs.copyFileSync(source, path.join(__dirname, 'ReferenceTitleClean20261109.png'), fs.constants.COPYFILE_EXCL);
fs.writeFileSync(png + '.meta', meta, {flag:'wx'});
fs.writeFileSync(prefab, after);
const manifestPath = path.join(__dirname, 'provenance.json');
const manifest = JSON.parse(fs.readFileSync(manifestPath));
const hash = p => crypto.createHash('sha256').update(fs.readFileSync(p)).digest('hex');
manifest.assets.push({path: path.relative(root, png), guid, sha256: hash(png), generatedSource: path.basename(source)});
manifest.prefabAfterSha256 = hash(prefab);
manifest.verification = 'Final sharp title and raised wheel await final Unity render.';
fs.writeFileSync(manifestPath, JSON.stringify(manifest,null,2));
console.log('Refined title sprite, wheel and support; all existing hierarchy IDs preserved.');
