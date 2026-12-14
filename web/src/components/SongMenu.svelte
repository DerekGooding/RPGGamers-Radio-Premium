<script lang="ts">
  import { library } from '../lib/library.svelte';
  import { player } from '../lib/player.svelte';
  import { showToast, toggleBlocked, toggleFavorite, ui } from '../lib/ui.svelte';
  import Icon, { type IconName } from './Icon.svelte';

  // Action sheet for one song: the web version of the desktop right-click menu.
  let song = $derived(ui.menuSong);

  function run(action: () => void) {
    action();
    ui.menuSong = null;
  }

  let actions = $derived.by(() => {
    if (!song) return [];
    const s = song;
    const list: { icon: IconName; label: string; run: () => void }[] = [
      { icon: 'play', label: 'Play', run: () => player.play(s) },
      { icon: 'next', label: 'Play next', run: () => (player.playNext(s), showToast('Playing next')) },
      { icon: 'queue', label: 'Add to queue', run: () => (player.addToQueue(s), showToast('Added to queue')) },
      {
        icon: library.favorites.has(s.id) ? 'star' : 'starOutline',
        label: library.favorites.has(s.id) ? 'Remove from favorites' : 'Add to favorites',
        run: () => toggleFavorite(s),
      },
      { icon: 'album', label: "Play this game's soundtrack", run: () => player.playGame(s.game) },
      {
        icon: 'block',
        label: library.blocked.has(s.id) ? 'Unblock' : 'Block (never play again)',
        run: () => toggleBlocked(s),
      },
    ];
    return list;
  });
</script>

{#if song}
  <div class="backdrop" onclick={() => (ui.menuSong = null)} role="presentation"></div>
  <div class="sheet" role="dialog" aria-label="Song actions">
    <div class="head">
      <img src={song.art} alt="" />
      <div class="text">
        <div class="title">{song.title}</div>
        <div class="game">{song.game}</div>
      </div>
    </div>
    {#each actions as action (action.label)}
      <button class="item" onclick={() => run(action.run)}>
        <Icon name={action.icon} size={22} />
        {action.label}
      </button>
    {/each}
    <button class="item cancel" onclick={() => (ui.menuSong = null)}>Cancel</button>
  </div>
{/if}

<style>
  .backdrop {
    position: fixed;
    inset: 0;
    background: rgb(0 0 0 / 0.45);
    z-index: 40;
  }
  .sheet {
    position: fixed;
    left: 50%;
    bottom: 0;
    transform: translateX(-50%);
    width: min(520px, 100%);
    z-index: 41;
    background: var(--surface);
    border-radius: 16px 16px 0 0;
    padding: 12px 8px calc(12px + env(safe-area-inset-bottom));
    box-shadow: 0 -8px 30px rgb(0 0 0 / 0.3);
  }
  .head {
    display: flex;
    gap: 12px;
    align-items: center;
    padding: 4px 12px 12px;
    border-bottom: 1px solid var(--border);
    margin-bottom: 6px;
  }
  .head img {
    width: 52px;
    height: 52px;
    border-radius: 8px;
    object-fit: cover;
  }
  .text {
    min-width: 0;
  }
  .title {
    font-weight: 600;
  }
  .game {
    font-size: 13px;
    color: var(--text-2);
  }
  .title,
  .game {
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }
  .item {
    display: flex;
    align-items: center;
    gap: 16px;
    width: 100%;
    padding: 12px;
    border: 0;
    border-radius: 10px;
    background: none;
    color: inherit;
    font: inherit;
    text-align: left;
    cursor: pointer;
  }
  .item:hover {
    background: var(--hover);
  }
  .cancel {
    justify-content: center;
    color: var(--text-2);
  }
</style>
