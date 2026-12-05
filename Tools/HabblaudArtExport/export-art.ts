// Xuất pixel-art thủ tục (procedural) của Habblaud (MIT) thành PNG + metadata JSON cho Unity.
// Chỉ gọi các hàm thuần (PixelBuf, không DOM). Chạy: bundle bằng esbuild rồi `node out.mjs <srcRoot> <outDir>`.
import { writeFileSync, mkdirSync } from 'node:fs';
import { join } from 'node:path';
import { deflateSync } from 'node:zlib';

import { FURNITURE, TILE, type Dir, type FurnitureKind, type HeldItem, type Pose, type FloorKind, type WallStyle, type IconName } from '@art/api';
import { PixelBuf } from '@art/core/pixbuf';
import { renderCharacter, CHAR_W, CHAR_H, CHAR_AX, CHAR_AY, POSE_FRAMES, POSE_DURATION } from '@art/character/render';
import { appearanceFromSeed } from '@art/character/appearance';
import { renderFurniture, SEED_VARIATIONS } from '@art/furniture/index';
import { floorChunk, CHUNK_PX } from '@art/surfaces/floor';
import { wallFaceTile, southWallTile, capColor, WALL_FACE_H } from '@art/surfaces/walls';
import { renderRug } from '@art/surfaces/rug';
import { renderIcon, ICON_NAMES } from '@art/icons';
import { roomTheme, THEME_COUNT } from '@art/theme';

const OUT = process.argv[2];
if (!OUT) throw new Error('usage: node export.mjs <outDir>');

// ---------------------------------------------------------------- PNG
const CRC_TABLE = (() => {
  const t = new Uint32Array(256);
  for (let n = 0; n < 256; n++) {
    let c = n;
    for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1;
    t[n] = c >>> 0;
  }
  return t;
})();
function crc32(buf: Uint8Array): number {
  let c = 0xffffffff;
  for (const b of buf) c = CRC_TABLE[(c ^ b) & 0xff] ^ (c >>> 8);
  return (c ^ 0xffffffff) >>> 0;
}
function chunk(type: string, data: Uint8Array): Buffer {
  const len = Buffer.alloc(4);
  len.writeUInt32BE(data.length);
  const td = Buffer.concat([Buffer.from(type, 'ascii'), Buffer.from(data)]);
  const crc = Buffer.alloc(4);
  crc.writeUInt32BE(crc32(td));
  return Buffer.concat([len, td, crc]);
}
function png(b: PixelBuf): Buffer {
  const ihdr = Buffer.alloc(13);
  ihdr.writeUInt32BE(b.w, 0);
  ihdr.writeUInt32BE(b.h, 4);
  ihdr[8] = 8; // bit depth
  ihdr[9] = 6; // RGBA
  const raw = Buffer.alloc((b.w * 4 + 1) * b.h);
  for (let y = 0; y < b.h; y++) {
    raw[y * (b.w * 4 + 1)] = 0;
    Buffer.from(b.data.buffer, y * b.w * 4, b.w * 4).copy(raw, y * (b.w * 4 + 1) + 1);
  }
  return Buffer.concat([
    Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]),
    chunk('IHDR', ihdr),
    chunk('IDAT', deflateSync(raw, { level: 9 })),
    chunk('IEND', new Uint8Array(0)),
  ]);
}
function save(rel: string, b: PixelBuf): void {
  const p = join(OUT, rel);
  mkdirSync(join(p, '..'), { recursive: true });
  writeFileSync(p, png(b));
}
function saveJson(rel: string, obj: unknown): void {
  const p = join(OUT, rel);
  mkdirSync(join(p, '..'), { recursive: true });
  writeFileSync(p, JSON.stringify(obj, null, 1));
}
/** Copia src para dst em (dx, dy) — sobrescreve (sem mistura). */
function blit(dst: PixelBuf, src: PixelBuf, dx: number, dy: number): void {
  for (let y = 0; y < src.h; y++) {
    for (let x = 0; x < src.w; x++) {
      const X = x + dx, Y = y + dy;
      if (X < 0 || Y < 0 || X >= dst.w || Y >= dst.h) continue;
      const si = (y * src.w + x) * 4, di = (Y * dst.w + X) * 4;
      if (src.data[si + 3] === 0) continue;
      for (let k = 0; k < 4; k++) dst.data[di + k] = src.data[si + k];
    }
  }
}

