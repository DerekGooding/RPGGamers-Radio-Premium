// Small bits of UI state shared between components, and actions that touch both library and player.

import { library, type Song } from './library.svelte';
import { player } from './player.svelte';

export const ui = $state({
  /** Song whose action sheet is open. */
  menuSong: null as Song | null,
  toast: '',
  /** Chrome/Edge/Android install prompt, captured so we can show our own Install button. */
  installEvent: null as BeforeInstallPromptEvent | null,
  /** Songs page search and filter, kept while moving between pages. */
  search: '',
  songsFilter: 'all' as SongFilter,
});

export type SongFilter = 'all' | 'favorites' | 'blocked' | 'notPlayed' | 'mostPlayed';

let toastTimer: ReturnType<typeof setTimeout> | undefined;

export function showToast(text: string): void {
  ui.toast = text;
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => (ui.toast = ''), 3500);
}

export function toggleFavorite(song: Song): void {
  library.toggleFavorite(song);
  player.libraryChanged();
}

export function toggleBlocked(song: Song): void {
  const wasCurrent = player.current?.id === song.id;
  library.toggleBlocked(song);
  player.libraryChanged();
  if (library.isBlocked(song)) {
    showToast(`Blocked "${song.title}". It won't play again.`);
    if (wasCurrent && player.isPlaying) player.next();
  }
}

// ---- Install ----

export interface BeforeInstallPromptEvent extends Event {
  prompt(): Promise<void>;
  userChoice: Promise<{ outcome: 'accepted' | 'dismissed' }>;
}

addEventListener('beforeinstallprompt', (e) => {
  e.preventDefault();
  ui.installEvent = e as BeforeInstallPromptEvent;
});
addEventListener('appinstalled', () => (ui.installEvent = null));

export const isStandalone =
  matchMedia('(display-mode: standalone)').matches || (navigator as { standalone?: boolean }).standalone === true;

export const isIos =
  /iPad|iPhone|iPod/.test(navigator.userAgent) || (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1);

export async function install(): Promise<void> {
  const event = ui.installEvent;
  if (!event) return;
  await event.prompt();
  await event.userChoice;
  ui.installEvent = null;
}

export function formatTime(seconds: number): string {
  if (!Number.isFinite(seconds) || seconds < 0) seconds = 0;
  const s = Math.floor(seconds);
  return `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}`;
}
