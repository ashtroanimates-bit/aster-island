<p align="center">
  <img src="src/Assets/Aster.png" width="112" alt="Aster Island logo">
</p>

<h1 align="center">Aster Island</h1>
<p align="center">A Dynamic Island-style widget for Windows 10 and 11 · C# · WPF</p>

Aster Island puts the time, media controls, and your favorite apps at the top of the primary screen. The island stays visible on the desktop and slips out of the way when you switch to an app. Hover at the top edge to bring it back with a water-drop animation.

[![Aster Island for Windows showing its music controls, app shortcuts and system meters](docs/share.png)](https://ashtroanimates-bit.github.io/aster-island/)

[Watch the 13-second demo](https://ashtroanimates-bit.github.io/aster-island/demo.mp4) · [Try all four wallpapers in the interactive preview](https://ashtroanimates-bit.github.io/aster-island/)

## Download

**[Download Aster Island for Windows x64](https://github.com/ashtroanimates-bit/aster-island/releases/latest/download/AsterIsland.zip)**

Extract the ZIP into a writable folder and run `AsterIsland.exe`. The portable build includes the .NET runtime. It supports Windows 10 version 2004 or later and Windows 11. The executable is unsigned.

[All releases and checksums](https://github.com/ashtroanimates-bit/aster-island/releases) · [GitHub Packages](https://github.com/users/ashtroanimates-bit/packages?repo_name=aster-island)

## Using the island

| Action | Result |
| --- | --- |
| Hover over the pill | Expand the media player, launcher, and CPU, GPU, and RAM meters |
| Move away | Return to the compact clock on the desktop or hide in apps |
| Hold Ctrl and drag | Change the island’s position |
| Right-click the island | Open settings |
| Right-click the tray icon | Toggle the island or wallpaper, open settings, or exit |

Choose from Waves, Dunes, Night, and Lagoon, or use a local image. The wallpaper sits behind your desktop icons. Exiting Aster Island reveals your regular Windows wallpaper.

## Build and run

Use Windows 10 version 2004 or newer on x64 and the .NET 10 SDK with desktop development support. Run these commands in PowerShell from the repository root.

```powershell
.\build.ps1
.\app\AsterIsland.exe
```

To make a portable build that includes the .NET runtime, run `./release.ps1`. The `dist` folder contains the ZIP, the `Aster.Island` NuGet package, and SHA-256 checksums. The package carries the standalone executable under `tools/win-x64`.

## Checks

```powershell
dotnet run --project tests -c Release
```

Run the checks in an interactive Windows desktop session. They cover icon loading, hover behavior, animation transitions, scaling, and click-through behavior.

## Settings and limitations

- Media details depend on the player supporting Windows media controls.
- The island and wallpaper use the primary monitor. Wallpaper placement depends on Windows Explorer’s desktop window layout.
- Settings and error logs stay in the `data` folder beside the executable, with `%APPDATA%\AsterIsland` as a fallback.
- To remove the app, turn off **Start with Windows**, exit from the tray, and remove the extracted folder.

[Logo PNG](src/Assets/Aster.png) · [Windows icon](src/Assets/Aster.ico)

Aster Island is an independent project and is not affiliated with Apple.
