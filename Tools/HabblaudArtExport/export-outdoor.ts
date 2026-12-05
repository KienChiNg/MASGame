// Xuất cảnh ngoài trời (cỏ, cây, đường, đèn, xe...) và icon giao diện của Habblaud (MIT) cho Unity.
// Bố cục viết lại cho văn phòng 40×27 ô của MASGame, theo cùng nguyên tắc với client/src/world/layout/exterior.ts.
// Chạy:  npx -y esbuild@0.24.2 export-outdoor.ts --bundle --platform=node --format=esm --outfile=out.mjs --alias:@hab=<HAB>/client/src
//        node out.mjs <OUT>          rồi chép <OUT>/* vào Assets/Art/Habblaud/Resources/
import { writeFileSync, mkdirSync } from 'node:fs';
import { join } from 'node:path';
import { deflateSync } from 'node:zlib';

// ---------------------------------------------------------------- canvas tối thiểu (props.ts vẽ bằng canvas 2D)
type C4 = [number, number, number, number];
function parseCss(c: string): C4 {
  if (c[0] === '#') { const n = parseInt(c.slice(1), 16); return [(n >> 16) & 255, (n >> 8) & 255, n & 255, 255]; }
  const m = /rgba?\(([^)]+)\)/.exec(c)!; const p = m[1].split(',').map(Number);
  return [p[0], p[1], p[2], p.length > 3 ? Math.round(p[3] * 255) : 255];
}
class Ctx {
  fillStyle = '#000000'; imageSmoothingEnabled = false;
  constructor(readonly cv: Cv) {}
  fillRect(x: number, y: number, w: number, h: number): void {
    const [r, g, b, a] = parseCss(this.fillStyle); const d = this.cv.data;
    for (let yy = Math.round(y); yy < Math.round(y + h); yy++) for (let xx = Math.round(x); xx < Math.round(x + w); xx++) {
      if (xx < 0 || yy < 0 || xx >= this.cv.width || yy >= this.cv.height) continue;
      const i = (yy * this.cv.width + xx) * 4, sa = a / 255, da = d[i + 3] / 255, oa = sa + da * (1 - sa);
      if (oa <= 0) continue;
      [r, g, b].forEach((v, k) => { d[i + k] = Math.round((v * sa + d[i + k] * da * (1 - sa)) / oa); });
      d[i + 3] = Math.round(oa * 255);
    }
  }
  getImageData(): { data: Uint8ClampedArray } { return { data: new Uint8ClampedArray(this.cv.data) }; }
  putImageData(d: { data: Uint8ClampedArray }): void { this.cv.data.set(d.data); }
  translate(): void {} scale(): void {}
}
class Cv {
  private w = 0; private h = 0; data = new Uint8ClampedArray(0);
  get width() { return this.w; } set width(v: number) { this.w = v; this.alloc(); }
  get height() { return this.h; } set height(v: number) { this.h = v; this.alloc(); }
  private alloc() { this.data = new Uint8ClampedArray(this.w * this.h * 4); }
  getContext() { return new Ctx(this); }
}
(globalThis as unknown as { document: unknown }).document = { createElement: () => new Cv() };

import { TILE, type FloorKind } from '@hab/art/api';
import { floorChunk, CHUNK_TILES } from '@hab/art/surfaces/floor';
import { propSprite, carSprite } from '@hab/world/render/props';
import { ICONS } from '@hab/ui/icons';
import { renderRug } from '@hab/art/surfaces/rug';

const OUT = process.argv[2];
if (!OUT) throw new Error('usage: node out.mjs <outDir>');

