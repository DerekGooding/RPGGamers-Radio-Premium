// The radio: what's playing, what plays next (queue, then the playback mode), history, preloading,
// the sleep timer and the lock-screen controls. Follows the desktop PlayerService's rules.

import { library, type Song } from './library.svelte';
import { saveSettings, settings, type PlaybackMode } from './settings.svelte';
import { AccessAbortedError, getSong, preload } from './songSource';

const HISTORY_MAX = 50;
const RECENTLY_PLAYED_MAX = 20;
const NEXT_SONG_ATTEMPTS = 3;
const RESTART_THRESHOLD = 3; // seconds: Previous restarts the song after this

type PlayResult = 'played' | 'superseded' | 'failed' | 'aborted';
export type SleepMode = 'off' | 'timed' | 'endOfSong';

/** A short silent WAV, played from the first tap so iOS lets us start songs later without a tap. */
function silentWavUrl(): string {
  const samples = 800;
  const buffer = new ArrayBuffer(44 + samples * 2);
  const v = new DataView(buffer);
  const text = (offset: number, s: string) => [...s].forEach((c, i) => v.setUint8(offset + i, c.charCodeAt(0)));
  text(0, 'RIFF');
  v.setUint32(4, 36 + samples * 2, true);
  text(8, 'WAVEfmt ');
  v.setUint32(16, 16, true);
  v.setUint16(20, 1, true); // PCM
  v.setUint16(22, 1, true); // mono
  v.setUint32(24, 8000, true);
  v.setUint32(28, 16000, true);
  v.setUint16(32, 2, true);
  v.setUint16(34, 16, true);
  text(36, 'data');
  v.setUint32(40, samples * 2, true);
  return URL.createObjectURL(new Blob([buffer], { type: 'audio/wav' }));
}

class Player {
  current: Song | null = $state(null);
  isPlaying = $state(false);
  isLoading = $state(false);
  position = $state(0);
  duration = $state(0);
  queue: Song[] = $state([]);
  recentlyPlayed: Song[] = $state([]);
  upNext: Song | null = $state(null);
  sleepMode: SleepMode = $state('off');
  sleepStatus = $state('');
  /** Last error to show the user; cleared by the UI. */
  message = $state('');

  #audio = new Audio();
  #objectUrl = '';
  #unlocked = false;
  #requestId = 0;
  #abort: AbortController | null = null;
  #history: Song[] = [];
  #recentIds: number[] = [];
  #plannedNext: Song | null = null;
  #sleepEndsAt = 0;
  #sleepTimer: ReturnType<typeof setInterval> | undefined;

