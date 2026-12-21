# Radio

A super-minimal internet radio for Windows, with a focus on Ethiopian stations.

<img src="docs/screenshot.png" width="320" alt="Radio app showing Fana FM 98.1">

## Features

- **Tuning dial.** Drag it, scroll over it, or use ← →. The frequency glides as you tune.
- **Ethiopia first.** 18 Ethiopian stations, including Sheger FM 102.1, Fana FM 98.1, FM Addis 97.1, EBC 104.7, Ahadu 94.3, Bisrat 101.1, Ethio FM 107.8, Tizita FM, EthiOldies and more.
- **Any country.** A picker with about 40 more countries, loaded live from the free [radio-browser.info](https://www.radio-browser.info) directory.
- **Media keys and the Windows media flyout** work for normal streams.
- **Knob-style window controls** for minimize, maximize (full-screen, scaled up) and close.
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
| F11 | Maximize / restore |
| Esc | Close picker, restore, or minimize |

Start with `Radio.exe --play` to begin playing immediately.

## Build from source

```powershell
.\build.ps1
```

This uses the C# compiler that ships with Windows (.NET Framework 4.8), so no Visual Studio is needed. The first run downloads Microsoft's WebView2 SDK package from nuget.org. The output goes to `dist\`.

## About the streams

Streams belong to their broadcasters, and the app only plays their public feeds.

- **Fana FM** has no open feed, so the app plays Fana's own official web player hidden inside the app.
- **OBN Radio**'s public feed is currently offline, so it shows *NO SIGNAL* until the station is back on air.
