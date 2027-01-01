Local changes adapted from TrustNo1/Darner v2026.12.28.01 (738fa445bb6b646a024bc0aa9401339d7f14f081), GPL, https://git.gtahub.st/TrustNo1/Darner

Renderer pipeline history prefetch, RAM-aware warmup and deferred D3D12 resource release. AizenVI checks free physical memory before expanding warmup, enforces Send and caps the release backlog at 128 objects.

Ray tracing instance validation follows the same Darner release. A top-level structure cannot be a child instance when it reuses a bottom-level address.

Local outdoor build, 2026-12-30. Adapted TrustNo1/Darner PR 1399, commit 6de73a732 (GPL), https://git.gtahub.st/TrustNo1/Darner/commit/6de73a732
Graphics ray builds share a permanent 32 MiB scratch allocation per renderer. Compute lists use independent buffers. Oversized builds keep the existing per-recorder path. This avoids retiring memory referenced by an unsubmitted list in this older renderer. Includes the adapted two-recorder ray-hit test. AizenVI also reuses descriptor row keys and skips futile texture heap searches. No shader, visual or cache format changes.

AizenVI 1.0.4. Texture snapshots, host memory budgeting, video memory monitoring and delayed-read scheduling from TrustNo1/Darner v2026.12.28.01 (GPL-3.0). The longer noise sequence for shadows and lighting from LarpSandwich Native (GPL-3.0-or-later), by way of Tequila v1.1.0-rc1. See CREDITS.md.

AizenVI 1.0.5. No new ports. The `fly` step of the benchmark routes (scene/mod.rs) is AizenVI's own.