// ---------------------------------------------------------------- PNG
const CRC = (() => { const t = new Uint32Array(256); for (let n = 0; n < 256; n++) { let c = n; for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1; t[n] = c >>> 0; } return t; })();
const crc32 = (b: Uint8Array) => { let c = 0xffffffff; for (const v of b) c = CRC[(c ^ v) & 0xff] ^ (c >>> 8); return (c ^ 0xffffffff) >>> 0; };
function chunk(type: string, data: Uint8Array): Buffer {
  const len = Buffer.alloc(4); len.writeUInt32BE(data.length);
  const td = Buffer.concat([Buffer.from(type, 'ascii'), Buffer.from(data)]);
  const crc = Buffer.alloc(4); crc.writeUInt32BE(crc32(td));
  return Buffer.concat([len, td, crc]);
}
interface Img { width: number; height: number; data: Uint8ClampedArray | Uint8Array }
function save(rel: string, b: Img): void {
  const ihdr = Buffer.alloc(13); ihdr.writeUInt32BE(b.width, 0); ihdr.writeUInt32BE(b.height, 4); ihdr[8] = 8; ihdr[9] = 6;
  const raw = Buffer.alloc((b.width * 4 + 1) * b.height);
  for (let y = 0; y < b.height; y++) Buffer.from(b.data.buffer, b.data.byteOffset + y * b.width * 4, b.width * 4).copy(raw, y * (b.width * 4 + 1) + 1);
  const p = join(OUT, rel); mkdirSync(join(p, '..'), { recursive: true });
  writeFileSync(p, Buffer.concat([Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]), chunk('IHDR', ihdr), chunk('IDAT', deflateSync(raw, { level: 9 })), chunk('IEND', new Uint8Array(0))]));
}
function rng32(a: number) { return () => { a |= 0; a = (a + 0x6d2b79f5) | 0; let t = Math.imul(a ^ (a >>> 15), 1 | a); t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t; return ((t ^ (t >>> 14)) >>> 0) / 4294967296; }; }

// ---------------------------------------------------------------- bố cục (ô; gốc = góc trên-trái văn phòng, y hướng xuống)
const W = 40, H = 27;                       // OfficeLayout.Width / Height
const B = { x: -26, y: -18, w: W + 52, h: H + 40 };
const CORR_Y = 12, CORR_H = 3;              // hành lang; cửa kính ở hai đầu tây và đông
const DOOR_X = W + 3, DOOR_W = 2;           // đường dạo phía đông: khách đi từ phố lên đây rồi rẽ vào hành lang
const south = H;
const WALK = south + 3, STREET = south + 5, WALK2 = STREET + 5;

const ground = new Cv(); ground.width = B.w * TILE; ground.height = B.h * TILE;
const gctx = ground.getContext();
const chunks = new Map<string, { w: number; data: Uint8ClampedArray | Uint8Array }>();
/** Lát sàn theo px thế giới; hoa văn bám lưới thế giới nên các mảng cùng loại nối liền nhau. */
function floor(kind: FloorKind, x: number, y: number, w: number, h: number, seed: number): void {
  for (let py = Math.max(y, B.y * TILE); py < Math.min(y + h, (B.y + B.h) * TILE); py++) for (let px = Math.max(x, B.x * TILE); px < Math.min(x + w, (B.x + B.w) * TILE); px++) {
    const S = CHUNK_TILES * TILE, cx = Math.floor(px / S), cy = Math.floor(py / S), key = `${kind}:${seed}:${cx}:${cy}`;
    let c = chunks.get(key);
    if (!c) { const b = floorChunk(kind, cx, cy, { seed }); c = { w: b.w, data: b.data }; chunks.set(key, c); }
    const si = ((py - cy * S) * c.w + (px - cx * S)) * 4, di = ((py - B.y * TILE) * ground.width + (px - B.x * TILE)) * 4;
    for (let k = 0; k < 4; k++) ground.data[di + k] = c.data[si + k];
  }
}
const T = (n: number) => Math.round(n * TILE);
const rect = (x: number, y: number, w: number, h: number, c: string) => { gctx.fillStyle = c; gctx.fillRect(x - B.x * TILE, y - B.y * TILE, w, h); };