  constructor() {
    const a = this.#audio;
    a.preload = 'auto';
    // Events from the silent unlock clip (no song loaded yet) are ignored.
    a.addEventListener('timeupdate', () => {
      if (!this.#objectUrl) return;
      this.position = a.currentTime;
      this.#updatePositionState();
    });
    a.addEventListener('durationchange', () => {
      if (this.#objectUrl) this.duration = Number.isFinite(a.duration) ? a.duration : 0;
    });
    a.addEventListener('play', () => (this.isPlaying = !!this.#objectUrl));
    a.addEventListener('pause', () => (this.isPlaying = false));
    a.addEventListener('ended', () => this.#onEnded());
    this.applyVolume();
    this.#setupMediaSession();

    // Show the last song (paused) when the app opens; browsers need a tap before audio can start.
    $effect.root(() => {
      $effect(() => {
        if (library.loaded && !this.current && settings.resumeLastSong) {
          const last = library.find(settings.lastSongId);
          if (last) {
            this.current = last;
            this.#refreshUpNext();
          }
        }
      });
    });
  }

  // ---- Settings-backed state ----

  get mode(): PlaybackMode {
    return settings.playbackMode;
  }

  set mode(value: PlaybackMode) {
    settings.playbackMode = value;
    saveSettings();
    this.#plannedNext = null;
    this.#refreshUpNext();
  }

  get modeGame(): string | null {
    return settings.modeGame;
  }

  set modeGame(value: string | null) {
    settings.modeGame = value;
    saveSettings();
    this.#plannedNext = null;
    this.#refreshUpNext();
  }

  get repeatOne(): boolean {
    return settings.repeatOne;
  }

  set repeatOne(value: boolean) {
    settings.repeatOne = value;
    saveSettings();
  }

  get modeText(): string {
    const game = this.#effectiveModeGame;
    switch (this.mode) {
      case 'shuffleFavorites':
        return 'Shuffle favorites';
      case 'shuffleGame':
        return game ? `Shuffle ${game}` : 'Shuffle this game';
      case 'gameInOrder':
        return game ? `${game} in order` : 'This game in order';
      default:
        return 'Shuffle all';
    }
  }

  applyVolume(): void {
    this.#audio.volume = Math.min(1, Math.max(0, settings.volume));
    this.#audio.muted = settings.isMuted;
  }

  // ---- Transport (call these from taps) ----

  play(song: Song): void {
    this.#unlock();
    void this.#playCore(song, true);
  }

  togglePlayPause(): void {
    this.#unlock();
    if (!this.current || !this.#objectUrl) {
      if (this.current) void this.#playCore(this.current, false);
      else this.next();
      return;
    }
    if (this.#audio.paused) void this.#audio.play().catch(() => {});
    else this.#audio.pause();
  }

  next(): void {
    this.#unlock();
    void this.#advance(true);
  }

  previous(): void {
    this.#unlock();
    void this.#previous();
  }

  seek(fraction: number): void {
    if (this.duration > 0) this.#audio.currentTime = Math.min(1, Math.max(0, fraction)) * this.duration;
  }

  playNext(song: Song): void {
    this.queue = [song, ...this.queue.filter((s) => s.id !== song.id)];
    this.#refreshUpNext();
  }

  addToQueue(song: Song): void {
    if (!this.queue.some((s) => s.id === song.id)) this.queue = [...this.queue, song];
    this.#refreshUpNext();
  }

  removeFromQueue(song: Song): void {
    this.queue = this.queue.filter((s) => s.id !== song.id);
    this.#refreshUpNext();
  }

  clearQueue(): void {
    this.queue = [];
    this.#refreshUpNext();
  }

  /** Plays a game's soundtrack in order, from its first song. */
  playGame(game: string): void {
    this.modeGame = game;
    this.mode = 'gameInOrder';
    const first = library.songsForGame(game).find((s) => !library.isBlocked(s));
    if (first) this.play(first);
  }

  /** Re-picks the next song after favorites/blocked change. */
  libraryChanged(): void {
    this.#refreshUpNext();
  }

  // ---- Sleep timer ----

  setSleepTimer(minutes: number | null): void {
    clearInterval(this.#sleepTimer);
    if (minutes == null) {
      this.cancelSleepTimer();
      return;
    }
    this.#sleepEndsAt = Date.now() + minutes * 60_000;
    this.sleepMode = 'timed';
    this.#sleepTimer = setInterval(() => this.#sleepTick(), 1000);
    this.#sleepTick();
  }

  sleepAtEndOfSong(): void {
    clearInterval(this.#sleepTimer);
    this.sleepMode = 'endOfSong';
    this.sleepStatus = 'Stopping after this song';
  }

  cancelSleepTimer(): void {
    clearInterval(this.#sleepTimer);
    this.sleepMode = 'off';
    this.sleepStatus = '';
  }

  #sleepTick(): void {
    const remaining = Math.round((this.#sleepEndsAt - Date.now()) / 1000);
    if (remaining <= 0) {
      this.cancelSleepTimer();
      this.#audio.pause();
      return;
    }
    this.sleepStatus = `Sleeping in ${Math.floor(remaining / 60)}:${String(remaining % 60).padStart(2, '0')}`;
  }

  // ---- Core ----

  /** iOS only allows audio started from a tap; playing silence once from a tap unlocks the element. */
  #unlock(): void {
    if (this.#unlocked) return;
    this.#unlocked = true;
    if (this.#objectUrl) return;
    this.#audio.src = silentWavUrl();
    void this.#audio.play().catch(() => {});
  }

  async #playCore(song: Song, addToHistory: boolean): Promise<PlayResult> {
    // Cancel any download still in flight so a slow, older request can't win the race.
    const requestId = ++this.#requestId;
    this.#abort?.abort();
    const abort = (this.#abort = new AbortController());

    this.isLoading = true;
    try {
      const blob = await getSong(song.id, abort.signal);
      if (requestId !== this.#requestId) return 'superseded';

      const previousUrl = this.#objectUrl;
      this.#objectUrl = URL.createObjectURL(blob);
      this.#audio.src = this.#objectUrl;
      if (previousUrl) URL.revokeObjectURL(previousUrl);

      this.#onSongStarted(song, addToHistory);
      try {
        await this.#audio.play();
      } catch (e) {
        // Autoplay blocked (no tap yet): the song is ready, the user just has to press play.
        if (!(e instanceof DOMException && e.name === 'NotAllowedError')) throw e;
      }
      return 'played';
    } catch (e) {
      if (requestId !== this.#requestId || abort.signal.aborted) return 'superseded';
      if (e instanceof AccessAbortedError) return 'aborted';
      console.warn(`Failed to play song ${song.id}`, e);
      this.message = `Couldn't play "${song.title}". Skipping it.`;
      return 'failed';
    } finally {
      if (requestId === this.#requestId) this.isLoading = false;
    }
  }

  #onSongStarted(song: Song, addToHistory: boolean): void {
    this.#plannedNext = null;
    const previous = this.current;
    if (addToHistory && previous && previous.id !== song.id) {
      this.#history.unshift(previous);
      this.#history.length = Math.min(this.#history.length, HISTORY_MAX);
    }

    this.current = song;
    this.position = 0;

    this.recentlyPlayed = [song, ...this.recentlyPlayed.filter((s) => s.id !== song.id)].slice(0, RECENTLY_PLAYED_MAX);

    this.#recentIds.unshift(song.id);
    this.#recentIds.length = Math.min(this.#recentIds.length, Math.max(0, settings.avoidRepeatCount));

    library.recordPlay(song);
    settings.lastSongId = song.id;
    saveSettings();

    this.#refreshUpNext();
    this.#updateMediaMetadata();
    document.title = `${song.title} · ${song.game}`;
  }

  /** Moves on: queue first, then the playback mode. Retries so one bad song doesn't stop the radio. */
  async #advance(userInitiated: boolean): Promise<void> {
    if (this.repeatOne && !userInitiated && this.current && this.#objectUrl) {
      this.#audio.currentTime = 0;
      void this.#audio.play().catch(() => {});
      this.#onSongStarted(this.current, false);
      return;
    }

    for (let attempt = 0; attempt < NEXT_SONG_ATTEMPTS; attempt++) {
      const next = this.#takeNext();
      if (!next) break;
      const result = await this.#playCore(next, true);
      if (result !== 'failed') return;
      this.#plannedNext = null;
    }
  }

  async #previous(): Promise<void> {
    // Like most players: Previous restarts the song unless it has only just begun.
    if (this.#objectUrl && this.#audio.currentTime > RESTART_THRESHOLD) {
      this.#audio.currentTime = 0;
      return;
    }
    const previous = this.#history[0];
    if (!previous) return;
    // Remove it only once it actually plays, so a failed download doesn't lose the entry.
    if ((await this.#playCore(previous, false)) === 'played' && this.#history[0]?.id === previous.id) {
      this.#history.shift();
    }
  }

  #onEnded(): void {
    if (!this.#objectUrl) return; // the silent unlock clip
    if (this.sleepMode === 'endOfSong') {
      this.cancelSleepTimer();
      return;
    }
    void this.#advance(false);
  }

  // ---- Choosing the next song ----

  #takeNext(): Song | null {
    if (this.queue.length > 0) {
      const [first, ...rest] = this.queue;
      this.queue = rest;
      return first;
    }
    if (this.#plannedNext && this.#isCandidate(this.#plannedNext)) return this.#plannedNext;
    return this.#pickFromMode();
  }

  #refreshUpNext(): void {
    if (!this.#plannedNext || !this.#isCandidate(this.#plannedNext)) this.#plannedNext = this.#pickFromMode();
    this.upNext = this.queue[0] ?? this.#plannedNext;
    if (this.upNext && settings.preloadNext) preload(this.upNext.id);
  }

  get #effectiveModeGame(): string | null {
    return settings.modeGame ?? this.current?.game ?? null;
  }

  #isCandidate(song: Song): boolean {
    if (library.isBlocked(song)) return false;
    switch (this.mode) {
      case 'shuffleFavorites':
        return library.isFavorite(song) || !library.favoriteSongs.some((f) => !library.isBlocked(f));
      case 'shuffleGame':
      case 'gameInOrder':
        return song.game === this.#effectiveModeGame;
      default:
        return true;
    }
  }

  #pickFromMode(): Song | null {
    if (!library.loaded) return null;
    const game = this.#effectiveModeGame;

    if (this.mode === 'gameInOrder' && game) {
      const tracks = library.songsForGame(game).filter((s) => !library.isBlocked(s));
      if (tracks.length > 0) {
        const index = tracks.findIndex((s) => s.id === this.current?.id);
        return tracks[(index + 1) % tracks.length]; // wraps to the first track at the end
      }
    }

    const pool =
      this.mode === 'shuffleFavorites'
        ? library.favoriteSongs
        : this.mode === 'shuffleGame' && game
          ? library.songsForGame(game)
          : library.songs;

    let playable = pool.filter((s) => !library.isBlocked(s));
    if (playable.length === 0 && this.mode !== 'shuffleAll') playable = library.songs.filter((s) => !library.isBlocked(s));
    if (playable.length === 0) return null;

    // Avoid the current song and recent ones when there's anything else to choose.
    const recent = new Set(this.#recentIds);
    let fresh = playable.filter((s) => s.id !== this.current?.id && !recent.has(s.id));
    if (fresh.length === 0) fresh = playable.filter((s) => s.id !== this.current?.id);
    if (fresh.length === 0) fresh = playable;
    return fresh[Math.floor(Math.random() * fresh.length)];
  }

  // ---- Lock screen / notification controls ----

  #setupMediaSession(): void {
    const session = navigator.mediaSession;
    if (!session) return;
    const handlers: [MediaSessionAction, MediaSessionActionHandler][] = [
      ['play', () => this.togglePlayPause()],
      ['pause', () => this.#audio.pause()],
      ['nexttrack', () => this.next()],
      ['previoustrack', () => this.previous()],
      ['seekto', (d) => d.seekTime != null && (this.#audio.currentTime = d.seekTime)],
    ];
    for (const [action, handler] of handlers) {
      try {
        session.setActionHandler(action, handler);
      } catch {
        // action not supported on this browser
      }
    }
  }

  #updateMediaMetadata(): void {
    if (!navigator.mediaSession || !this.current) return;
    const art = new URL(this.current.art, location.href).href;
    navigator.mediaSession.metadata = new MediaMetadata({
      title: this.current.title,
      artist: this.current.game,
      album: 'RPGGamer Radio',
      artwork: [{ src: art, sizes: '400x400', type: 'image/webp' }],
    });
  }

  #lastPositionUpdate = 0;

  #updatePositionState(): void {
    const now = Date.now();
    if (!navigator.mediaSession?.setPositionState || now - this.#lastPositionUpdate < 1000) return;
    this.#lastPositionUpdate = now;
    const a = this.#audio;
    if (!Number.isFinite(a.duration) || a.duration <= 0) return;
    try {
      navigator.mediaSession.setPositionState({
        duration: a.duration,
        position: Math.min(a.currentTime, a.duration),
        playbackRate: a.playbackRate,
      });
    } catch {
      // ignore browsers with partial support
    }
  }
}

export const player = new Player();
