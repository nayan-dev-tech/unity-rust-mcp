use std::sync::Arc;

use rmcp::{
    handler::server::wrapper::Parameters, model::*, tool, tool_handler, tool_router,
    ErrorData as McpError, ServerHandler,
};
use schemars::JsonSchema;
use serde::{Deserialize, Serialize};
use serde_json::{json, Value};

use crate::bridge::BridgeClient;
use crate::policy::ServerPolicy;
use crate::tools::catalog;
use crate::tools::pro_tools::BatchStepArg;

#[derive(Clone)]
pub struct UnityMcpServer {
    bridge: Arc<BridgeClient>,
    policy: ServerPolicy,
}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct UnityCapabilitiesArgs {
    /// Optional exact category filter, e.g. "look", "exec", "lighting", "ui", "terrain", "blender", "prefab", "material", "scene", "script", "validation".
    #[serde(skip_serializing_if = "Option::is_none")]
    pub category: Option<String>,
    /// Optional text search over command names, categories, and descriptions.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub search: Option<String>,
    /// Optional exact command name. Use with include_schema=true before calling unity_call.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub command: Option<String>,
    /// Include JSON parameter schema for returned commands. Defaults to false to keep context small.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub include_schema: Option<bool>,
}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct UnityCallArgs {
    /// Internal Unity Rust MCP command name returned by unity_capabilities.
    pub command: String,
    /// JSON parameters for the command. Pass {} (or omit) for commands with no parameters.
    #[serde(default = "default_parameters")]
    #[schemars(with = "serde_json::Map<String, Value>")]
    pub parameters: Value,
    /// Canonical absolute path to the Unity project root. Omit to default to this process's workspace.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub workspace: Option<String>,
    /// Optional exact Unity session ID from unity_sessions.
    #[serde(rename = "sessionId", skip_serializing_if = "Option::is_none")]
    pub session_id: Option<String>,
}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct UnityBatchArgs {
    /// Up to 200 ordered commands executed in ONE round trip and ONE Unity Undo group.
    pub steps: Vec<BatchStepArg>,
    /// Undo label shown in Unity Edit > Undo.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub undo_name: Option<String>,
    /// Stop on first failing step (default true).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub stop_on_error: Option<bool>,
    /// Automatically revert all Undo ops in this batch on failure (default true).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub rollback_on_error: Option<bool>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub workspace: Option<String>,
    #[serde(rename = "sessionId", skip_serializing_if = "Option::is_none")]
    pub session_id: Option<String>,
}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct UnityLookArgs {
    /// View mode: "game" (default), "scene", "orbit" (4-angle 2x2 contact sheet), or "closeup".
    #[serde(skip_serializing_if = "Option::is_none")]
    pub mode: Option<String>,
    /// Target GameObject name (for orbit/closeup framing).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub target_name: Option<String>,
    /// Camera GameObject name (for game mode).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub camera_name: Option<String>,
    /// Width in pixels (default 960 for game/scene, 768 for closeup).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub width: Option<u32>,
    /// Height in pixels (default 540 for game/scene, 512 for closeup).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub height: Option<u32>,
    /// Tile size in pixels for orbit 2x2 contact sheet (default 480).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub tile_size: Option<u32>,
    /// Yaw angle in degrees (closeup mode).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub yaw: Option<f32>,
    /// Pitch angle in degrees (closeup mode).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub pitch: Option<f32>,
    /// Optional disk path to save the captured PNG.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub save_path: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub workspace: Option<String>,
    #[serde(rename = "sessionId", skip_serializing_if = "Option::is_none")]
    pub session_id: Option<String>,
}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct UnityExecArgs {
    /// C# snippet body compiled in memory via Unity 6.3's bundled Roslyn (no domain reload!). Return any value to inspect it.
    pub code: String,
    /// Optional extra using namespaces (e.g. ["UnityEngine.Rendering.Universal"]).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub usings: Option<Vec<String>>,
    /// Wrap execution in an Undo group and roll back automatically if an exception occurs (default true).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub undo_group: Option<bool>,
    /// Undo label.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub undo_name: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub workspace: Option<String>,
    #[serde(rename = "sessionId", skip_serializing_if = "Option::is_none")]
    pub session_id: Option<String>,
}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct UnitySessionsArgs {}

