// Everything the app remembers between visits. Kept in this device's browser storage only.
// Mirrors the desktop app's AppSettings where the feature exists on the web.

export type ThemeMode = 'system' | 'light' | 'dark';
export type PlaybackMode = 'shuffleAll' | 'shuffleFavorites' | 'shuffleGame' | 'gameInOrder';
export type SongViewMode = 'tiles' | 'list' | 'byGame';

export interface Settings {
  theme: ThemeMode;
  volume: number;
  isMuted: boolean;
  playbackMode: PlaybackMode;
  modeGame: string | null;
  repeatOne: boolean;
  avoidRepeatCount: number;
  preloadNext: boolean;
  resumeLastSong: boolean;
  lastSongId: number | null;
  cacheLimitMb: number;
  songsViewMode: SongViewMode;
  favorites: number[];
  blocked: number[];
  playCounts: Record<number, number>;
}

const KEY = 'rgr.settings';

const defaults: Settings = {
  theme: 'dark',
  volume: 0.5,
  isMuted: false,
  playbackMode: 'shuffleAll',
  modeGame: null,
  repeatOne: false,
  avoidRepeatCount: 50,
  preloadNext: true,
  resumeLastSong: true,
  lastSongId: null,
  cacheLimitMb: 300,
  songsViewMode: 'tiles',
  favorites: [],
  blocked: [],
  playCounts: {},
};

function load(): Settings {
  try {
    const saved = JSON.parse(localStorage.getItem(KEY) ?? '{}') as Partial<Settings>;
    // New settings fall back to their default; older saves simply lack them.
    return { ...defaults, ...saved };
  } catch {
    return { ...defaults };
  }
}

export const settings: Settings = $state(load());

let saveTimer: ReturnType<typeof setTimeout> | undefined;

/** Saves shortly after the last change, so dragging a slider doesn't write on every step. */
export function saveSettings(): void {
  clearTimeout(saveTimer);
  saveTimer = setTimeout(saveNow, 300);
}

export function saveNow(): void {
  clearTimeout(saveTimer);
  try {
    localStorage.setItem(KEY, JSON.stringify($state.snapshot(settings)));
  } catch (e) {
    console.warn('Saving settings failed', e);
  }
}

// Don't lose a pending save when the app is closed or sent to the background.
addEventListener('pagehide', saveNow);
document.addEventListener('visibilitychange', () => {
  if (document.visibilityState === 'hidden') saveNow();
});

/** Applies the theme to the page; "system" follows the device setting. */
export function applyTheme(): void {
  const dark =
    settings.theme === 'dark' ||
    (settings.theme === 'system' && matchMedia('(prefers-color-scheme: dark)').matches);
  document.documentElement.dataset.theme = dark ? 'dark' : 'light';
  document.querySelector('meta[name="theme-color"]')?.setAttribute('content', dark ? '#1c1c1c' : '#f3f3f3');
}

matchMedia('(prefers-color-scheme: dark)').addEventListener('change', applyTheme);
