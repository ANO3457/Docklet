# Changelog

## 0.2.24 (2026-12-31)

- Visible, animated docks hold their last frame when the pointer is away and resume as it approaches.
- Existing fades, ripples and interactions finish before the dock pauses its animation.

## 0.2.23 (2026-12-31)

- Docks with lights or a case animation no longer keep the PC busy: while the pointer is away or still they step on one shared clock about 30 times a second instead of holding WPF at the full screen rate.
- A dock that lies completely behind another window stops drawing and goes on within half a second of showing again.
- `--perfbench <docks.json> <report> <seconds> [--hover]` measures CPU and memory use on a copy of a real layout.

## 0.2.15 (2026-12-14)

- The Windows sign-in task now registers with the current user's SID (falling back to Domain\User) and enables `StartWhenAvailable`, so Microsoft account and non-local Windows 11 setups reliably use the fast sign-in task instead of falling back to the delayed Run entry.
- Startup now paints the docks first and defers non-visual work (tray setup, game mode check, running-app scan, startup task migration, and hotkey helper launch) until after the first render, making cold-boot launch noticeably faster on busy systems.

## 0.2.14 (2026-12-13)

- Start with Windows uses a sign-in task, which runs as soon as the desktop is there; the Run entry Windows holds back after sign-in is moved to it. Falls back to the Run entry if the task cannot be made.
- The Studio switch shows off when Start with Windows was turned off in Task Manager; switching it on here turns it back on.
- Building a dock no longer waits while Windows looks for a moved folder; the search runs in the background.

## 0.2.13 (2026-12-12)

- The right-click menu of a program shortcut has Run as administrator. It is not shown for folders, web links and Windows places; saying no to the Windows prompt is not an error.

## 0.2.12 (2026-12-11)

- The update check no longer trusts a 10-minute-old answer: it asks GitHub whether anything changed (ETag), so a release published a moment ago is seen on the next start. Restarts within one minute reuse the last answer.
- Opening the Studio also checks for an update and shows the update window again if one is waiting.

## 0.2.11 (2026-12-11)

- A search box at the top of the Studio side bar finds a setting on any page; picking a result opens the page and makes the setting glow.
- The Theme section header is a card like the other settings: current theme, its note and an arrow.

## 0.2.10 (2026-12-11)

- When a folder can't be found, choosing its new place picks a folder, not a file.
- Folders and files moved or renamed after they were added are found at their new place, using Windows link tracking.
- The follow records are deleted as soon as their item leaves every dock (item removed or dock deleted).
- Import from desktop also brings the folders on the desktop, not only shortcuts and programs.
- A folder whose picture the shell cannot give (for example a cloud folder) shows the standard folder icon instead of an empty spot.
- The move handle sits just outside the case in the theme's text color, so it never covers an icon.
- Docklet checks for updates two seconds after it starts (also after the on/off shortcut) and reuses GitHub's answer for ten minutes.
- A shelf icon whose shadowed picture comes out empty is drawn live instead of vanishing.

## 0.2.9 (2026-12-11)

- Shortcut names setting per dock: Off hides them, Default shows the name beside the icon you point at, Always on writes each name under its icon.
- A look you save keeps its icon size, dock length and name setting, and brings them along when applied to another dock. Ready-made looks still leave sizes alone.
- A small move handle on the case edge appears when the pointer is over an unlocked dock, so clear cases are easy to drag.

## 0.2.8 (2026-12-11)

- Preserve Turkish and other Unicode characters in the update notice.

## 0.2.7 (2026-12-11)

- Open the file location from a shortcut's right-click menu. Windows shortcuts reveal their target when it exists.
- Restore each dock's wheel position on restart, including when Docklet closes while the wheel is still moving.

## 0.2.6 (2026-12-09)

- Four calm case animations with their own look: lava lamp, rain on glass, calm sea and falling leaves.
- Four calm ready-made looks: Peach lamp, Rainy café, Mint sea and Autumn.
- Shortcuts can be dragged to reorder on a locked dock too. Moving the dock and dragging an icon off to remove it still need it unlocked.
- While an update is waiting, a small icon at the top right of the Studio opens the update window again. A Docklet left running checks once a day.

## 0.2.5 (2026-12-09)

- Another check that automatic updates work. No other changes from 0.2.4.

## 0.2.4 (2026-12-09)

- Checks that automatic updates work end to end. No other changes from 0.2.3.

## 0.2.3 (2026-12-09)

- Automatic updates: when a new release is out, Docklet asks on start with Update or Later. Update downloads it, replaces the old program files and reopens; settings and saved looks stay.

## 0.2.2 (2026-12-09)

- Much lighter in the background: shelf icon shadows are drawn once instead of on every frame, and an invisible frame glow is switched off. With several glowing docks this halves the CPU work and cuts memory and GPU use, with the same look and smoothness.
- Docks stop drawing while the PC is locked.

## 0.2.1 (2026-12-09)

- Eighteen ready-made looks at the top of the Appearance page: lively neon, aurora, retro and matrix looks, and calm pastels. A Random card at the end rolls a whole new look, colors included, on every click. Save your own look under a name and it joins the list. Picking one changes only the design; shortcuts, position, name and orientation stay.
- Option lists stay open after a pick and close only when you fold them.
- The Studio header keeps one main button, New Dock; apps are added from the Shortcuts page.

## 0.2.0 (2026-12-09)

- New icon-rim mode, Icons Appear on Approach: icons and their rims stay hidden and only the case shows; the icons nearest the pointer fade in with rims in your colors.
- Case animations are now a quiet background by default: colors are muted and the lane under the icons is shaded. A brightness setting brings back the bright look.
- Three new case animations in your own colors: fireflies, color waves and a light sweep.
- Case animations have their own colors, picked right under the animation on the Appearance page. Existing docks start from their case light colors.
- Eight more case animations that look clearly different: scanner, comet, equalizer, flames, bubbles, ripples, neon stripes and mosaic.
- Case animations are picked from a gallery of large moving previews in your own colors. Speed, brightness and the amount of pieces are sliders now, and the animation can run the other way.
- The case animation is a picker card like the others, with a live preview. Its colors and motion settings sit right under the chosen mode.
- The scanner case animation follows the pointer: its bright core and trail chase the pointer along the case and sway in the middle when the pointer is away.
- Twenty-five ready-made color palettes, such as northern lights, galaxy, lava, sakura, synthwave and rainbow. They work for the case light, the icon rims and the case animation.
- Color Twinkle picks each glow's color at random instead of walking the colors in order, and neighbouring icons avoid fading into the same color.

## 0.1.0 (2026-12-09)

First public release.

- Several horizontal or vertical docks, each with its own theme, frame, lighting and shortcuts.
- A magnify effect with a launch bounce, plus tiles, a 3D wheel and other icon effects.
- Running-app dots, recent files and folder contents in the right-click menu.
- More than twenty themes in a gallery, including retro glass, blue bar and brushed metal looks, and a theme that follows Windows light or dark mode and accent color.
- Wallpaper tint, edge auto-hide and night dimming.
- Game mode that pauses animations during full-screen games and can hide or close Docklet for listed games.
- A global shortcut that fully closes and reopens Docklet.
- Studio editor with a live preview, picture-card options and theme gallery.
- English, Turkish, German and Spanish.