#[derive(Debug, Deserialize, Serialize, JsonSchema)]
pub struct UnityHealthArgs {
    /// Also call Unity get_editor_state + get_render_pipeline_info through the bridge.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub include_unity_state: Option<bool>,
    /// Also call Unity bridge-level ping without touching main-thread APIs.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub include_bridge_diagnostics: Option<bool>,
}

fn default_parameters() -> Value {
    json!({})
}

fn normalize_parameters(value: Value) -> Result<Value, String> {
    match value {
        Value::Null => Ok(json!({})),
        Value::Object(_) => Ok(value),
        Value::String(s) => {
            if s.trim().is_empty() {
                return Ok(json!({}));
            }
            match serde_json::from_str::<Value>(&s) {
                Ok(Value::Object(map)) => Ok(Value::Object(map)),
                Ok(other) => Err(format!(
                    "Invalid parameters: string parsed as JSON {} but a JSON object is required.",
                    value_type_name(&other)
                )),
                Err(e) => Err(format!(
                    "Invalid parameters: string is not valid JSON ({e}). Pass a JSON object, e.g. {{}}."
                )),
            }
        }
        other => Err(format!(
            "Invalid parameters: got JSON {} but a JSON object (e.g. {{}}) is required.",
            value_type_name(&other)
        )),
    }
}

fn value_type_name(value: &Value) -> &'static str {
    match value {
        Value::Null => "null",
        Value::Bool(_) => "boolean",
        Value::Number(_) => "number",
        Value::String(_) => "string",
        Value::Array(_) => "array",
        Value::Object(_) => "object",
    }
}

/// Converts a bridge JSON result into MCP content blocks. When the Unity side
/// returns `imageBase64` (e.g. from `capture_game_view` / `capture_scene_view` /
/// `capture_camera_orbit` / `capture_object_closeup`), we strip the massive
/// base64 string from the JSON metadata text and emit it as a native MCP
/// `image/png` content block so AI vision models actually SEE the rendered view.
fn bridge_value_to_content(value: Option<Value>) -> Vec<ContentBlock> {
    let Some(mut val) = value else {
        return vec![ContentBlock::text("OK")];
    };

    let mut image_b64: Option<String> = None;
    let mut mime = "image/png".to_string();
    if let Value::Object(ref mut map) = val {
        if let Some(Value::String(b64)) = map.remove("imageBase64") {
            if !b64.is_empty() {
                image_b64 = Some(b64);
            }
        }
        if let Some(Value::String(m)) = map.get("mimeType") {
            mime = m.clone();
        }
    }

    let text = serde_json::to_string(&val).unwrap_or_else(|e| {
        tracing::warn!("Failed to serialize bridge response: {}", e);
        format!("{:?}", val)
    });

    if let Some(b64) = image_b64 {
        vec![ContentBlock::image(b64, mime), ContentBlock::text(text)]
    } else {
        vec![ContentBlock::text(text)]
    }
}

impl UnityMcpServer {
    pub fn new(bridge: Arc<BridgeClient>, policy: ServerPolicy) -> Self {
        Self { bridge, policy }
    }

