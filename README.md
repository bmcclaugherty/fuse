<p align="center">
  <img src="docs/media/fuse.svg" width="84" height="84" alt="">
</p>
<h1 align="center">Fuse</h1>
<p align="center"><strong>Drag Windows apps together. Move and resize them as a group.</strong></p>
<p align="center">
  Windows 11 x64 &nbsp; · &nbsp; <a href="https://github.com/bmcclaugherty/fuse/releases/tag/v0.3.0">v0.3.0</a> &nbsp; · &nbsp; Local window management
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

## Update notifications

Fuse checks GitHub for the latest stable release once a day by default. If a newer version is available, **View release** opens that version’s GitHub page in your browser. **Remind me later** waits until the next daily check. **Skip this version** suppresses automatic prompts for that version only.

Right-click the tray icon and choose **Check for updates…** to check immediately, even for a skipped version. For manual checks only, double-click the tray icon and clear **Check GitHub for updates daily** in Preferences.

Fuse only requests public release metadata. GitHub receives the request, including your IP address and Fuse version. Your window titles, workspace data and settings stay on your PC. Fuse stores the next check time and skipped version in `%LOCALAPPDATA%\Fuse\update-check.json`. If GitHub is unreachable, it retries after six hours.

Fuse never downloads or installs updates automatically. To upgrade, exit Fuse and run the newer MSI or replace your portable executable. Saved workspaces and preferences are retained.

## Saved workspaces

1. Arrange one or more groups. Right-click the Fuse tray icon, choose **Save workspace…** and enter a name. Fuse saves all current groups, including their monitors, positions, gaps and divider proportions. Ungrouped windows are omitted.
2. Open your apps and choose **Restore workspace → your workspace name**. Fuse matches windows by app and title. If a match is unclear, choose windows by tile position. If an app is missing, open it and click **Refresh**. All tiles need a match before Fuse moves anything.
3. Choose **Workspaces…** to preview, rename, update or delete a layout. **Update layout** replaces the selected workspace with all current groups. Deleting a workspace leaves the open windows in place.

For automatic restore, check **Restore this workspace when Fuse starts** for one workspace. For sign-in, also enable **Start Fuse when I sign in** in Preferences. Fuse waits up to two minutes for the apps to appear. Opening Workspaces, creating a group, pausing or choosing **Cancel startup restore** stops the wait for this session.

Fuse arranges open windows. You or Windows must reopen apps, tabs and files. If a display is missing, the group moves to the primary display. Saved positions scale to the available work area. Restoring a workspace replaces any existing groups that share its windows.

Workspace names, layout data, process names and SHA-256 fingerprints of window titles stay in `%LOCALAPPDATA%\Fuse\workspaces.json`. Fuse does not save full window titles, screenshots or launch commands there.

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

Double-click the tray icon to adjust the snap distance, gap, excluded processes or optional sign-in startup. Settings are stored in `%LOCALAPPDATA%\Fuse\settings.json`. Pausing or exiting clears active groups and keeps saved workspaces.

## Compatibility

- Use resizable windows on the same desktop. Fuse skips maximized, fullscreen and always-on-top windows, tool windows and standard dialogs. Elevated apps and custom title bars may ignore drag or positioning events.
- Windows Snap, display changes or an app enforcing a different size can release a group. Windows handles minimize animations.
- Fuse runs locally using Win32 events and layered windows. Recording is confined to the separate development tools.

To remove Fuse, disable sign-in startup if enabled and exit from the tray. Uninstall through Windows Settings or delete the portable EXE. Preferences and saved workspaces are retained.

## Contributing

[Build and test](CONTRIBUTING.md) · [Report a bug](https://github.com/bmcclaugherty/fuse/issues/new?template=bug.yml) · [Suggest a feature](https://github.com/bmcclaugherty/fuse/issues/new?template=feature.yml)

The GIF shows Chrome, Windows Calculator and Microsoft Paint on Windows 11. The page visible in Chrome is [Mount Fuji on Wikipedia](https://en.wikipedia.org/wiki/Mount_Fuji).
