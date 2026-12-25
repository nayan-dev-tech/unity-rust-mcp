use schemars::JsonSchema;
use serde_json::{json, Value};

use crate::tools::{
    AddComponentArgs, ApplyPrefabOverridesArgs, AssignMaterialArgs, BatchAddComponentsArgs,
    BatchSetPropertiesArgs, BatchSetTransformArgs, BeginUndoGroupArgs, ClearConsoleArgs,
    ClosePrefabStageArgs, CompileAndGetErrorsArgs, CreateFolderArgs, CreateGameObjectArgs,
    CreateMaterialArgs, CreatePrefabArgs, CreateScriptArgs, DeleteAssetArgs, DeleteGameObjectArgs,
    DuplicateGameObjectArgs, EditPrefabAssetArgs, EndUndoGroupArgs, ExecuteMenuItemArgs,
    FindAssetsByNameArgs, FindAssetsByTypeArgs, FindGameObjectsByComponentArgs,
    FindGameObjectsByLayerArgs, FindGameObjectsByPathArgs, FindGameObjectsByTagArgs,
    ForceRecompileArgs, GetAnimatorInfoArgs, GetAssemblyTypesArgs, GetAssetInfoArgs,
    GetBuildSettingsArgs, GetCompilationErrorsArgs, GetConsoleLogsArgs, GetEditorStateArgs,
    GetGameObjectComponentsArgs, GetGameObjectInfoArgs, GetHierarchyArgs,
    GetMaterialPropertiesArgs, GetPlayerSettingsArgs, GetPrefabInfoArgs, GetProjectSettingsArgs,
    GetSceneInfoArgs, GetSceneStatsArgs, GetScriptContentArgs, GetScriptableObjectArgs,
    GetSelectionArgs, GetTestListArgs, GetTestResultsArgs, GetUndoStackArgs, InstantiatePrefabArgs,
    ListAnimationClipsArgs, ListPrefabComponentsArgs, LogToConsoleArgs, MoveAssetArgs,
    NewSceneArgs, OpenPrefabStageArgs, OpenSceneArgs, QueryGameObjectsArgs, RedoArgs,
    RefreshAssetDatabaseArgs, RemoveComponentArgs, RenameAssetArgs, ReparentGameObjectArgs,
    RequestScriptReloadArgs, ResolveScriptTypeArgs, RevertPrefabOverridesArgs, RunTestsArgs,
    SaveSceneArgs, SetActiveStateArgs, SetAnimatorParameterArgs, SetAssetLabelsArgs,
    SetBuildScenesArgs, SetBuildTargetArgs, SetLayerArgs, SetMaterialPropertyArgs, SetPlayModeArgs,
    SetPlayerSettingsArgs, SetPropertyArgs, SetScriptableObjectFieldArgs, SetSelectionArgs,
    SetTagArgs, SetTransformArgs, UndoArgs, UnpackPrefabArgs, ValidateAssetsArgs,
    ValidateSceneArgs,
    AddUiElementArgs, AlignSceneViewArgs, AuditProjectHealthArgs, BakeLightingArgs,
    BakeNavMeshArgs, BatchExecuteArgs, BuildPlayerArgs, CaptureCameraOrbitArgs,
    CaptureGameViewArgs, CaptureObjectCloseupArgs, CaptureSceneViewArgs, ConfigurePhysicsArgs,
    CreateAnimatorControllerArgs, CreateCameraArgs, CreatePbrMaterialArgs, CreateShaderArgs,
    CreateTerrainArgs, CreateUiCanvasArgs, CreateVolumeProfileArgs, EditScriptArgs,
    ExecuteCSharpArgs, FrameCameraOnTargetArgs, GenerateTextureArgs, GetLightingInfoArgs,
    GetProfilerSnapshotArgs, GetRenderPipelineInfoArgs, ImportBlenderAssetArgs,
    InspectModelAssetArgs, ListPackagesArgs, ManagePackageArgs, MeasureBoundsArgs,
    OptimizeProjectArgs, RaycastSceneArgs, ScatterPrefabsArgs, SculptTerrainNoiseArgs,
    SearchScriptsArgs, SetupLightingArgs,
};

