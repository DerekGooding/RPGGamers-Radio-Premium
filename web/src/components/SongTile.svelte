<script lang="ts">
  import type { Song } from '../lib/library.svelte';
  import { library } from '../lib/library.svelte';
  import { player } from '../lib/player.svelte';
  import { toggleFavorite, ui } from '../lib/ui.svelte';
  import Icon from './Icon.svelte';

  let { song }: { song: Song } = $props();
  let playing = $derived(player.current?.id === song.id);
  let favorite = $derived(library.favorites.has(song.id));
  let blocked = $derived(library.blocked.has(song.id));
</script>

<div class="tile" class:playing class:blocked>
  <button class="art" onclick={() => player.play(song)} aria-label="Play {song.title}">
    <img src={song.art} alt="" loading="lazy" decoding="async" />
    {#if playing}<span class="badge"><Icon name="queue" size={14} /> Playing</span>{/if}
  </button>
  <div class="info">
    <div class="text">
      <div class="title">{song.title}</div>
      <div class="game">{song.game}</div>
    </div>
    <button class="icon-btn" class:on={favorite} onclick={() => toggleFavorite(song)} aria-label="Favorite">
      <Icon name={favorite ? 'star' : 'starOutline'} size={20} />
    </button>
    <button class="icon-btn" onclick={() => (ui.menuSong = song)} aria-label="More">
      <Icon name="more" size={20} />
    </button>
  </div>
</div>

<style>
  .tile {
    display: flex;
    flex-direction: column;
    min-width: 0;
    border-radius: 14px;
    background: var(--card);
    overflow: hidden;
    border: 2px solid transparent;
  }
  .tile.playing {
    border-color: var(--accent);
  }
  .tile.blocked {
    opacity: 0.45;
  }
  .art {
    position: relative;
    flex: 1;
    min-height: 0;
    padding: 0;
    border: 0;
    background: var(--card-strong);
    cursor: pointer;
  }
  .art img {
    width: 100%;
    height: 100%;
    object-fit: cover;
    display: block;
  }
  .badge {
    position: absolute;
    top: 8px;
    left: 8px;
    display: flex;
    align-items: center;
    gap: 4px;
    padding: 3px 8px;
    border-radius: 8px;
    font-size: 11px;
    background: var(--accent);
    color: var(--on-accent);
  }
  .info {
    display: flex;
    align-items: center;
    padding: 6px 2px 6px 10px;
    gap: 0;
  }
  .text {
    flex: 1;
    min-width: 0;
  }
  .title,
  .game {
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }
  .title {
    font-weight: 600;
    font-size: 14px;
  }
  .game {
    font-size: 12px;
    color: var(--text-2);
  }
</style>
