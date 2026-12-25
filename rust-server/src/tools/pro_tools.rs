use schemars::JsonSchema;
use serde::{Deserialize, Serialize};
use serde_json::Value;

// ---------------------------------------------------------------------------
// Visual Capture (Look)
// ---------------------------------------------------------------------------

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct CaptureGameViewArgs {
    /// Optional scene camera GameObject name. Defaults to Camera.main (or first enabled camera).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub camera_name: Option<String>,
    /// Output image width in pixels (128..1920, default 960).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub width: Option<u32>,
    /// Output image height in pixels (128..1080, default 540).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub height: Option<u32>,
    /// Optional temporary field-of-view override in degrees.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub fov: Option<f32>,
    /// Optional project-relative or absolute path to also save the PNG on disk.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub save_path: Option<String>,
    /// Return base64 PNG for direct MCP image viewing (default true).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub include_base64: Option<bool>,
}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct CaptureSceneViewArgs {
    /// Output image width in pixels (128..1920, default 960).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub width: Option<u32>,
    /// Output image height in pixels (128..1080, default 540).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub height: Option<u32>,
    /// Optional path to also save the PNG on disk.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub save_path: Option<String>,
    /// Return base64 PNG for direct MCP image viewing (default true).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub include_base64: Option<bool>,
}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct CaptureCameraOrbitArgs {
    /// Optional target GameObject name to orbit around. Omit to frame scene bounds/origin.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub target_name: Option<String>,
    /// Optional instanceId of target GameObject.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub instance_id: Option<i32>,
    /// Single-tile size in pixels (256..640, default 480; 2x2 contact sheet is 2x wide & tall).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub tile_size: Option<u32>,
    /// Optional distance multiplier (default 1.35).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub distance_scale: Option<f32>,
    /// Optional path to also save the PNG contact sheet on disk.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub save_path: Option<String>,
    /// Return base64 PNG for direct MCP image viewing (default true).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub include_base64: Option<bool>,
}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct CaptureObjectCloseupArgs {
    /// Name of the target GameObject to frame closely.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub target_name: Option<String>,
    /// Optional instanceId of target GameObject.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub instance_id: Option<i32>,
    /// Horizontal yaw angle around target in degrees (default 35).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub yaw: Option<f32>,
    /// Vertical pitch angle in degrees (default 20).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub pitch: Option<f32>,
    /// Distance multiplier relative to bounds radius (default 1.25).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub distance_scale: Option<f32>,
    /// Width in pixels (default 768).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub width: Option<u32>,
    /// Height in pixels (default 512).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub height: Option<u32>,
    /// Optional path to save PNG on disk.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub save_path: Option<String>,
    /// Return base64 PNG (default true).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub include_base64: Option<bool>,
}

// ---------------------------------------------------------------------------
// In-memory Roslyn C# Execution & Transactional Batch
// ---------------------------------------------------------------------------

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct ExecuteCSharpArgs {
    /// C# snippet body executed inside a static method with UnityEngine, UnityEditor, System, System.Linq, System.Collections.Generic in scope. Return any object to inspect it.
    pub code: String,
    /// Optional extra using namespaces (e.g. ["UnityEngine.Rendering.Universal"]).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub usings: Option<Vec<String>>,
    /// Execution policy enforced by Rust server / Unity bridge ("guarded" or "full").
    #[serde(skip_serializing_if = "Option::is_none")]
    pub policy: Option<String>,
    /// Wrap execution in a Unity Undo group and automatically revert if an exception is thrown (default true).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub undo_group: Option<bool>,
    /// Undo label shown in Unity Edit > Undo menu.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub undo_name: Option<String>,
}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct BatchStepArg {
    /// Internal Unity command name.
    pub command: String,
    /// JSON parameters object for the command.
    #[serde(default)]
    #[schemars(with = "serde_json::Map<String, Value>")]
    pub params: Value,
}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct BatchExecuteArgs {
    /// Ordered list of up to 200 commands to run in one round trip and one Undo group.
    pub steps: Vec<BatchStepArg>,
    /// Undo group label (default "Unity Rust MCP Batch").
    #[serde(skip_serializing_if = "Option::is_none")]
    pub undo_name: Option<String>,
    /// Stop immediately on first error (default true).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub stop_on_error: Option<bool>,
    /// Revert all Unity Undo operations performed in this batch when any step fails (default true).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub rollback_on_error: Option<bool>,
}