floor('grass', T(B.x), T(B.y), T(B.w), T(B.h), 11);
floor('sidewalk', T(B.x), T(WALK), T(B.w), T(2), 12);
floor('street', T(B.x), T(STREET), T(B.w), T(5), 13);
floor('sidewalk', T(B.x), T(WALK2), T(B.w), T(2), 14);
// lề đường và vạch giữa
rect(T(B.x), T(STREET) - 2, T(B.w), 2, '#9a948a'); rect(T(B.x), T(WALK2), T(B.w), 2, '#9a948a');
for (let x = T(B.x) + 4; x < T(B.x + B.w); x += 24) rect(x, T(STREET) + T(2.5) - 1, 12, 2, 'rgba(255,236,170,0.75)');
// vạch qua đường trước cửa
for (let y = T(STREET) + 6; y < T(WALK2) - 6; y += 12) rect(T(DOOR_X), y, T(DOOR_W), 6, 'rgba(240,240,236,0.85)');
floor('sidewalk', T(DOOR_X), T(WALK2 + 2), T(DOOR_W), T(8), 15);
// đường dạo quanh nhà phía tây, nối vỉa hè với hai sân ngồi
floor('sidewalk', T(-5), T(2), T(2), T(WALK - 2), 16);
const patio = (x: number, y: number, w: number, h: number, s: number) => {
  floor('sidewalk', T(x), T(y), T(w), T(h), s);
  floor('wood', T(x) + 4, T(y) + 4, T(w) - 8, T(h) - 8, s + 1);
};
patio(-13, 4, 8, 6, 21); patio(-13, 16, 8, 6, 23);
// sân phía đông
floor('sidewalk', T(W + 3), T(CORR_Y), T(2), T(WALK - CORR_Y), 18); patio(W + 5, 10, 8, 6, 25);
// sân trước hai cửa hành lang và thảm chùi chân
floor('sidewalk', T(-3), T(CORR_Y - 0.5), T(3), T(CORR_H + 1), 15); floor('sidewalk', T(W), T(CORR_Y - 0.5), T(3), T(CORR_H + 1), 17);
for (const mx of [-1.75, W + 0.25]) {
  const my = T(CORR_Y + 0.4), mh = T(CORR_H - 0.8);
  rect(T(mx), my, T(1.5), mh, '#3f4652'); rect(T(mx) + 2, my + 2, T(1.5) - 4, mh - 4, '#596170');
  for (let y = my + 4; y < my + mh - 4; y += 3) rect(T(mx) + 3, y, T(1.5) - 6, 1, '#4b525f');
}
// bóng đổ sát chân nhà
rect(0, T(south), T(W), 3, 'rgba(28,36,52,0.22)'); rect(T(W), 6, 4, T(H) - 4, 'rgba(28,36,52,0.18)');
for (let i = 0; i < ground.data.length; i += 4) {
  const l = 0.3 * ground.data[i] + 0.59 * ground.data[i + 1] + 0.11 * ground.data[i + 2];
  for (let q = 0; q < 3; q++) ground.data[i + q] = Math.round(ground.data[i + q] + (l - ground.data[i + q]) * 0.16);
}
save('Outdoor/ground.png', ground);

