---
name: unity-rust-mcp
description: >-
  Builds, inspects, shades, lights, optimizes, and tests Unity 6.3 LTS games via `unity-rust-mcp` (124 commands, pure Rust). Use when creating Unity scenes, scripts, URP PBR materials, shaders, UI, terrain, lighting, Animator controllers, importing Blender `.fbx`/`.glb`/`.obj` assets, running visual checks (`unity_look`), executing in-memory Roslyn C# (`unity_exec`), or building Windows/Android/WebGL players.
---

# Unity Rust MCP Pro Workflow (Unity 6.3 LTS)

## Core Loop
1. **Check health & pipeline first**: Call `unity_health(include_unity_state: true)` to confirm Unity version, active render pipeline (`URP`/`HDRP`/`BuiltIn`), and session status.
2. **Discover commands lazily**: Use `unity_capabilities(category: "...", search: "...", include_schema: true)` before calling unfamiliar commands.
3. **Prefer typed tools & `unity_batch`**: Combine multiple scene/GameObject/component/material operations into a single `unity_batch` call (one TCP round trip, one Undo group, automatic rollback on error).
4. **Always inspect visually**: After layout, lighting, shader, UI, or Blender-import changes, call `unity_look`:
   - `mode: "game"` — player camera view
   - `mode: "scene"` — editor SceneView camera
   - `mode: "orbit"` — 4-angle (Front/Right/Back/Top-3/4) 2×2 contact sheet
   - `mode: "closeup"` — tight bounds inspection of textures, normals, and clipping
5. **Validate spatial grounding**: Use `measure_bounds(check_ground_gap: true)` and `raycast_scene` to catch floating or sunk props.
6. **Verify scripts properly**: After `create_script` / `edit_script`, call `compile_and_get_errors`. For reload-time `OnEnable`/`OnDisable` errors, follow with `request_script_reload` and `get_console_logs`.
7. **In-memory Roslyn prototyping**: Use `unity_exec` for rapid procedural geometry, math, or inspection without triggering a domain reload. Keep destructive or risky ops out of guarded mode.

## Seamless Blender (`esplender`) → Unity 6.3 LTS Pipeline
1. Export mesh + baked PBR textures (`_albedo`/`_basecolor`, `_normal`, `_metallic`/`_orm`, `_ao`, `_emission`) from Blender via `rust-blender-mcp`.
2. Call `unity_call("import_blender_asset", { source_path, textures_dir, auto_wire_pbr: true, create_prefab: true, spawn_position: [0,0,0] })`.
3. Never leave flat smooth plastic materials — use `generate_texture("grime")` / `generate_texture("normal_from_noise")` + `create_pbr_material` when prototyping.
4. Run `unity_look(mode: "orbit", target_name: "<asset>")` and `audit_project_health` before finishing.

## Hardware & Build Optimization
- Use `optimize_project(profile: "ultra" | "balanced" | "high", disable_splash_screen: true)` to apply official Unity 6 splash removal and tuned URP render scale, MSAA, HDR, and shadow budgets.
- Check live stats with `get_profiler_snapshot` and compile/package with `build_player`.