// ---------------------------------------------------------------------------
// Script Patching & Search
// ---------------------------------------------------------------------------

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct ScriptEditOp {
    /// Exact text to find inside the script.
    pub target: String,
    /// Replacement text.
    pub replacement: String,
}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct EditScriptArgs {
    /// Project-relative path under Assets/ (e.g. "Assets/Scripts/Player.cs").
    pub path: String,
    /// Single exact target string to replace (use either target+replacement or edits).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub target: Option<String>,
    /// Replacement text for single edit.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub replacement: Option<String>,
    /// Multiple non-overlapping exact edits applied atomically.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub edits: Option<Vec<ScriptEditOp>>,
    /// Replace all occurrences of target (default false, requires unique match).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub replace_all: Option<bool>,
    /// Refresh AssetDatabase after writing (default true).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub refresh: Option<bool>,
}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct SearchScriptsArgs {
    /// Search text or regex pattern.
    pub query: String,
    /// Optional project-relative folder (default "Assets").
    #[serde(skip_serializing_if = "Option::is_none")]
    pub folder: Option<String>,
    /// File extensions without dot (default ["cs", "shader", "hlsl", "uss", "uxml"]).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub extensions: Option<Vec<String>>,
    /// Treat query as regex (default false).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub regex: Option<bool>,
    /// Case-sensitive search (default false).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub case_sensitive: Option<bool>,
    /// Maximum matched lines returned (default 100).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub max_results: Option<u32>,
}

// ---------------------------------------------------------------------------
// Lighting, Atmosphere & Post-Processing
// ---------------------------------------------------------------------------

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct SetupLightingArgs {
    /// Preset: "daylight", "golden_hour", "night_moon", "studio", "horror_dark", "sci_fi_neon", or "hd4000_ultra".
    #[serde(skip_serializing_if = "Option::is_none")]
    pub preset: Option<String>,
    /// Optional sun intensity override.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub sun_intensity: Option<f32>,
    /// Optional sun color [r,g,b] (0..1).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub sun_color: Option<Vec<f32>>,
    /// Optional sun Euler rotation [x,y,z].
    #[serde(skip_serializing_if = "Option::is_none")]
    pub sun_rotation: Option<Vec<f32>>,
    /// Enable exponential fog (default based on preset).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub enable_fog: Option<bool>,
    /// Fog density (default based on preset).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub fog_density: Option<f32>,
    /// Create/update a Global URP Volume with Tonemapping, Bloom, Vignette & ColorAdjustments (default true).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub create_volume: Option<bool>,
    /// Create a default Reflection Probe if missing (default true).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub create_reflection_probe: Option<bool>,
}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct CreateVolumeProfileArgs {
    /// Asset path for profile (default "Assets/Settings/GlobalVolumeProfile.asset").
    #[serde(skip_serializing_if = "Option::is_none")]
    pub profile_path: Option<String>,
    /// GameObject name for Volume (default "Global Volume").
    #[serde(skip_serializing_if = "Option::is_none")]
    pub name: Option<String>,
    /// Enable ACES Tonemapping (default true).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub tonemapping_aces: Option<bool>,
    /// Bloom intensity (0 to disable, default 0.35).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub bloom_intensity: Option<f32>,
    /// Bloom threshold (default 0.9).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub bloom_threshold: Option<f32>,
    /// Vignette intensity (0 to disable, default 0.22).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub vignette_intensity: Option<f32>,
    /// Post exposure EV adjustment (default 0.0).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub post_exposure: Option<f32>,
    /// Contrast (-100..100, default 10).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub contrast: Option<f32>,
    /// Saturation (-100..100, default 5).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub saturation: Option<f32>,
}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct BakeLightingArgs {
    /// Action: "bake" (starts async bake), "status", or "cancel".
    #[serde(skip_serializing_if = "Option::is_none")]
    pub action: Option<String>,
}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct GetLightingInfoArgs {}

