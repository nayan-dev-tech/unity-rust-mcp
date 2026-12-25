# unity-rust-mcp (v2.0.0)

**Ultra-fast pure-Rust MCP server for Unity 6.3 LTS (`6000.3+`)** — **124 commands**, native **PNG visual verification (`unity_look`)**, **in-memory Roslyn C# execution (`unity_exec`)**, **transactional batching with automatic Undo rollback (`unity_batch`)**, **URP/HDRP PBR materials & shaders**, **Blender → Unity asset pipeline**, **lighting presets**, **UI builder**, **terrain & prefab scatter**, **package manager**, **player builds**, and **hardware-tuned optimization**.

Built on the MIT-licensed TCP broker architecture of [Patina Unity MCP](https://github.com/taygunsavas/patina-unity-mcp) (see [NOTICE.md](NOTICE.md)).

---

## Why `unity-rust-mcp`?

- **Pure Rust & Tiny RAM Footprint:** Single stripped binary (LTO, `opt-level = 3`, `TCP_NODELAY`) — zero Python, zero `uv`, zero Node.js runtime bloat. Ideal for 8 GB RAM machines and rapid iteration.
- **Zero-Blindness Visual Loop (`unity_look`):** Captures GameView, SceneView, **4-angle 2×2 orbit contact sheets**, and tight **object close-ups** offscreen and returns them as **native MCP `image/png` blocks** so AI models *actually see* your scene, lighting, shaders, and UI.
- **In-Memory Roslyn C# Exec (`unity_exec`):** Compiles C# using Unity 6.3's bundled `DotNetSdkRoslyn` into memory via `Assembly.Load` — **zero domain reload!** Wrapped in a Unity Undo group with automatic rollback on exception and `--exec off|guarded|full` safety policy.
- **Transactional Batching (`unity_batch`):** Run up to **200 commands** in one TCP round trip and **one Undo group**, with atomic `Undo.RevertAllDownToGroup` rollback on failure.
- **Domain-Reload Resilient:** Parks Unity sessions across script recompiles and automatically replays safe read requests.
- **Compact 7-Tool MCP Surface:** Only `unity_capabilities`, `unity_call`, `unity_batch`, `unity_look`, `unity_exec`, `unity_sessions`, `unity_health` are advertised — keeping LLM context clean across **124 commands**!

---

## Installation

### 1. Add the Unity 6.3 LTS Package (UPM Git URL)
In Unity 6.3 LTS:
1. **Window → Package Manager**
2. Click **`+`** → **Add package from git URL…**
3. Paste:
```text
https://github.com/nayan-dev-tech/unity-rust-mcp.git?path=/unity-package
```

### 2. Configure Your MCP Client (Antigravity / Claude Code / Cursor / Codex / Gemini CLI)
Download `unity-rust-mcp.exe` from the [GitHub Releases](https://github.com/nayan-dev-tech/unity-rust-mcp/releases) page (or build from `rust-server/` with `cargo build --release`), then add to `mcp_config.json`:

```json
{
  "mcpServers": {
    "unity-rust-mcp": {
      "command": "C:\\path\\to\\unity-rust-mcp.exe",
      "args": ["--exec", "guarded"]
    }
  }
}
```

### 3. Build from Source
```bash
cd rust-server
cargo test
cargo build --release
```

### 4. CLI Utilities
```bash
unity-rust-mcp doctor               # Check binary, port & live Unity sessions
unity-rust-mcp instances            # List registered Unity 6.3 sessions
unity-rust-mcp commands             # Dump all 124 commands
unity-rust-mcp call get_scene_info  # One-shot JSON command call
```

### Safety Flags & Environment Variables
| Flag | Env | Default | Purpose |
| --- | --- | --- | --- |
| `--port <n>` | `UMCP_PORT` | `9800` | Shared loopback TCP broker port |
| `--exec off\|guarded\|full` | `UMCP_EXEC` | `guarded` | Controls `execute_csharp` policy |
| `--read-only` | `UMCP_READ_ONLY` | `false` | Blocks all mutating commands & `execute_csharp` |

---

## 124 Built-in Commands (Summary)

| Category | Highlights |
| --- | --- |
| **`look` (4)** | `capture_game_view`, `capture_scene_view`, `capture_camera_orbit` (2×2 sheet), `capture_object_closeup` |
| **`exec` / `batch` (4)** | `execute_csharp` (in-memory Roslyn), `batch_execute` (up to 200 steps + Undo rollback), `batch_set_transform`, `batch_add_components`, `batch_set_properties` |
| **`scene` / `camera` (8)** | `get_hierarchy`, `get_scene_info`, `open_scene`, `save_scene`, `new_scene`, `get_build_settings`, `set_build_scenes`, `align_scene_view`, `create_camera`, `frame_camera_on_target` |
| **`lighting` (4)** | `setup_lighting` (7 presets incl. `golden_hour`, `horror_dark`, `sci_fi_neon`, `hd4000_ultra`), `create_volume_profile` (ACES/Bloom/Vignette), `bake_lighting`, `get_lighting_info` |
| **`material` / `shader` (7)** | `create_pbr_material` (auto URP/HDRP/Standard + NormalMap importer fix), `create_shader` (live compiler diagnostics), `generate_texture` (`noise_fbm`, `grime`, `normal_from_noise`, `checker`, `grid_prototype`, `gradient`, `radial_glow`), plus base material CRUD |
| **`blender` (2)** | `import_blender_asset` (`.fbx`/`.obj`/`.glb` + auto PBR wiring + prefab + collider + spawn), `inspect_model_asset` |
| **`ui` (2)** | `create_ui_canvas` (CanvasScaler + EventSystem), `add_ui_element` (Panel/Button/TMP Text/Image/Slider/Toggle/InputField/ScrollView) |
| **`terrain` / `navigation` (4)** | `create_terrain`, `sculpt_terrain_noise` (FBM/ridged/island), `scatter_prefabs` (slope-filtered grounded scatter), `bake_navmesh` |
| **`physics` (3)** | `configure_physics`, `raycast_scene`, `measure_bounds` (ground gap / floating / intersection checks) |
| **`script` (10)** | `create_script`, `edit_script` (atomic patches), `search_scripts`, `compile_and_get_errors`, `request_script_reload`, `force_recompile`, `get_compilation_errors`, `get_script_content`, `get_assembly_types`, `resolve_script_type` |
| **`prefab` (10)** | `edit_prefab_asset` (no modal stage!), `create_prefab`, `instantiate_prefab`, `get_prefab_info`, `list_prefab_components`, `unpack_prefab`, `apply/revert_prefab_overrides`, `open/close_prefab_stage` |
| **`package` / `build` / `profiler` (9)** | `list_packages`, `manage_package`, `build_player`, `get_render_pipeline_info`, `get_profiler_snapshot`, `optimize_project` (official Unity 6 splash removal + URP profiles), `get/set_player_settings`, `set_build_target` |
| **`animation` (4)** | `create_animator_controller`, `get_animator_info`, `set_animator_parameter`, `list_animation_clips` |
| **Core Editor / QA** | GameObjects, Components, Assets, ScriptableObjects, Query/Search, Console, Selection, Undo/Redo, Test Runner, `validate_scene`, `validate_assets`, `audit_project_health`, `get_scene_stats` |

---

## Companion Skill

See [`skills/unity-rust-mcp/SKILL.md`](skills/unity-rust-mcp/SKILL.md) for the AI agent workflow playbook (Blender → Unity 6.3 LTS PBR pipeline, visual verification loop, URP tuning, zero-compile-error checks).

## License

MIT — see [LICENSE](LICENSE) and [NOTICE.md](NOTICE.md).
