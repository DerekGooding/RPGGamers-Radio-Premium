import { SvelteMap, SvelteSet } from 'svelte/reactivity';
import { saveSettings, settings } from './settings.svelte';

export interface Song {
  id: number;
  game: string;
  title: string;
  /** URL of the game's art. */
  art: string;
}

interface LibraryFile {
  games: string[];
  art: string[];
  songs: [number, number, string][];
}

const base = import.meta.env.BASE_URL;

class Library {
  songs: Song[] = $state.raw([]);
  loaded = $state(false);
  error = $state('');

  favorites = new SvelteSet<number>(settings.favorites);
  blocked = new SvelteSet<number>(settings.blocked);
  playCounts = new SvelteMap<number, number>(
    Object.entries(settings.playCounts).map(([id, n]) => [Number(id), n]),
  );

  #byId = new Map<number, Song>();
  #byGame = new Map<string, Song[]>();

  async load(): Promise<void> {
    try {
      const response = await fetch(`${base}generated/library.json`);
      if (!response.ok) throw new Error(`HTTP ${response.status}`);
      const data = (await response.json()) as LibraryFile;
      const songs = data.songs.map(([id, g, title]) => ({
        id,
        game: data.games[g],
        title,
        art: `${base}generated/art/${data.art[g]}`,
      }));

      for (const song of songs) {
        this.#byId.set(song.id, song);
        const list = this.#byGame.get(song.game);
        if (list) list.push(song);
        else this.#byGame.set(song.game, [song]);
      }
      for (const list of this.#byGame.values()) list.sort((a, b) => a.id - b.id);

      this.songs = songs;
      this.loaded = true;
    } catch (e) {
      this.error = `Couldn't load the song list (${e instanceof Error ? e.message : e}).`;
    }
  }

  find(id: number | null | undefined): Song | undefined {
    return id == null ? undefined : this.#byId.get(id);
  }

  songsForGame(game: string): Song[] {
    return this.#byGame.get(game) ?? [];
  }

  get games(): string[] {
    return [...this.#byGame.keys()];
  }

  /** Favorites in the order they were added. */
  get favoriteSongs(): Song[] {
    return [...this.favorites].map((id) => this.#byId.get(id)).filter((s): s is Song => !!s);
  }

  isFavorite = (song: Song) => this.favorites.has(song.id);
  isBlocked = (song: Song) => this.blocked.has(song.id);
  playCount = (song: Song) => this.playCounts.get(song.id) ?? 0;

  toggleFavorite(song: Song): void {
    if (this.favorites.has(song.id)) this.favorites.delete(song.id);
    else this.favorites.add(song.id);
    this.#persist();
  }

  toggleBlocked(song: Song): void {
    if (this.blocked.has(song.id)) this.blocked.delete(song.id);
    else this.blocked.add(song.id);
    this.#persist();
  }

  recordPlay(song: Song): void {
    this.playCounts.set(song.id, this.playCount(song) + 1);
    this.#persist();
  }

  clearFavorites(): void {
    this.favorites.clear();
    this.#persist();
  }

  /** Same JSON shape as the desktop app's export, so files move between the two. */
  exportJson(): string {
    return JSON.stringify({ Favorites: [...this.favorites], Blocked: [...this.blocked] }, null, 2);
  }

  /** Merges favorites and blocked songs from an exported file (desktop or web). */
  importJson(text: string): { favorites: number; blocked: number } {
    const data = JSON.parse(text) as { Favorites?: number[]; Blocked?: number[] };
    let favorites = 0;
    let blocked = 0;
    for (const id of data.Favorites ?? []) {
      if (this.#byId.has(id) && !this.favorites.has(id)) {
        this.favorites.add(id);
        favorites++;
      }
    }
    for (const id of data.Blocked ?? []) {
      if (this.#byId.has(id) && !this.blocked.has(id)) {
        this.blocked.add(id);
        blocked++;
      }
    }
    this.#persist();
    return { favorites, blocked };
  }

  #persist(): void {
    settings.favorites = [...this.favorites];
    settings.blocked = [...this.blocked];
    settings.playCounts = Object.fromEntries(this.playCounts);
    saveSettings();
  }
}

export const library = new Library();
