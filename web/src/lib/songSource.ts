// Downloads songs from the private SongBackup repository and keeps a local cache.
//
// Browsers can't send a token to raw.githubusercontent.com (it rejects the CORS preflight),
// so songs come through GitHub's contents API, which allows it and returns the raw MP3.

import { settings } from './settings.svelte';
import { SONG_REPO_API, promptForToken, testToken, token } from './token.svelte';

const CACHE_NAME = 'songs';
const INDEX_KEY = 'rgr.songCache';

/** The user declined to enter a token, so the song can't be fetched. */
export class AccessAbortedError extends Error {
  constructor() {
    super('No GitHub token');
  }
}

function songUrl(id: number): string {
  const padded = String(id).padStart(4, '0');
  return `${SONG_REPO_API}/contents/SongBackup/Songs/${padded[0]}000/${padded}.mp3?ref=master`;
}

// ---- Cache (Cache Storage, trimmed to the size limit, least recently used first) ----

type CacheIndex = Record<number, { size: number; used: number }>;

function readIndex(): CacheIndex {
  try {
    return JSON.parse(localStorage.getItem(INDEX_KEY) ?? '{}') as CacheIndex;
  } catch {
    return {};
  }
}

function writeIndex(index: CacheIndex): void {
  localStorage.setItem(INDEX_KEY, JSON.stringify(index));
}

const cacheKey = (id: number) => `${import.meta.env.BASE_URL}__songs/${id}.mp3`;

async function fromCache(id: number): Promise<Blob | null> {
  if (!('caches' in globalThis)) return null;
  try {
    const cache = await caches.open(CACHE_NAME);
    const hit = await cache.match(cacheKey(id));
    if (!hit) return null;
    const index = readIndex();
    if (index[id]) {
      index[id].used = Date.now();
      writeIndex(index);
    }
    return await hit.blob();
  } catch {
    return null;
  }
}

async function toCache(id: number, blob: Blob): Promise<void> {
  if (!('caches' in globalThis) || settings.cacheLimitMb <= 0) return;
  try {
    const cache = await caches.open(CACHE_NAME);
    await cache.put(cacheKey(id), new Response(blob, { headers: { 'Content-Type': 'audio/mpeg' } }));
    const index = readIndex();
    index[id] = { size: blob.size, used: Date.now() };
    await trim(cache, index);
    writeIndex(index);
  } catch (e) {
    console.warn(`Caching song ${id} failed`, e);
  }
}

async function trim(cache: Cache, index: CacheIndex): Promise<void> {
  const limit = settings.cacheLimitMb * 1024 * 1024;
  let total = Object.values(index).reduce((sum, e) => sum + e.size, 0);
  const oldestFirst = Object.entries(index).sort(([, a], [, b]) => a.used - b.used);
  for (const [id, entry] of oldestFirst) {
    if (total <= limit) break;
    await cache.delete(cacheKey(Number(id)));
    delete index[Number(id)];
    total -= entry.size;
  }
}

export function cacheSizeBytes(): number {
  return Object.values(readIndex()).reduce((sum, e) => sum + e.size, 0);
}

export async function clearSongCache(): Promise<void> {
  if ('caches' in globalThis) await caches.delete(CACHE_NAME);
  localStorage.removeItem(INDEX_KEY);
}

/** Re-applies the size limit after the user lowers it. */
export async function applyCacheLimit(): Promise<void> {
  if (!('caches' in globalThis)) return;
  const index = readIndex();
  await trim(await caches.open(CACHE_NAME), index);
  writeIndex(index);
}

// ---- Download ----

async function download(id: number, allowPrompt: boolean, signal?: AbortSignal): Promise<Blob> {
  for (let attempt = 0; ; attempt++) {
    if (!token.value) {
      if (!allowPrompt || !(await promptForToken('Enter your GitHub token to play songs.'))) throw new AccessAbortedError();
    }

    const response = await fetch(songUrl(id), {
      headers: { Authorization: `Bearer ${token.value}`, Accept: 'application/vnd.github.raw+json' },
      cache: 'no-store',
      signal,
    });
    if (response.ok) {
      // GitHub labels raw files with its own content type; Safari only plays blobs labelled as audio.
      const blob = await response.blob();
      return blob.slice(0, blob.size, 'audio/mpeg');
    }

    // A private repo answers 404 to a bad token too, so check the token before blaming the song.
    const accessProblem =
      [401, 403, 404].includes(response.status) && (await testToken(token.value)) === 'invalid';
    if (attempt === 0 && accessProblem) {
      if (!allowPrompt || !(await promptForToken('Your GitHub token was rejected. Enter a new one to keep listening.')))
        throw new AccessAbortedError();
      continue;
    }
    throw new Error(`Song ${id}: HTTP ${response.status}`);
  }
}

// ---- Public API ----

const preloads = new Map<number, Promise<Blob>>();

/** Gets a song from the cache, a finished preload, or GitHub (prompting for a token if needed). */
export async function getSong(id: number, signal?: AbortSignal): Promise<Blob> {
  const cached = await fromCache(id);
  if (cached) return cached;

  const preload = preloads.get(id);
  if (preload) {
    try {
      return await preload;
    } catch {
      // fall through to a fresh download, which can prompt for a token
    }
  }

  const blob = await download(id, true, signal);
  void toCache(id, blob);
  return blob;
}

/** Starts downloading the next song in the background. Never prompts; failures are ignored. */
export function preload(id: number): void {
  if (preloads.has(id) || !token.value) return;
  // Keep only the newest preload, like the desktop app's single preload slot.
  preloads.clear();
  const task = (async () => {
    const cached = await fromCache(id);
    if (cached) return cached;
    const blob = await download(id, false);
    void toCache(id, blob);
    return blob;
  })();
  task.catch(() => preloads.delete(id));
  preloads.set(id, task);
}