    async fn call_bridge_targeted(
        &self,
        command: &str,
        params: Value,
        workspace: Option<&str>,
        session_id: Option<&str>,
    ) -> Result<CallToolResult, McpError> {
        match self
            .bridge
            .request_targeted(command, params, workspace, session_id)
            .await
        {
            Ok(response) => {
                if response.success {
                    Ok(CallToolResult::success(bridge_value_to_content(
                        response.result,
                    )))
                } else {
                    let err_msg = response
                        .error
                        .map(|e| format!("[{}] {}", e.code, e.message))
                        .unwrap_or_else(|| "Unknown bridge error".to_string());
                    Ok(CallToolResult::error(vec![ContentBlock::text(err_msg)]))
                }
            }
            Err(e) => Ok(CallToolResult::error(vec![ContentBlock::text(e)])),
        }
    }

    async fn call_bridge(&self, command: &str, params: Value) -> Result<CallToolResult, McpError> {
        self.call_bridge_targeted(command, params, None, None).await
    }

    fn json_result(value: Value) -> Result<CallToolResult, McpError> {
        let text = serde_json::to_string(&value)
            .map_err(|e| McpError::internal_error(e.to_string(), None))?;
        Ok(CallToolResult::success(vec![ContentBlock::text(text)]))
    }
}

const SERVER_INSTRUCTIONS: &str = concat!(
    "unity-rust-mcp drives Unity 6.3 LTS over an ultra-fast pure-Rust TCP bridge with 124 commands. ",
    "1. Call unity_capabilities to discover commands (categories: look, exec, batch, scene, gameobject, component, prefab, material, shader, lighting, camera, ui, physics, terrain, navigation, blender, script, scriptable_object, animation, package, build, profiler, validation, console, editor, selection, undo, query, inspection, test). ",
    "2. Prefer dedicated typed commands via unity_call, and combine multi-step edits with unity_batch (one round trip, one Undo group, atomic rollback on error). ",
    "3. Call unity_look (mode: game | scene | orbit | closeup) after building geometry, materials, lighting, or UI so you visually verify the real rendered pixels. ",
    "4. Use unity_exec for fast in-memory Roslyn C# scripts without triggering a Unity domain reload (policy-guarded, Undo-wrapped). ",
    "5. Write prefabs with edit_prefab_asset (never opens a blocking modal stage); if you enter a prefab stage, always exit with close_prefab_stage. ",
    "6. After script edits, call compile_and_get_errors (and request_script_reload + get_console_logs when validating OnEnable/OnDisable reload errors). ",
    "Repository: https://github.com/nayan-dev-tech/unity-rust-mcp."
);

