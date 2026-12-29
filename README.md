# AizenVI

## [💬 Join the AizenVI Discord](https://discord.gg/XrKPNMmcdT)

Get help, share screenshots and performance results, or send feedback in English or French.

> [!IMPORTANT]
> NVIDIA is the primary GPU target. AMD support is experimental. Intel graphics are unsupported.

A Windows x64 launcher for VI Native engine. Choose a console profile and a graphics preset, prepare known shaders and pipelines, then launch from the same executable next time.

[Download AizenVI 1.0.1 for Windows x64](https://github.com/Natryzz/AizenVI/releases/download/v1.0.1/AizenVI-1.0.1-win-x64.exe) · [Release files and checksums](https://github.com/Natryzz/AizenVI/releases/tag/v1.0.1)

![AizenVI first launch](docs/setup.png)

## Before you start

You need 64-bit Windows, .NET Framework 4.8, a DirectX 12–capable NVIDIA graphics card with a compatible driver, and your own compatible game files. The download contains no game installation, saves or prebuilt game caches. The executable is unsigned. Check its SHA-256 against the published checksums. Keep Windows security protections enabled.

## First launch

1. Run **AizenVI-1.0.1-win-x64.exe**. The app unpacks its runtime under `%LOCALAPPDATA%\AizenVI\shared`. Keep free space there for generated files.
2. Optionally use **Import saves** or **Runtimes** on the welcome screen. Browse to the game folder or drop it onto the folder screen. AizenVI checks for `game_scarlett_master.exe`, `common.rpf` and the `data` folder.
3. Select Series S or Series X and choose a preset. Start with **Series S · Balanced** if unsure.
4. Click **Prepare & play**. The first run can take time. You may minimize preparation. The compact splash appears as the game starts.

Run the same executable again to reuse your choices. Hold **Shift** at startup or use `--setup` to revisit setup. Applying a preset again replaces the five settings below. Later launches preserve in-game edits.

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

| Profile | Preset | Upscaler mode | Texture levels down | Draw distance | Crowd and traffic |
|---|---|---|---:|---:|---:|
| Series S | Performance | Performance | 2 | 40% | 25% |
| Series S | Balanced | Balanced | 2 | 50% | 40% |
| Series S | Quality | Quality | 1 | 60% | 50% |
| Series X | Performance | Performance | 2 | 50% | 40% |
| Series X | Balanced | Balanced | 1 | 70% | 50% |
| Series X | Quality | Quality | 0 | 90% | 65% |

Render scale depends on an active upscaler. GPU-specific features such as XeSS frame generation require separate compatible runtimes and drivers. The package does not bundle XeSS, DLSS or Streamline. The engine may offer optional runtime downloads. The upstream fixed-save benchmark is disabled. New scenes can still trigger compilation, especially before a pipeline list exists.

## Moving from another launcher

Choose **Import saves** and select a compatible `saves` folder or its parent. Close the previous launcher first. AizenVI recognizes the 7952987A profile with the standard 0009000000000001 account and versioned SARC save slots. A single loose file or a different console/account layout is unsupported. Importing replaces the entire AizenVI save profile after confirmation and file verification. It does not merge individual slots. The original folder is left in place.

## Runtimes and updates

**Runtimes** opens the Microsoft Visual C++ x64 installer download or installs optional NVIDIA DLSS, AMD FSR or Intel XeSS components. FSR and XeSS are optional features on compatible NVIDIA hardware. Direct3D Agility and SDL3 are bundled. Internet access is required to download optional components.

Choose **Update** to download the next stable release and install it automatically after checksum and runtime checks, or **Skip** to keep playing. If the GitHub digest is unavailable, use the release page. After an automatic update, keep using the same shortcut. Hold **Ctrl + Shift** on launch or run with `--rollback` to switch back to the previous launcher. Rollback leaves game saves and settings in place.

## Local data and support

Settings and saves live under `%APPDATA%\app.aizeniv.build\data\7952987A`. Back this up before removing the runtime. Previous save profiles are kept in `%APPDATA%\app.aizeniv.build\backups`. Your launcher profile, settings, saves and optional SDKs use the same roaming home between releases. Engine binaries and the shader cache remain local.

[Report a problem](https://github.com/Natryzz/AizenVI/issues) with your GPU, driver, profile and steps to reproduce. Remove personal paths and identifiers from any log excerpts.

## Source and credits

See [BUILD.md](BUILD.md) for the launcher and corresponding engine source. AizenVI is an independent community project built on Suspect Native and Darner. The engine's GPL license, credits and third-party notices are included in the matching source archive and installed runtime. Microsoft Direct3D and SDL are provided under their own terms. No affiliation with the game developer, publisher or console manufacturers is implied.
