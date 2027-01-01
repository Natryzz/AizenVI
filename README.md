# AizenVI — GTA VI launcher for Windows x64

AizenVI is an independent, open-source launcher for Grand Theft Auto VI (GTA VI) on Windows. Choose a graphics preset, prepare shaders and pipelines, and import compatible saves. After setup, open the dashboard or launch straight into the game.

**[Download AizenVI for Windows](https://github.com/Natryzz/AizenVI/releases/latest)** · **[Join Discord](https://discord.gg/XrKPNMmcdT)** · [Project website](https://natryzz.github.io/AizenVI/) · [Compare presets](#presets)

![AizenVI Home page with the Play button, quick settings and saves](docs/dashboard.png)

## What you can do with AizenVI

- Choose between Series S and Series X profiles, each with Performance, Balanced and Quality presets.
- See your real FPS, memory use and what slowed the game down after each session.
- Search graphics settings in the dashboard or open the in-game menu with **F10**.
- Reuse compatible shader and pipeline caches across launcher updates.
- Import a supported save profile with a backup of the current one.

You need your own game files. NVIDIA is the primary GPU target. AMD support is experimental. Intel graphics are unsupported.

## Before you start

The updated dashboard uses Microsoft Edge WebView2 Runtime. You need 64-bit Windows, .NET Framework 4.8, a DirectX 12–capable NVIDIA graphics card with a compatible driver, and your own compatible game files. The download contains no game installation, saves or prebuilt game caches. The executable is unsigned. Check its SHA-256 against the published checksums. Keep Windows security protections enabled.

## First launch

1. Open the [latest release](https://github.com/Natryzz/AizenVI/releases/latest) and run the Windows x64 EXE. The app unpacks its runtime under `%LOCALAPPDATA%\AizenVI\shared`. Keep free space there for generated files.
2. Optionally use **Import saves** or **Runtimes** on the welcome screen. Browse to the game folder or drop it onto the folder screen. AizenVI checks for `game_scarlett_master.exe`, `common.rpf` and the `data` folder.
3. Select Series S or Series X and choose a preset. Start with **Series S · Balanced** if unsure.
4. Click **Prepare & play**. The first run can take time. You may minimize preparation. The compact splash appears as the game starts.

Run the same executable again to reuse your choices. Hold **Shift** at startup or use `--setup` to revisit setup. Applying a preset again replaces the settings in the table below. Your previous settings are kept as a profile you can load. Later launches preserve in-game edits.

## Dashboard and controls

Choose **Dashboard** under **Startup** to see the launcher before each game, or **Direct launch** to skip it. The dashboard includes light and dark themes, a searchable settings editor, game files, save tools and runtime setup.

| Key | Action |
| --- | --- |
| Hold **Ctrl** when opening AizenVI | Open the dashboard once |
| Hold **Shift** when opening AizenVI | Run setup again |
| **F10** in game | Open **Display and info → Start → Show launcher on startup** to change the next launch |
| **F9** in game | Cycle through FPS only, compact, full and off |
| **F4** in game | Toggle the standalone FPS line |

Upgrading from 1.0.0? Open the new EXE once and keep the old installation in place until migration finishes. The first run copies caches to the shared directory. Allow space for a second copy. Driver or hardware changes and a different program path can trigger pipeline preparation.

## Presets

| Profile | Preset | Upscaler | Textures | Draw distance | Crowd, traffic | Sun shadows | Lamp shadows | Reflections | Volumetrics |
|---|---|---|---|---:|---:|---|---|---|---|
| Series S | Performance | Performance | 1 level down | 40% | 40%, 40% | Medium | Low | Low | Low |
| Series S | Balanced | Balanced | 1 level down | 50% | 40%, 40% | High | High | Medium | Low |
| Series S | Quality | Quality | Full | 100% | 100%, 100% | High | High | High | Medium |
| Series X | Performance | Performance | 1 level down | 60% | 50%, 50% | Medium | Medium | Medium | Low |
| Series X | Balanced | Balanced | Full | 80% | 75%, 75% | High | High | High | Medium |
| Series X | Quality | Quality | Full | 100% | 100%, 100% | High | High | Ultra | Medium |

A preset changes only these settings. It leaves your upscaler, frame generation, resolution, language and everything else alone.

Render scale depends on an active upscaler. GPU-specific features such as XeSS frame generation require separate compatible runtimes and drivers. The package does not bundle XeSS, DLSS or Streamline. The engine may offer optional runtime downloads. The upstream fixed-save benchmark is disabled. New scenes can still trigger compilation, especially before a pipeline list exists.

## Moving from another launcher

Choose **Import saves** and select a compatible `saves` folder or its parent. Close the previous launcher first. AizenVI recognizes the 7952987A profile with the standard 0009000000000001 account and versioned SARC save slots. A single loose file or a different console/account layout is unsupported. Importing replaces the entire AizenVI save profile after confirmation and file verification. It does not merge individual slots. The original folder is left in place. To go back, open **Saves → Restore** and pick a backup. The profile being replaced is kept as a new backup, so a restore can be undone.

## Runtimes and updates

**Runtimes** opens the Microsoft Visual C++ x64 installer download or installs optional NVIDIA DLSS, AMD FSR or Intel XeSS components. FSR and XeSS are optional features on compatible NVIDIA hardware. Direct3D Agility and SDL3 are bundled. Internet access is required to download optional components.

Choose **Update** to download the next stable release and install it automatically after checksum and runtime checks, or **Skip** to keep playing. If the GitHub digest is unavailable, use the release page. After an automatic update, keep using the same shortcut. Hold **Ctrl + Shift** on launch or run with `--rollback` to switch back to the previous launcher. Rollback leaves game saves and settings in place.

## Local data and support

Settings and saves live under `%APPDATA%\app.aizeniv.build\data\7952987A`. Back this up before removing the runtime. Previous save profiles are kept in `%APPDATA%\app.aizeniv.build\backups`. Your launcher profile, settings, saves and optional SDKs use the same roaming home between releases. Engine binaries and the shader cache remain local.

[Report a problem](https://github.com/Natryzz/AizenVI/issues) with your GPU, driver, profile and steps to reproduce. **System → Support report** saves a text file on your PC with your hardware, changed settings and last session, and removes names, paths and tokens. Nothing is sent. Read it before you attach it.

## Source and credits

See [BUILD.md](BUILD.md) for the launcher and corresponding engine source. AizenVI is an independent community project built on Suspect Native and Darner. The engine's GPL license, credits and third-party notices are included in the matching source archive and installed runtime. Microsoft Direct3D and SDL are provided under their own terms. No affiliation with the game developer, publisher or console manufacturers is implied.

Dashboard styles and section definitions adapted from VODKA 0.9.2 under GPLv3. See [dashboard license](launcher/dashboard/LICENSE) and [Archivo font license](launcher/dashboard/fonts/OFL.txt).
