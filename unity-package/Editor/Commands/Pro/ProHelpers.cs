using System;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Patina.Editor.Commands.Pro
{
    internal static class ProHelpers
    {
        public static string ProjectRoot =>
            Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        public static string ToAbsoluteProjectPath(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath))
                throw new ArgumentException("Asset path is required.");
            if (Path.IsPathRooted(assetPath))
                return Path.GetFullPath(assetPath);
            string normalized = assetPath.Replace('\\', '/').TrimStart('/');
            return Path.GetFullPath(Path.Combine(ProjectRoot, normalized));
        }

        public static string EnsureAssetsRelativePath(string path, string fieldName = "path")
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException($"{fieldName} is required.");
            string norm = path.Replace('\\', '/').Trim();
            if (norm.StartsWith("/"))
                norm = norm.Substring(1);
            if (!norm.StartsWith("Assets/", StringComparison.Ordinal) && norm != "Assets")
                throw new ArgumentException($"{fieldName} must be inside Assets/: got '{path}'");
            string full = ToAbsoluteProjectPath(norm);
            string assetsRoot = Path.GetFullPath(Application.dataPath);
            if (!full.StartsWith(assetsRoot, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException($"{fieldName} escapes the Assets directory.");
            return norm;
        }

        public static void EnsureFolder(string assetFolder)
        {
            string norm = EnsureAssetsRelativePath(assetFolder, "folder").TrimEnd('/');
            if (AssetDatabase.IsValidFolder(norm))
                return;
            string[] parts = norm.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }

        public static Vector2 ReadVec2(JToken token, Vector2 fallback)
        {
            if (token is JArray arr && arr.Count >= 2)
                return new Vector2(arr[0].Value<float>(), arr[1].Value<float>());
            if (token is JObject obj)
                return new Vector2(
                    obj["x"]?.Value<float>() ?? fallback.x,
                    obj["y"]?.Value<float>() ?? fallback.y
                );
            return fallback;
        }

        public static Vector3 ReadVec3(JToken token, Vector3 fallback)
        {
            if (token is JArray arr && arr.Count >= 3)
                return new Vector3(
                    arr[0].Value<float>(),
                    arr[1].Value<float>(),
                    arr[2].Value<float>()
                );
            if (token is JObject obj)
                return new Vector3(
                    obj["x"]?.Value<float>() ?? fallback.x,
                    obj["y"]?.Value<float>() ?? fallback.y,
                    obj["z"]?.Value<float>() ?? fallback.z
                );
            return fallback;
        }

        public static Color ReadColor(JToken token, Color fallback)
        {
            if (token is JArray arr && arr.Count >= 3)
            {
                float a = arr.Count >= 4 ? arr[3].Value<float>() : 1f;
                return new Color(
                    arr[0].Value<float>(),
                    arr[1].Value<float>(),
                    arr[2].Value<float>(),
                    a
                );
            }
            if (token is JObject obj)
            {
                return new Color(
                    obj["r"]?.Value<float>() ?? fallback.r,
                    obj["g"]?.Value<float>() ?? fallback.g,
                    obj["b"]?.Value<float>() ?? fallback.b,
                    obj["a"]?.Value<float>() ?? fallback.a
                );
            }
            return fallback;
        }

        public static JArray Vec3Json(Vector3 v) => new JArray(v.x, v.y, v.z);

        public static JArray ColorJson(Color c) => new JArray(c.r, c.g, c.b, c.a);

        public static bool TryComputeBounds(GameObject go, out Bounds bounds)
        {
            bounds = new Bounds(go != null ? go.transform.position : Vector3.zero, Vector3.one);
            if (go == null)
                return false;

            var renderers = go.GetComponentsInChildren<Renderer>(true);
            bool found = false;
            foreach (var r in renderers)
            {
                if (!found)
                {
                    bounds = r.bounds;
                    found = true;
                }
                else
                {
                    bounds.Encapsulate(r.bounds);
                }
            }
            if (found)
                return true;

            var colliders = go.GetComponentsInChildren<Collider>(true);
            foreach (var c in colliders)
            {
                if (!found)
                {
                    bounds = c.bounds;
                    found = true;
                }
                else
                {
                    bounds.Encapsulate(c.bounds);
                }
            }
            return found;
        }

        public static Bounds ComputeSceneBounds()
        {
            var renderers = UnityEngine.Object.FindObjectsByType<Renderer>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None
            );
            bool found = false;
            Bounds bounds = new Bounds(Vector3.zero, Vector3.one * 10f);
            foreach (var r in renderers)
            {
                if (r == null || !r.enabled)
                    continue;
                if (!found)
                {
                    bounds = r.bounds;
                    found = true;
                }
                else
                {
                    bounds.Encapsulate(r.bounds);
                }
            }
            return bounds;
        }

        public static string DetectRenderPipeline()
        {
            var asset = GraphicsSettings.currentRenderPipeline;
            if (asset == null)
                return "BuiltIn";
            string typeName = asset.GetType().FullName ?? asset.GetType().Name;
            if (typeName.Contains("Universal"))
                return "URP";
            if (typeName.Contains("HD"))
                return "HDRP";
            return typeName;
        }

        public static Shader FindBestLitShader(string overrideName = null)
        {
            if (!string.IsNullOrEmpty(overrideName))
            {
                var s = Shader.Find(overrideName);
                if (s != null)
                    return s;
            }
            string pipeline = DetectRenderPipeline();
            if (pipeline == "URP")
            {
                var urp = Shader.Find("Universal Render Pipeline/Lit");
                if (urp != null)
                    return urp;
            }
            else if (pipeline == "HDRP")
            {
                var hdrp = Shader.Find("HDRP/Lit");
                if (hdrp != null)
                    return hdrp;
            }
            return Shader.Find("Standard")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Unlit/Color");
        }

        public static Type FindTypeByName(string fullName)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    var t = asm.GetType(fullName, false);
                    if (t != null)
                        return t;
                }
                catch
                {
                    // Ignore dynamic or reflection-only assemblies
                }
            }
            return null;
        }

        public static void SetReflectedMember(object target, string name, object value)
        {
            if (target == null)
                return;
            var flags =
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
            var type = target.GetType();
            var prop = type.GetProperty(name, flags);
            if (prop != null && prop.CanWrite)
            {
                object converted = Convert.ChangeType(value, prop.PropertyType);
                prop.SetValue(target, converted);
                return;
            }
            var field = type.GetField(name, flags);
            if (field != null)
            {
                object converted = Convert.ChangeType(value, field.FieldType);
                field.SetValue(target, converted);
            }
        }
    }
}