#[tool_router]
impl UnityMcpServer {
    #[tool(
        name = "unity_capabilities",
        description = "Browse Unity Rust MCP's 124 Unity 6.3 LTS commands without bloating context. Filter by category/search/command; pass include_schema=true only for commands you plan to execute."
    )]
    async fn unity_capabilities(
        &self,
        Parameters(args): Parameters<UnityCapabilitiesArgs>,
    ) -> Result<CallToolResult, McpError> {
        if let Some(command) = args.command.as_deref() {
            if catalog::find_command(command).is_none() {
                return Ok(CallToolResult::error(vec![ContentBlock::text(format!(
                    "Unknown command: {command}"
                ))]));
            }
        }

        let result = catalog::query(
            args.category.as_deref(),
            args.search.as_deref(),
            args.command.as_deref(),
            args.include_schema.unwrap_or(false),
        );
        Self::json_result(result)
    }

    #[tool(
        name = "unity_call",
        description = "Execute any of the 124 internal Unity commands. Image-returning capture commands automatically attach a native PNG image block so you can see the result directly."
    )]
    async fn unity_call(
        &self,
        Parameters(args): Parameters<UnityCallArgs>,
    ) -> Result<CallToolResult, McpError> {
        if catalog::find_command(&args.command).is_none() {
            return Ok(CallToolResult::error(vec![ContentBlock::text(format!(
                "Unknown command: {}",
                args.command
            ))]));
        }

        if let Err(msg) = self
            .policy
            .check_command(&args.command, catalog::is_read_only_command(&args.command))
        {
            return Ok(CallToolResult::error(vec![ContentBlock::text(msg)]));
        }

        let mut parameters = match normalize_parameters(args.parameters) {
            Ok(value) => value,
            Err(message) => return Ok(CallToolResult::error(vec![ContentBlock::text(message)])),
        };

        // Always force server-configured exec policy for execute_csharp so callers
        // cannot escalate from guarded -> full when the server forbids it.
        if args.command == "execute_csharp" {
            if let Value::Object(ref mut map) = parameters {
                map.insert(
                    "policy".to_string(),
                    Value::String(self.policy.exec_policy.as_str().to_string()),
                );
            }
        }

        self.call_bridge_targeted(
            &args.command,
            parameters,
            args.workspace.as_deref(),
            args.session_id.as_deref(),
        )
        .await
    }

    #[tool(
        name = "unity_batch",
        description = "Execute up to 200 Unity commands in a SINGLE TCP round trip and ONE Undo group, with automatic Undo rollback on failure."
    )]
    async fn unity_batch(
        &self,
        Parameters(args): Parameters<UnityBatchArgs>,
    ) -> Result<CallToolResult, McpError> {
        if args.steps.is_empty() {
            return Ok(CallToolResult::error(vec![ContentBlock::text(
                "unity_batch requires at least one step.",
            )]));
        }
        if args.steps.len() > 200 {
            return Ok(CallToolResult::error(vec![ContentBlock::text(
                "unity_batch supports at most 200 steps per call.",
            )]));
        }

        let mut normalized_steps = Vec::with_capacity(args.steps.len());
        for (idx, step) in args.steps.into_iter().enumerate() {
            if catalog::find_command(&step.command).is_none() {
                return Ok(CallToolResult::error(vec![ContentBlock::text(format!(
                    "Step {idx}: unknown command '{}'",
                    step.command
                ))]));
            }
            if step.command == "batch_execute" {
                return Ok(CallToolResult::error(vec![ContentBlock::text(format!(
                    "Step {idx}: nested batch_execute is not allowed."
                ))]));
            }
            if let Err(msg) = self
                .policy
                .check_command(&step.command, catalog::is_read_only_command(&step.command))
            {
                return Ok(CallToolResult::error(vec![ContentBlock::text(format!(
                    "Step {idx}: {msg}"
                ))]));
            }
            let mut params = match normalize_parameters(step.params) {
                Ok(v) => v,
                Err(e) => {
                    return Ok(CallToolResult::error(vec![ContentBlock::text(format!(
                        "Step {idx}: {e}"
                    ))]))
                }
            };
            if step.command == "execute_csharp" {
                if let Value::Object(ref mut map) = params {
                    map.insert(
                        "policy".to_string(),
                        Value::String(self.policy.exec_policy.as_str().to_string()),
                    );
                }
            }
            normalized_steps.push(json!({
                "command": step.command,
                "params": params,
            }));
        }

        let mut payload = json!({
            "steps": normalized_steps,
            "stop_on_error": args.stop_on_error.unwrap_or(true),
            "rollback_on_error": args.rollback_on_error.unwrap_or(true),
        });
        if let Some(name) = args.undo_name {
            payload["undo_name"] = Value::String(name);
        }

        self.call_bridge_targeted(
            "batch_execute",
            payload,
            args.workspace.as_deref(),
            args.session_id.as_deref(),
        )
        .await
    }

    #[tool(
        name = "unity_look",
        description = "Visually inspect your Unity 6.3 scene as a real PNG image! mode: 'game' (Main/named camera), 'scene' (SceneView), 'orbit' (4-angle 2x2 contact sheet), or 'closeup' (tight bounds crop)."
    )]
    async fn unity_look(
        &self,
        Parameters(args): Parameters<UnityLookArgs>,
    ) -> Result<CallToolResult, McpError> {
        let mode = args
            .mode
            .as_deref()
            .unwrap_or("game")
            .trim()
            .to_ascii_lowercase();

        let (command, mut params) = match mode.as_str() {
            "game" => {
                let mut p = json!({ "include_base64": true });
                if let Some(c) = args.camera_name {
                    p["camera_name"] = Value::String(c);
                }
                if let Some(w) = args.width {
                    p["width"] = json!(w);
                }
                if let Some(h) = args.height {
                    p["height"] = json!(h);
                }
                ("capture_game_view", p)
            }
            "scene" => {
                let mut p = json!({ "include_base64": true });
                if let Some(w) = args.width {
                    p["width"] = json!(w);
                }
                if let Some(h) = args.height {
                    p["height"] = json!(h);
                }
                ("capture_scene_view", p)
            }
            "orbit" => {
                let mut p = json!({ "include_base64": true });
                if let Some(t) = args.target_name {
                    p["target_name"] = Value::String(t);
                }
                if let Some(ts) = args.tile_size {
                    p["tile_size"] = json!(ts);
                }
                ("capture_camera_orbit", p)
            }
            "closeup" => {
                let mut p = json!({ "include_base64": true });
                if let Some(t) = args.target_name {
                    p["target_name"] = Value::String(t);
                }
                if let Some(y) = args.yaw {
                    p["yaw"] = json!(y);
                }
                if let Some(pt) = args.pitch {
                    p["pitch"] = json!(pt);
                }
                if let Some(w) = args.width {
                    p["width"] = json!(w);
                }
                if let Some(h) = args.height {
                    p["height"] = json!(h);
                }
                ("capture_object_closeup", p)
            }
            other => {
                return Ok(CallToolResult::error(vec![ContentBlock::text(format!(
                    "Invalid unity_look mode '{other}'. Expected: game, scene, orbit, closeup."
                ))]));
            }
        };

        if let Some(sp) = args.save_path {
            params["save_path"] = Value::String(sp);
        }

        self.call_bridge_targeted(
            command,
            params,
            args.workspace.as_deref(),
            args.session_id.as_deref(),
        )
        .await
    }

    #[tool(
        name = "unity_exec",
        description = "Execute C# directly inside Unity 6.3 using bundled Roslyn compiled in memory (zero domain reload!). Wrapped in an Undo group with automatic rollback on exception. Obeys --exec off|guarded|full and --read-only."
    )]
    async fn unity_exec(
        &self,
        Parameters(args): Parameters<UnityExecArgs>,
    ) -> Result<CallToolResult, McpError> {
        if let Err(msg) = self.policy.check_command("execute_csharp", false) {
            return Ok(CallToolResult::error(vec![ContentBlock::text(msg)]));
        }

        let mut payload = json!({
            "code": args.code,
            "policy": self.policy.exec_policy.as_str(),
            "undo_group": args.undo_group.unwrap_or(true),
        });
        if let Some(usings) = args.usings {
            payload["usings"] = json!(usings);
        }
        if let Some(name) = args.undo_name {
            payload["undo_name"] = Value::String(name);
        }

        self.call_bridge_targeted(
            "execute_csharp",
            payload,
            args.workspace.as_deref(),
            args.session_id.as_deref(),
        )
        .await
    }

    #[tool(
        name = "unity_sessions",
        description = "List active Unity 6.3 Editor sessions registered with the shared Rust broker, including workspace paths, health, state (connected|reloading|stale), and reloadCount."
    )]
    async fn unity_sessions(
        &self,
        Parameters(_args): Parameters<UnitySessionsArgs>,
    ) -> Result<CallToolResult, McpError> {
        self.call_bridge("__patina_broker_sessions", json!({}))
            .await
    }

    #[tool(
        name = "unity_health",
        description = "Return unity-rust-mcp version, execution policy, bridge port, command count (124), broker session summary, and optional live Unity editor + render pipeline diagnostics."
    )]
    async fn unity_health(
        &self,
        Parameters(args): Parameters<UnityHealthArgs>,
    ) -> Result<CallToolResult, McpError> {
        let mut result = json!({
            "server": "unity-rust-mcp",
            "version": env!("CARGO_PKG_VERSION"),
            "execPolicy": self.policy.exec_policy.as_str(),
            "readOnly": self.policy.read_only,
            "advertisedToolCount": 7,
            "internalCommandCount": catalog::command_count(),
            "bridgePort": self.bridge.port(),
            "agentWorkspace": self.bridge.workspace(),
            "categories": catalog::categories(),
        });
        if let Ok(response) = self
            .bridge
            .request("__patina_broker_health", json!({}))
            .await
        {
            if response.success {
                result["broker"] = response.result.unwrap_or(Value::Null);
            }
        }

        if args.include_unity_state.unwrap_or(false) {
            match self.bridge.request("get_editor_state", json!({})).await {
                Ok(response) if response.success => {
                    result["unityState"] = response.result.unwrap_or(Value::Null);
                }
                Ok(response) => {
                    result["unityStateError"] = response
                        .error
                        .map(|error| json!({ "code": error.code, "message": error.message }))
                        .unwrap_or_else(|| json!({ "message": "Unknown bridge error" }));
                }
                Err(error) => {
                    result["unityStateError"] = json!({ "message": error });
                }
            }
            if let Ok(rp) = self
                .bridge
                .request("get_render_pipeline_info", json!({}))
                .await
            {
                if rp.success {
                    result["renderPipeline"] = rp.result.unwrap_or(Value::Null);
                }
            }
        }

        if args.include_bridge_diagnostics.unwrap_or(false) {
            match self.bridge.request("__patina_bridge_ping", json!({})).await {
                Ok(response) if response.success => {
                    result["bridgeDiagnostics"] = response.result.unwrap_or(Value::Null);
                }
                Ok(response) => {
                    result["bridgeDiagnosticsError"] = response
                        .error
                        .map(|error| json!({ "code": error.code, "message": error.message }))
                        .unwrap_or_else(|| json!({ "message": "Unknown bridge error" }));
                }
                Err(error) => {
                    result["bridgeDiagnosticsError"] = json!({ "message": error });
                }
            }
        }

        Self::json_result(result)
    }
}