pub struct CommandSpec {
    pub name: &'static str,
    pub category: &'static str,
    pub description: &'static str,
    schema: fn() -> Value,
}

impl CommandSpec {
    pub fn summary(&self, include_schema: bool) -> Value {
        let mut value = json!({
            "name": self.name,
            "category": self.category,
            "description": self.description,
        });

        if include_schema {
            value["parametersSchema"] = (self.schema)();
        }

        value
    }
}

fn schema_for<T: JsonSchema>() -> Value {
    serde_json::to_value(schemars::schema_for!(T)).unwrap_or_else(|_| json!({}))
}

macro_rules! command {
    ($name:literal, $category:literal, $args:ty, $description:literal) => {
        CommandSpec {
            name: $name,
            category: $category,
            description: $description,
            schema: schema_for::<$args>,
        }
    };
}

pub fn command_count() -> usize {
    COMMANDS.len()
}

/// True when `command` is safe to hold and automatically replay against a Unity
/// session that is mid assembly-reload. Deliberately conservative: only reads
/// (and the four compile/refresh/reload triggers, which are themselves
/// idempotent) qualify. Every command that mutates project or scene state must
/// fail fast with `SESSION_RELOADING` instead of being replayed, or a write
/// could apply twice.
pub fn is_read_only_command(command: &str) -> bool {
    command.starts_with("get_")
        || command.starts_with("find_")
        || command.starts_with("list_")
        || command.starts_with("query_")
        || command.starts_with("resolve_")
        || command.starts_with("validate_")
        || command.starts_with("capture_")
        || matches!(
            command,
            "search_scripts"
                | "raycast_scene"
                | "measure_bounds"
                | "inspect_model_asset"
                | "audit_project_health"
        )
}

pub fn is_reload_replay_safe(command: &str) -> bool {
    matches!(
        command,
        "compile_and_get_errors"
            | "force_recompile"
            | "refresh_asset_database"
            | "request_script_reload"
            | "search_scripts"
            | "list_packages"
            | "inspect_model_asset"
            | "audit_project_health"
    ) || command.starts_with("get_")
        || command.starts_with("find_")
        || command.starts_with("list_")
        || command.starts_with("query_")
        || command.starts_with("resolve_")
        || command.starts_with("validate_")
}

pub fn find_command(name: &str) -> Option<&'static CommandSpec> {
    COMMANDS.iter().find(|command| command.name == name)
}

pub fn categories() -> Vec<&'static str> {
    let mut values = COMMANDS
        .iter()
        .map(|command| command.category)
        .collect::<Vec<_>>();
    values.sort_unstable();
    values.dedup();
    values
}

pub fn query(
    category: Option<&str>,
    search: Option<&str>,
    command: Option<&str>,
    include_schema: bool,
) -> Value {
    let normalized_search = search.map(|value| value.to_lowercase());
    let commands = COMMANDS
        .iter()
        .filter(|spec| command.is_none_or(|name| spec.name == name))
        .filter(|spec| category.is_none_or(|value| spec.category == value))
        .filter(|spec| {
            normalized_search.as_ref().is_none_or(|needle| {
                spec.name.contains(needle)
                    || spec.category.contains(needle)
                    || spec.description.to_lowercase().contains(needle)
            })
        })
        .map(|spec| spec.summary(include_schema))
        .collect::<Vec<_>>();

    json!({
        "commandCount": command_count(),
        "returnedCount": commands.len(),
        "categories": categories(),
        "commands": commands,
    })
}

