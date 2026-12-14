<script lang="ts">
  import type { Song } from '../lib/library.svelte';
  import { library } from '../lib/library.svelte';
  import { player } from '../lib/player.svelte';
  import { toggleFavorite, ui } from '../lib/ui.svelte';
  import Icon from './Icon.svelte';

  let { song, showGame = true }: { song: Song; showGame?: boolean } = $props();
  let playing = $derived(player.current?.id === song.id);
  let favorite = $derived(library.favorites.has(song.id));
  let blocked = $derived(library.blocked.has(song.id));
  let plays = $derived(library.playCounts.get(song.id) ?? 0);
</script>

<div class="row" class:playing class:blocked>
  <button class="main" onclick={() => player.play(song)}>
    <img src={song.art} alt="" loading="lazy" decoding="async" />
    <span class="text">
      <span class="title">{song.title}</span>
      {#if showGame}<span class="game">{song.game}</span>{/if}
    </span>
    {#if plays > 0}<span class="plays">{plays} {plays === 1 ? 'play' : 'plays'}</span>{/if}
  </button>
  <button class="icon-btn" class:on={favorite} onclick={() => toggleFavorite(song)} aria-label="Favorite">
    <Icon name={favorite ? 'star' : 'starOutline'} size={20} />
  </button>
  <button class="icon-btn" onclick={() => (ui.menuSong = song)} aria-label="More">
    <Icon name="more" size={20} />
  </button>
</div>

<style>
  .row {
    display: flex;
    align-items: center;
    min-width: 0;
    border-radius: 10px;
  }
  .row.playing {
    background: var(--accent-soft);
  }
  .row.playing .title {
    font-weight: 700;
    color: var(--accent-text);
  }
  .row.blocked {
    opacity: 0.45;
  }
  .main {
    flex: 1;
    min-width: 0;
    display: flex;
    align-items: center;
    gap: 12px;
    padding: 4px 6px;
    border: 0;
    background: none;
    color: inherit;
    text-align: left;
    cursor: pointer;
    font: inherit;
  }
  img {
    width: 44px;
    height: 44px;
    border-radius: 6px;
    object-fit: cover;
    background: var(--card-strong);
    flex-shrink: 0;
  }
  .text {
    flex: 1;
    min-width: 0;
    display: flex;
    flex-direction: column;
  }
  .title,
  .game {
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }
  .game {
    font-size: 13px;
    color: var(--text-2);
  }
  .plays {
    font-size: 12px;
    color: var(--text-3);
    white-space: nowrap;
  }
</style>
