use serde::{Deserialize, Serialize};

#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "lowercase")]
pub enum ExecPolicy {
    Off,
    Guarded,
    Full,
}

impl ExecPolicy {
    pub fn parse(raw: &str) -> Result<Self, String> {
        match raw.trim().to_ascii_lowercase().as_str() {
            "off" | "none" | "disabled" => Ok(Self::Off),
            "guarded" | "safe" | "default" => Ok(Self::Guarded),
            "full" | "unrestricted" => Ok(Self::Full),
            other => Err(format!(
                "Invalid exec policy '{other}'. Expected one of: off, guarded, full."
            )),
        }
    }

    pub fn as_str(self) -> &'static str {
        match self {
            Self::Off => "off",
            Self::Guarded => "guarded",
            Self::Full => "full",
        }
    }
}

#[derive(Debug, Clone, Copy)]
pub struct ServerPolicy {
    pub exec_policy: ExecPolicy,
    pub read_only: bool,
}

impl Default for ServerPolicy {
    fn default() -> Self {
        Self {
            exec_policy: ExecPolicy::Guarded,
            read_only: false,
        }
    }
}

impl ServerPolicy {
    pub fn check_command(&self, command: &str, is_read_only_cmd: bool) -> Result<(), String> {
        if command == "execute_csharp" {
            if self.read_only {
                return Err(
                    "READ_ONLY_MODE: execute_csharp is blocked when --read-only / UMCP_READ_ONLY is enabled."
                        .to_string(),
                );
            }
            if self.exec_policy == ExecPolicy::Off {
                return Err(
                    "EXEC_DISABLED: execute_csharp is disabled (--exec off / UMCP_EXEC=off)."
                        .to_string(),
                );
            }
            return Ok(());
        }

        if self.read_only && !is_read_only_cmd {
            return Err(format!(
                "READ_ONLY_MODE: mutating command '{command}' is blocked when --read-only / UMCP_READ_ONLY is enabled."
            ));
        }

        Ok(())
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn parses_exec_policies() {
        assert_eq!(ExecPolicy::parse("off").unwrap(), ExecPolicy::Off);
        assert_eq!(ExecPolicy::parse("GUARDED").unwrap(), ExecPolicy::Guarded);
        assert_eq!(ExecPolicy::parse("full").unwrap(), ExecPolicy::Full);
        assert!(ExecPolicy::parse("bogus").is_err());
    }

    #[test]
    fn enforces_read_only_and_exec_off() {
        let ro = ServerPolicy {
            exec_policy: ExecPolicy::Guarded,
            read_only: true,
        };
        assert!(ro.check_command("get_hierarchy", true).is_ok());
        assert!(ro.check_command("create_game_object", false).is_err());
        assert!(ro.check_command("execute_csharp", false).is_err());

        let no_exec = ServerPolicy {
            exec_policy: ExecPolicy::Off,
            read_only: false,
        };
        assert!(no_exec.check_command("create_game_object", false).is_ok());
        assert!(no_exec.check_command("execute_csharp", false).is_err());
    }
}