static COMMANDS: &[CommandSpec] = &[
    command!(
        "log_to_console",
        "console",
        LogToConsoleArgs,
        "Emit a message to the Unity Editor Console."
    ),
    command!(
        "get_hierarchy",
        "hierarchy",
        GetHierarchyArgs,
        "Return the active scene GameObject tree as nested JSON."
    ),
    command!(
        "create_game_object",
        "gameobject",
        CreateGameObjectArgs,
        "Create an empty GameObject or built-in primitive."
    ),
    command!(
        "get_scene_info",
        "scene",
        GetSceneInfoArgs,
        "Return metadata for the active scene."
    ),
    command!(
        "add_component",
        "component",
        AddComponentArgs,
        "Add a Unity component to a named GameObject."
    ),
    command!(
        "set_property",
        "component",
        SetPropertyArgs,
        "Set a public field, public writable property or [SerializeField] field (including inherited) on a component. Also writes nested [Serializable] classes, lists and Vector2Int/Vector3Int."
    ),
    command!(
        "remove_component",
        "component",
        RemoveComponentArgs,
        "Remove a component from a named GameObject."
    ),
    command!(
        "reparent_game_object",
        "hierarchy",
        ReparentGameObjectArgs,
        "Move a GameObject under a new parent or scene root."
    ),
    command!(
        "delete_game_object",
        "hierarchy",
        DeleteGameObjectArgs,
        "Delete a named GameObject and its children."
    ),
    command!(
        "duplicate_game_object",
        "hierarchy",
        DuplicateGameObjectArgs,
        "Duplicate a named GameObject and its children."
    ),
    command!(
        "create_prefab",
        "prefab",
        CreatePrefabArgs,
        "Save a scene GameObject as a prefab asset."
    ),
    command!(
        "instantiate_prefab",
        "prefab",
        InstantiatePrefabArgs,
        "Instantiate a prefab into the active scene."
    ),
    command!(
        "get_prefab_info",
        "prefab",
        GetPrefabInfoArgs,
        "Inspect a prefab asset or scene prefab instance."
    ),
    command!(
        "unpack_prefab",
        "prefab",
        UnpackPrefabArgs,
        "Unpack a scene prefab instance."
    ),
    command!(
        "apply_prefab_overrides",
        "prefab",
        ApplyPrefabOverridesArgs,
        "Apply scene prefab instance overrides to its source asset."
    ),
    command!(
        "revert_prefab_overrides",
        "prefab",
        RevertPrefabOverridesArgs,
        "Revert scene prefab instance overrides."
    ),
    command!(
        "find_assets_by_type",
        "asset",
        FindAssetsByTypeArgs,
        "Search the Asset Database by Unity type filter."
    ),
    command!(
        "find_assets_by_name",
        "asset",
        FindAssetsByNameArgs,
        "Search the Asset Database by partial name."
    ),
    command!(
        "create_folder",
        "asset",
        CreateFolderArgs,
        "Create a folder in the Asset Database."
    ),
    command!(
        "move_asset",
        "asset",
        MoveAssetArgs,
        "Move an asset to a new project-relative path."
    ),
    command!(
        "rename_asset",
        "asset",
        RenameAssetArgs,
        "Rename an asset in place."
    ),
    command!(
        "delete_asset",
        "asset",
        DeleteAssetArgs,
        "Delete an asset by project-relative path."
    ),
    command!(
        "get_asset_info",
        "asset",
        GetAssetInfoArgs,
        "Return metadata for an asset."
    ),
    command!(
        "refresh_asset_database",
        "asset",
        RefreshAssetDatabaseArgs,
        "Trigger AssetDatabase.Refresh. This does not force a domain reload, so a clean result here does not cover reload-time OnEnable/OnDisable errors; use request_script_reload for that."
    ),
    command!(
        "set_asset_labels",
        "asset",
        SetAssetLabelsArgs,
        "Replace labels on an asset."
    ),
    command!(
        "get_game_object_info",
        "inspection",
        GetGameObjectInfoArgs,
        "Return detailed data for a named GameObject."
    ),
    command!(
        "get_game_object_components",
        "inspection",
        GetGameObjectComponentsArgs,
        "Return a lightweight component list for a GameObject."
    ),
    command!(
        "find_game_objects_by_tag",
        "inspection",
        FindGameObjectsByTagArgs,
        "Find active GameObjects with a tag."
    ),
    command!(
        "find_game_objects_by_component",
        "inspection",
        FindGameObjectsByComponentArgs,
        "Find scene objects with a component type."
    ),
    command!(
        "find_game_objects_by_layer",
        "inspection",
        FindGameObjectsByLayerArgs,
        "Find scene objects on a layer."
    ),
    command!(
        "open_scene",
        "scene",
        OpenSceneArgs,
        "Open a scene by project-relative path."
    ),
    command!(
        "save_scene",
        "scene",
        SaveSceneArgs,
        "Save the active scene or a scene at a path."
    ),
    command!(
        "new_scene",
        "scene",
        NewSceneArgs,
        "Create and save a new scene."
    ),
    command!(
        "get_build_settings",
        "scene",
        GetBuildSettingsArgs,
        "Return project Build Settings."
    ),
    command!(
        "set_build_scenes",
        "scene",
        SetBuildScenesArgs,
        "Replace the Build Settings scene list."
    ),
    command!(
        "create_script",
        "script",
        CreateScriptArgs,
        "Create a C# script file in the Unity project."
    ),
    command!(
        "create_material",
        "material",
        CreateMaterialArgs,
        "Create a Material asset."
    ),
    command!(
        "set_material_property",
        "material",
        SetMaterialPropertyArgs,
        "Set a shader property on a Material asset."
    ),
    command!(
        "get_material_properties",
        "material",
        GetMaterialPropertiesArgs,
        "Read exposed shader properties from a Material."
    ),
    command!(
        "assign_material",
        "material",
        AssignMaterialArgs,
        "Assign a Material asset to a Renderer slot."
    ),
    command!(
        "get_editor_state",
        "editor",
        GetEditorStateArgs,
        "Return current Unity Editor state."
    ),
    command!(
        "set_play_mode",
        "editor",
        SetPlayModeArgs,
        "Enter, exit, pause, unpause, or step play mode."
    ),
    command!(
        "get_console_logs",
        "console",
        GetConsoleLogsArgs,
        "Read buffered Unity console log entries, including ones logged during a domain reload window; each entry carries a phase of normal, reloadTeardown, or reloadStartup."
    ),
    command!(
        "execute_menu_item",
        "editor",
        ExecuteMenuItemArgs,
        "Execute a Unity Editor menu item."
    ),
    command!(
        "clear_console",
        "console",
        ClearConsoleArgs,
        "Clear Unity Editor console log entries."
    ),
    command!(
        "get_player_settings",
        "build",
        GetPlayerSettingsArgs,
        "Read Unity Player Settings."
    ),
    command!(
        "set_player_settings",
        "build",
        SetPlayerSettingsArgs,
        "Write Unity Player Settings fields."
    ),
    command!(
        "set_build_target",
        "build",
        SetBuildTargetArgs,
        "Switch the active Unity build target."
    ),
    command!(
        "get_selection",
        "selection",
        GetSelectionArgs,
        "Return the current Editor selection."
    ),
    command!(
        "set_selection",
        "selection",
        SetSelectionArgs,
        "Set the Editor selection."
    ),
    command!(
        "set_active_state",
        "gameobject",
        SetActiveStateArgs,
        "Set active state on a GameObject."
    ),
    command!(
        "set_tag",
        "gameobject",
        SetTagArgs,
        "Set the tag on a GameObject."
    ),
    command!(
        "set_layer",
        "gameobject",
        SetLayerArgs,
        "Set the layer on a GameObject."
    ),
    command!(
        "set_transform",
        "gameobject",
        SetTransformArgs,
        "Set position, rotation, or scale on a GameObject."
    ),
    command!(
        "get_project_settings",
        "project",
        GetProjectSettingsArgs,
        "Return a read-only project settings snapshot."
    ),
    command!(
        "batch_set_properties",
        "batch",
        BatchSetPropertiesArgs,
        "Apply set_property style mutations across multiple GameObjects."
    ),
    command!(
        "batch_add_components",
        "batch",
        BatchAddComponentsArgs,
        "Add components to multiple GameObjects."
    ),
    command!(
        "batch_set_transform",
        "batch",
        BatchSetTransformArgs,
        "Apply transform changes to multiple GameObjects."
    ),
    command!(
        "query_game_objects",
        "query",
        QueryGameObjectsArgs,
        "Find GameObjects matching compound filters."
    ),
    command!(
        "find_game_objects_by_path",
        "query",
        FindGameObjectsByPathArgs,
        "Find GameObjects by hierarchy path prefix."
    ),
    command!(
        "begin_undo_group",
        "undo",
        BeginUndoGroupArgs,
        "Open a named Undo group."
    ),
    command!(
        "end_undo_group",
        "undo",
        EndUndoGroupArgs,
        "Collapse operations into an Undo group."
    ),
    command!("undo", "undo", UndoArgs, "Perform one or more Undo steps."),
    command!("redo", "undo", RedoArgs, "Perform one or more Redo steps."),
    command!(
        "get_undo_stack",
        "undo",
        GetUndoStackArgs,
        "Return current Undo and Redo stack entry names."
    ),
    command!(
        "get_compilation_errors",
        "script",
        GetCompilationErrorsArgs,
        "Return compilation errors and warnings."
    ),
    command!(
        "get_script_content",
        "script",
        GetScriptContentArgs,
        "Read a Unity C# script asset."
    ),
    command!(
        "get_assembly_types",
        "script",
        GetAssemblyTypesArgs,
        "List public types in a Unity assembly."
    ),
    command!(
        "force_recompile",
        "script",
        ForceRecompileArgs,
        "Trigger a Unity script recompile. A clean result does not guarantee a domain reload happened, so it does not cover reload-time OnEnable/OnDisable errors; use request_script_reload for that."
    ),
    command!(
        "request_script_reload",
        "script",
        RequestScriptReloadArgs,
        "Force a real domain reload and return once it has completed, so reload-time OnEnable/OnDisable errors become observable. Read them afterwards with get_console_logs."
    ),
    command!(
        "validate_scene",
        "validation",
        ValidateSceneArgs,
        "Scan the active scene for quality issues."
    ),
    command!(
        "get_scene_stats",
        "validation",
        GetSceneStatsArgs,
        "Return lightweight active scene statistics."
    ),
    command!(
        "get_scriptable_object",
        "scriptable_object",
        GetScriptableObjectArgs,
        "Read serialized fields from a ScriptableObject asset. Vectors, quaternions and colors are arrays at every depth; enums are the member name, or the integer when the value is not exactly one defined member (for example [Flags] combinations); fields Unity does not serialize are left out."
    ),
    command!(
        "set_scriptable_object_field",
        "scriptable_object",
        SetScriptableObjectFieldArgs,
        "Set one serialized ScriptableObject field."
    ),
    command!(
        "run_tests",
        "test",
        RunTestsArgs,
        "Start a Unity Test Runner execution. The optional filter is a case-sensitive substring of a test name or full name; a filter matching no tests returns an error. The response includes runId and matchedCount (null when no filter is given)."
    ),
    command!(
        "get_test_results",
        "test",
        GetTestResultsArgs,
        "Return results from the most recent test run, with runId, startedAt and finishedAt to identify the run. A domain reload during a run resets them to null with empty results, which means the run was lost."
    ),
    command!(
        "get_test_list",
        "test",
        GetTestListArgs,
        "List available Unity tests."
    ),
    command!(
        "get_animator_info",
        "animation",
        GetAnimatorInfoArgs,
        "Read Animator Controller parameters and state info."
    ),
    command!(
        "set_animator_parameter",
        "animation",
        SetAnimatorParameterArgs,
        "Set an Animator parameter in play mode."
    ),
    command!(
        "list_animation_clips",
        "animation",
        ListAnimationClipsArgs,
        "List AnimationClip assets in the project."
    ),
    command!(
        "compile_and_get_errors",
        "script",
        CompileAndGetErrorsArgs,
        "Trigger compilation and return compiler errors only. A clean result does not cover reload-time OnEnable/OnDisable errors when no domain reload actually happened in the window; check the compilationRan and domainReloadObserved fields on the result to see whether anything did, and use request_script_reload if you need to force one."
    ),
    command!(
        "resolve_script_type",
        "script",
        ResolveScriptTypeArgs,
        "Resolve a MonoScript GUID by fully qualified C# type."
    ),
    command!(
        "list_prefab_components",
        "prefab",
        ListPrefabComponentsArgs,
        "List components on a prefab asset, optionally including child transform paths."
    ),
    command!(
        "edit_prefab_asset",
        "prefab",
        EditPrefabAssetArgs,
        "Batch edit a prefab asset through Unity APIs, including object-reference fields and GameObject layer, tag, isStatic, name and activeSelf. Runs OnValidate on touched components after saving so computed serialized state persists; components whose OnValidate was skipped or threw are listed in warnings."
    ),
    command!(
        "open_prefab_stage",
        "prefab",
        OpenPrefabStageArgs,
        "Open a prefab asset in Unity's prefab stage. Leaving the stage dirty and calling StageUtility.GoToMainStage() by hand from editor script locks the Editor behind a modal; use close_prefab_stage to exit instead."
    ),
    command!(
        "close_prefab_stage",
        "prefab",
        ClosePrefabStageArgs,
        "Close the active prefab stage. A dirty stage is resolved programmatically instead of raising Unity's blocking save prompt: save_changes=true saves, false discards."
    ),
    command!(
        "validate_assets",
        "validation",
        ValidateAssetsArgs,
        "Validate a prefab asset or folder recursively."
    ),
    command!(
        "capture_game_view",
        "look",
        CaptureGameViewArgs,
        "Render Main Camera (or named camera) to PNG offscreen and return base64 image + metadata."
    ),
    command!(
        "capture_scene_view",
        "look",
        CaptureSceneViewArgs,
        "Render the active SceneView camera to PNG and return base64 image + metadata."
    ),
    command!(
        "capture_camera_orbit",
        "look",
        CaptureCameraOrbitArgs,
        "Render a 4-angle (Front/Right/Back/Top-3/4) 2x2 contact sheet around a target GameObject or scene bounds."
    ),
    command!(
        "capture_object_closeup",
        "look",
        CaptureObjectCloseupArgs,
        "Auto-frame and render a tight closeup of a target GameObject to inspect textures, normals, and clipping."
    ),
    command!(
        "execute_csharp",
        "exec",
        ExecuteCSharpArgs,
        "Compile and run C# in memory via Unity's bundled Roslyn compiler (no domain reload!) inside an Undo group with automatic rollback on exception."
    ),
    command!(
        "batch_execute",
        "batch",
        BatchExecuteArgs,
        "Execute up to 200 commands in one round trip and one Undo group with optional atomic rollback on failure."
    ),
    command!(
        "edit_script",
        "script",
        EditScriptArgs,
        "Apply exact single or multi-edit patches inside a .cs/.shader/.hlsl/.uss/.uxml script without overwriting the entire file."
    ),
    command!(
        "search_scripts",
        "script",
        SearchScriptsArgs,
        "Fast text or regex search across scripts and shaders under Assets/."
    ),
    command!(
        "setup_lighting",
        "lighting",
        SetupLightingArgs,
        "Apply cinematic lighting presets (daylight, golden_hour, night_moon, studio, horror_dark, sci_fi_neon, hd4000_ultra) including sun, fog, reflection probe, and URP Volume."
    ),
    command!(
        "create_volume_profile",
        "lighting",
        CreateVolumeProfileArgs,
        "Create or update a Global URP Volume profile with ACES Tonemapping, Bloom, Vignette, and ColorAdjustments."
    ),
    command!(
        "bake_lighting",
        "lighting",
        BakeLightingArgs,
        "Trigger async Lightmapping bake, query status, or cancel an in-progress bake."
    ),
    command!(
        "get_lighting_info",
        "lighting",
        GetLightingInfoArgs,
        "Inspect active skybox, fog, ambient settings, sun light, and probes."
    ),
    command!(
        "create_camera",
        "camera",
        CreateCameraArgs,
        "Create a configured Camera with optional look-at target and URP post-processing."
    ),
    command!(
        "frame_camera_on_target",
        "camera",
        FrameCameraOnTargetArgs,
        "Frame a Camera around a target GameObject's world bounds at specified yaw/pitch/distance."
    ),
    command!(
        "create_ui_canvas",
        "ui",
        CreateUiCanvasArgs,
        "Create a uGUI Canvas with CanvasScaler, GraphicRaycaster, and EventSystem."
    ),
    command!(
        "add_ui_element",
        "ui",
        AddUiElementArgs,
        "Add a styled uGUI element (panel, text, button, image, slider, toggle, inputfield, rawimage, scrollview) with anchor presets."
    ),
    command!(
        "configure_physics",
        "physics",
        ConfigurePhysicsArgs,
        "Configure Physics gravity, solver iterations, and layer collision matrix."
    ),
    command!(
        "raycast_scene",
        "physics",
        RaycastSceneArgs,
        "Cast a ray or sphere through the active scene and return hit object, point, normal, and distance."
    ),
    command!(
        "measure_bounds",
        "physics",
        MeasureBoundsArgs,
        "Measure world Renderer/Collider bounds, height gap above ground, and distance between two GameObjects."
    ),
    command!(
        "create_terrain",
        "terrain",
        CreateTerrainArgs,
        "Create a Unity Terrain and TerrainData asset with configured dimensions and resolution."
    ),
    command!(
        "sculpt_terrain_noise",
        "terrain",
        SculptTerrainNoiseArgs,
        "Sculpt a Terrain heightmap with multi-octave FBM/ridged noise and optional island falloff."
    ),
    command!(
        "scatter_prefabs",
        "terrain",
        ScatterPrefabsArgs,
        "Scatter grounded props/prefabs with slope filtering, minimum spacing, yaw/scale jitter in one Undo group."
    ),
    command!(
        "bake_navmesh",
        "navigation",
        BakeNavMeshArgs,
        "Bake NavMeshSurfaces via reflection if com.unity.ai.navigation is installed."
    ),
    command!(
        "create_pbr_material",
        "material",
        CreatePbrMaterialArgs,
        "Create a full PBR material auto-detecting URP/Lit, HDRP/Lit, or Standard and auto-fixing Normal map importers."
    ),
    command!(
        "create_shader",
        "shader",
        CreateShaderArgs,
        "Write a .shader or .hlsl asset and return immediate ShaderUtil compiler diagnostics."
    ),
    command!(
        "generate_texture",
        "material",
        GenerateTextureArgs,
        "Generate procedural PNG textures (noise_fbm, grime, normal_from_noise, checker, grid_prototype, gradient, radial_glow) into Assets/Textures/."
    ),
    command!(
        "import_blender_asset",
        "blender",
        ImportBlenderAssetArgs,
        "Import an exported .fbx/.obj/.glb model from Blender, fix normal maps, auto-wire URP PBR materials, optionally create a Prefab and spawn in scene."
    ),
    command!(
        "inspect_model_asset",
        "blender",
        InspectModelAssetArgs,
        "Inspect vertex/triangle/submesh/material/animation/rig metadata for an imported model asset."
    ),
    command!(
        "list_packages",
        "package",
        ListPackagesArgs,
        "List installed Unity packages from Packages/manifest.json and packages-lock.json."
    ),
    command!(
        "manage_package",
        "package",
        ManagePackageArgs,
        "Add or remove a UPM package via UnityEditor.PackageManager.Client."
    ),
    command!(
        "build_player",
        "build",
        BuildPlayerArgs,
        "Build a StandaloneWindows64, Android, or WebGL player and return size, duration, errors, and warnings."
    ),
    command!(
        "get_render_pipeline_info",
        "profiler",
        GetRenderPipelineInfoArgs,
        "Inspect active render pipeline (URP/HDRP/Built-in), render scale, MSAA, HDR, shadows, cascades, and color space."
    ),
    command!(
        "get_profiler_snapshot",
        "profiler",
        GetProfilerSnapshotArgs,
        "Return Unity memory usage, GC heap, triangles, vertices, object counts, renderers, lights, and textures."
    ),
    command!(
        "optimize_project",
        "profiler",
        OptimizeProjectArgs,
        "Apply official Unity 6 splash removal and hardware-tuned URP profiles (ultra/balanced/high)."
    ),
    command!(
        "audit_project_health",
        "validation",
        AuditProjectHealthArgs,
        "Scan project for missing scripts, pink/error shaders, oversized textures, and misconfigured normal maps."
    ),
    command!(
        "create_animator_controller",
        "animation",
        CreateAnimatorControllerArgs,
        "Build an AnimatorController with parameters, states, clips, and transitions in one call."
    ),
    command!(
        "align_scene_view",
        "scene",
        AlignSceneViewArgs,
        "Align the active SceneView camera to frame a target GameObject or explicit pivot/rotation/size."
    ),
];

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn request_script_reload_is_reload_replay_safe() {
        assert!(is_reload_replay_safe("request_script_reload"));
    }

    #[test]
    fn request_script_reload_is_in_catalog_under_script_category() {
        let command = find_command("request_script_reload").expect("command should be registered");
        assert_eq!(command.category, "script");
    }
}