#[tool_handler]
impl ServerHandler for UnityMcpServer {
    fn get_info(&self) -> ServerConfig {
        let mut info = ServerConfig::default();
        info.server_info = Implementation::default();
        info.server_info.name = "unity-rust-mcp".into();
        info.server_info.version = env!("CARGO_PKG_VERSION").into();
        info.instructions = Some(SERVER_INSTRUCTIONS.into());
        info.capabilities = ServerCapabilities::builder().enable_tools().build();
        info
    }
}

#[cfg(test)]
mod tests {
    use super::{bridge_value_to_content, normalize_parameters};
    use serde_json::json;

    #[test]
    fn null_becomes_empty_object() {
        assert_eq!(normalize_parameters(json!(null)).unwrap(), json!({}));
    }

    #[test]
    fn object_passes_through_unchanged() {
        let value = json!({"x": 1, "y": "z"});
        assert_eq!(normalize_parameters(value.clone()).unwrap(), value);
    }

    #[test]
    fn valid_json_object_string_is_parsed() {
        assert_eq!(
            normalize_parameters(json!("{\"x\": 1}")).unwrap(),
            json!({"x": 1})
        );
    }

    #[test]
    fn invalid_inputs_are_rejected() {
        assert!(normalize_parameters(json!("not json")).is_err());
        assert!(normalize_parameters(json!(42)).is_err());
        assert!(normalize_parameters(json!(true)).is_err());
        assert!(normalize_parameters(json!([1, 2, 3])).is_err());
    }

    #[test]
    fn extracts_image_base64_into_image_content_block() {
        let blocks = bridge_value_to_content(Some(json!({
            "width": 512,
            "height": 512,
            "mimeType": "image/png",
            "imageBase64": "iVBORw0KGgo="
        })));
        assert_eq!(blocks.len(), 2);
    }
}