// ---------------------------------------------------------------- vật thể
interface P { s: string; x: number; y: number }
const props: P[] = [], used = new Map<string, { name: string; ax: number; ay: number; w: number; h: number }>();
const r = rng32(0xc0de + W);
const inRect = (x: number, y: number, a: number, b: number, w: number, h: number) => x >= a && x < a + w && y >= b && y < b + h;
/** Không trồng cây lên đường dạo, sân và lối đi. */
const blocked = (x: number, y: number) => inRect(x, y, -14, 3, 10, 21) || inRect(x, y, W - 1, 9, 16, 9) || inRect(x, y, -4, CORR_Y - 2, 5, 7) || inRect(x, y, W + 2, 11, 4, WALK - 10) || inRect(x, y, -6, 1, 4, WALK) || inRect(x, y, DOOR_X - 1, 8, DOOR_W + 2, 60);
function put(kind: string, x: number, y: number, seed: number, force = false): void {
  if (!force && blocked(x / TILE, y / TILE)) return;
  const single = kind === 'lamp' || kind === 'bench';
  const name = single ? kind : `${kind}_${seed % 7}`;
  if (!used.has(name)) {
    const s = propSprite({ kind, x: 0, y: 0, seed } as never) as unknown as { canvas: Cv; ax: number; ay: number };
    save(`Outdoor/${name}.png`, s.canvas);
    used.set(name, { name, ax: s.ax, ay: s.ay, w: s.canvas.width, h: s.canvas.height });
  }
  props.push({ s: name, x: Math.round(x), y: Math.round(y) });
}
const sd = () => Math.floor(r() * 1e9);
const tree = () => (r() < 0.28 ? 'pine' : 'tree');
// rừng phía bắc: các hàng thưa dần
for (let x = B.x + 1; x < B.x + B.w - 1; x += 4 + Math.floor(r() * 3)) { put(tree(), T(x) + r() * 8, T(-2.5) - r() * 16, sd()); if (r() < 0.6) put('bush', T(x + 2), T(-1) - 2, sd()); }
for (const [row, gap] of [[-6, 5], [-10, 6], [-14, 8]] as const) for (let x = B.x + 2; x < B.x + B.w - 1; x += gap + Math.floor(r() * 4)) put(tree(), T(x) + r() * 8, T(row) - r() * 12, sd());
// hai bên đông, tây
for (const side of [-1, 1]) for (const band of [0, 7, 13]) for (let y = 1; y < H + 2; y += 3 + Math.floor(r() * 3)) {
  const bx = side < 0 ? -9 - band : W + 4 + band;
  put(tree(), T(bx + Math.floor(r() * 5)), T(y + 1), sd());
  if (band === 0 && r() < 0.5) put('bush', T(side < 0 ? -1.5 : W + 1.5), T(y + 2), sd());
}
// hàng rào và bồn hoa dọc mặt nam, chừa cửa
for (let x = 0; x < W; x += 2) { put((x / 2) % 3 === 1 ? 'flowers' : 'hedge', T(x) + TILE, T(south + 1) + 10, x * 7 + 3, true); }
// bồn hoa hai bên sân cửa
for (const y of [CORR_Y - 1.1, CORR_Y + CORR_H + 1.4]) { put('flowers', T(-1.2), T(y), 2, true); put('flowers', T(W + 1.4), T(y), 5, true); }
// đèn đường hai bên phố, đèn lối đi
for (let x = B.x + 4; x < B.x + B.w; x += 10) if (Math.abs(x - DOOR_X - 1.5) > 2.5) put('lamp', T(x), T(WALK + 1) + 6, 0, true);
for (let x = B.x + 9; x < B.x + B.w; x += 10) put('lamp', T(x), T(WALK2 + 1) + 8, 0, true);
for (const x of [-2.6, W + 2.6]) put('lamp', T(x), T(CORR_Y + CORR_H + 1.2), 0, true);
put('lamp', T(DOOR_X + DOOR_W + 0.5), T(WALK - 1.5), 0, true);
for (const y of [2.5, 13, 24]) put('lamp', T(-5.6), T(y), 0, true);
put('lamp', T(W + 5.4), T(9.6), 0, true); put('lamp', T(W + 5.4), T(20), 0, true); put('lamp', T(W + 13.4), T(17), 0, true);
// sân ngồi
for (const [x, y] of [[-13, 4], [-13, 16], [W + 5, 10]] as const) {
  put('parasol', T(x + 2.2), T(y + 3.6), x + 40, true); put('parasol', T(x + 5.8), T(y + 3.6), x + 41, true);
  put('bush', T(x + 0.6), T(y + 0.8), sd(), true); put('bush', T(x + 7.4), T(y + 0.8), sd(), true);
  for (const dx of [1.6, 4, 6.4]) put('flowers', T(x + dx), T(y + 6.9), x + dx * 5 | 0, true);
}
put('bench', T(-2), T(6), 1, true); put('bench', T(-2), T(20), 1, true); put('bench', T(W + 1.6), T(18), 1, true); put('bench', T(W + 1.6), T(8), 1, true);
for (let x = B.x + 8; x < B.x + B.w - 4; x += 20) put('bench', T(x), T(WALK) + 12, 1, true);
put('rock', T(W + 3), T(5), 3, true); put('rock', T(-8), T(13), 4, true); put('rock', T(-16), T(24), 5, true);
// công viên bên kia đường
for (const row of [14, 18, 21]) for (let x = B.x + 3; x < B.x + B.w - 2; x += 6 + Math.floor(r() * 5)) { put(tree(), T(x) + r() * 10, T(south + row) + r() * 10, sd()); if (r() < 0.35) put('bush', T(x + 3), T(south + row + 1), sd()); }

// ---------------------------------------------------------------- xe (quay phải; Unity lật khi chạy sang trái)
for (let v = 0; v < 6; v++) { const s = carSprite(v, false) as unknown as { canvas: Cv; ax: number; ay: number }; save(`Outdoor/car_${v}.png`, s.canvas); used.set(`car_${v}`, { name: `car_${v}`, ax: s.ax, ay: s.ay, w: s.canvas.width, h: s.canvas.height }); }