// ---------------------------------------------------------------------------
// Cameras
// ---------------------------------------------------------------------------

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct CreateCameraArgs {
    /// Camera GameObject name (default "Game Camera").
    #[serde(skip_serializing_if = "Option::is_none")]
    pub name: Option<String>,
    /// World position [x,y,z].
    #[serde(skip_serializing_if = "Option::is_none")]
    pub position: Option<Vec<f32>>,
    /// World Euler rotation [x,y,z].
    #[serde(skip_serializing_if = "Option::is_none")]
    pub rotation: Option<Vec<f32>>,
    /// Optional target GameObject name to look at / frame.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub look_at: Option<String>,
    /// Field of view in degrees (default 60).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub fov: Option<f32>,
    /// Near clip plane (default 0.1).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub near_clip: Option<f32>,
    /// Far clip plane (default 1000).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub far_clip: Option<f32>,
    /// Tag camera as MainCamera (default true).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub set_main: Option<bool>,
    /// Enable URP post-processing on camera (default true).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub enable_post_processing: Option<bool>,
}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct FrameCameraOnTargetArgs {
    /// Camera GameObject name (default Camera.main).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub camera_name: Option<String>,
    /// Target GameObject name.
    pub target_name: String,
    /// Horizontal yaw offset in degrees (default 35).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub yaw: Option<f32>,
    /// Vertical pitch offset in degrees (default 22).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub pitch: Option<f32>,
    /// Distance multiplier around target bounds (default 1.4).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub distance_scale: Option<f32>,
}

// ---------------------------------------------------------------------------
// UI Builder
// ---------------------------------------------------------------------------

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct CreateUiCanvasArgs {
    /// Canvas name (default "Canvas").
    #[serde(skip_serializing_if = "Option::is_none")]
    pub name: Option<String>,
    /// Render mode: "ScreenSpaceOverlay", "ScreenSpaceCamera", or "WorldSpace".
    #[serde(skip_serializing_if = "Option::is_none")]
    pub render_mode: Option<String>,
    /// Reference resolution [w, h] for ScaleWithScreenSize (default [1920, 1080]).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub reference_resolution: Option<Vec<f32>>,
    /// Create EventSystem if missing (default true).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub ensure_event_system: Option<bool>,
}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct AddUiElementArgs {
    /// Element type: "panel", "text", "button", "image", "slider", "toggle", "inputfield", "rawimage", "scrollview".
    pub element_type: String,
    /// GameObject name.
    pub name: String,
    /// Parent Canvas/RectTransform GameObject name (default finds first Canvas).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub parent_name: Option<String>,
    /// Text content (for text, button, toggle).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub text: Option<String>,
    /// SizeDelta [width, height].
    #[serde(skip_serializing_if = "Option::is_none")]
    pub size: Option<Vec<f32>>,
    /// Anchored position [x, y].
    #[serde(skip_serializing_if = "Option::is_none")]
    pub anchored_position: Option<Vec<f32>>,
    /// Anchor preset: "center", "top_left", "top_center", "top_right", "bottom_left", "bottom_center", "bottom_right", "stretch".
    #[serde(skip_serializing_if = "Option::is_none")]
    pub anchor_preset: Option<String>,
    /// RGBA color [r,g,b,a] (0..1) for image/panel/button background.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub color: Option<Vec<f32>>,
    /// RGBA text color [r,g,b,a] (0..1).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub text_color: Option<Vec<f32>>,
    /// Font size (default 24).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub font_size: Option<f32>,
    /// Optional sprite texture asset path (e.g. "Assets/Textures/btn.png").
    #[serde(skip_serializing_if = "Option::is_none")]
    pub sprite_path: Option<String>,
}