// ---------------------------------------------------------------- nhân vật
interface Row { name: string; pose: Pose; dir: Dir; held?: HeldItem; seated?: boolean }
const DIRS: Dir[] = ['down', 'left', 'right', 'up'];
const rows: Row[] = [];
for (const d of DIRS) rows.push({ name: `stand_${d}`, pose: 'stand', dir: d });
for (const d of DIRS) rows.push({ name: `walk_${d}`, pose: 'walk', dir: d });
for (const d of DIRS) rows.push({ name: `run_${d}`, pose: 'run', dir: d });
for (const d of DIRS) rows.push({ name: `walk_coffee_${d}`, pose: 'walk', dir: d, held: 'coffee' });
for (const d of DIRS) rows.push({ name: `walk_papers_${d}`, pose: 'walk', dir: d, held: 'papers' });
for (const d of DIRS) rows.push({ name: `sit_${d}`, pose: 'sit', dir: d });
for (const d of DIRS) rows.push({ name: `talk_${d}`, pose: 'talk', dir: d });
rows.push(
  { name: 'type_up', pose: 'type', dir: 'up' },
  { name: 'type_down', pose: 'type', dir: 'down' },
  { name: 'sleep_up', pose: 'sleep', dir: 'up' },
  { name: 'sleep_down', pose: 'sleep', dir: 'down' },
  { name: 'wait_up', pose: 'wait', dir: 'up' },
  { name: 'wait_down', pose: 'wait', dir: 'down' },
  { name: 'raise_hand_down', pose: 'raise_hand', dir: 'down' },
  { name: 'raise_hand_seated_up', pose: 'raise_hand', dir: 'up', seated: true },
  { name: 'raise_hand_seated_down', pose: 'raise_hand', dir: 'down', seated: true },
  { name: 'drink_coffee_down', pose: 'drink', dir: 'down', held: 'coffee' },
  { name: 'drink_coffee_up', pose: 'drink', dir: 'up', held: 'coffee' },
  { name: 'use_up', pose: 'use', dir: 'up' },
  { name: 'read_papers_down', pose: 'read', dir: 'down', held: 'papers' },
  { name: 'read_seated_up', pose: 'read', dir: 'up', held: 'papers', seated: true },
  { name: 'stretch_down', pose: 'stretch', dir: 'down' },
  { name: 'play_left', pose: 'play', dir: 'left', held: 'paddle' },
  { name: 'play_right', pose: 'play', dir: 'right', held: 'paddle' },
  { name: 'game_seated_up', pose: 'game', dir: 'up', held: 'controller', seated: true },
  { name: 'game_up', pose: 'game', dir: 'up', held: 'controller' },
  { name: 'phone_seated_down', pose: 'sit', dir: 'down', held: 'phone' },
  { name: 'cheer_down', pose: 'cheer', dir: 'down' },
  { name: 'laugh_down', pose: 'laugh', dir: 'down' },
  { name: 'sulk_down', pose: 'sulk', dir: 'down' },
  { name: 'rps_down', pose: 'rps', dir: 'down' },
);
const COLS = 4;
const EMPLOYEES = [
  { id: 'employee_01', seed: 101, look: 'f' as const },
  { id: 'employee_02', seed: 202, look: 'm' as const },
  { id: 'employee_03', seed: 303, look: 'f' as const },
  { id: 'employee_04', seed: 404, look: 'm' as const },
  { id: 'employee_05', seed: 505, look: 'f' as const },
  { id: 'employee_06', seed: 606, look: 'm' as const },
  { id: 'employee_07', seed: 707, look: 'f' as const },
  { id: 'employee_08', seed: 808, look: 'm' as const },
  // Khách hàng (loại việc "Gặp khách"): vest tối màu để phân biệt với nhân viên.
  { id: 'client_01', seed: 909, look: 'm' as const,
    over: { topStyle: 'jacket', top: '#2c3e57', topAccent: '#dfe6ee', bottom: '#1f2630', shoes: '#141414', lanyard: null, accessory: 'none' } },
] as { id: string; seed: number; look: 'f' | 'm'; over?: Record<string, unknown> }[];
let sizeMismatch = 0;
for (const e of EMPLOYEES) {
  const app = { ...appearanceFromSeed(e.seed, { look: e.look }), ...(e.over ?? {}) } as ReturnType<typeof appearanceFromSeed>;
  const sheet = new PixelBuf(COLS * CHAR_W, rows.length * CHAR_H);
  rows.forEach((r, ri) => {
    const n = POSE_FRAMES[r.pose];
    for (let f = 0; f < n; f++) {
      const s = renderCharacter({ appearance: app, dir: r.dir, pose: r.pose, frame: f, held: r.held, seated: r.seated ?? false });
      if (s.buf.w !== CHAR_W || s.buf.h !== CHAR_H || s.ax !== CHAR_AX || s.ay !== CHAR_AY) sizeMismatch++;
      // Căn theo anchor để mọi ô có cùng pivot (CHAR_AX, CHAR_AY).
      blit(sheet, s.buf, f * CHAR_W + (CHAR_AX - s.ax), ri * CHAR_H + (CHAR_AY - s.ay));
    }
  });
  save(`Characters/${e.id}.png`, sheet);
  saveJson(`Characters/${e.id}.json`, { appearance: app, seed: e.seed });
}
saveJson('Characters/_sheet.json', {
  cellW: CHAR_W, cellH: CHAR_H, pivotX: CHAR_AX, pivotY: CHAR_AY, cols: COLS,
  rows: rows.map((r) => ({ name: r.name, frames: POSE_FRAMES[r.pose], frameMs: POSE_DURATION[r.pose] })),
});

