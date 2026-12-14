<script lang="ts">
  import Icon from '../components/Icon.svelte';
  import SongRow from '../components/SongRow.svelte';
  import SongTile from '../components/SongTile.svelte';
  import VirtualGrid from '../components/VirtualGrid.svelte';
  import { library } from '../lib/library.svelte';
  import { player } from '../lib/player.svelte';
  import { settings } from '../lib/settings.svelte';

  let favorites = $derived(library.favoriteSongs);

  function shuffleFavorites() {
    player.mode = 'shuffleFavorites';
    player.next();
  }
</script>

<div class="page">
  <div class="toolbar">
    <button class="btn primary" onclick={shuffleFavorites} disabled={favorites.length === 0}>
      <Icon name="shuffle" size={20} /> Shuffle favorites
    </button>
    <span class="muted">{favorites.length === 1 ? '1 song' : `${favorites.length} songs`}</span>
  </div>

  {#if settings.songsViewMode === 'tiles'}
    <VirtualGrid items={favorites} rowHeight={236} minItemWidth={160} gap={10} key={(s) => s.id}>
      {#snippet item(song)}<SongTile {song} />{/snippet}
      {#snippet empty()}{@render none()}{/snippet}
    </VirtualGrid>
  {:else}
    <VirtualGrid items={favorites} rowHeight={56} key={(s) => s.id}>
      {#snippet item(song)}<SongRow {song} />{/snippet}
      {#snippet empty()}{@render none()}{/snippet}
    </VirtualGrid>
  {/if}
</div>

{#snippet none()}
  <div class="empty">
    <Icon name="starOutline" size={48} />
    <p>No favorites yet.</p>
    <p class="muted">Tap the star on any song to add it here.</p>
  </div>
{/snippet}

<style>
  .page {
    flex: 1;
    min-height: 0;
    display: flex;
    flex-direction: column;
    padding: 12px 12px 0;
  }
  .toolbar {
    display: flex;
    align-items: center;
    gap: 14px;
    padding-bottom: 12px;
  }
  .muted {
    color: var(--text-2);
  }
  .empty {
    display: flex;
    flex-direction: column;
    align-items: center;
    padding: 48px 16px;
    color: var(--text-2);
    text-align: center;
  }
  .empty p {
    margin: 6px 0 0;
  }
</style>
