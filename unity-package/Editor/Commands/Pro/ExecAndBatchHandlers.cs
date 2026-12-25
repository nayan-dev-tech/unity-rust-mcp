using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace Patina.Editor.Commands.Pro
{
    public sealed class ExecuteCSharpHandler : ICommandHandler
    {
        private static readonly string[] s_guardedDenyPatterns =
        {
            "System.Diagnostics.Process",
            "Process.Start",
            "Environment.Exit",
            "Application.Quit",
            "System.Net.Http",
            "System.Net.WebClient",
            "System.Net.Sockets",
            "Microsoft.Win32.Registry",
            "Directory.Delete",
            "FileUtil.DeleteFileOrDirectory",
            "System.Reflection.Emit",
            "DllImport",
        };

        private static int s_seq;

        public async Task<object> HandleAsync(JObject parameters)
        {
            string code = parameters?["code"]?.Value<string>();
            if (string.IsNullOrWhiteSpace(code))
                throw new ArgumentException("code is required.");

            string policy = (parameters?["policy"]?.Value<string>() ?? "guarded")
                .Trim()
                .ToLowerInvariant();
            if (policy == "off")
                throw new InvalidOperationException("execute_csharp is disabled (policy=off).");

            if (policy != "full")
            {
                foreach (var pattern in s_guardedDenyPatterns)
                {
                    if (code.IndexOf(pattern, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        throw new InvalidOperationException(
                            $"Blocked by guarded execution policy: disallowed API '{pattern}'. Start server with --exec full only if you explicitly trust the script."
                        );
                    }
                }
            }

            var extraUsings = parameters?["usings"]?.ToObject<List<string>>() ?? new List<string>();
            bool useUndo = parameters?["undo_group"]?.Value<bool>() ?? true;
            string undoName = parameters?["undo_name"]?.Value<string>() ?? "Unity Rust MCP Exec";

            return await MainThreadQueue.EnqueueAsync(() =>
                CompileAndRun(code, extraUsings, useUndo, undoName)
            );
        }

        private static JObject CompileAndRun(
            string body,
            List<string> extraUsings,
            bool useUndo,
            string undoName
        )
        {
            var sw = Stopwatch.StartNew();
            string tempDir = Path.Combine(ProHelpers.ProjectRoot, "Temp", "UnityRustMcpExec");
            Directory.CreateDirectory(tempDir);

            int id = ++s_seq;
            string typeName = $"__UmcpExec_{id}";
            string srcPath = Path.Combine(tempDir, $"{typeName}.cs");
            string dllPath = Path.Combine(tempDir, $"{typeName}.dll");
            string rspPath = Path.Combine(tempDir, $"{typeName}.rsp");

            var usingsSb = new StringBuilder();
            var baseUsings = new[]
            {
                "System",
                "System.Linq",
                "System.Collections.Generic",
                "System.Text",
                "UnityEngine",
                "UnityEditor",
                "UnityEditor.SceneManagement",
                "UnityEngine.SceneManagement",
            };
            foreach (var u in baseUsings.Concat(extraUsings).Distinct())
            {
                if (!string.IsNullOrWhiteSpace(u))
                    usingsSb.AppendLine($"using {u.Trim()};");
            }

            // Wrap snippet in a static Run() returning object. If caller didn't explicitly write `return`,
            // provide a clean fallback wrapper? First try verbatim expecting optional `return`.
            string wrappedSource = $@"{usingsSb}
public static class {typeName}
{{
    public static object Run()
    {{
        {body}
        return null;
    }}
}}
";
            File.WriteAllText(srcPath, wrappedSource, Encoding.UTF8);

            // Build reference list from live loaded assemblies inside Unity 6.3
            var refs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    if (asm.IsDynamic)
                        continue;
                    string loc = asm.Location;
                    if (!string.IsNullOrEmpty(loc) && File.Exists(loc))
                        refs.Add(loc);
                }
                catch
                {
                    // Skip assemblies without locations
                }
            }

            var rsp = new StringBuilder();
            rsp.AppendLine("-target:library");
            rsp.AppendLine("-nologo");
            rsp.AppendLine("-langversion:latest");
            rsp.AppendLine("-nowarn:0162,0168,0219,0414");
            rsp.AppendLine($"-out:\"{dllPath}\"");
            foreach (var r in refs)
            {
                rsp.AppendLine($"-r:\"{r}\"");
            }
            rsp.AppendLine($"\"{srcPath}\"");
            File.WriteAllText(rspPath, rsp.ToString(), Encoding.UTF8);

            var (exitCode, stdout, stderr) = RunRoslyn(rspPath);
            if (exitCode != 0 || !File.Exists(dllPath))
            {
                sw.Stop();
                string diag = (stdout + "\n" + stderr).Trim();
                TryDelete(srcPath);
                TryDelete(rspPath);
                TryDelete(dllPath);
                throw new InvalidOperationException(
                    $"Roslyn compile failed (exit {exitCode}):\n{diag}"
                );
            }

            byte[] assemblyBytes = File.ReadAllBytes(dllPath);
            TryDelete(srcPath);
            TryDelete(rspPath);
            TryDelete(dllPath);

            var asmLoaded = Assembly.Load(assemblyBytes);
            var method = asmLoaded.GetType(typeName)?.GetMethod("Run");
            if (method == null)
                throw new InvalidOperationException("Compiled execution entry point missing.");

            var logs = new JArray();
            Application.LogCallback onLog = (cond, stack, type) =>
            {
                if (logs.Count < 100)
                {
                    logs.Add(
                        new JObject
                        {
                            ["type"] = type.ToString(),
                            ["message"] = cond,
                        }
                    );
                }
            };

            int undoGroup = 0;
            bool rolledBack = false;
            object retVal = null;
            string runtimeError = null;

            if (useUndo)
            {
                Undo.IncrementCurrentGroup();
                undoGroup = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName(undoName);
            }

            Application.logMessageReceived += onLog;
            try
            {
                retVal = method.Invoke(null, null);
                if (useUndo)
                    Undo.CollapseUndoOperations(undoGroup);
            }
            catch (Exception ex)
            {
                Exception inner = ex is TargetInvocationException tie && tie.InnerException != null
                    ? tie.InnerException
                    : ex;
                runtimeError = $"{inner.GetType().Name}: {inner.Message}\n{inner.StackTrace}";
                if (useUndo)
                {
                    Undo.RevertAllDownToGroup(undoGroup);
                    rolledBack = true;
                }
            }
            finally
            {
                Application.logMessageReceived -= onLog;
            }

            sw.Stop();

            JToken serializedReturn = JValue.CreateNull();
            if (retVal != null)
            {
                try
                {
                    serializedReturn = JToken.FromObject(retVal);
                }
                catch
                {
                    serializedReturn = new JValue(retVal.ToString());
                }
            }

            var result = new JObject
            {
                ["success"] = runtimeError == null,
                ["result"] = serializedReturn,
                ["logs"] = logs,
                ["elapsedMs"] = sw.ElapsedMilliseconds,
                ["rolledBack"] = rolledBack,
            };
            if (runtimeError != null)
                result["error"] = runtimeError;
            return result;
        }

        private static (int exitCode, string stdout, string stderr) RunRoslyn(string rspPath)
        {
            string editorDir = Path.GetDirectoryName(EditorApplication.applicationPath);
            string dataDir = Path.Combine(editorDir ?? "", "Data");
            string dotnetExe = Path.Combine(
                dataDir,
                "NetCoreRuntime",
                Application.platform == RuntimePlatform.WindowsEditor ? "dotnet.exe" : "dotnet"
            );
            string cscDll = Path.Combine(dataDir, "DotNetSdkRoslyn", "csc.dll");

            if (!File.Exists(dotnetExe) || !File.Exists(cscDll))
            {
                throw new InvalidOperationException(
                    $"Bundled Unity Roslyn compiler not found (checked {dotnetExe} and {cscDll})."
                );
            }

            var psi = new ProcessStartInfo
            {
                FileName = dotnetExe,
                Arguments = $"\"{cscDll}\" @\"{rspPath}\"",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };

            using (var proc = Process.Start(psi))
            {
                string stdout = proc.StandardOutput.ReadToEnd();
                string stderr = proc.StandardError.ReadToEnd();
                proc.WaitForExit(30000);
                return (proc.ExitCode, stdout, stderr);
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch
            {
                // Best effort cleanup
            }
        }
    }

    public sealed class BatchExecuteHandler : ICommandHandler
    {
        public async Task<object> HandleAsync(JObject parameters)
        {
            var steps = parameters?["steps"] as JArray;
            if (steps == null || steps.Count == 0)
                throw new ArgumentException("steps array is required and must be non-empty.");
            if (steps.Count > 200)
                throw new ArgumentException("steps supports at most 200 items.");

            string undoName = parameters?["undo_name"]?.Value<string>() ?? "Unity Rust MCP Batch";
            bool stopOnError = parameters?["stop_on_error"]?.Value<bool>() ?? true;
            bool rollbackOnError = parameters?["rollback_on_error"]?.Value<bool>() ?? true;

            var sw = Stopwatch.StartNew();
            int undoGroup = await MainThreadQueue.EnqueueAsync(() =>
            {
                Undo.IncrementCurrentGroup();
                int g = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName(undoName);
                return g;
            });

            var results = new JArray();
            bool anyFailed = false;
            bool rolledBack = false;
            int failedIndex = -1;

            for (int i = 0; i < steps.Count; i++)
            {
                var step = steps[i] as JObject;
                string cmd = step?["command"]?.Value<string>();
                JObject stepParams = step?["params"] as JObject ?? new JObject();
                if (string.IsNullOrEmpty(cmd))
                {
                    anyFailed = true;
                    failedIndex = i;
                    results.Add(
                        new JObject
                        {
                            ["index"] = i,
                            ["command"] = cmd,
                            ["success"] = false,
                            ["error"] = "Missing command field",
                        }
                    );
                    if (stopOnError)
                        break;
                    continue;
                }
                if (cmd == "batch_execute")
                {
                    anyFailed = true;
                    failedIndex = i;
                    results.Add(
                        new JObject
                        {
                            ["index"] = i,
                            ["command"] = cmd,
                            ["success"] = false,
                            ["error"] = "Nested batch_execute is not allowed",
                        }
                    );
                    if (stopOnError)
                        break;
                    continue;
                }

                var stepSw = Stopwatch.StartNew();
                var resp = await CommandDispatcher.Dispatch(
                    new BridgeRequest
                    {
                        Id = $"batch-{i}",
                        Command = cmd,
                        Parameters = stepParams,
                    }
                );
                stepSw.Stop();

                if (resp.Success)
                {
                    JToken payload = JValue.CreateNull();
                    if (resp.Result != null)
                    {
                        payload =
                            resp.Result is JToken jt ? jt : JToken.FromObject(resp.Result);
                    }
                    results.Add(
                        new JObject
                        {
                            ["index"] = i,
                            ["command"] = cmd,
                            ["success"] = true,
                            ["elapsedMs"] = stepSw.ElapsedMilliseconds,
                            ["result"] = payload,
                        }
                    );
                }
                else
                {
                    anyFailed = true;
                    if (failedIndex < 0)
                        failedIndex = i;
                    results.Add(
                        new JObject
                        {
                            ["index"] = i,
                            ["command"] = cmd,
                            ["success"] = false,
                            ["elapsedMs"] = stepSw.ElapsedMilliseconds,
                            ["error"] = resp.Error?.Message ?? "Unknown error",
                        }
                    );
                    if (stopOnError)
                        break;
                }
            }

            await MainThreadQueue.EnqueueAsync(() =>
            {
                if (anyFailed && rollbackOnError)
                {
                    Undo.RevertAllDownToGroup(undoGroup);
                    rolledBack = true;
                }
                else
                {
                    Undo.CollapseUndoOperations(undoGroup);
                }
                return true;
            });

            sw.Stop();
            return new JObject
            {
                ["success"] = !anyFailed,
                ["stepCount"] = steps.Count,
                ["executedCount"] = results.Count,
                ["failedIndex"] = failedIndex >= 0 ? (JToken)failedIndex : JValue.CreateNull(),
                ["rolledBack"] = rolledBack,
                ["elapsedMs"] = sw.ElapsedMilliseconds,
                ["steps"] = results,
            };
        }
    }
}
