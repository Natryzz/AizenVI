## AizenVI 1.0.4

[**Download for Windows x64**](https://github.com/Natryzz/AizenVI/releases/download/v1.0.4/AizenVI-1.0.4-win-x64.exe) · [**Join Discord**](https://discord.gg/XrKPNMmcdT)

![AizenVI Home page](https://raw.githubusercontent.com/Natryzz/AizenVI/v1.0.4/docs/dashboard.png)

### New launcher

- **Home** has the Play button, your last session, quick settings and your saves in one place.
- **Sessions** shows your real FPS over time, without generated frames, and points out what slowed the game down: a full graphics card, a busy processor or crowded streets.
- **Settings** are searchable and explain what each option does. Three themes: Vice Sunset, Black and White.
- **Six new presets.** Performance, Balanced and Quality are now tuned separately for Series S and Series X, and include shadows, reflections and volumetrics. Your previous settings are kept when you apply one.
- **Discord Rich Presence**, off until you turn it on.

### Saves and support

- Back up your saves to a ZIP that is checked file by file, and restore any earlier backup. A restore keeps the saves it replaces.
- **System → Support report** writes a text file with your hardware and settings, with names and paths removed. Nothing is sent.

### In the game

- **Rain.** Falling rain is now turned on in free roam. Before, the world could get wet with no rain in the air.
- **Less grain** in shadows and lighting.
- **Textures.** Less moving of textures in and out of graphics memory when the card is nearly full, which should reduce blurry textures on cards with little memory.

### Good to know

- No FPS gain is promised. Results depend on your PC and settings.
- The launcher passes all its automated tests. In the engine, 976 tests pass and nine known ones fail (menu look, achievement texts, one shader check and a store file check). This exact build has not had a long play test. The rain and texture changes have not been confirmed in the game yet. Tested on one NVIDIA PC. If something goes wrong, [open an issue](https://github.com/Natryzz/AizenVI/issues) or tell us on Discord.

### Updating

Choose **Update** when AizenVI offers it, or download the EXE above. Your saves, settings and caches stay in place. After an automatic update, hold **Ctrl + Shift** at startup to go back to the previous launcher.

Windows x64, .NET Framework 4.8, Microsoft Edge WebView2 Runtime, compatible DirectX 12 graphics and your own game files are required. NVIDIA is the primary target. AMD support is experimental. Intel graphics are unsupported.

The executable is unsigned. Verify it against **SHA256SUMS.txt**. **AizenVI-1.0.4-source.zip** contains the launcher, engine source, pipeline catalog, build instructions, licenses and credits.
