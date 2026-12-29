## [💬 Join the AizenVI Discord](https://discord.gg/9kMYePX72f)

Get help, share screenshots and performance results, or send feedback in English or French.

> [!IMPORTANT]
> **NVIDIA GPUs only.** AizenVI 1.0.0 supports Windows x64 with a DirectX 12–capable NVIDIA GPU. AMD and Intel graphics cards are unsupported.

AizenVI 1.0.0 is the first public Windows x64 build. Download **AizenVI-1.0.0-win-x64.exe** below. You need your own compatible game files.

### What’s included

- Animated monochrome setup with drag-and-drop game folder selection.
- Series S and Series X profiles, each with Performance, Balanced and Quality presets.
- Optional save import for compatible 7952987A profiles, with a backup before replacement.
- Runtime setup for Microsoft Visual C++ x64, DLSS, FSR and XeSS.
- Update or Skip prompt for newer stable GitHub releases. Open the downloaded EXE to switch versions.
- Shader translation and known pipeline preparation with progress and elapsed time.
- Compact launch splash on repeat starts. Hold **Shift** to reopen setup.

### Getting started

Run the executable, select your game folder, choose your profile, then click **Prepare & play**. Series S Balanced is the default. The runtime unpacks to `%LOCALAPPDATA%\AizenVI\1.0.0`. Settings and saves use `%APPDATA%\app.aizeniv.build`. To move a compatible save profile, choose **Import saves** on the welcome screen. Import replaces the whole profile and keeps a backup. Hold Shift at launch to access these tools later.

### Before you install

This build is unsigned. Verify the download against **SHA256SUMS.txt**. Windows x64, .NET Framework 4.8, a DirectX 12–capable NVIDIA GPU and suitable drivers are required. Optional GPU vendor runtimes are separate. The optional fixed-save benchmark is disabled because its sample save is excluded. Newly encountered pipelines can still compile during gameplay. Hardware compatibility and in-game performance have not been benchmarked for this release.

### Source

The launcher source is in the tagged repository. **AizenVI-1.0.0-source.zip** also includes the corresponding modified Suspect Native engine source, build scripts, licenses and upstream credits. No game installation, saves or personal caches are included.