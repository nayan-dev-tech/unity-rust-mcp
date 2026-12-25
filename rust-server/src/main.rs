mod bridge;
mod policy;
mod server;
mod tools;

use rmcp::{transport::stdio, ServiceExt};
use serde_json::Value;
use tracing::info;
use tracing_subscriber::fmt::writer::MakeWriterExt;
use tracing_subscriber::{fmt, EnvFilter};

use bridge::{broker, BridgeClient};
use policy::{ExecPolicy, ServerPolicy};
use server::UnityMcpServer;
use tools::catalog;

fn parse_port(args: &[String]) -> u16 {
    for i in 0..args.len() {
        if args[i] == "--port" {
            if let Some(port_str) = args.get(i + 1) {
                match port_str.parse::<u16>() {
                    Ok(port) => return port,
                    Err(e) => {
                        eprintln!("Error: invalid port number '{}': {}", port_str, e);
                        std::process::exit(1);
                    }
                }
            }
        }
    }
    std::env::var("UMCP_PORT")
        .ok()
        .and_then(|v| v.parse().ok())
        .unwrap_or(9800)
}

fn parse_policy(args: &[String]) -> ServerPolicy {
    let mut exec_policy = match std::env::var("UMCP_EXEC") {
        Ok(raw) if !raw.trim().is_empty() => ExecPolicy::parse(&raw).unwrap_or_else(|e| {
            eprintln!("Error: {e}");
            std::process::exit(1);
        }),
        _ => ExecPolicy::Guarded,
    };

    for i in 0..args.len() {
        if args[i] == "--exec" {
            if let Some(val) = args.get(i + 1) {
                exec_policy = ExecPolicy::parse(val).unwrap_or_else(|e| {
                    eprintln!("Error: {e}");
                    std::process::exit(1);
                });
            }
        }
    }

    let read_only = args.iter().any(|a| a == "--read-only")
        || matches!(
            std::env::var("UMCP_READ_ONLY").ok().as_deref(),
            Some("1") | Some("true") | Some("TRUE") | Some("yes")
        );

    ServerPolicy {
        exec_policy,
        read_only,
    }
}

fn default_env_filter() -> EnvFilter {
    EnvFilter::try_from_default_env().unwrap_or_else(|_| EnvFilter::new("unity_rust_mcp=info,warn"))
}

#[derive(Clone)]
struct BrokerLogWriter(std::sync::Arc<std::sync::Mutex<std::fs::File>>);

impl std::io::Write for BrokerLogWriter {
    fn write(&mut self, buf: &[u8]) -> std::io::Result<usize> {
        let mut file = self
            .0
            .lock()
            .unwrap_or_else(|poisoned| poisoned.into_inner());
        file.write(buf)
    }

    fn flush(&mut self) -> std::io::Result<()> {
        let mut file = self
            .0
            .lock()
            .unwrap_or_else(|poisoned| poisoned.into_inner());
        file.flush()
    }
}

fn init_broker_tracing() {
    let log_path = std::env::temp_dir().join("unity-rust-mcp-broker.log");
    match std::fs::OpenOptions::new()
        .create(true)
        .append(true)
        .open(&log_path)
    {
        Ok(file) => {
            let writer = BrokerLogWriter(std::sync::Arc::new(std::sync::Mutex::new(file)));
            let combined = std::io::stderr.and(move || writer.clone());
            fmt()
                .with_env_filter(default_env_filter())
                .with_writer(combined)
                .with_ansi(false)
                .init();
        }
        Err(error) => {
            eprintln!(
                "[unity-rust-mcp] Could not open broker log file {}: {}. Logging to stderr only.",
                log_path.display(),
                error
            );
            fmt()
                .with_env_filter(default_env_filter())
                .with_writer(std::io::stderr)
                .init();
        }
    }
}

fn print_help() {
    println!(
        "unity-rust-mcp {} — Ultra-fast pure-Rust MCP server for Unity 6.3 LTS\n\n\
         USAGE:\n  \
           unity-rust-mcp [serve] [--port <n>] [--exec off|guarded|full] [--read-only]\n  \
           unity-rust-mcp --broker [--port <n>]\n  \
           unity-rust-mcp doctor [--port <n>]\n  \
           unity-rust-mcp instances [--port <n>]\n  \
           unity-rust-mcp call <command> [json-params] [--port <n>]\n  \
           unity-rust-mcp commands\n\n\
         ENV:\n  \
           UMCP_PORT       Bridge TCP port (default 9800)\n  \
           UMCP_EXEC       C# exec policy: off | guarded | full (default guarded)\n  \
           UMCP_READ_ONLY  Set to 1/true to block mutating commands",
        env!("CARGO_PKG_VERSION")
    );
}

