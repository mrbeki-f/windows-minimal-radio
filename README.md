# Windows Minimal Radio

A free, open-source, super-minimal **internet radio app for Windows 10 and 11**. Tune live radio stations from 40+ countries with a classic FM-style dial, save your favorites, and keep a tiny always-on-top mini player while you work.

<img src="docs/screenshot.png" width="320" alt="Windows Minimal Radio app">

<img src="docs/mini.png" width="320" alt="Windows Minimal Radio mini player">

## Features

- **Tuning dial.** Drag it, scroll over it, or use ← →. The frequency glides as you tune.
- **Stations from 40+ countries.** Pick a country and its stations load live from the free [radio-browser.info](https://www.radio-browser.info) directory.
- **Curated lists.** Hand-picked *Global picks* (SomaFM, KEXP, Radio Paradise, FIP and more) and a curated Ethiopia list.
- **Media keys and the Windows media flyout** work for normal streams.
- **Favorites.** Tap the ♥ next to any station (or press F) to save it. Your favorites from any country sit together at the top of the picker.
- **Mini player.** A tiny always-on-top pill with the station, play/pause and next/previous. Drag it anywhere; press M or its knob to switch.
- **Full-screen mode** keeps the card floating, with the frequency drawn huge and faint behind it.
- **Knob-style window controls** for mini player, minimize, maximize and close.
- **Remembers** your country, station and volume.

## Download

Get the latest `Radio.zip` from **Releases**, unzip it and run `Radio.exe`. Keep the two DLLs in the same folder.

Requires Windows 10 or 11, 64-bit. The WebView2 runtime it uses is built into Windows 11.

## Keyboard

| Key | Action |
| --- | --- |
| Space / Enter | Play / pause |
| ← → | Previous / next station |
| ↑ ↓ | Volume |
| C | Country picker |
| F | Favorite / unfavorite station |
| M | Mini player / full radio |
| F11 | Maximize / restore |
| Esc | Close picker, leave mini player, restore, or minimize |

Start options: `--play` begins playing immediately, `--mini` opens as the mini player, `--max` opens full-screen.

## Build from source

```powershell
.\build.ps1
```

This uses the C# compiler that ships with Windows (.NET Framework 4.8), so no Visual Studio is needed. The first run downloads Microsoft's WebView2 SDK package from nuget.org. The output goes to `dist\`.

## About the streams

Streams belong to their broadcasters, and the app only plays their public feeds.

- A few stations have no open feed. For those, the app plays the broadcaster's own official web player hidden inside the app.
- If a station's feed is offline, the app shows *NO SIGNAL* until it's back on air.

## Contributing

Contributions are welcome! Open an issue for bugs, ideas or a station or country that should be added (please include a working stream link), or send a pull request.

- All the app code is in `src/Radio.cs`. The curated station lists (`Global`, `Ethiopia`) are near the top.
- Build with `.\build.ps1` and test your change before opening a pull request.

## License

Windows Minimal Radio is open source under the [MIT License](LICENSE).

The release download also includes Microsoft's WebView2 files (`Microsoft.Web.WebView2.Core.dll` and `WebView2Loader.dll`). They are Microsoft's, under Microsoft's own WebView2 SDK license, and are not covered by the MIT License. Station names and streams belong to their broadcasters.
