// The user's GitHub token for the private song repository.
// Entered by the user, checked with GitHub, then saved in this device's browser storage only.
// It is sent to api.github.com and nowhere else.

const KEY = 'rgr.token';
export const SONG_REPO_API = 'https://api.github.com/repos/DerekGooding/SongBackup';

export type TokenStatus = 'valid' | 'invalid' | 'unreachable' | 'missing';

export const token = $state({
  value: localStorage.getItem(KEY) ?? '',
  /** True while the token dialog is open. */
  prompting: false,
  /** Why the dialog was opened, shown to the user. */
  reason: '',
});

let waiters: ((ok: boolean) => void)[] = [];

export function saveToken(value: string): void {
  token.value = value.trim();
  localStorage.setItem(KEY, token.value);
  // Ask the browser not to clear our storage when space runs low (Android/desktop; iOS ignores it).
  void navigator.storage?.persist?.();
}

export function forgetToken(): void {
  token.value = '';
  localStorage.removeItem(KEY);
}

/** Checks whether a token can see the song repository (the same check as the desktop app's Test button). */
export async function testToken(value: string): Promise<TokenStatus> {
  if (!value.trim()) return 'missing';
  try {
    const response = await fetch(SONG_REPO_API, {
      headers: { Authorization: `Bearer ${value.trim()}`, Accept: 'application/vnd.github+json' },
      cache: 'no-store',
    });
    return response.ok ? 'valid' : 'invalid';
  } catch {
    return 'unreachable';
  }
}

/**
 * Opens the token dialog and resolves when it closes: true if a working token was saved.
 * Several callers waiting at once share one dialog.
 */
export function promptForToken(reason: string): Promise<boolean> {
  token.reason = reason;
  token.prompting = true;
  return new Promise((resolve) => waiters.push(resolve));
}

/** Called by the dialog when it closes. */
export function finishPrompt(ok: boolean): void {
  token.prompting = false;
  const pending = waiters;
  waiters = [];
  for (const resolve of pending) resolve(ok);
}