async fn run_doctor(port: u16, policy: ServerPolicy) -> anyhow::Result<()> {
    println!(
        "unity-rust-mcp {} (exec={}, read_only={}, commands={})",
        env!("CARGO_PKG_VERSION"),
        policy.exec_policy.as_str(),
        policy.read_only,
        catalog::command_count()
    );
    println!("  categories: {}", catalog::categories().join(", "));

    if let Ok(exe) = std::env::current_exe() {
        println!("[ ok ] binary: {}", exe.display());
    }

    let addr = format!("127.0.0.1:{port}");
    match tokio::time::timeout(
        std::time::Duration::from_millis(600),
        tokio::net::TcpStream::connect(&addr),
    )
    .await
    {
        Ok(Ok(_)) => {
            println!("[ ok ] broker listening on tcp://{addr}");
            let bridge = BridgeClient::new(port);
            bridge.start().await;
            if let Ok(resp) = bridge
                .request("__patina_broker_sessions", serde_json::json!({}))
                .await
            {
                if resp.success {
                    let s = serde_json::to_string_pretty(&resp.result.unwrap_or(Value::Null))?;
                    println!("[ ok ] sessions:\n{s}");
                }
            }
            bridge.shutdown().await;
        }
        _ => {
            println!("[info] no broker running on tcp://{addr} (it auto-starts when Unity opens with the package installed)");
        }
    }
    Ok(())
}

async fn run_instances(port: u16) -> anyhow::Result<()> {
    let bridge = BridgeClient::new(port);
    bridge.start().await;
    let resp = bridge
        .request("__patina_broker_sessions", serde_json::json!({}))
        .await;
    bridge.shutdown().await;
    match resp {
        Ok(r) if r.success => {
            println!(
                "{}",
                serde_json::to_string_pretty(&r.result.unwrap_or(Value::Null))?
            );
            Ok(())
        }
        Ok(r) => anyhow::bail!(
            "{}",
            r.error
                .map(|e| format!("[{}] {}", e.code, e.message))
                .unwrap_or_else(|| "Unknown broker error".into())
        ),
        Err(e) => anyhow::bail!("{e}"),
    }
}

async fn run_one_shot(
    port: u16,
    policy: ServerPolicy,
    command: &str,
    raw_params: Option<&str>,
) -> anyhow::Result<()> {
    if catalog::find_command(command).is_none() {
        anyhow::bail!("Unknown command '{command}'. Run `unity-rust-mcp commands` to list all.");
    }
    policy
        .check_command(command, catalog::is_read_only_command(command))
        .map_err(anyhow::Error::msg)?;
    let mut params: Value = match raw_params {
        Some(s) if !s.trim().is_empty() => serde_json::from_str(s)?,
        _ => serde_json::json!({}),
    };
    if command == "execute_csharp" {
        if let Value::Object(ref mut map) = params {
            map.insert(
                "policy".to_string(),
                Value::String(policy.exec_policy.as_str().to_string()),
            );
        }
    }
    let bridge = BridgeClient::new(port);
    bridge.start().await;
    let resp = bridge.request(command, params).await;
    bridge.shutdown().await;
    match resp {
        Ok(r) if r.success => {
            println!(
                "{}",
                serde_json::to_string_pretty(&r.result.unwrap_or(Value::Null))?
            );
            Ok(())
        }
        Ok(r) => anyhow::bail!(
            "{}",
            r.error
                .map(|e| format!("[{}] {}", e.code, e.message))
                .unwrap_or_else(|| "Unknown bridge error".into())
        ),
        Err(e) => anyhow::bail!("{e}"),
    }
}

#[tokio::main]
async fn main() -> anyhow::Result<()> {
    let args: Vec<String> = std::env::args().collect();
    if args.iter().any(|a| a == "-h" || a == "--help") {
        print_help();
        return Ok(());
    }
    if args.iter().any(|a| a == "-V" || a == "--version") {
        println!("unity-rust-mcp {}", env!("CARGO_PKG_VERSION"));
        return Ok(());
    }

    let port = parse_port(&args);
    let policy = parse_policy(&args);
    let is_broker = args.iter().any(|arg| arg == "--broker");

    if is_broker {
        init_broker_tracing();
        return broker::run(port).await;
    }

    match args.get(1).map(String::as_str) {
        Some("doctor") => return run_doctor(port, policy).await,
        Some("instances") => return run_instances(port).await,
        Some("commands") => {
            let list = catalog::query(None, None, None, false);
            println!("{}", serde_json::to_string_pretty(&list)?);
            return Ok(());
        }
        Some("call") => {
            let cmd = args
                .get(2)
                .map(String::as_str)
                .ok_or_else(|| anyhow::anyhow!("Usage: unity-rust-mcp call <command> [json]"))?;
            let raw = args.get(3).map(String::as_str);
            return run_one_shot(port, policy, cmd, raw).await;
        }
        _ => {}
    }

    fmt()
        .with_env_filter(default_env_filter())
        .with_writer(std::io::stderr)
        .init();

    info!(
        "Starting unity-rust-mcp v{} (port={}, exec={}, read_only={})",
        env!("CARGO_PKG_VERSION"),
        port,
        policy.exec_policy.as_str(),
        policy.read_only
    );

    let bridge = BridgeClient::new(port);
    bridge.start().await;

    let handler = UnityMcpServer::new(bridge.clone(), policy);
    let service_result: anyhow::Result<()> = match handler.serve(stdio()).await {
        Ok(service) => service.waiting().await.map(|_| ()).map_err(Into::into),
        Err(error) => Err(error.into()),
    };
    bridge.shutdown().await;

    service_result
}
