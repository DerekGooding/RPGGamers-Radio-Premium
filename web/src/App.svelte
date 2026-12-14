<script lang="ts">
  import Icon, { type IconName } from './components/Icon.svelte';
  import MiniPlayer from './components/MiniPlayer.svelte';
  import SongMenu from './components/SongMenu.svelte';
  import TokenDialog from './components/TokenDialog.svelte';
  import { library } from './lib/library.svelte';
  import { player } from './lib/player.svelte';
  import { token } from './lib/token.svelte';
  import { showToast, ui } from './lib/ui.svelte';
  import Favorites from './pages/Favorites.svelte';
  import NowPlaying from './pages/NowPlaying.svelte';
  import Settings from './pages/Settings.svelte';
  import Songs from './pages/Songs.svelte';

  type Route = 'now' | 'songs' | 'favorites' | 'settings';
  const tabs: { route: Route; label: string; icon: IconName }[] = [
    { route: 'now', label: 'Playing', icon: 'home' },
    { route: 'songs', label: 'Songs', icon: 'library' },
    { route: 'favorites', label: 'Favorites', icon: 'star' },
    { route: 'settings', label: 'Settings', icon: 'settings' },
  ];

  // Hash routes (#/songs) work on GitHub Pages without any server setup.
  function routeFromHash(): Route {
    const r = location.hash.replace(/^#\/?/, '') as Route;
    return tabs.some((t) => t.route === r) ? r : 'now';
  }
  let route = $state(routeFromHash());
  function go(to: Route) {
    location.hash = to === 'now' ? '/' : `/${to}`;
  }

  // Playback errors from the player show as a toast.
  $effect(() => {
    if (player.message) {
      showToast(player.message);
      player.message = '';
    }
  });

  function onKey(e: KeyboardEvent) {
    const target = e.target as HTMLElement;
    if (target.closest('input, select, textarea, button')) return;
    if (e.code === 'Space') {
      e.preventDefault();
      player.togglePlayPause();
    } else if (e.code === 'ArrowRight' && e.altKey) player.next();
    else if (e.code === 'ArrowLeft' && e.altKey) player.previous();
  }

  void library.load();
</script>

<svelte:window onhashchange={() => (route = routeFromHash())} onkeydown={onKey} />

<div class="app">
  <nav class="rail" aria-label="Main">
    {#each tabs as tab (tab.route)}
      <button class:active={route === tab.route} onclick={() => go(tab.route)} aria-current={route === tab.route}>
        <Icon name={tab.icon} />
        <span>{tab.label}</span>
      </button>
    {/each}
  </nav>

  <main>
    {#if route === 'now'}
      <NowPlaying />
    {:else if route === 'songs'}
      <Songs />
    {:else if route === 'favorites'}
      <Favorites />
    {:else}
      <Settings
        onShowBlocked={() => {
          ui.search = '';
          ui.songsFilter = 'blocked';
          go('songs');
        }}
      />
    {/if}
  </main>

  <div class="player"><MiniPlayer onOpen={() => go('now')} /></div>

  <nav class="tabs" aria-label="Main">
    {#each tabs as tab (tab.route)}
      <button class:active={route === tab.route} onclick={() => go(tab.route)} aria-current={route === tab.route}>
        <Icon name={tab.icon} />
        <span>{tab.label}</span>
      </button>
    {/each}
  </nav>
</div>

<SongMenu />
{#if token.prompting}<TokenDialog />{/if}
{#if ui.toast}<div class="toast" role="status">{ui.toast}</div>{/if}

<style>
  .app {
    height: 100dvh;
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    grid-template-rows: 1fr auto auto;
    grid-template-areas: 'main' 'player' 'tabs';
  }
  main {
    grid-area: main;
    min-height: 0;
    min-width: 0;
    display: flex;
    flex-direction: column;
    padding-top: env(safe-area-inset-top);
  }
  .player {
    grid-area: player;
  }
  .rail {
    display: none;
  }
  .tabs {
    grid-area: tabs;
    display: flex;
    background: var(--surface);
    border-top: 1px solid var(--border);
    padding-bottom: env(safe-area-inset-bottom);
  }
  nav button {
    flex: 1;
    display: flex;
    flex-direction: column;
    align-items: center;
    gap: 2px;
    padding: 8px 4px 6px;
    border: 0;
    background: none;
    color: var(--text-2);
    font: inherit;
    font-size: 11px;
    cursor: pointer;
  }
  nav button.active {
    color: var(--accent-text);
  }

  /* Wider screens: a side rail instead of bottom tabs. */
  @media (min-width: 760px) {
    .app {
      grid-template-columns: 84px minmax(0, 1fr);
      grid-template-rows: 1fr auto;
      grid-template-areas: 'rail main' 'player player';
    }
    .tabs {
      display: none;
    }
    .rail {
      grid-area: rail;
      display: flex;
      flex-direction: column;
      gap: 4px;
      padding: 12px 6px;
      background: var(--surface);
      border-right: 1px solid var(--border);
    }
    .rail button {
      flex: 0;
      border-radius: 10px;
      padding: 10px 4px;
    }
    .rail button.active {
      background: var(--accent-soft);
    }
  }

  .toast {
    position: fixed;
    left: 50%;
    bottom: calc(150px + env(safe-area-inset-bottom));
    transform: translateX(-50%);
    max-width: calc(100% - 32px);
    padding: 10px 16px;
    border-radius: 10px;
    background: var(--toast);
    color: var(--toast-text);
    font-size: 14px;
    z-index: 60;
    box-shadow: 0 6px 20px rgb(0 0 0 / 0.3);
  }
</style>
