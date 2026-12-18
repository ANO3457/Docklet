<p align="center"><img src="docs/icon.png" width="96" alt="Docklet icon"></p>

<h1 align="center">Docklet</h1>

<p align="center">
A dock launcher for Windows that you can shape the way you like.<br>
Make separate docks for games, browsers and work apps, then style each one in a studio with a live preview.
</p>

<p align="center">
  <a href="https://github.com/ANO3457/Docklet/releases/latest"><img alt="Download" src="https://img.shields.io/github/v/release/ANO3457/Docklet?label=download&style=flat-square"></a>
  <a href="https://github.com/ANO3457/Docklet/actions/workflows/build.yml"><img alt="Build" src="https://img.shields.io/github/actions/workflow/status/ANO3457/Docklet/build.yml?branch=main&style=flat-square"></a>
  <img alt="Windows 10 and 11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?style=flat-square">
  <a href="LICENSE"><img alt="MIT license" src="https://img.shields.io/badge/license-MIT-green?style=flat-square"></a>
</p>

<p align="center"><img src="docs/media/magnify.gif" width="540" alt="Icons growing under the pointer as it moves along the dock"></p>

## What it looks like

| Frame lighting | Color twinkle on icon borders |
| --- | --- |
| ![The dock frame cycling through colors](docs/media/lighting.gif) | ![Each icon border glowing in its own rhythm and moving to the next color](docs/media/twinkle.gif) |
| **3D wheel, scrolled with the mouse wheel** | **Animated case background** |
| ![A 3D wave of icons gliding to the next icon on each wheel notch](docs/media/wheel.gif) | ![Northern-lights ribbons drifting inside the dock](docs/media/case.gif) |
| **Icons appear as the pointer comes near** | |
| ![Hidden icons fading in one by one as the pointer moves along the dock](docs/media/reveal.gif) | |

![The Docklet Studio editor with a live preview and the theme gallery](docs/screenshots/studio.png)

## Features

- **As many docks as you want.** Each dock can be horizontal or vertical, with its own position, theme and shortcuts. Line docks up with one click from the right-click menu.
- **Icon effects.** Magnify, bounce, spotlight, fish-eye, a 3D wheel and more. Scrolling glides on a spring, so it stays smooth on 60, 120 and 144 Hz screens and with touchpads.
- **Lighting.** The frame and icon borders can run RGB waves, a slow calm fade, a single steady color, or light up where the pointer is. You pick up to seven colors.
- **Case animations.** Seventeen moving backgrounds, from northern lights and plasma to a scanner, comets, an equalizer, flames, bubbles, ripples and a mosaic. Pick your own colors or a ready palette, and set speed, brightness, how many pieces and which way they run. They stay a quiet background behind the icons.
- **More than twenty themes.** Glass, neon, matte and retro looks. One theme follows the Windows light or dark mode and accent color. You can save a look to a file and share it.
- **Add anything.** Drag files, folders or shortcuts onto a dock. Recycle Bin, This PC, Documents, Downloads, Settings and other Windows places are one click away. Drag an icon off an unlocked dock to remove it.
- **Handy right-click menu.** Open a program's recent files, browse a folder's contents, or empty the Recycle Bin.
- **Running-app dots and live window previews.** Hover a running app to see its window.
- **Icons on approach.** An icon-rim mode that hides the icons and their rims, leaving only the case. The icons nearest the pointer fade in with rims in your colors as it comes close.
- **Gets out of the way.** Hide a dock at the screen edge, dim it at night, and let game mode pause animations or fully close Docklet while a game runs.
- **Global shortcut.** One key combination closes Docklet completely and opens it again. The default is **Ctrl + Alt + F10**.
- **Light on resources.** Animations sleep when nothing moves.
- **Languages.** English, Turkish, German and Spanish. Docklet follows the Windows display language and falls back to English.

| Magnify on hover | Vertical dock |
| --- | --- |
| ![A horizontal dock with the hovered icon enlarged](docs/screenshots/dock-magnify.png) | ![A vertical glass dock](docs/screenshots/dock-vertical.png) |

![The studio with a vertical dock, showing the preview in a side column](docs/screenshots/studio-vertical.png)

## Smart folders and monitor layouts

Hold **Ctrl** while dragging one dock shortcut onto another, or right-click a shortcut and choose **Group with**. To add another shortcut, drag it onto the folder with **Ctrl**. Click the folder to see the apps, then click one to launch it. Drag an icon within the open folder to change its position. Hold **Ctrl** and drag it outside the folder to put it back on the dock. Edit the title and press Enter to rename the folder. Right-click the folder to move a shortcut out or ungroup everything. Grouping does not move files on disk.

Docklet remembers each dock's position for each screen arrangement automatically. Arrange the docks once with your second monitor connected and once without it. When you return to a saved arrangement, Docklet restores the positions. Layouts use resolutions, desktop coordinates and the primary display. Identical arrangements share positions.

## Install

1. Download the ZIP from the [latest release](https://github.com/ANO3457/Docklet/releases/latest) and extract it to a folder you plan to keep.
2. Keep `Docklet.exe`, `DockletHotkey.exe` and `Docklet.ico` together, then start `Docklet.exe`.
3. Right-click a dock to add apps or open the studio.

Docklet runs on Windows 10 and 11 and needs .NET Framework 4.x, which Windows includes. No installer and no admin rights are needed. Settings are saved in `%APPDATA%\Docklet\docks.json`. The release is not code-signed, so Windows SmartScreen may ask before the first start.

To start Docklet with Windows, turn on **System → Show Dock at sign-in**. **Enable the hotkey at sign-in** keeps the shortcut working before you open Docklet.

## Build from source

You need 64-bit Windows. Run these commands in PowerShell:

```powershell
./build.ps1
./build/Docklet.exe --selftest
```

`build.ps1` compiles both programs with the .NET Framework compiler that ships with Windows and writes them to `build/`. The selftest uses a temporary profile and exits with code 0 when every check passes. Add `--english`, `--german` or `--spanish` to test another language. On failure the details are written to `%TEMP%\dock_selftest_err.txt`.

Other tools:

- `./build/Docklet.exe --screenshots <folder>` renders the demo images used in this README.
- `./build/Docklet.exe --gifframes <folder>` records the demo animations, and `python tools/make-gifs.py <folder> docs/media` turns them into GIFs (needs Pillow).
- `./build/Docklet.exe --fpsbench <report.txt>` measures frame times for every effect.
- `./package.ps1` builds the portable ZIP in `dist/`, without any personal settings.

## Report a problem

Open an issue with your Windows version, the steps that cause the problem and what you expected. Screenshots help with layout problems. If Docklet crashes, attach `%APPDATA%\Docklet\crash.log`. Before you share a profile export, check it, because it contains your local file paths.

## License

MIT. See [LICENSE](LICENSE).
