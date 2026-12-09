// Run with Node.js to regenerate the deterministic, periodic PU textures.
const fs = require('node:fs');
const path = require('node:path');
const zlib = require('node:zlib');
const crypto = require('node:crypto');
const dir = __dirname;
const size = 1024, cells = 80;
const wrap = (n, m) => (n % m + m) % m;
function hash(x, y, seed = 0) {
  let h = Math.imul(x ^ 0x9e3779b9, 374761393) ^ Math.imul(y + seed, 668265263);
  h = Math.imul(h ^ (h >>> 13), 1274126177);
  return ((h ^ (h >>> 16)) >>> 0) / 4294967296;
}
function crc32(buf) {
  let c = 0xffffffff;
  for (const b of buf) {
    c ^= b;
    for (let i = 0; i < 8; i++) c = (c >>> 1) ^ ((c & 1) ? 0xedb88320 : 0);
  }
  return (c ^ 0xffffffff) >>> 0;
}
function png(name, rgb) {
  const chunk = (type, data) => {
    const body = Buffer.concat([Buffer.from(type), data]);
    const n = Buffer.alloc(4), crc = Buffer.alloc(4);
    n.writeUInt32BE(data.length); crc.writeUInt32BE(crc32(body));
    return Buffer.concat([n, body, crc]);
  };
  const header = Buffer.alloc(13);
  header.writeUInt32BE(size); header.writeUInt32BE(size, 4);
  header[8] = 8; header[9] = 2;
  const rows = Buffer.alloc(size * (size * 3 + 1));
  for (let y = 0; y < size; y++) rgb.copy(rows, y * (size * 3 + 1) + 1, y * size * 3, (y + 1) * size * 3);
  fs.writeFileSync(path.join(dir, name), Buffer.concat([
    Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', header),
    chunk('IDAT', zlib.deflateSync(rows)), chunk('IEND', Buffer.alloc(0))
  ]));
}
const height = new Float32Array(size * size);
const albedo = Buffer.alloc(size * size * 3);
for (let y = 0; y < size; y++) for (let x = 0; x < size; x++) {
  const angleX = x * 2 * Math.PI / size, angleY = y * 2 * Math.PI / size;
  const u = x * cells / size + 0.13 * Math.sin(angleY * 139 + Math.sin(angleX * 73));
  const v = y * cells / size + 0.13 * Math.sin(angleX * 131 + Math.sin(angleY * 79));
  const cx = Math.floor(u), cy = Math.floor(v);
  let first = Infinity, second = Infinity, grain = 0;
  for (let dy = -2; dy <= 2; dy++) for (let dx = -2; dx <= 2; dx++) {
    const gx = cx + dx, gy = cy + dy, wx = wrap(gx, cells), wy = wrap(gy, cells);
    const px = gx + 0.15 + 0.7 * hash(wx, wy, 13);
    const py = gy + 0.15 + 0.7 * hash(wx, wy, 41);
    const d = Math.hypot(u - px, v - py);
    if (d < first) { second = first; first = d; grain = hash(wx, wy, 97); }
    else if (d < second) second = d;
  }
  const edge = Math.min(1, (second - first) / 0.14);
  const rounded = edge * edge * (3 - 2 * edge);
  const micro = hash(x, y, 123);
  const i = y * size + x;
  height[i] = rounded * (0.55 + 0.3 * grain) + 0.16 * micro;
  const shade = 0.78 + 0.30 * grain + 0.16 * micro - 0.13 * (1 - rounded);
  [166, 58, 43].forEach((c, k) => albedo[i * 3 + k] = Math.min(255, Math.round(c * shade)));
}
const normal = Buffer.alloc(size * size * 3);
const h = (x, y) => height[wrap(y, size) * size + wrap(x, size)];
for (let y = 0; y < size; y++) for (let x = 0; x < size; x++) {
  // Image rows point down; tangent-space +Y points up (Unity/OpenGL convention).
  const nx = -(h(x + 1, y) - h(x - 1, y)) * 1.7;
  const ny = (h(x, y + 1) - h(x, y - 1)) * 1.7;
  const length = Math.hypot(nx, ny, 1), i = (y * size + x) * 3;
  [nx, ny, 1].forEach((c, k) => normal[i + k] = Math.round((c / length * 0.5 + 0.5) * 255));
}
png('PUTrack_BrickRed_BaseColor.png', albedo);
png('PUTrack_Normal.png', normal);
// Retain GUIDs when regenerating so existing scene references stay valid.
function meta(name, body) {
  const target = path.join(dir, name + '.meta');
  const old = fs.existsSync(target) ? fs.readFileSync(target, 'utf8').match(/guid: ([a-f0-9]+)/)?.[1] : null;
  const guid = old || crypto.randomBytes(16).toString('hex');
  fs.writeFileSync(target, `fileFormatVersion: 2\nguid: ${guid}\n${body}`);
  return guid;
}
const textureTemplate = fs.readFileSync(path.join(dir, '../Metal023_4K-JPG/Metal023_4K_NormalGL.jpg.meta'), 'utf8').split('TextureImporter:')[1];
function textureMeta(name, isNormal) {
  let body = textureTemplate.replace('maxTextureSize: 2048', 'maxTextureSize: 1024').replace('aniso: 1', 'aniso: 8');
  if (isNormal) body = body.replace('sRGBTexture: 1', 'sRGBTexture: 0').replace('textureType: 0', 'textureType: 1');
  return meta(name, 'TextureImporter:' + body);
}
const baseGuid = textureMeta('PUTrack_BrickRed_BaseColor.png', false);
const normalGuid = textureMeta('PUTrack_Normal.png', true);
const template = fs.readFileSync(path.join(dir, '../../Prefabs/PokeButtonMaterials/PokeButton_Base.mat'), 'utf8');
function material(name, whiteLine) {
  let text = template.replace('m_Name: PokeButton_Base', `m_Name: ${name}`)
    .replace('m_Cull: 0', 'm_Cull: 2').replace('_Cull: 0', '_Cull: 2')
    .replace('m_DoubleSidedGI: 1', 'm_DoubleSidedGI: 0')
    .replace('_Smoothness: 0.35', '_Smoothness: 0.2');
  if (!whiteLine) {
    text = text.replace('m_ValidKeywords: []', 'm_ValidKeywords:\n  - _NORMALMAP');
    for (const [slot, guid] of [['_BaseMap', baseGuid], ['_MainTex', baseGuid], ['_BumpMap', normalGuid]]) {
      text = text.replace(new RegExp(`(- ${slot}:\\s+m_Texture:) \\{fileID: 0\\}(\\s+m_Scale:) \\{x: 1, y: 1\\}`),
        `$1 {fileID: 2800000, guid: ${guid}, type: 3}$2 {x: 8, y: 8}`);
    }
  }
  const c = whiteLine ? 0.94 : 1;
  text = text.replace(/- _BaseColor: \{[^}]+\}/, `- _BaseColor: {r: ${c}, g: ${c}, b: ${c}, a: 1}`)
    .replace(/- _Color: \{[^}]+\}/, `- _Color: {r: ${c}, g: ${c}, b: ${c}, a: 1}`);
  fs.writeFileSync(path.join(dir, name + '.mat'), text);
  meta(name + '.mat', 'NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n');
}
material('M_PUTrack_BrickRed', false);
material('M_PUTrack_WhiteLine', true);
console.log('Generated two 1024px periodic textures and two URP Lit materials.');
