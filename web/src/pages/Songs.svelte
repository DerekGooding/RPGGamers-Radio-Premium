<script lang="ts">
  import Icon from '../components/Icon.svelte';
  import SongRow from '../components/SongRow.svelte';
  import SongTile from '../components/SongTile.svelte';
  import VirtualGrid from '../components/VirtualGrid.svelte';
  import { library, type Song } from '../lib/library.svelte';
  import { player } from '../lib/player.svelte';
  import { saveSettings, settings, type SongViewMode } from '../lib/settings.svelte';
  import { ui, type SongFilter } from '../lib/ui.svelte';

  const filters: { value: SongFilter; label: string }[] = [
    { value: 'all', label: 'All' },
    { value: 'favorites', label: 'Favorites' },
    { value: 'blocked', label: 'Blocked' },
    { value: 'notPlayed', label: 'Not played yet' },
    { value: 'mostPlayed', label: 'Most played' },
  ];

  const views: { value: SongViewMode; icon: 'grid' | 'list' | 'album'; label: string }[] = [
    { value: 'tiles', icon: 'grid', label: 'Tiles' },
    { value: 'list', icon: 'list', label: 'List' },
    { value: 'byGame', icon: 'album', label: 'By game' },
  ];

  // Typing re-filters 4,500 songs: wait for a short pause instead of every keystroke.
  let input = $state(ui.search);
  let timer: ReturnType<typeof setTimeout> | undefined;
  function onInput(value: string) {
    input = value;
    clearTimeout(timer);
    timer = setTimeout(() => (ui.search = value), 200);
  }

  let results = $derived.by(() => {
    let songs: Song[] = library.songs;
    const term = ui.search.trim().toLocaleLowerCase();
    if (term) songs = songs.filter((s) => s.title.toLocaleLowerCase().includes(term) || s.game.toLocaleLowerCase().includes(term));

    switch (ui.songsFilter) {
      case 'favorites':
        return songs.filter((s) => library.favorites.has(s.id));
      case 'blocked':
        return songs.filter((s) => library.blocked.has(s.id));
      case 'notPlayed':
        return songs.filter((s) => !library.playCounts.has(s.id));
      case 'mostPlayed':
        return songs
          .filter((s) => library.playCounts.has(s.id))
          .sort((a, b) => (library.playCounts.get(b.id) ?? 0) - (library.playCounts.get(a.id) ?? 0));
      default:
        return songs;
    }
  });

  let groups = $derived.by(() => {
    if (settings.songsViewMode !== 'byGame') return [];
    const byGame = new Map<string, Song[]>();
    for (const song of results) {
      const list = byGame.get(song.game);
      if (list) list.push(song);
      else byGame.set(song.game, [song]);
    }
    return [...byGame.entries()]
      .sort(([a], [b]) => a.localeCompare(b, undefined, { sensitivity: 'base' }))
      .map(([game, songs]) => ({ game, songs: songs.sort((a, b) => a.id - b.id) }));
  });

  let expanded = $state(new Set<string>());
  function toggleGroup(game: string) {
    const next = new Set(expanded);
    if (next.has(game)) next.delete(game);
    else next.add(game);
    expanded = next;
  }
  // Searching usually means looking for something specific: open every matching game.
  let searching = $derived(ui.search.trim().length > 0);

  function setView(value: SongViewMode) {
    settings.songsViewMode = value;
    saveSettings();
  }

  let countText = $derived(results.length === 1 ? '1 song' : `${results.length.toLocaleString()} songs`);
</script>

