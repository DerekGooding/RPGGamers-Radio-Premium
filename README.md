## RPGGamers-Radio-Premium

<a style="text-decoration:none" href="https://derekgooding.github.io/RPGGamers-Radio-Premium/">
    <img src="https://img.shields.io/badge/Open%20the%20web%20app-blue.svg?style=flat-round" alt="Open the web app" />
</a>
<a style="text-decoration:none" href="https://github.com/DerekGooding/RPGGamers-Radio-Premium/raw/main/bin/publish/setup.exe">
    <img src="https://img.shields.io/badge/Windows%20installer-555.svg?style=flat-round" alt="Windows installer" />
</a>
<a style="text-decoration:none" href="http://www.rpgamers.net/radio/">
    <img src="https://img.shields.io/badge/Original%20Site-8A2BE2" alt="Original site" />
</a>

![GitHub issues](https://img.shields.io/github/issues/DerekGooding/RPGGamers-Radio-Premium?logo=github)
[![CodeQL](https://github.com/DerekGooding/RPGGamers-Radio-Premium/actions/workflows/github-code-scanning/codeql/badge.svg)](https://github.com/DerekGooding/RPGGamers-Radio-Premium/actions/workflows/github-code-scanning/codeql)
[![Web app](https://github.com/DerekGooding/RPGGamers-Radio-Premium/actions/workflows/web.yml/badge.svg)](https://github.com/DerekGooding/RPGGamers-Radio-Premium/actions/workflows/web.yml)

![The radio on a phone: now playing, the song list, and a song's menu](Screenshot_mobile.png)

<a style="text-decoration:none" href="https://derekgooding.github.io/RPGGamers-Radio-Premium/">
    <img src="download.png" alt="Open the web app" width=500/>
</a>

RPGGamer-Radio.com is nice for listening to your favourite game music but, like a radio, you have limited control over what you can do.

This radio gives you that control without downloading a library of songs: search over 4,500 tracks from 640+ games, favorite or block songs, queue what plays next, shuffle a single game's soundtrack or play it in order, and set a sleep timer.

### Get it

**On a phone or any browser:** open **https://derekgooding.github.io/RPGGamers-Radio-Premium/**

- **Android:** open it in Chrome, then tap **Install app** (or Settings → Install app inside the radio).
- **iPhone/iPad:** open it in Safari, tap **Share**, then **Add to Home Screen**.

Once installed it opens like any other app, with play/pause and skip on the lock screen. Songs you've played are kept on the device, so they replay without using data.

**On Windows:** run the [desktop installer](https://github.com/DerekGooding/RPGGamers-Radio-Premium/raw/main/bin/publish/setup.exe). It adds media keys, a tray icon, song pop-ups and crossfade, and keeps itself up to date automatically.

![The web app in a desktop browser](Screenshot_web.png)
![The Windows desktop app](Screenshot_desktop.png)

### API key
This no longer uses RPGRadio as the base foundation for this application. To use it, you'll require an API key issued specifically by me. There is no other option.

Both versions use the same key. You enter it once on each device, and it's stored only on that device. Favorites can be exported from one version and imported into the other (Settings → Library).

### Source
The desktop app is the .NET project in this folder. The web app's source is in [`web/`](web/README.md).
