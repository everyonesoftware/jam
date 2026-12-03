# Jam for Windows

Jam (formerly Music) is a native WinUI 3/C# client for the same Navidrome server used by the Android app. The approved visual reference is `../../mockups/windows-native-v3.html`; the production app does not embed that HTML, mockup artwork, example credentials, or a demo music library.

## Projects

- `Music.App/`: native WinUI/XAML shell, Windows audio playback, protected credentials, connection and update settings.
- `Music.Core/`: platform-independent Navidrome protocol, music models, SQLite playback/view persistence.
- `Music.Core.Tests/`: executable protocol and persistence tests with isolated fixtures. These tests do not contact a personal server.

Android remains in the existing `android/` directory. This work does not reorganize or change its implementation or release workflow.

## Prerequisites and commands

Use the .NET SDK selected by `global.json` (10.0.404, allowing later servicing patches). Windows 10 version 2004 or newer and x64 are the initial target. Run the native application on Windows, not Linux/WSL.

From this directory:

```powershell
# Protocol, persistence, and collection behavior tests (Windows or Linux).
dotnet test Music.Core.Tests/Music.Core.Tests.csproj -c Release

# Runtime-XAML source contracts and platform-independent request/view policy checks.
python -m unittest discover -s validation -p test_source_contracts.py -v
dotnet run --project validation/LogicChecks.csproj -c Release

# Build on Windows.
dotnet build Music.App/Music.App.csproj -c Release

# Publish a self-contained Windows folder on Windows.
dotnet publish Music.App/Music.App.csproj -c Release -r win-x64 --self-contained true -o artifacts/windows/win-x64

# Launch the published app on Windows.
./artifacts/windows/win-x64/Music.exe
```

Keep the entire published folder together. This raw folder is **not an installer or a signed release**. Use the [installer and release tooling](RELEASING.md) to create a Velopack setup package from a clean committed checkout on Windows.

The interface XAML is embedded and loaded by WinUI's native `XamlReader`, with event handlers attached by C#. It remains native WinUI, not a WebView. This also allows the real Windows-targeted C# code to be cross-compiled without the Windows-only XAML compilation tools. A cross-build does **not** verify runtime XAML loading, actual playback, device switching, or a complete distributable package:

```sh
dotnet build Music.App/Music.App.csproj -c Release -p:OutputType=Library -p:WindowsAppSDKSelfContained=false -p:PrepareForRunDependsOn=CopyFilesToOutputDirectory
```

These overrides compile a library and skip Windows SDK resource processing for the Linux compile gate only. Never apply them to the Windows release build. Full self-contained deployment uses Windows SDK manifest tools and must be built on Windows. Changed Windows inputs run Linux compatibility checks and native Windows packaging, launch and uninstall gates. Only the final release job writes the verified installer and full update feed into the shared release. Local checks do not establish hosted execution.

## Product constraints

- Familiar sage palette, album-first Library, and desktop-only layout.
- Sidebar: Library, Playlists, Albums, Songs (musical note), with Settings separately anchored.
- Playlists and Albums default to grids. View preferences belong to each collection; dedicated collection pages do not link to “View all” themselves.
- Search hides result sections without matches, including Playlists.
- Settings is a main-view page with actual connection fields and an Updates section.
- There is no option to forget playback position and no launch-at-sign-in feature.
- Browsing a collection must not replace the active queue. Playback starts only through an explicit action.
- Queue order, duplicate song occurrences, selected occurrence, and position are scoped to a connection. Cold restore must remain paused.
- Media output is bottom left and Queue is bottom right, beneath transport.

## Security and data

Only connect to a trusted HTTPS Navidrome endpoint. Unit-test loopback HTTP support is explicit and must not enable arbitrary insecure production servers. Credentials must not appear in logs, error details, SQLite, view models bound to XAML, artwork references, or saved stream URLs. The Android client is the compatibility reference for salted Subsonic token authentication and safe error handling; the server still receives authenticated requests over HTTPS.

Windows credentials remain in the `EveryoneSoftware.Music` PasswordVault scope, and the profile, offline cache and playback state retain their existing locations. The Jam name does not require a data migration or a fresh sign-in. Failed connection attempts must not discard the previously working connection/session. No real credentials are included in this repository or required to run the core tests.

## Updates and release

Velopack setup and Settings display **Jam**, but the executable is still `Music.exe`, the Velopack package ID is still `MusicWindows`, and Windows release asset names are unchanged. The app checks for updates at startup on managed installs and in Settings; downloading and restarting to install are explicit actions. The Windows installer and update feed are published in the shared release alongside the Android download; see [RELEASING.md](RELEASING.md).

No forced restart during playback, no startup registration, and no audio auto-resume at cold launch are intended product behavior.

## Validation boundary

Actual check results and the Windows smoke-test checklist are recorded in [VALIDATION.md](VALIDATION.md).

Core tests and Windows-targeted C# compilation can run in the development container. The container does not expose a Windows desktop or mounted Windows toolchain. Native UI launch, runtime XAML resolution, audio decoding/seek/restore, media keys, Bluetooth/device selection, credential storage, installation, and upgrade survival must be exercised on Windows before this is called a verified usable Windows release. Testing against a real Navidrome library is separate from isolated protocol fixtures.
