<p align="center"><img src="docs/icon.png" width="96" alt="Docklet icon"></p>

# Docklet

Docklet is a dock launcher for Windows. You can make separate docks for games, browsers or work apps, and style each one in a studio with a live preview.

![The Docklet Studio editor with a live preview and the theme gallery](docs/screenshots/studio.png)

## Features

- **Several docks.** Each dock can be horizontal or vertical and has its own position, theme and shortcuts. Drag icons on the dock to reorder them.
- **Magnify effect.** Icons grow under the pointer and bounce when you launch them. Tiles, a 3D wheel and other effects are available as options.
- **Running-app dots.** A small dot sits under every shortcut whose program is running.
- **Theme gallery.** More than twenty themes, including glass, neon, matte and retro styles. Frame shapes include a pill, open rails and floating islands. Frame lighting can cycle through RGB colors.
- **Wallpaper tint.** The dock can take its color from your desktop picture and update when the picture changes.
- **Right-click menu.** Open a program's recent files, browse the contents of a folder shortcut, or change an icon. If a shortcut's file has moved, Docklet asks you to pick the new location.
- **Hide at the edge.** A dock resting against a screen edge slides away when the pointer leaves. Push the pointer into the edge to bring it back.
- **Dim at night.** Between 22:00 and 07:00 the dock fades until you point at it.
- **Game mode.** Docklet pauses its animations while a full-screen game runs. It can also hide or fully close for the games you list.
- **Global shortcut.** One key combination closes Docklet completely and opens it again. The default is **Ctrl + Alt + F10**.
- **Languages.** English, Turkish, German and Spanish. Docklet follows the Windows display language and falls back to English.

| Magnify on hover | Vertical dock |
| --- | --- |
| ![A horizontal dock with the hovered icon enlarged](docs/screenshots/dock-magnify.png) | ![A vertical glass dock](docs/screenshots/dock-vertical.png) |

![The studio with a vertical dock, showing the preview in a side column](docs/screenshots/studio-vertical.png)

## Install

1. Download the ZIP from the latest release and extract it to a folder you plan to keep.
2. Keep `Docklet.exe`, `DockletHotkey.exe` and `Docklet.ico` together, then start `Docklet.exe`.
3. Right-click a dock to add apps or open the studio.

Docklet runs on Windows 10 and 11 and needs .NET Framework 4.x, which Windows includes. Settings are saved in `%APPDATA%\Docklet\docks.json`. The release is not code-signed, so Windows SmartScreen may ask before the first start.

To start Docklet with Windows, turn on **System → Show Dock at sign-in**. **Enable the hotkey at sign-in** keeps the shortcut working before you open Docklet.

## Build from source

You need 64-bit Windows. Run these commands in PowerShell:

```powershell
./build.ps1
./build/Docklet.exe --selftest
```

`build.ps1` compiles both programs with the .NET Framework compiler that ships with Windows and writes them to `build/`. The selftest uses a temporary profile and exits with code 0 when every check passes. Add `--english`, `--german` or `--spanish` to test another language. On failure the details are written to `%TEMP%\dock_selftest_err.txt`.

`./build/Docklet.exe --screenshots <folder>` renders the demo images used in this README. `./package.ps1` builds the portable ZIP in `dist/`, without any personal settings.

## Report a problem

Open an issue with your Windows version, the steps that cause the problem and what you expected. Screenshots help with layout problems. If Docklet crashes, attach `%APPDATA%\Docklet\crash.log`. Before you share a profile export, check it, because it contains your local file paths.

## License

MIT. See [LICENSE](LICENSE).
