# Build AizenVI 1.0.4

The launcher is in **launcher** and the engine in **engine**. The one missing piece is aizen-pipelines.bin (62 MB, too large for the repository): take it from **AizenVI-1.0.4-source.zip** on the release page and put it next to Build-Engine.ps1.

Use Windows x64 with Visual Studio C++ build tools, Windows SDK, the .NET Framework C# compiler, and rustup with the toolchain specified by engine/rust-toolchain.toml. Use the MSVC x64 target.

1. Put Microsoft's Direct3D Agility SDK 1.620.2 x64 D3D12Core.dll and its license under D3D12 as D3D12Core.dll and microsoft-d3d12-license.txt. The package is Microsoft.Direct3D.D3D12 from NuGet.
2. In PowerShell, run Build-Engine.ps1 at the archive root to build the native library, maker and host. The build uses both Cargo lockfiles. The host embeds the native components and Direct3D runtime.
3. Create launcher/runtime and copy build/host/release/suspect-native.exe into it. Copy LICENSE, NOTICE.md, THIRD-PARTY-NOTICES.md and CREDITS.md from engine into launcher/runtime. Copy microsoft-d3d12-license.txt from D3D12 into launcher/runtime. Add the official SDL 3.4.20 Windows x64 SDL3.dll and its license as sdl3-license.txt there.
4. Run launcher/Build.ps1. The result is launcher/AizenVI-1.0.4-win-x64.exe.

Run the executable with --portable-check in a new writable directory to verify extraction under AizenVI-test without starting the game. Use --preview-setup for UI previews.

The source archive contains the engine fork used for this build, including Aizen changes to pre-launch preparation, input and rendering. The upstream engine documentation may reference earlier names and commands. See engine/NOTICE.md, engine/CREDITS.md, engine/THIRD-PARTY-NOTICES.md and engine/LICENSE. The included GPL text covers the engine. Individual third-party components retain their notices.

Keep aizen-pipelines.bin in the archive root. Build-Engine.ps1 embeds these pipeline descriptions in the host. For isolated migration and update tests, run launcher/tests/Run.ps1. The candidate executable is a test fixture only.

Before building the launcher or running its tests, extract the Microsoft.Web.WebView2 1.0.2903.40 NuGet package into a temporary folder and copy lib/net462 and runtimes/win-x64/native to the same relative paths in launcher. The dashboard includes adapted VODKA 0.9.2 styles and section definitions under GPLv3 and Archivo fonts under SIL OFL. See launcher/dashboard/LICENSE and launcher/dashboard/fonts/OFL.txt.


launcher/tests/RunFeatures.ps1 covers backups, restore, report redaction and session figures. launcher/tests/RunPresence.ps1 covers Discord IPC.
