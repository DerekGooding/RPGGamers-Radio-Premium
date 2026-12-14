// Builds the web app's data from the desktop app's assets, so both read the same source files:
//   ../Assets/Links/database.csv   -> public/generated/library.json
//   ../Assets/Backgrounds/*.jpg    -> public/generated/art/<n>.webp (resized for phones)
//   ../Assets/Icons/radio.ico      -> public/generated/icons/*.png  (install icons)
// Output is git-ignored and rebuilt on every `npm run dev` / `npm run build`; unchanged art is skipped.

import { readFile, readdir, mkdir, writeFile, stat } from 'node:fs/promises';
import { existsSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import sharp from 'sharp';

const here = path.dirname(fileURLToPath(import.meta.url));
const assets = path.resolve(here, '../../Assets');
const out = path.resolve(here, '../public/generated');
const ART_WIDTH = 400; // tiles are 200 CSS px wide; 2x for phone screens
const FALLBACK = 'ComingSoon';

/** Same rule as the desktop ImageService: drop accents and characters that can't be in file names. */
function normalizeGameName(name) {
  return name
    .normalize('NFD')
    .replace(/\p{Mn}/gu, '')
    .replace(/[:/\\<>?*"|]/g, '')
    .normalize('NFC')
    .toLowerCase();
}

async function isUpToDate(source, target) {
  if (!existsSync(target)) return false;
  const [s, t] = await Promise.all([stat(source), stat(target)]);
  return t.mtimeMs >= s.mtimeMs;
}

async function buildArt() {
  const dir = path.join(assets, 'Backgrounds');
  const files = (await readdir(dir)).filter((f) => f.toLowerCase().endsWith('.jpg')).sort();
  await mkdir(path.join(out, 'art'), { recursive: true });

  /** normalized game name -> output file name */
  const byGame = new Map();
  let converted = 0;
  for (const [index, file] of files.entries()) {
    const name = `${index}.webp`;
    const key = normalizeGameName(file.slice(0, -'.jpg'.length));
    if (!byGame.has(key)) byGame.set(key, name);

    const source = path.join(dir, file);
    const target = path.join(out, 'art', name);
    if (await isUpToDate(source, target)) continue;
    await sharp(source).resize({ width: ART_WIDTH, withoutEnlargement: true }).webp({ quality: 72 }).toFile(target);
    converted++;
  }
  console.log(`art: ${files.length} images (${converted} converted)`);
  return byGame;
}

async function buildLibrary(artByGame) {
  const csv = await readFile(path.join(assets, 'Links', 'database.csv'), 'utf8');
  const games = [];
  const gameIndex = new Map();
  const songs = [];

  for (const line of csv.split(/\r?\n/)) {
    if (!line.trim()) continue;
    const [id, , game, title] = line.split('|');
    if (!id || !game || title === undefined) continue;
    if (!gameIndex.has(game)) {
      gameIndex.set(game, games.length);
      games.push(game);
    }
    songs.push([Number(id), gameIndex.get(game), title]);
  }

  const fallback = artByGame.get(normalizeGameName(FALLBACK));
  const art = games.map((g) => artByGame.get(normalizeGameName(g)) ?? fallback);
  const missing = art.filter((a) => a === fallback).length;

  // Compact form: songs are [id, gameIndex, title]; art[i] belongs to games[i].
  await writeFile(path.join(out, 'library.json'), JSON.stringify({ games, art, songs }));
  console.log(`library: ${songs.length} songs, ${games.length} games (${missing} use the fallback art)`);
}

async function buildIcons() {
  // The desktop .ico holds one 256x256 PNG; ICO header (6) + one directory entry (16) = PNG at byte 22.
  const ico = await readFile(path.join(assets, 'Icons', 'radio.ico'));
  const png = ico.subarray(ico.readUInt32LE(18), ico.readUInt32LE(18) + ico.readUInt32LE(14));
  const dir = path.join(out, 'icons');
  await mkdir(dir, { recursive: true });

  const background = { r: 32, g: 32, b: 32, alpha: 1 };
  for (const size of [192, 512]) {
    await sharp(png).resize(size, size).png().toFile(path.join(dir, `icon-${size}.png`));
    // Maskable icons get cropped to a circle/squircle on Android: keep the art inside the safe zone.
    const inner = Math.round(size * 0.7);
    await sharp({ create: { width: size, height: size, channels: 4, background } })
      .composite([{ input: await sharp(png).resize(inner, inner).toBuffer(), gravity: 'center' }])
      .png()
      .toFile(path.join(dir, `maskable-${size}.png`));
  }
  await sharp(png).resize(180, 180).flatten({ background }).png().toFile(path.join(dir, 'apple-touch-icon.png'));
  await sharp(png).resize(64, 64).png().toFile(path.join(dir, 'favicon.png'));
  console.log('icons: done');
}

await mkdir(out, { recursive: true });
const artByGame = await buildArt();
await buildLibrary(artByGame);
await buildIcons();
