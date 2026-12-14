# RPGGamer Radio: web version

A browser and installable phone version of the desktop radio. It's a static site, published to GitHub Pages by
[`.github/workflows/web.yml`](../.github/workflows/web.yml) whenever `web/` or the song list/art changes on `main`.

## Develop

```sh
cd web
npm install
npm run dev      # http://localhost:5173
npm run check    # type check
npm run build    # production build in dist/
```

`npm run dev` and `npm run build` first run `scripts/build-data.mjs`, which reads the desktop app's files so both
versions share one copy of the data:

| Desktop file | Web output (git-ignored) |
|---|---|
| `Assets/Links/database.csv` | `public/generated/library.json` |
| `Assets/Backgrounds/*.jpg` | `public/generated/art/*.webp` (400 px wide) |
| `Assets/Icons/radio.ico` | `public/generated/icons/*.png` |

## How it works

- **Songs** come from the private `SongBackup` repository through GitHub's contents API
  (`api.github.com/.../contents/...` with `Accept: application/vnd.github.raw+json`). Browsers can't send a token to
  `raw.githubusercontent.com`, which is what the desktop app uses.
- **The token** is entered by the user, checked against the repository, and saved in `localStorage` on that device
  only. It's sent to `api.github.com` and nowhere else.
- **Played songs** are kept in Cache Storage up to the size limit in Settings, oldest first out.
- **Offline and install** come from `vite-plugin-pwa`: a web app manifest and a service worker that precaches the app
  and song list; game art is cached as it's viewed.
- **Lock-screen controls** use the Media Session API.
- **Player rules** (queue, shuffle modes, avoiding repeats, Previous restarting after 3 seconds, sleep timer) follow
  the desktop `PlayerService`.

Code map: `src/lib/` holds the logic (`player`, `library`, `songSource`, `token`, `settings`), `src/pages/` the four
screens, `src/components/` shared pieces.
