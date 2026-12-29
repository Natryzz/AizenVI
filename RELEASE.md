[**Download AizenVI 1.0.1 for Windows x64**](https://github.com/Natryzz/AizenVI/releases/download/v1.0.1/AizenVI-1.0.1-win-x64.exe) · [**Join Discord**](https://discord.gg/XrKPNMmcdT)

### Upgrading from 1.0.0

Open the new EXE once and use it for future launches. The 1.0.0 updater can download this release, but you still need to open it yourself. Keep the old installation in place until migration finishes.

### What changed

- **Shared shader and pipeline cache.** The first launch copies the old cache into `%LOCALAPPDATA%\AizenVI\shared`. Allow enough free space for a second copy. The original stays in place. Saves and settings remain under `%APPDATA%\app.aizeniv.build`.
- **Compatibility checks.** The engine validates the game build, shader format, graphics card, driver and runtime. Moving the cache can trigger a one-time pipeline check. Incompatible or damaged data may be rebuilt, and new scenes can still need compilation.
- **Startup.** The launcher reads frequently used files during game checks and detects the game window sooner.
- **Automatic installation after approval.** Starting with 1.0.1, choose **Update** to download, verify, install and open a newer stable release. Choose **Skip** to continue on the current version. Keep using the same shortcut.
- **Rollback.** After an automatic install, hold **Ctrl + Shift** when opening AizenVI, or run it with `--rollback`, to restore the previous launcher. This does not restore earlier saves or settings.

### Requirements

Windows x64, .NET Framework 4.8, compatible DirectX 12 graphics and your own game files. NVIDIA is the primary target. AMD support is experimental. Intel graphics are unsupported.

This release is unsigned. Check the EXE against **SHA256SUMS.txt**. **AizenVI-1.0.1-source.zip** includes the launcher and matching engine sources, build instructions and licenses.