// ---------------------------------------------------------------------------
// Physics & Spatial Measurements
// ---------------------------------------------------------------------------

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct ConfigurePhysicsArgs {
    /// Gravity vector [x,y,z].
    #[serde(skip_serializing_if = "Option::is_none")]
    pub gravity: Option<Vec<f32>>,
    /// Default solver iterations.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub default_solver_iterations: Option<i32>,
    /// Optional collision pair toggle: {"layerA": "Player", "layerB": "Enemy", "ignore": false}.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub layer_collision: Option<Value>,
}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct RaycastSceneArgs {
    /// Ray origin [x,y,z].
    pub origin: Vec<f32>,
    /// Ray direction [x,y,z].
    pub direction: Vec<f32>,
    /// Max distance (default 1000).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub max_distance: Option<f32>,
    /// Optional spherecast radius (0 for raycast).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub radius: Option<f32>,
    /// Return all hits sorted by distance (default false).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub all_hits: Option<bool>,
}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct MeasureBoundsArgs {
    /// Target GameObject name.
    pub target_name: String,
    /// Optional second GameObject name to compute center-to-center & surface-gap distance.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub other_name: Option<String>,
    /// Raycast down from target bottom center to detect floating gap above ground (default true).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub check_ground_gap: Option<bool>,
}

// ---------------------------------------------------------------------------
// Terrain & Procedural Scatter
// ---------------------------------------------------------------------------

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct CreateTerrainArgs {
    /// Terrain GameObject name (default "Terrain").
    #[serde(skip_serializing_if = "Option::is_none")]
    pub name: Option<String>,
    /// World size [width, height, length] (default [128, 32, 128]).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub size: Option<Vec<f32>>,
    /// Heightmap resolution (65, 129, 257, 513, default 257).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub heightmap_resolution: Option<i32>,
    /// Folder to save TerrainData asset (default "Assets/Terrain").
    #[serde(skip_serializing_if = "Option::is_none")]
    pub save_folder: Option<String>,
    /// World position [x,y,z] (default [-size.x/2, 0, -size.z/2] centered at origin).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub position: Option<Vec<f32>>,
}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct SculptTerrainNoiseArgs {
    /// Terrain GameObject name (default first active Terrain).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub terrain_name: Option<String>,
    /// Random seed (default 42).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub seed: Option<i32>,
    /// Base noise frequency (default 3.0).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub frequency: Option<f32>,
    /// Normalized height amplitude 0..1 (default 0.45).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub amplitude: Option<f32>,
    /// FBM octaves 1..8 (default 5).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub octaves: Option<i32>,
    /// Ridged mountain style (default false).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub ridged: Option<bool>,
    /// Smoothly drop terrain edges toward 0 (default true).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub island_falloff: Option<bool>,
}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct ScatterPrefabsArgs {
    /// Prefab asset path (e.g. "Assets/Prefabs/Rock.prefab"). If omitted, creates simple PrimitiveType.Cube/Sphere proxy.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub prefab_path: Option<String>,
    /// Number of instances to place (1..500, default 40).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub count: Option<i32>,
    /// Scatter center [x, z] (default [0, 0]).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub center: Option<Vec<f32>>,
    /// Scatter radius in meters (default 30).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub radius: Option<f32>,
    /// Minimum spacing between placed objects (default 1.5).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub min_spacing: Option<f32>,
    /// Maximum ground slope in degrees (default 35).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub max_slope_deg: Option<f32>,
    /// Scale jitter [min, max] (default [0.85, 1.25]).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub scale_range: Option<Vec<f32>>,
    /// Random Y rotation (default true).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub random_yaw: Option<bool>,
    /// Parent container GameObject name (default "ScatteredProps").
    #[serde(skip_serializing_if = "Option::is_none")]
    pub parent_name: Option<String>,
    /// Random seed (default 123).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub seed: Option<i32>,
}

// ---------------------------------------------------------------------------
// Navigation
// ---------------------------------------------------------------------------

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct BakeNavMeshArgs {
    /// Optional GameObject name holding NavMeshSurface. Omit to bake all NavMeshSurfaces in active scene.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub surface_name: Option<String>,
}