// ---------------------------------------------------------------- bảng hiệu trước cửa (hình của MASGame: khung như totem, chữ VP)
{
  const c = new Cv(); c.width = 14; c.height = 34; const k = c.getContext();
  const f = (x: number, y: number, w: number, h: number, col: string) => { k.fillStyle = col; k.fillRect(x, y, w, h); };
  f(1, 31, 12, 3, 'rgba(28,36,52,0.25)'); f(2, 2, 10, 30, '#141b30'); f(3, 3, 8, 28, '#1c2541'); f(3, 3, 1, 28, '#2a355a'); f(3, 5, 8, 2, '#f2a33a');
  for (const [x, y] of [[4, 11], [4, 12], [4, 13], [5, 14], [5, 15], [6, 16], [7, 15], [7, 14], [8, 13], [8, 12], [8, 11]]) f(x, y, 1, 1, '#f5f1e6');
  f(5, 19, 1, 7, '#f2a33a'); f(6, 19, 2, 1, '#f2a33a'); f(8, 20, 1, 2, '#f2a33a'); f(6, 22, 2, 1, '#f2a33a'); f(1, 31, 12, 2, '#8d96a3');
  save('Outdoor/sign.png', c); used.set('sign', { name: 'sign', ax: 7, ay: 32, w: 14, h: 34 });
  props.push({ s: 'sign', x: T(-2.6), y: T(CORR_Y - 0.7) }, { s: 'sign', x: T(W + 2.6), y: T(CORR_Y - 0.7) });
}
// thảm dài trong hành lang
for (const [i, col] of ['#8b9bb0', '#8597ab', '#909fb3'].entries()) { const g = renderRug(T(10), 18, col, 502 + i); save(`Decor/runner_${i}.png`, { width: g.w, height: g.h, data: g.data }); }
writeFileSync(join(OUT, 'Outdoor/outdoor.json'), JSON.stringify({
  bounds: { x: B.x, y: B.y, w: B.w, h: B.h }, streetY: T(STREET), streetH: T(5), walkX: DOOR_X + DOOR_W / 2, sprites: [...used.values()], props,
}));

// ---------------------------------------------------------------- icon giao diện (trắng; Unity tô màu)
let n = 0;
for (const [name, svg] of Object.entries(ICONS) as [string, string][]) {
  const vb = /viewBox="0 0 (\d+) (\d+)"/.exec(svg)!; const c = new Cv(); c.width = +vb[1]; c.height = +vb[2]; const k = c.getContext(); k.fillStyle = '#ffffff';
  for (const m of svg.matchAll(/M(\d+) (\d+)h(\d+)v1/g)) k.fillRect(+m[1], +m[2], +m[3], 1);
  save(`UI/${name}.png`, c); n++;
}
// icon riêng của MASGame, cùng kiểu
const own: Record<string, string[]> = {
  pause: ['##..##', '##..##', '##..##', '##..##', '##..##', '##..##', '##..##', '##..##'],
  moon: ['...###....', '..##......', '.##.......', '.##.......', '.##.......', '.###...#..', '..######..', '...####...'],
  sun: ['....#.....', '.#..#..#..', '..#...#...', '...###....', '##.###.##.', '...###....', '..#...#...', '.#..#..#..', '....#.....'],
  home: ['....##....', '...####...', '..######..', '.########.', '##########', '.##....##.', '.##.##.##.', '.##.##.##.'],
  heart: ['.##..##.', '########', '########', '########', '.######.', '..####..', '...##...'],
  meeting: ['.##....##.', '.##....##.', '..........', '####..####', '####..####', '..........', '.########.', '.########.'],
  coin: ['..####..', '.#....#.', '#..##..#', '#..##..#', '#..##..#', '#..##..#', '.#....#.', '..####..'],
  coffee: ['.#..#...', '..#..#..', '########', '######.#', '######.#', '######.#', '########', '.####...'],
  sofa: ['..........', '.########.', '.########.', '#.######.#', '##.####.##', '##########', '##########', '.#......#.'],
  arcade: ['.######.', '.#....#.', '.#....#.', '.######.', '########', '#.#..##.', '########', '.######.', '.######.'],
  desk: ['..####....', '..#..#....', '..####....', '...##.....', '##########', '#........#', '#........#', '#........#'],
};
for (const [name, rows] of Object.entries(own)) { const c = new Cv(); c.width = Math.max(...rows.map((x) => x.length)); c.height = rows.length; const k = c.getContext(); k.fillStyle = '#ffffff'; rows.forEach((row, y) => [...row].forEach((ch, x) => { if (ch === '#') k.fillRect(x, y, 1, 1); })); save(`UI/${name}.png`, c); n++; }
console.log(`OK: ground ${ground.width}x${ground.height}, ${props.length} props, ${used.size} sprites, ${n} icons`);
