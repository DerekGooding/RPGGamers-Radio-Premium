<script lang="ts" generics="T">
  import type { Snippet } from 'svelte';

  // Draws only the rows on screen, so thousands of songs stay smooth on a phone.
  // columns: fixed number, or "auto" to fit as many items of minItemWidth as the width allows.
  let {
    items,
    rowHeight,
    minItemWidth = 0,
    gap = 0,
    key,
    item,
    empty,
  }: {
    items: T[];
    rowHeight: number;
    minItemWidth?: number;
    gap?: number;
    key: (item: T) => number | string;
    item: Snippet<[T]>;
    empty?: Snippet;
  } = $props();

  let scrollTop = $state(0);
  let viewportHeight = $state(0);
  let width = $state(0);
  let viewport: HTMLDivElement | undefined = $state();

  const OVERSCAN = 4;

  let columns = $derived(minItemWidth > 0 ? Math.max(1, Math.floor((width + gap) / (minItemWidth + gap))) : 1);
  let rowCount = $derived(Math.ceil(items.length / columns));
  let stride = $derived(rowHeight + gap);
  let firstRow = $derived(Math.max(0, Math.floor(scrollTop / stride) - OVERSCAN));
  let lastRow = $derived(Math.min(rowCount, Math.ceil((scrollTop + viewportHeight) / stride) + OVERSCAN));
  let visible = $derived(items.slice(firstRow * columns, lastRow * columns));

  /** Back to the top when the list itself changes (new search or filter). */
  $effect(() => {
    void items;
    if (viewport) viewport.scrollTop = 0;
  });
</script>

<div
  class="viewport"
  bind:this={viewport}
  bind:clientHeight={viewportHeight}
  bind:clientWidth={width}
  onscroll={(e) => (scrollTop = e.currentTarget.scrollTop)}
>
  {#if items.length === 0}
    {@render empty?.()}
  {:else}
    <div class="spacer" style:height="{rowCount * stride - gap}px">
      <div
        class="window"
        style:transform="translateY({firstRow * stride}px)"
        style:grid-template-columns="repeat({columns}, minmax(0, 1fr))"
        style:grid-auto-rows="{rowHeight}px"
        style:gap="{gap}px"
      >
        {#each visible as entry (key(entry))}
          {@render item(entry)}
        {/each}
      </div>
    </div>
  {/if}
</div>

<style>
  .viewport {
    flex: 1;
    min-height: 0;
    overflow-y: auto;
    overscroll-behavior: contain;
    -webkit-overflow-scrolling: touch;
  }
  .spacer {
    position: relative;
  }
  .window {
    position: absolute;
    inset: 0 0 auto 0;
    display: grid;
    will-change: transform;
  }
</style>
