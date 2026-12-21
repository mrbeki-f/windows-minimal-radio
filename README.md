<img src="docs/logo-256.png" width="72" alt="Radio logo">

# Windows Minimal Radio

**Website: [mrbeki-f.github.io/windows-minimal-radio](https://mrbeki-f.github.io/windows-minimal-radio/)**

A free, open-source, super-minimal **internet radio and podcast app for Windows 10 and 11**. Tune live radio stations from 40+ countries or by genre with a classic FM-style dial, play the latest episodes of top podcasts, save your favorites, and keep a tiny island player at the top of your screen while you work.

<img src="docs/screenshot.png" width="320" alt="Windows Minimal Radio app">

<img src="docs/mini.png" width="320" alt="Windows Minimal Radio island mini player">

## Features

- **Tuning dial.** Drag it, scroll over it, or use ← →. The frequency glides as you tune.
- **Stations from 40+ countries.** Pick a country (or any country found from your location) and its stations load live from the free [radio-browser.info](https://www.radio-browser.info) directory.
- **Genres.** Browse live stations by style: Jazz, News, Sports, Pop, Rock, Hip-hop, Classical, Electronic, Lo-fi & chill, Talk, Reggae and Oldies.
- **Podcasts.** Top shows from Apple's free public podcast charts (overall, News, Comedy, Society & culture, Tech, Business, True crime, Sports, Education). Each plays its newest episode straight from the show's own public feed. Pause keeps your place, and ♥ a show to keep it in Favorites.
- **Curated lists.** Hand-picked *Global picks* (SomaFM, KEXP, Radio Paradise, FIP and more) and a curated Ethiopia list.
- **Media keys and the Windows media flyout** work for normal streams.
- **Tune in near you.** With your permission, the app uses Windows location once to find your country and tune in to local stations. It's optional, asked once, and available any time as *Near me* in the picker.
- **Favorites.** Tap the ♥ next to any station (or press F) to save it. Your favorites from any country sit together at the top of the picker.
- **Island mini player.** A slim black pill docked at the top centre of your screen, always on top. It shows the station and a little equalizer, and grows on hover to show play/pause and next/previous. Minimizing the app (the knob, Esc or M) turns it into the island; double-click it to bring the full radio back. Drag it elsewhere if you like.
- **Full-screen mode** keeps the card floating, with the frequency drawn huge and faint behind it.
- **Knob-style window controls** for minimize (to the island), maximize and close.
- **Remembers** your country, station and volume.

## Download

**[⬇ Download Radio.exe](https://github.com/mrbeki-f/windows-minimal-radio/releases/latest/download/Radio.exe)**: a single file, nothing to install. Just run it.

Or install it with Start menu and desktop shortcuts, no admin needed. Run this in PowerShell:

```powershell
irm https://raw.githubusercontent.com/mrbeki-f/windows-minimal-radio/main/install.ps1 | iex
```

Windows may show a SmartScreen warning because the app isn't code-signed. Choose **More info → Run anyway**.

Requires Windows 10 or 11, 64-bit. The WebView2 runtime it uses is built into Windows 11.

## Keyboard

| Key | Action |
| --- | --- |
| Space / Enter | Play / pause |
| ← → | Previous / next station |
| ↑ ↓ | Volume |
| C | Country picker |
| F | Favorite / unfavorite station |
| M | Minimize to the island / back to the full radio |
| F11 | Maximize / restore |
| Esc | Close picker, restore from full screen, or minimize to the island (and back) |

Start options: `--play` begins playing immediately, `--mini` opens as the island mini player, `--max` opens full-screen, `--picker` opens the station picker.

## Build from source

```powershell
.\build.ps1
```

This uses the C# compiler that ships with Windows (.NET Framework 4.8), so no Visual Studio is needed. The first run downloads Microsoft's WebView2 SDK package from nuget.org. The output goes to `dist\`.

## Privacy

Location is only used when you choose **Use my location**. Windows asks for permission first. The position is rounded to about 1 km and sent once to a free lookup service ([BigDataCloud](https://www.bigdatacloud.com), or [OpenStreetMap Nominatim](https://nominatim.org) as a backup) to find your country. Only the country code is saved, on your PC.

## About the streams

Streams and podcasts belong to their broadcasters and creators, and the app only plays their public feeds.

- A few stations have no open feed. For those, the app plays the broadcaster's own official web player hidden inside the app.
- If a station's feed is offline, the app shows *NO SIGNAL* until it's back on air.

## Contributing

Contributions are welcome! Open an issue for bugs, ideas or a station or country that should be added (please include a working stream link), or send a pull request.

- All the app code is in `src/Radio.cs`. The curated station lists (`Global`, `Ethiopia`) are near the top.
- Build with `.\build.ps1` (it produces one standalone `dist\Radio.exe`) and test your change before opening a pull request.

## License

Windows Minimal Radio is open source under the [MIT License](LICENSE).

`Radio.exe` has Microsoft's WebView2 files (`Microsoft.Web.WebView2.Core.dll` and `WebView2Loader.dll`) built in. They are Microsoft's, under Microsoft's own WebView2 SDK license, and are not covered by the MIT License. Station names and streams belong to their broadcasters.
