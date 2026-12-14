<script lang="ts">
  import Icon from '../components/Icon.svelte';
  import { library } from '../lib/library.svelte';
  import { player } from '../lib/player.svelte';
  import type { PlaybackMode } from '../lib/settings.svelte';
  import { formatTime, toggleBlocked, toggleFavorite, ui } from '../lib/ui.svelte';

  let song = $derived(player.current);
  let favorite = $derived(song ? library.favorites.has(song.id) : false);

  const modes: { value: PlaybackMode; label: string }[] = [
    { value: 'shuffleAll', label: 'Shuffle all' },
    { value: 'shuffleFavorites', label: 'Shuffle favorites' },
    { value: 'shuffleGame', label: 'Shuffle this game' },
    { value: 'gameInOrder', label: 'This game in order' },
  ];

  function setMode(value: PlaybackMode) {
    // Game modes follow the game that's playing now.
    if ((value === 'shuffleGame' || value === 'gameInOrder') && player.current) player.modeGame = player.current.game;
    player.mode = value;
  }

  function onSleep(value: string) {
    if (value === 'off') player.cancelSleepTimer();
    else if (value === 'end') player.sleepAtEndOfSong();
    else player.setSleepTimer(Number(value));
  }
</script>

<div class="page">
  {#if song}
    <div class="backdrop" style:background-image="url('{song.art}')"></div>
  {/if}

  <div class="hero">
    <div class="art">
      {#if song}<img src={song.art} alt="" />{:else}<Icon name="album" size={96} />{/if}
    </div>

    <div class="details">
      {#if song}
        <h1>{song.game}</h1>
        <h2>{song.title}</h2>
        <div class="seek">
          <span>{formatTime(player.position)}</span>
          <input
            type="range"
            min="0"
            max="1"
            step="0.001"
            value={player.duration > 0 ? player.position / player.duration : 0}
            oninput={(e) => player.seek(Number(e.currentTarget.value))}
            aria-label="Seek"
          />
          <span>{formatTime(player.duration)}</span>
        </div>

        <div class="transport">
          <button class="icon-btn big" onclick={() => player.previous()} aria-label="Previous">
            <Icon name="previous" size={32} />
          </button>
          <button class="play" onclick={() => player.togglePlayPause()} aria-label={player.isPlaying ? 'Pause' : 'Play'}>
            {#if player.isLoading}<span class="spinner"></span>{:else}<Icon
                name={player.isPlaying ? 'pause' : 'play'}
                size={36}
              />{/if}
          </button>
          <button class="icon-btn big" onclick={() => player.next()} aria-label="Next">
            <Icon name="next" size={32} />
          </button>
        </div>

        <div class="chips">
          <button class="chip" class:active={favorite} onclick={() => toggleFavorite(song)}>
            <Icon name={favorite ? 'star' : 'starOutline'} size={18} />
            {favorite ? 'Favorited' : 'Favorite'}
          </button>
          <button class="chip" onclick={() => toggleBlocked(song)}>
            <Icon name="block" size={18} /> Block
          </button>
          <button class="chip" onclick={() => player.playGame(song.game)}>
            <Icon name="album" size={18} /> Play this game
          </button>
          <button class="chip" class:active={player.repeatOne} onclick={() => (player.repeatOne = !player.repeatOne)}>
            <Icon name="repeatOne" size={18} /> Repeat one
          </button>
        </div>
      {:else}
        <h1>RPGGamer Radio</h1>
        <p class="muted">Press play to start the radio, or pick a song from Songs.</p>
        <button class="btn primary start" onclick={() => player.next()}><Icon name="play" /> Start radio</button>
      {/if}

      <div class="options">
        <label>
          <Icon name="shuffle" size={18} />
          <select value={player.mode} onchange={(e) => setMode(e.currentTarget.value as PlaybackMode)}>
            {#each modes as m (m.value)}<option value={m.value}>{m.label}</option>{/each}
          </select>
        </label>
        <label>
          <Icon name="sleep" size={18} />
          <select value={player.sleepMode === 'off' ? 'off' : ''} onchange={(e) => onSleep(e.currentTarget.value)}>
            <option value="off">Sleep timer off</option>
            {#if player.sleepMode !== 'off'}<option value="" disabled>{player.sleepStatus}</option>{/if}
            <option value="15">Sleep in 15 minutes</option>
            <option value="30">Sleep in 30 minutes</option>
            <option value="60">Sleep in 1 hour</option>
            <option value="90">Sleep in 90 minutes</option>
            <option value="end">Stop after this song</option>
          </select>
        </label>
      </div>
      {#if player.mode !== 'shuffleAll'}<p class="muted small">{player.modeText}</p>{/if}
    </div>
  </div>

  <section>
    <div class="section-head">
      <h3>Up next</h3>
      {#if player.queue.length > 0}<button class="link" onclick={() => player.clearQueue()}>Clear queue</button>{/if}
    </div>
    {#if player.queue.length > 0}
      <ol class="queue">
        {#each player.queue as q (q.id)}
          <li>
            <button class="queue-item" onclick={() => player.play(q)}>
              <span class="q-title">{q.title}</span> <span class="muted">– {q.game}</span>
            </button>
            <button class="icon-btn" onclick={() => player.removeFromQueue(q)} aria-label="Remove from queue">
              <Icon name="close" size={18} />
            </button>
          </li>
        {/each}
      </ol>
    {:else if player.upNext}
      <button class="queue-item single" onclick={() => player.upNext && (ui.menuSong = player.upNext)}>
        <span class="q-title">{player.upNext.title}</span> <span class="muted">– {player.upNext.game}</span>
      </button>
      <p class="muted small">Use a song's ⋮ menu to play it next or add it to the queue.</p>
    {/if}
  </section>

  {#if player.recentlyPlayed.length > 1}
    <section>
      <h3>Recently played</h3>
      <div class="recent">
        {#each player.recentlyPlayed.slice(1) as r (r.id)}
          <button class="recent-card" onclick={() => player.play(r)}>
            <img src={r.art} alt="" loading="lazy" />
            <span class="r-title">{r.title}</span>
            <span class="r-game">{r.game}</span>
          </button>
        {/each}
      </div>
    </section>
  {/if}
</div>

<style>
  .page {
    position: relative;
    overflow-y: auto;
    flex: 1;
    padding: 20px 16px 24px;
    isolation: isolate;
  }
  .backdrop {
    position: absolute;
    inset: 0;
    z-index: -1;
    background-size: cover;
    background-position: center;
    filter: blur(50px) saturate(1.3);
    opacity: 0.25;
    transform: scale(1.2);
    pointer-events: none;
  }
  .hero {
    display: flex;
    gap: 28px;
    align-items: flex-start;
  }
  .art {
    width: min(340px, 38vw);
    aspect-ratio: 1;
    border-radius: 18px;
    overflow: hidden;
    background: var(--card-strong);
    display: grid;
    place-items: center;
    color: var(--text-3);
    flex-shrink: 0;
    box-shadow: 0 10px 30px rgb(0 0 0 / 0.3);
  }
  .art img {
    width: 100%;
    height: 100%;
    object-fit: cover;
  }
  .details {
    flex: 1;
    min-width: 0;
  }
  h1 {
    font-size: clamp(22px, 4vw, 40px);
    margin: 0;
    line-height: 1.15;
  }
  h2 {
    font-size: clamp(16px, 2.6vw, 26px);
    font-weight: 400;
    margin: 6px 0 14px;
  }
  .seek {
    display: flex;
    align-items: center;
    gap: 10px;
    font-size: 12px;
    color: var(--text-2);
    font-variant-numeric: tabular-nums;
  }
  .seek input {
    flex: 1;
  }
  .transport {
    display: flex;
    align-items: center;
    gap: 18px;
    margin: 10px 0 16px;
  }
  .play {
    width: 64px;
    height: 64px;
    border-radius: 50%;
    border: 0;
    display: grid;
    place-items: center;
    background: var(--accent);
    color: var(--on-accent);
    cursor: pointer;
  }
  .spinner {
    width: 28px;
    height: 28px;
    border-radius: 50%;
    border: 3px solid currentColor;
    border-right-color: transparent;
    animation: spin 0.8s linear infinite;
  }
  @keyframes spin {
    to {
      transform: rotate(360deg);
    }
  }
  .chips {
    display: flex;
    flex-wrap: wrap;
    gap: 8px;
  }
  .options {
    display: flex;
    flex-wrap: wrap;
    gap: 10px;
    margin-top: 14px;
  }
  .options label {
    display: flex;
    align-items: center;
    gap: 6px;
    color: var(--text-2);
  }
  .start {
    margin-top: 8px;
  }
  section {
    margin-top: 26px;
  }
  .section-head {
    display: flex;
    align-items: center;
    justify-content: space-between;
  }
  h3 {
    margin: 0 0 8px;
    font-size: 17px;
  }
  .queue {
    list-style: none;
    margin: 0;
    padding: 0;
  }
  .queue li {
    display: flex;
    align-items: center;
  }
  .queue-item {
    flex: 1;
    min-width: 0;
    border: 0;
    background: none;
    color: inherit;
    font: inherit;
    text-align: left;
    padding: 6px 0;
    cursor: pointer;
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }
  .queue-item.single {
    width: 100%;
  }
  .recent {
    display: flex;
    gap: 10px;
    overflow-x: auto;
    padding-bottom: 6px;
  }
  .recent-card {
    width: 120px;
    flex-shrink: 0;
    display: flex;
    flex-direction: column;
    gap: 2px;
    border: 0;
    padding: 6px;
    border-radius: 10px;
    background: var(--card);
    color: inherit;
    font: inherit;
    text-align: left;
    cursor: pointer;
  }
  .recent-card img {
    width: 100%;
    aspect-ratio: 1.3;
    object-fit: cover;
    border-radius: 6px;
  }
  .r-title,
  .r-game {
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
    font-size: 12px;
  }
  .r-game {
    color: var(--text-2);
    font-size: 11px;
  }
  .muted {
    color: var(--text-2);
  }
  .small {
    font-size: 13px;
  }

  /* Phones: stack the art above the details and centre everything. */
  @media (max-width: 640px) {
    .hero {
      flex-direction: column;
      align-items: center;
      text-align: center;
      gap: 18px;
    }
    .art {
      width: min(78vw, 360px);
    }
    .details {
      width: 100%;
    }
    .transport,
    .chips,
    .options {
      justify-content: center;
    }
  }
</style>
