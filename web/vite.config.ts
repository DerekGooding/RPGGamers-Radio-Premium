import { defineConfig } from 'vite';
import { svelte } from '@sveltejs/vite-plugin-svelte';
import { VitePWA } from 'vite-plugin-pwa';
import pkg from './package.json' with { type: 'json' };

// GitHub Pages serves the site from /<repo>/; the deploy workflow sets BASE_PATH. Locally it's "/".
const base = process.env.BASE_PATH ?? '/';

export default defineConfig({
  base,
  define: { __APP_VERSION__: JSON.stringify(pkg.version) },
  plugins: [
    svelte(),
    VitePWA({
      registerType: 'autoUpdate',
      includeAssets: ['generated/icons/favicon.png', 'generated/icons/apple-touch-icon.png'],
      manifest: {
        name: 'RPGGamer Radio',
        short_name: 'RPG Radio',
        description: 'Video game music radio.',
        start_url: '.',
        scope: '.',
        display: 'standalone',
        orientation: 'any',
        background_color: '#1c1c1c',
        theme_color: '#1c1c1c',
        icons: [
          { src: 'generated/icons/icon-192.png', sizes: '192x192', type: 'image/png' },
          { src: 'generated/icons/icon-512.png', sizes: '512x512', type: 'image/png' },
          { src: 'generated/icons/maskable-192.png', sizes: '192x192', type: 'image/png', purpose: 'maskable' },
          { src: 'generated/icons/maskable-512.png', sizes: '512x512', type: 'image/png', purpose: 'maskable' },
        ],
      },
      workbox: {
        // App shell and song list are precached so the app opens offline.
        globPatterns: ['**/*.{js,css,html,svg,png,json}'],
        globIgnores: ['**/generated/art/**'],
        navigateFallback: 'index.html',
        runtimeCaching: [
          {
            // Game art: cached as it's viewed.
            urlPattern: ({ url }) => url.pathname.includes('/generated/art/'),
            handler: 'CacheFirst',
            options: {
              cacheName: 'art',
              expiration: { maxEntries: 700 },
            },
          },
        ],
        // Songs come from api.github.com and are cached by the app itself (see songSource.ts).
      },
    }),
  ],
});
