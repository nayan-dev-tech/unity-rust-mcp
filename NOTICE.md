# Third-Party Attribution & Notice

**unity-rust-mcp** v2.0.0 is derived from and builds upon the MIT-licensed project:

- **Patina Unity MCP** (`taygunsavas/patina-unity-mcp` v1.3.0)
  - Copyright (c) Taygun Savas
  - License: MIT (`https://github.com/taygunsavas/patina-unity-mcp/blob/main/LICENSE`)
  - Upstream foundation: local TCP broker + session management, assembly-reload parking/replay, modal-dialog mitigation, and the original 87 Unity Editor command handlers.

## v2.0.0 Additions by Nayan Dev Tech (`nayan-dev-tech/unity-rust-mcp`)

- Renamed crate/binary/UPM package to `unity-rust-mcp` / `com.nayandev.unity-rust-mcp` with `opt-level = 3`, full LTO, `codegen-units = 1`, `panic = "abort"`, `strip = true` release optimization.
- Raised bridge frame limit from 4 MB to 16 MB and enabled `TCP_NODELAY` on broker sockets.
- Added `--exec off|guarded|full` (`UMCP_EXEC`) and `--read-only` (`UMCP_READ_ONLY`) server-enforced safety policies plus `doctor`, `instances`, `commands`, and `call` CLI subcommands.
- Added first-class MCP tools: `unity_capabilities`, `unity_call` (with native MCP `image/png` content block extraction!), `unity_batch`, `unity_look`, `unity_exec`, `unity_sessions`, and `unity_health`.
- Added 37 new Unity 6.3 LTS Editor commands (`87 -> 124` total): visual captures (Game/Scene/2x2 Orbit/Closeup), in-memory Roslyn C# execution (zero domain reload, Undo rollback), transactional `batch_execute`, script patching & search, lighting presets & URP Volume builder, cameras, uGUI Canvas/elements builder, physics & grounding measurements, terrain sculpting & prefab scattering, reflection-safe NavMesh bake, PBR materials & shader compiler diagnostics & procedural PNG textures, Blender-to-Unity asset importer & model inspector, Package Manager control, player builds, render pipeline/profiler snapshots, official Unity 6 splash/URP optimizer, project health audit, Animator Controller builder, and SceneView alignment.
