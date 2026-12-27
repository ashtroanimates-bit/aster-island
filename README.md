<p align="center">
  <img src="src/Assets/Ashtro.png" width="112" alt="Ashtro Desktop logo">
</p>

<h1 align="center">Ashtro Desktop</h1>
<p align="center">A floating island for Windows 10 and 11 · C# · WPF</p>

Ashtro puts the time, media controls, and your favorite apps at the top of the primary screen. The island stays visible on the desktop and slips out of the way when you switch to an app. Hover at the top edge to bring it back with a water-drop animation.

## Using the island

| Action | Result |
| --- | --- |
| Hover over the pill | Expand the media player, launcher, and CPU, GPU, and RAM meters |
| Move away | Return to the compact clock on the desktop or hide in apps |
| Hold Ctrl and drag | Change the island’s position |
| Right-click the island | Open settings |
| Right-click the tray icon | Toggle the island or wallpaper, open settings, or exit |

Choose from Waves, Dunes, Night, and Lagoon, or use a local image. The wallpaper sits behind your desktop icons. Exiting Ashtro reveals your regular Windows wallpaper.

## Build and run

Use Windows 10 version 2004 or newer on x64 and the .NET 10 SDK with desktop development support. Run these commands in PowerShell from the repository root.

```powershell
.\build.ps1
.\app\AshtroDesktop.exe
```

To make a portable build that includes the .NET runtime, run `./release.ps1`. Extract `dist/AshtroDesktop.zip` into a writable folder and launch `AshtroDesktop.exe`. The executable is unsigned.

## Checks

```powershell
dotnet run --project tests -c Release
```

Run the checks in an interactive Windows desktop session. They cover icon loading, hover behavior, animation transitions, scaling, and click-through behavior.

## Settings and limitations

- Media details depend on the player supporting Windows media controls.
- The island and wallpaper use the primary monitor. Wallpaper placement depends on Windows Explorer’s desktop window layout.
- Settings and error logs stay in the `data` folder beside the executable, with `%APPDATA%\AshtroDesktop` as a fallback.
- To remove the app, turn off **Start with Windows**, exit from the tray, and remove the extracted folder.

[Logo PNG](src/Assets/Ashtro.png) · [Windows icon](src/Assets/Ashtro.ico)

Ashtro Desktop is an independent project and is not affiliated with Apple.