// ---------------------------------------------------------------- đồ đạc
const furn: Record<string, unknown> = {};
for (const kind of Object.keys(FURNITURE) as FurnitureKind[]) {
  if (kind === 'sign') continue; // biển tên phòng: chữ do renderer viết, bỏ qua
  const def = FURNITURE[kind];
  const variants: (string | undefined)[] = def.variants ? [...def.variants] : [undefined];
  const states = def.states ?? 1;
  const seeds = SEED_VARIATIONS[kind] ?? 1;
  for (const v of variants) for (let st = 0; st < states; st++) for (let sd = 0; sd < seeds; sd++) {
    const f = renderFurniture(kind, v, st, sd);
    let name = kind;
    if (v) name += `_${v}`;
    if (states > 1) name += `_s${st}`;
    if (seeds > 1) name += `_v${sd}`;
    save(`Furniture/${name}.png`, f.base.buf);
    const entry: Record<string, unknown> = {
      kind, variant: v ?? null, state: st, seed: sd, mount: def.mount, footprint: def.footprint, blocks: def.blocks, seat: !!def.seat,
      w: f.base.buf.w, h: f.base.buf.h, ax: f.base.ax, ay: f.base.ay, rects: f.base.rects ?? {},
    };
    if (f.front) {
      save(`Furniture/${name}_front.png`, f.front.buf);
      entry.front = { w: f.front.buf.w, h: f.front.buf.h, ax: f.front.ax, ay: f.front.ay };
    }
    furn[name] = entry;
  }
}
saveJson('Furniture/_furniture.json', furn);

