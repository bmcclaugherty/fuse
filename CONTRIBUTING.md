# Working on Fuse

## Build and test

```powershell
.\build.ps1 -Installer
```

Use the .NET 10 SDK on Windows x64. Run `.\build.ps1` for the geometry tests and standalone release. Add `-Installer` to provision WiX 5.0.2 locally and build the MSI. The included icon is ready to use. Its optional generator uses Python and Pillow.

`dotnet run --project Tests -c Release` checks all four attachment edges, nested geometry, minimum sizes, collapse and 300 seeded randomized sequences. Tests for real desktop interaction are separate. They move the mouse, launch isolated test windows and require a dedicated, unlocked, idle desktop. Exit any running Fuse instance before using them.

1. Build the standalone app and run `dotnet build Showcase -c Release`. Python 3 and the .NET 10 runtime must be on the path. If using a private SDK, set DOTNET_ROOT to its directory.
2. For the sample-window test, set FUSE_STAGE to the top-left physical x,y coordinates of a free 1680 × 1080 area at 100% scaling. The default is 2970,145. Run `python tools/demo.py --record` with FFmpeg available. This records that desktop rectangle to `recording/raw.mp4`. Keep other windows and notifications outside it. Without --record, Pillow is used for diagnostic screenshots.
3. For the cross-process test, build `dotnet build Fuse -c Release` and review the display coordinates in `tools/interop.py` for your setup. The test assumes Chrome, a 100% screen to the right and a 125% screen to the left. It uses a separate Chrome profile. Set FUSE_BIN to the absolute path of the published executable to test that instead of the development build.

The sample-window test uses three real native sample windows displaying original travel content. A separate test harness drives desktop input, commands the restore of one window and verifies the geometry. The captions are rendered in a background window. In both integration tests, Fuse is restricted to the test process IDs.

## Code map

| Path | Responsibility |
| --- | --- |
| `Fuse/Layout.cs` | Split tree, geometry, minimum sizes and edge matching |
| `Fuse/Manager.cs` | Drag, snap, resize, minimize and restore events |
| `Fuse/Win.cs` | Win32 calls, eligibility and DWM bounds |
| `Fuse/Glass.cs` | Connection previews and draggable dividers |
| `Fuse/Program.cs` | Tray menu, preferences and application lifetime |
| `Setup/Fuse.wxs` | Per-user installer and Start menu shortcut |

## Review

Use a branch and describe the desktop workflow in your pull request. For changes to window positioning, include the Windows build, scaling and applications you tested. Keep raw recordings, credentials, personal files and build outputs out of commits.

## Release

1. Update the version in `Fuse/Fuse.csproj`. The MSI reads this value during the build. Update the README and changelog.
2. Run the installer build from a clean checkout. Check that the MSI contains the same executable as the portable build.
3. Tag the tested commit. Create a draft GitHub release with the MSI, portable EXE and SHA-256 manifest.
4. Compare the uploaded digests with the local files. Publish the release and verify the download links.
