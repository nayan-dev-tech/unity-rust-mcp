using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEditor;

namespace Patina.Editor.Commands.Pro
{
    public sealed class EditScriptHandler : ICommandHandler
    {
        public async Task<object> HandleAsync(JObject parameters)
        {
            string relPath = ProHelpers.EnsureAssetsRelativePath(
                parameters?["path"]?.Value<string>(),
                "path"
            );
            string target = parameters?["target"]?.Value<string>();
            string replacement = parameters?["replacement"]?.Value<string>() ?? string.Empty;
            var edits = parameters?["edits"] as JArray;
            bool replaceAll = parameters?["replace_all"]?.Value<bool>() ?? false;
            bool refresh = parameters?["refresh"]?.Value<bool>() ?? true;

            return await MainThreadQueue.EnqueueAsync(() =>
            {
                string abs = ProHelpers.ToAbsoluteProjectPath(relPath);
                if (!File.Exists(abs))
                    throw new FileNotFoundException($"Script not found: {relPath}");

                string content = File.ReadAllText(abs);
                int applied = 0;

                if (edits != null && edits.Count > 0)
                {
                    foreach (var item in edits)
                    {
                        string t = item?["target"]?.Value<string>();
                        string r = item?["replacement"]?.Value<string>() ?? string.Empty;
                        if (string.IsNullOrEmpty(t))
                            throw new ArgumentException("Each edit requires non-empty 'target'.");
                        int idx = content.IndexOf(t, StringComparison.Ordinal);
                        if (idx < 0)
                            throw new InvalidOperationException(
                                $"Edit target not found in {relPath}."
                            );
                        if (!replaceAll && content.IndexOf(t, idx + t.Length, StringComparison.Ordinal) >= 0)
                            throw new InvalidOperationException(
                                $"Edit target matched multiple times in {relPath}; include more surrounding context or set replace_all=true."
                            );
                        content = replaceAll
                            ? content.Replace(t, r)
                            : content.Substring(0, idx) + r + content.Substring(idx + t.Length);
                        applied++;
                    }
                }
                else if (!string.IsNullOrEmpty(target))
                {
                    int idx = content.IndexOf(target, StringComparison.Ordinal);
                    if (idx < 0)
                        throw new InvalidOperationException($"target not found in {relPath}.");
                    if (!replaceAll && content.IndexOf(target, idx + target.Length, StringComparison.Ordinal) >= 0)
                        throw new InvalidOperationException(
                            $"target matched multiple times in {relPath}; include more context or set replace_all=true."
                        );
                    content = replaceAll
                        ? content.Replace(target, replacement)
                        : content.Substring(0, idx)
                            + replacement
                            + content.Substring(idx + target.Length);
                    applied = 1;
                }
                else
                {
                    throw new ArgumentException("Provide either 'target'+'replacement' or 'edits'.");
                }

                File.WriteAllText(abs, content);
                if (refresh)
                    AssetDatabase.ImportAsset(relPath, ImportAssetOptions.ForceUpdate);

                return new JObject
                {
                    ["path"] = relPath,
                    ["editsApplied"] = applied,
                    ["refreshed"] = refresh,
                    ["success"] = true,
                };
            });
        }
    }

    public sealed class SearchScriptsHandler : ICommandHandler
    {
        public async Task<object> HandleAsync(JObject parameters)
        {
            string query = parameters?["query"]?.Value<string>();
            if (string.IsNullOrEmpty(query))
                throw new ArgumentException("query is required.");
            string folder = parameters?["folder"]?.Value<string>() ?? "Assets";
            var exts =
                parameters?["extensions"]?.ToObject<List<string>>()
                ?? new List<string> { "cs", "shader", "hlsl", "uss", "uxml" };
            bool isRegex = parameters?["regex"]?.Value<bool>() ?? false;
            bool caseSensitive = parameters?["case_sensitive"]?.Value<bool>() ?? false;
            int maxResults = Math.Max(1, parameters?["max_results"]?.Value<int>() ?? 100);

            return await MainThreadQueue.EnqueueAsync(() =>
            {
                string absFolder = ProHelpers.ToAbsoluteProjectPath(
                    ProHelpers.EnsureAssetsRelativePath(folder, "folder")
                );
                if (!Directory.Exists(absFolder))
                    throw new DirectoryNotFoundException($"Folder not found: {folder}");

                var extSet = new HashSet<string>(
                    exts.Select(e => "." + e.TrimStart('.').ToLowerInvariant())
                );
                Regex rx = isRegex
                    ? new Regex(
                        query,
                        caseSensitive ? RegexOptions.None : RegexOptions.IgnoreCase
                    )
                    : null;
                var comparison = caseSensitive
                    ? StringComparison.Ordinal
                    : StringComparison.OrdinalIgnoreCase;

                string projectRoot = ProHelpers.ProjectRoot.Replace('\\', '/');
                var matches = new JArray();
                foreach (var file in Directory.EnumerateFiles(absFolder, "*.*", SearchOption.AllDirectories))
                {
                    if (!extSet.Contains(Path.GetExtension(file).ToLowerInvariant()))
                        continue;
                    string[] lines = File.ReadAllLines(file);
                    for (int i = 0; i < lines.Length; i++)
                    {
                        bool hit = rx != null
                            ? rx.IsMatch(lines[i])
                            : lines[i].IndexOf(query, comparison) >= 0;
                        if (!hit)
                            continue;
                        string rel = file.Replace('\\', '/');
                        if (rel.StartsWith(projectRoot, StringComparison.OrdinalIgnoreCase))
                            rel = rel.Substring(projectRoot.Length).TrimStart('/');
                        matches.Add(
                            new JObject
                            {
                                ["path"] = rel,
                                ["line"] = i + 1,
                                ["text"] = lines[i].Length > 240 ? lines[i].Substring(0, 240) : lines[i],
                            }
                        );
                        if (matches.Count >= maxResults)
                        {
                            return new JObject
                            {
                                ["query"] = query,
                                ["count"] = matches.Count,
                                ["truncated"] = true,
                                ["matches"] = matches,
                            };
                        }
                    }
                }

                return new JObject
                {
                    ["query"] = query,
                    ["count"] = matches.Count,
                    ["truncated"] = false,
                    ["matches"] = matches,
                };
            });
        }
    }
}