// ---------------------------------------------------------------------------
// PBR Materials, Shaders & Procedural Textures
// ---------------------------------------------------------------------------

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct CreatePbrMaterialArgs {
    /// Material asset name (without .mat).
    pub material_name: String,
    /// Destination folder under Assets/ (default "Assets/Materials").
    #[serde(skip_serializing_if = "Option::is_none")]
    pub save_folder: Option<String>,
    /// Optional shader override. Defaults to active pipeline's Lit shader (URP/Lit, HDRP/Lit, or Standard).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub shader_name: Option<String>,
    /// Optional Base Color RGBA [r,g,b,a].
    #[serde(skip_serializing_if = "Option::is_none")]
    pub base_color: Option<Vec<f32>>,
    /// Project-relative albedo texture path.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub albedo_path: Option<String>,
    /// Project-relative normal map path (automatically sets TextureImporterType.NormalMap).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub normal_path: Option<String>,
    /// Normal map strength (default 1.0).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub normal_scale: Option<f32>,
    /// Metallic scalar 0..1 (default 0.0).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub metallic: Option<f32>,
    /// Smoothness scalar 0..1 (default 0.35; lower = rougher matte).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub smoothness: Option<f32>,
    /// Optional Metallic/Smoothness map path.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub metallic_map_path: Option<String>,
    /// Optional AO/Occlusion map path.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub occlusion_path: Option<String>,
    /// Optional Emission color [r,g,b] (HDR supported).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub emission_color: Option<Vec<f32>>,
    /// Optional Emission texture path.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub emission_path: Option<String>,
    /// UV tiling [x, y] (default [1, 1]).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub tiling: Option<Vec<f32>>,
    /// Optional surface type: "opaque" or "transparent" (default "opaque").
    #[serde(skip_serializing_if = "Option::is_none")]
    pub surface: Option<String>,
    /// Optional alpha clip cutoff (0..1; sets alpha clipping if > 0).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub alpha_cutoff: Option<f32>,
    /// Optional GameObject name to immediately assign this material to.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub assign_to: Option<String>,
}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct CreateShaderArgs {
    /// Project-relative path ending in .shader or .hlsl (e.g. "Assets/Shaders/TriplanarRock.shader").
    pub path: String,
    /// Complete ShaderLab/HLSL source code.
    pub content: String,
    /// Overwrite if file already exists (default true).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub overwrite: Option<bool>,
}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct GenerateTextureArgs {
    /// Texture filename without extension (e.g. "concrete_grime").
    pub name: String,
    /// Destination folder under Assets/ (default "Assets/Textures").
    #[serde(skip_serializing_if = "Option::is_none")]
    pub save_folder: Option<String>,
    /// Pattern: "noise_fbm", "grime", "normal_from_noise", "checker", "grid_prototype", "gradient", "radial_glow".
    #[serde(skip_serializing_if = "Option::is_none")]
    pub pattern: Option<String>,
    /// Image size in pixels (64..2048, default 512).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub size: Option<i32>,
    /// Noise scale / grid repeat count (default 8.0).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub scale: Option<f32>,
    /// Random seed (default 17).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub seed: Option<i32>,
    /// Primary RGBA color [r,g,b,a].
    #[serde(skip_serializing_if = "Option::is_none")]
    pub color_a: Option<Vec<f32>>,
    /// Secondary RGBA color [r,g,b,a].
    #[serde(skip_serializing_if = "Option::is_none")]
    pub color_b: Option<Vec<f32>>,
    /// Strength (for normal_from_noise bump strength, default 2.5).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub strength: Option<f32>,
}

