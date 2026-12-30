<p align="center">
  <img src="docs/media/fuse.svg" width="84" height="84" alt="">
</p>
<h1 align="center">Fuse</h1>
<p align="center"><strong>Drag Windows apps together. Move and resize them as a group.</strong></p>
<p align="center">
  Windows 11 x64 &nbsp; · &nbsp; <a href="https://github.com/bmcclaugherty/fuse/releases/tag/v0.1.0">v0.1.0</a> &nbsp; · &nbsp; Runs locally
</p>

<p align="center">
  <a href="https://github.com/bmcclaugherty/fuse/releases/latest/download/Fuse-Setup.msi"><strong>Download installer</strong></a>
  &nbsp; · &nbsp; <a href="https://github.com/bmcclaugherty/fuse/releases/latest/download/Fuse.exe">Portable EXE</a>
  &nbsp; · &nbsp; <a href="CHANGELOG.md">Changelog</a>
</p>

<p align="center">
  <img src="docs/media/grouping.gif" width="832" alt="Chrome and Calculator snap together. Paint docks below Calculator and the shared dividers resize all three windows.">
</p>

Fuse lives in the Windows notification area. Pull a calculator alongside a browser, drop Paint underneath it, then drag the long divider to give your browser more room. The group floats anywhere on your desktop. Each app keeps its title bar and taskbar button.

> [!IMPORTANT]
> **AI-generated code**
> OpenAI Codex generated the code for Fuse. The tests cover common layouts, but bugs may still cause windows to move or resize unexpectedly. Save your work before trying Fuse and review the source before relying on it.

## Get started

1. Download the [per-user installer](https://github.com/bmcclaugherty/fuse/releases/latest/download/Fuse-Setup.msi) and launch **Fuse** from Start, or run [Fuse.exe](https://github.com/bmcclaugherty/fuse/releases/latest/download/Fuse.exe) directly. Both include the .NET runtime. Use one copy at a time.
2. Open two resizable windows. Drag one by its title bar toward an edge of the other.
3. Release when the teal connection appears. Drag the divider to adjust the split.

The binaries are unsigned. The [release page](https://github.com/bmcclaugherty/fuse/releases/latest) includes SHA-256 checksums for both downloads.

## Controls

| To | Do this |
| --- | --- |
| Stack another app | Drag a window to the top or bottom edge of a tile. |
| Resize a row or column | Click a grouped window and drag a teal divider. Short dividers affect only their stack. |
| Move the group | Drag any member’s title bar. |
| Minimize or restore | Minimize one member, then restore any member from the taskbar. |
| Detach a window | Hold **Ctrl** and drag its title bar. The other windows fill the gap. |
| Skip snapping | Hold **Shift** during a drag. Starting a grouped drag with Shift also detaches that window. |
| Release all groups | Right-click the Fuse tray icon and choose **Ungroup all**. |

Double-click the tray icon to adjust the snap distance, gap, excluded processes or optional sign-in startup. Settings are stored in `%LOCALAPPDATA%\Fuse\settings.json`. Pausing or exiting leaves windows in place and clears group membership.

## Compatibility

- Use resizable windows on the same desktop. Fuse skips maximized, fullscreen and always-on-top windows, tool windows and standard dialogs. Elevated apps and custom title bars may ignore drag or positioning events.
- Windows Snap, display changes or an app enforcing a different size can release a group. Windows handles minimize animations.
- Fuse runs locally using Win32 events and layered windows. Recording is confined to the separate development tools.

To remove Fuse, disable sign-in startup if enabled and exit from the tray. Uninstall through Windows Settings or delete the portable EXE. Preferences are retained.

## Contributing

[Build and test](CONTRIBUTING.md) · [Report a bug](https://github.com/bmcclaugherty/fuse/issues/new?template=bug.yml) · [Suggest a feature](https://github.com/bmcclaugherty/fuse/issues/new?template=feature.yml)

The GIF shows Chrome, Windows Calculator and Microsoft Paint on Windows 11. The page visible in Chrome is [Mount Fuji on Wikipedia](https://en.wikipedia.org/wiki/Mount_Fuji).
