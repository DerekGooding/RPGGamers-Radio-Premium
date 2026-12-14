<script lang="ts">
  import Icon from '../components/Icon.svelte';
  import { library } from '../lib/library.svelte';
  import { applyTheme, saveSettings, settings, type ThemeMode } from '../lib/settings.svelte';
  import { applyCacheLimit, cacheSizeBytes, clearSongCache } from '../lib/songSource';
  import { forgetToken, promptForToken, testToken, token } from '../lib/token.svelte';
  import { install, isIos, isStandalone, showToast, ui } from '../lib/ui.svelte';

  let { onShowBlocked }: { onShowBlocked: () => void } = $props();

  let tokenStatus = $state('');
  let cacheBytes = $state(cacheSizeBytes());
  let fileInput: HTMLInputElement | undefined = $state();

  const maskedToken = $derived(token.value ? `${token.value.slice(0, 11)}…${token.value.slice(-4)}` : 'Not set');

  async function checkToken() {
    tokenStatus = 'Checking…';
    const status = await testToken(token.value);
    tokenStatus =
      status === 'valid'
        ? 'Working ✓'
        : status === 'unreachable'
          ? "Couldn't reach GitHub"
          : status === 'missing'
            ? 'No token saved'
            : 'Rejected by GitHub';
  }

  async function changeToken() {
    if (await promptForToken('Enter a new GitHub token.')) tokenStatus = 'Working ✓';
  }

  function removeToken() {
    if (!confirm('Remove the saved token from this device? You will need to enter it again to play songs.')) return;
    forgetToken();
    tokenStatus = '';
  }

  function setTheme(value: ThemeMode) {
    settings.theme = value;
    applyTheme();
    saveSettings();
  }

  async function setCacheLimit(mb: number) {
    settings.cacheLimitMb = mb;
    saveSettings();
    await applyCacheLimit();
    cacheBytes = cacheSizeBytes();
  }

  async function clearCache() {
    await clearSongCache();
    cacheBytes = 0;
    showToast('Downloaded songs cleared');
  }

  function exportFavorites() {
    const blob = new Blob([library.exportJson()], { type: 'application/json' });
    const a = document.createElement('a');
    a.href = URL.createObjectURL(blob);
    a.download = 'rpggamer-radio-favorites.json';
    a.click();
    setTimeout(() => URL.revokeObjectURL(a.href), 1000);
  }

  async function importFavorites(file: File | undefined) {
    if (!file) return;
    try {
      const { favorites, blocked } = library.importJson(await file.text());
      showToast(`Added ${favorites} favorites and ${blocked} blocked songs`);
    } catch {
      showToast("That file isn't a favorites export.");
    }
    if (fileInput) fileInput.value = '';
  }

  function clearFavorites() {
    if (confirm(`Remove all ${library.favorites.size} favorites?`)) library.clearFavorites();
  }

  const mb = (bytes: number) => `${(bytes / 1024 / 1024).toFixed(0)} MB`;
</script>

