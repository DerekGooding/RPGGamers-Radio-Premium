<script lang="ts">
  import { player } from '../lib/player.svelte';
  import { saveSettings, settings } from '../lib/settings.svelte';
  import { formatTime } from '../lib/ui.svelte';
  import Icon from './Icon.svelte';

  // The playback bar shown on every page (like the desktop mini player).
  let { onOpen }: { onOpen: () => void } = $props();
  let song = $derived(player.current);
  let progress = $derived(player.duration > 0 ? player.position / player.duration : 0);

  function seek(e: PointerEvent & { currentTarget: HTMLDivElement }) {
    const rect = e.currentTarget.getBoundingClientRect();
    player.seek((e.clientX - rect.left) / rect.width);
  }

  function setVolume(value: number) {
    settings.volume = value;
    settings.isMuted = false;
    player.applyVolume();
    saveSettings();
  }

  function toggleMute() {
    settings.isMuted = !settings.isMuted;
    player.applyVolume();
    saveSettings();
  }
</script>

<div class="bar">
  <div
    class="progress"
    onpointerdown={seek}
    role="slider"
    tabindex="-1"
    aria-label="Seek"
    aria-valuemin={0}
    aria-valuemax={Math.round(player.duration)}
    aria-valuenow={Math.round(player.position)}
  >
    <div class="fill" style:width="{progress * 100}%"></div>
  </div>

  <div class="content">
    <button class="now" onclick={onOpen} disabled={!song}>
      {#if song}
        <img src={song.art} alt="" />
        <span class="text">
          <span class="title">{song.title}</span>
          <span class="game">{song.game}</span>
        </span>
      {:else}
        <span class="text"><span class="title muted">Nothing playing</span></span>
      {/if}
    </button>

    <div class="controls">
      <button class="icon-btn" onclick={() => player.previous()} aria-label="Previous"><Icon name="previous" /></button>
      <button class="play" onclick={() => player.togglePlayPause()} aria-label={player.isPlaying ? 'Pause' : 'Play'}>
        {#if player.isLoading}
          <span class="spinner"></span>
        {:else}
          <Icon name={player.isPlaying ? 'pause' : 'play'} size={28} />
        {/if}
      </button>
      <button class="icon-btn" onclick={() => player.next()} aria-label="Next"><Icon name="next" /></button>
    </div>

    <div class="extra">
      <span class="time">{formatTime(player.position)} / {formatTime(player.duration)}</span>
      <button class="icon-btn" onclick={toggleMute} aria-label={settings.isMuted ? 'Unmute' : 'Mute'}>
        <Icon name={settings.isMuted || settings.volume === 0 ? 'volumeOff' : 'volume'} size={20} />
      </button>
      <input
        type="range"
        min="0"
        max="1"
        step="0.01"
        value={settings.isMuted ? 0 : settings.volume}
        oninput={(e) => setVolume(Number(e.currentTarget.value))}
        aria-label="Volume"
      />
    </div>
  </div>
</div>

<style>
  .bar {
    background: var(--surface);
    border-top: 1px solid var(--border);
  }
  .progress {
    height: 14px;
    margin-top: -7px;
    margin-bottom: -7px;
    position: relative;
    cursor: pointer;
    touch-action: none;
  }
  .progress::before,
  .fill {
    content: '';
    position: absolute;
    left: 0;
    top: 6px;
    height: 3px;
  }
  .progress::before {
    right: 0;
    background: var(--border);
  }
  .fill {
    background: var(--accent);
  }
  .content {
    display: flex;
    align-items: center;
    gap: 8px;
    padding: 8px 10px;
  }
  .now {
    flex: 1;
    min-width: 0;
    display: flex;
    align-items: center;
    gap: 10px;
    border: 0;
    background: none;
    color: inherit;
    font: inherit;
    text-align: left;
    padding: 0;
    cursor: pointer;
  }
  .now img {
    width: 48px;
    height: 48px;
    border-radius: 8px;
    object-fit: cover;
    flex-shrink: 0;
  }
  .text {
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
  .title {
    font-weight: 600;
  }
  .game {
    font-size: 13px;
    color: var(--text-2);
  }
  .muted {
    color: var(--text-2);
    font-weight: 400;
  }
  .controls {
    display: flex;
    align-items: center;
    gap: 2px;
  }
  .play {
    width: 48px;
    height: 48px;
    border-radius: 50%;
    border: 0;
    display: grid;
    place-items: center;
    background: var(--accent);
    color: var(--on-accent);
    cursor: pointer;
  }
  .spinner {
    width: 22px;
    height: 22px;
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
  .extra {
    display: none;
    align-items: center;
    gap: 4px;
    flex: 1;
    justify-content: flex-end;
  }
  .time {
    font-size: 12px;
    color: var(--text-2);
    margin-right: 8px;
    font-variant-numeric: tabular-nums;
  }
  .extra input {
    width: 110px;
  }
  /* Phones: song info + transport only. Wider screens get time and volume. */
  @media (min-width: 760px) {
    .extra {
      display: flex;
    }
  }
</style>