// ---------------------------------------------------------------------------
// Blender -> Unity 6.3 Seamless Pipeline
// ---------------------------------------------------------------------------

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct ImportBlenderAssetArgs {
    /// Absolute path to exported .fbx, .obj, or .glb file from Blender (e.g. esplender output).
    pub source_path: String,
    /// Asset folder name under Assets/Models/ (defaults to filename stem).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub asset_name: Option<String>,
    /// Optional absolute folder containing companion PBR textures (_albedo/_basecolor, _normal, _roughness, _metallic, _ao, _emission).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub textures_dir: Option<String>,
    /// Import scale factor (default 1.0).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub global_scale: Option<f32>,
    /// Rig animation type: "none", "generic", or "humanoid" (default "none").
    #[serde(skip_serializing_if = "Option::is_none")]
    pub rig_type: Option<String>,
    /// Generate secondary lightmap UVs (default false).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub generate_lightmap_uvs: Option<bool>,
    /// Automatically create & wire a URP/Lit PBR material from matching textures (default true).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub auto_wire_pbr: Option<bool>,
    /// Also create a Prefab asset in Assets/Prefabs/ (default true).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub create_prefab: Option<bool>,
    /// Add MeshCollider / BoxCollider to created prefab (default false).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub add_collider: Option<bool>,
    /// Spawn into active scene at optional position [x,y,z].
    #[serde(skip_serializing_if = "Option::is_none")]
    pub spawn_position: Option<Vec<f32>>,
}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct InspectModelAssetArgs {
    /// Project-relative path to model asset under Assets/ (e.g. "Assets/Models/Crate/Crate.fbx").
    pub asset_path: String,
}

// ---------------------------------------------------------------------------
// Packages, Build, Render Pipeline & Performance Diagnostics
// ---------------------------------------------------------------------------

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct ListPackagesArgs {}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct ManagePackageArgs {
    /// Action: "add" or "remove".
    pub action: String,
    /// Package identifier or git URL (e.g. "com.unity.ai.navigation" or "com.unity.cinemachine@3.1.2").
    pub package_id: String,
}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct BuildPlayerArgs {
    /// Build target: "StandaloneWindows64", "Android", "WebGL" (defaults to active build target).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub target: Option<String>,
    /// Output executable/folder path (e.g. "Builds/Win64/Game.exe").
    pub output_path: String,
    /// Explicit scene paths (defaults to enabled scenes in Build Settings).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub scenes: Option<Vec<String>>,
    /// Build development player (default false).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub development: Option<bool>,
}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct GetRenderPipelineInfoArgs {}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct GetProfilerSnapshotArgs {}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct OptimizeProjectArgs {
    /// Optimization profile: "ultra" (low-end/Intel HD 4000), "balanced", or "high".
    #[serde(skip_serializing_if = "Option::is_none")]
    pub profile: Option<String>,
    /// Disable official Unity 6 splash screen & logo (legitimately free on Unity 6+ Personal; default true).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub disable_splash_screen: Option<bool>,
    /// Tune URP pipeline asset render scale, MSAA, HDR, and shadows (default true).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub tune_urp: Option<bool>,
}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct AuditProjectHealthArgs {
    /// Check Assets/ textures above this max resolution (default 2048).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub max_texture_size: Option<i32>,
}

// ---------------------------------------------------------------------------
// Animator Builder & Scene View Align
// ---------------------------------------------------------------------------

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct CreateAnimatorControllerArgs {
    /// Project-relative path ending in .controller (e.g. "Assets/Animations/Hero.controller").
    pub path: String,
    /// Parameters: [{"name":"Speed","type":"float","default":0.0}, ...]. Types: float, int, bool, trigger.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub parameters: Option<Vec<Value>>,
    /// States: [{"name":"Idle","clip_path":"Assets/...anim","default":true}, ...].
    #[serde(skip_serializing_if = "Option::is_none")]
    pub states: Option<Vec<Value>>,
    /// Transitions: [{"from":"Idle","to":"Run","has_exit_time":false,"duration":0.15,"conditions":[{"param":"Speed","mode":"greater","threshold":0.1}]}].
    #[serde(skip_serializing_if = "Option::is_none")]
    pub transitions: Option<Vec<Value>>,
}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct AlignSceneViewArgs {
    /// Optional target GameObject name to frame in the SceneView.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub target_name: Option<String>,
    /// Optional pivot position [x,y,z].
    #[serde(skip_serializing_if = "Option::is_none")]
    pub pivot: Option<Vec<f32>>,
    /// Optional Euler rotation [x,y,z].
    #[serde(skip_serializing_if = "Option::is_none")]
    pub rotation: Option<Vec<f32>>,
    /// Optional view distance/size.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub size: Option<f32>,
}