<div class="page">
  <h1>Settings</h1>

  <section>
    <h2>GitHub token</h2>
    <div class="row">
      <div>
        <div class="mono">{maskedToken}</div>
        <div class="hint">Saved only in this browser on this device.{tokenStatus ? ` ${tokenStatus}` : ''}</div>
      </div>
    </div>
    <div class="buttons">
      <button class="btn" onclick={checkToken} disabled={!token.value}>Test</button>
      <button class="btn" onclick={changeToken}>{token.value ? 'Change' : 'Enter token'}</button>
      {#if token.value}<button class="btn danger" onclick={removeToken}>Remove</button>{/if}
    </div>
  </section>

  <section>
    <h2>Appearance</h2>
    <div class="segmented" role="radiogroup" aria-label="Theme">
      {#each [['system', 'Use device setting'], ['light', 'Light'], ['dark', 'Dark']] as [value, label] (value)}
        <button
          role="radio"
          aria-checked={settings.theme === value}
          class:active={settings.theme === value}
          onclick={() => setTheme(value as ThemeMode)}>{label}</button
        >
      {/each}
    </div>
  </section>

  <section>
    <h2>Playback</h2>
    <label class="toggle">
      <span>
        Load the next song early
        <span class="hint">Downloads the next song while this one plays, so it starts instantly.</span>
      </span>
      <input type="checkbox" bind:checked={settings.preloadNext} onchange={saveSettings} />
    </label>
    <label class="toggle">
      <span>
        Show the last song when the app opens
        <span class="hint">Press play to carry on where you left off.</span>
      </span>
      <input type="checkbox" bind:checked={settings.resumeLastSong} onchange={saveSettings} />
    </label>
    <label class="toggle">
      <span>
        Avoid repeats
        <span class="hint">Don't replay any of the last {settings.avoidRepeatCount} songs while shuffling.</span>
      </span>
      <input
        type="number"
        min="0"
        max="1000"
        step="10"
        bind:value={settings.avoidRepeatCount}
        onchange={saveSettings}
        class="num"
      />
    </label>
  </section>

  <section>
    <h2>Storage</h2>
    <label class="toggle">
      <span>
        Keep downloaded songs
        <span class="hint">Songs you've played are kept on this device, so they replay without using data. Using {mb(
            cacheBytes,
          )}.</span>
      </span>
      <select value={String(settings.cacheLimitMb)} onchange={(e) => setCacheLimit(Number(e.currentTarget.value))}>
        <option value="0">Off</option>
        <option value="100">Up to 100 MB</option>
        <option value="300">Up to 300 MB</option>
        <option value="1000">Up to 1 GB</option>
        <option value="3000">Up to 3 GB</option>
      </select>
    </label>
    <div class="buttons">
      <button class="btn" onclick={clearCache} disabled={cacheBytes === 0}>Clear downloaded songs</button>
    </div>
  </section>

  <section>
    <h2>Library</h2>
    <p class="hint">
      {library.favorites.size} favorites, {library.blocked.size} blocked. Export and import use the same file as the desktop
      app, so you can move favorites between your PC and phone.
    </p>
    <div class="buttons">
      <button class="btn" onclick={exportFavorites}>Export favorites</button>
      <button class="btn" onclick={() => fileInput?.click()}>Import favorites</button>
      <button class="btn" onclick={onShowBlocked}>Manage blocked songs</button>
      <button class="btn danger" onclick={clearFavorites} disabled={library.favorites.size === 0}>Clear favorites</button>
    </div>
    <input
      type="file"
      accept="application/json,.json"
      hidden
      bind:this={fileInput}
      onchange={(e) => importFavorites(e.currentTarget.files?.[0])}
    />
  </section>

  {#if !isStandalone}
    <section>
      <h2>Install</h2>
      {#if ui.installEvent}
        <p class="hint">Add RPGGamer Radio to your home screen or desktop as an app.</p>
        <button class="btn primary" onclick={install}><Icon name="install" size={20} /> Install app</button>
      {:else if isIos}
        <p class="hint">
          In Safari, tap the <strong>Share</strong> button, then <strong>Add to Home Screen</strong>. The installed app
          keeps its own storage, so you'll enter your token once more there.
        </p>
      {:else}
        <p class="hint">Use your browser's menu and choose <strong>Install app</strong> or <strong>Add to Home screen</strong>.</p>
      {/if}
    </section>
  {/if}

  <section>
    <h2>About</h2>
    <p class="hint">
      RPGGamer Radio for the web, version {__APP_VERSION__}.
      <a href="https://github.com/DerekGooding/RPGGamers-Radio-Premium" target="_blank" rel="noopener">Desktop app and source</a>
    </p>
  </section>
</div>

<style>
  .page {
    flex: 1;
    overflow-y: auto;
    padding: 16px 16px 32px;
  }
  .page > * {
    max-width: 720px;
  }
  h1 {
    margin: 0 0 12px;
  }
  section {
    background: var(--card);
    border: 1px solid var(--border);
    border-radius: 14px;
    padding: 14px 16px;
    margin-bottom: 12px;
  }
  h2 {
    font-size: 16px;
    margin: 0 0 10px;
  }
  .hint {
    display: block;
    font-size: 13px;
    color: var(--text-2);
    margin: 2px 0 0;
  }
  .mono {
    font-family: ui-monospace, Consolas, monospace;
  }
  .buttons {
    display: flex;
    flex-wrap: wrap;
    gap: 8px;
    margin-top: 10px;
  }
  .toggle {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 16px;
    padding: 8px 0;
  }
  .toggle + .toggle {
    border-top: 1px solid var(--border);
  }
  .toggle input[type='checkbox'] {
    width: 22px;
    height: 22px;
    flex-shrink: 0;
    accent-color: var(--accent);
  }
  .num {
    width: 80px;
  }
  .segmented {
    display: inline-flex;
    border: 1px solid var(--border);
    border-radius: 10px;
    overflow: hidden;
    flex-wrap: wrap;
  }
  .segmented button {
    border: 0;
    padding: 8px 14px;
    background: none;
    color: inherit;
    font: inherit;
    cursor: pointer;
  }
  .segmented button.active {
    background: var(--accent);
    color: var(--on-accent);
  }
  a {
    color: var(--accent-text);
  }
</style>
