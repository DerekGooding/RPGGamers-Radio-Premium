<script lang="ts">
  import { finishPrompt, saveToken, testToken, token } from '../lib/token.svelte';

  // Asks for the GitHub token, checks it, and saves it on this device only if GitHub accepts it.
  let value = $state(token.value);
  let show = $state(false);
  let busy = $state(false);
  let error = $state('');

  async function submit(e: SubmitEvent) {
    e.preventDefault();
    busy = true;
    error = '';
    const status = await testToken(value);
    busy = false;
    if (status === 'valid') {
      saveToken(value);
      finishPrompt(true);
    } else if (status === 'missing') {
      error = 'Paste your token first.';
    } else if (status === 'unreachable') {
      error = "Couldn't reach GitHub. Check your connection and try again.";
    } else {
      error = "GitHub didn't accept that token, or it can't read the song repository.";
    }
  }
</script>

<div class="backdrop" role="presentation"></div>
<form class="dialog" onsubmit={submit} aria-labelledby="token-title">
  <h2 id="token-title">GitHub token</h2>
  <p>{token.reason}</p>
  <p class="small">
    Songs come from a private GitHub repository, so you need a token that can read it, the same one the desktop app
    uses. It's saved only in this browser on this device and sent only to GitHub.
  </p>

  <label class="field">
    <span>Token</span>
    <span class="input-row">
      <input
        type={show ? 'text' : 'password'}
        bind:value
        autocomplete="off"
        autocapitalize="off"
        spellcheck="false"
        placeholder="github_pat_…"
      />
      <button type="button" class="link" onclick={() => (show = !show)}>{show ? 'Hide' : 'Show'}</button>
    </span>
  </label>

  {#if error}<p class="error">{error}</p>{/if}

  <div class="actions">
    <button type="button" class="btn" onclick={() => finishPrompt(false)} disabled={busy}>Cancel</button>
    <button type="submit" class="btn primary" disabled={busy}>{busy ? 'Checking…' : 'Save'}</button>
  </div>
</form>

<style>
  .backdrop {
    position: fixed;
    inset: 0;
    background: rgb(0 0 0 / 0.55);
    z-index: 50;
  }
  .dialog {
    position: fixed;
    z-index: 51;
    left: 50%;
    top: 50%;
    transform: translate(-50%, -50%);
    width: min(440px, calc(100% - 32px));
    background: var(--surface);
    border-radius: 16px;
    padding: 20px;
    box-shadow: 0 12px 40px rgb(0 0 0 / 0.4);
  }
  h2 {
    margin: 0 0 8px;
    font-size: 20px;
  }
  p {
    margin: 0 0 10px;
  }
  .small {
    font-size: 13px;
    color: var(--text-2);
  }
  .field {
    display: flex;
    flex-direction: column;
    gap: 6px;
    margin: 12px 0;
  }
  .input-row {
    display: flex;
    gap: 8px;
  }
  .input-row input {
    flex: 1;
    min-width: 0;
  }
  .error {
    color: var(--danger);
    font-size: 14px;
  }
  .actions {
    display: flex;
    justify-content: flex-end;
    gap: 8px;
    margin-top: 8px;
  }
</style>