<div class="page">
  <div class="toolbar">
    <label class="search">
      <Icon name="search" size={20} />
      <input
        type="search"
        value={input}
        oninput={(e) => onInput(e.currentTarget.value)}
        placeholder="Search songs or games"
        aria-label="Search"
      />
      {#if input}
        <button class="icon-btn" onclick={() => onInput('')} aria-label="Clear search"><Icon name="close" size={18} /></button>
      {/if}
    </label>
    <div class="views" role="radiogroup" aria-label="View">
      {#each views as v (v.value)}
        <button
          class="icon-btn"
          class:selected={settings.songsViewMode === v.value}
          role="radio"
          aria-checked={settings.songsViewMode === v.value}
          aria-label={v.label}
          title={v.label}
          onclick={() => setView(v.value)}
        >
          <Icon name={v.icon} size={22} />
        </button>
      {/each}
    </div>
  </div>

  <div class="filters">
    {#each filters as f (f.value)}
      <button class="chip" class:active={ui.songsFilter === f.value} onclick={() => (ui.songsFilter = f.value)}>
        {f.label}
      </button>
    {/each}
    <span class="count">{countText}</span>
  </div>

  {#if !library.loaded}
    <p class="muted pad">{library.error || 'Loading songs…'}</p>
  {:else if settings.songsViewMode === 'tiles'}
    <VirtualGrid items={results} rowHeight={236} minItemWidth={160} gap={10} key={(s) => s.id}>
      {#snippet item(song)}<SongTile {song} />{/snippet}
      {#snippet empty()}<p class="muted pad">No songs match.</p>{/snippet}
    </VirtualGrid>
  {:else if settings.songsViewMode === 'list'}
    <VirtualGrid items={results} rowHeight={56} key={(s) => s.id}>
      {#snippet item(song)}<SongRow {song} />{/snippet}
      {#snippet empty()}<p class="muted pad">No songs match.</p>{/snippet}
    </VirtualGrid>
  {:else}
    <div class="groups">
      {#each groups as group (group.game)}
        {@const open = searching || expanded.has(group.game)}
        <div class="group">
          <div class="group-head">
            <button class="group-toggle" onclick={() => toggleGroup(group.game)} aria-expanded={open}>
              <img src={group.songs[0].art} alt="" loading="lazy" />
              <span class="g-name">{group.game}</span>
              <span class="muted g-count">{group.songs.length}</span>
              <span class="chev" class:open><Icon name="expand" size={20} /></span>
            </button>
            <button class="icon-btn" onclick={() => player.playGame(group.game)} aria-label="Play soundtrack" title="Play soundtrack">
              <Icon name="play" size={22} />
            </button>
          </div>
          {#if open}
            <div class="group-songs">
              {#each group.songs as song (song.id)}<SongRow {song} showGame={false} />{/each}
            </div>
          {/if}
        </div>
      {:else}
        <p class="muted pad">No songs match.</p>
      {/each}
    </div>
  {/if}
</div>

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
    gap: 8px;
    align-items: center;
  }
  .search {
    flex: 1;
    min-width: 0;
    display: flex;
    align-items: center;
    gap: 8px;
    padding: 0 6px 0 12px;
    border-radius: 12px;
    background: var(--card);
    border: 1px solid var(--border);
    color: var(--text-2);
  }
  .search input {
    flex: 1;
    min-width: 0;
    border: 0;
    background: none;
    padding: 10px 0;
    outline: none;
  }
  .views {
    display: flex;
  }
  .filters {
    display: flex;
    gap: 6px;
    align-items: center;
    overflow-x: auto;
    padding: 10px 0;
    scrollbar-width: none;
  }
  .count {
    margin-left: auto;
    padding-left: 8px;
    font-size: 13px;
    color: var(--text-2);
    white-space: nowrap;
  }
  .groups {
    flex: 1;
    min-height: 0;
    overflow-y: auto;
    padding-bottom: 12px;
  }
  .group-head {
    display: flex;
    align-items: center;
  }
  .group-toggle {
    flex: 1;
    min-width: 0;
    display: flex;
    align-items: center;
    gap: 12px;
    padding: 6px;
    border: 0;
    border-radius: 10px;
    background: none;
    color: inherit;
    font: inherit;
    text-align: left;
    cursor: pointer;
  }
  .group-toggle:hover {
    background: var(--hover);
  }
  .group-toggle img {
    width: 40px;
    height: 40px;
    border-radius: 6px;
    object-fit: cover;
  }
  .g-name {
    flex: 1;
    min-width: 0;
    font-weight: 600;
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }
  .g-count {
    font-size: 13px;
  }
  .chev {
    transition: transform 0.15s;
    color: var(--text-2);
  }
  .chev.open {
    transform: rotate(180deg);
  }
  .group-songs {
    padding: 0 0 8px 20px;
  }
  .muted {
    color: var(--text-2);
  }
  .pad {
    padding: 16px 4px;
  }
</style>