// ---------------------------------------------------------------- sàn (4x4 chunk = 32x32 tile, nối liền)
const FLOOR_CHUNKS = 4;
function floorSheet(kind: FloorKind, opts: { seed: number; tint?: string; tint2?: string }): PixelBuf {
  const b = new PixelBuf(FLOOR_CHUNKS * CHUNK_PX, FLOOR_CHUNKS * CHUNK_PX);
  for (let cy = 0; cy < FLOOR_CHUNKS; cy++) for (let cx = 0; cx < FLOOR_CHUNKS; cx++) blit(b, floorChunk(kind, cx, cy, opts), cx * CHUNK_PX, cy * CHUNK_PX);
  return b;
}
const floorKinds: FloorKind[] = ['wood', 'tile_check', 'tile_white', 'concrete', 'marble', 'grass', 'sidewalk'];
for (const k of floorKinds) save(`Floors/floor_${k}.png`, floorSheet(k, { seed: 1 }));
for (let t = 0; t < THEME_COUNT; t++) {
  const th = roomTheme(t);
  save(`Floors/floor_carpet_theme${t}.png`, floorSheet('carpet', { seed: 1, tint: th.carpet, tint2: th.carpet2 }));
}

// ---------------------------------------------------------------- tường (dải 16 tile)
const STRIP = 16;
const wallStyles: Record<string, WallStyle> = {};
for (let t = 0; t < THEME_COUNT; t++) wallStyles[`theme${t}`] = roomTheme(t).wall;
Object.assign(wallStyles, {
  kitchen: { base: '#f4f6f7', trim: '#8fa3b5', pattern: 'tiles' },
  bathroom: { base: '#eef3f6', trim: '#7d9bb3', pattern: 'tiles' },
  lounge: { base: '#f3ece2', trim: '#9a7652', pattern: 'wood_panel' },
  meeting: { base: '#eaf1f8', trim: '#7f9cc0', pattern: 'glass' },
  lobby: { base: '#f2f0ec', trim: '#a89f92', pattern: 'marble' },
  exterior: { base: '#cfc8bf', trim: '#8a8178', pattern: 'brick', exterior: true },
} satisfies Record<string, WallStyle>);
const walls: Record<string, unknown> = {};
for (const [name, style] of Object.entries(wallStyles)) {
  const face = new PixelBuf(STRIP * TILE, WALL_FACE_H);
  const south = new PixelBuf(STRIP * TILE, TILE);
  for (let tx = 0; tx < STRIP; tx++) {
    blit(face, wallFaceTile(style, (tx * 7 + 3) % 4, tx & 1), tx * TILE, 0);
    blit(south, southWallTile(style, tx & 3), tx * TILE, 0);
  }
  save(`Walls/wall_face_${name}.png`, face);
  save(`Walls/wall_south_${name}.png`, south);
  walls[name] = { ...style, cap: capColor(style) };
}
saveJson('Walls/_walls.json', walls);

// ---------------------------------------------------------------- thảm, icon
const rugColors: Record<string, string> = { blue: '#5b8fe0', orange: '#ec8a3c', green: '#4cae6a', red: '#e2604f', purple: '#8d66cf' };
for (const [n, c] of Object.entries(rugColors)) {
  save(`Rugs/rug_${n}_3x2.png`, renderRug(3 * TILE, 2 * TILE, c, 1));
  save(`Rugs/rug_${n}_5x3.png`, renderRug(5 * TILE, 3 * TILE, c, 2));
}
const icons: Record<string, unknown> = {};
for (const n of ICON_NAMES as IconName[]) {
  const s = renderIcon(n);
  save(`Icons/icon_${n}.png`, s.buf);
  icons[n] = { w: s.buf.w, h: s.buf.h, ax: s.ax, ay: s.ay };
}
saveJson('Icons/_icons.json', icons);

console.log(`OK: ${EMPLOYEES.length} characters x ${rows.length} rows, ${Object.keys(furn).length} furniture, ${floorKinds.length + THEME_COUNT} floors, ${Object.keys(walls).length} wall styles, ${ICON_NAMES.length} icons. size mismatches: ${sizeMismatch}`);
