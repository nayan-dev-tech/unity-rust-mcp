using System;
using System.IO;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace Patina.Editor.Commands.Pro
{
    internal static class PbrTextureHelper
    {
        public static void EnsureNormalMapImporter(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath))
                return;
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }
        }

        public static void SetLinearIfNeeded(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath))
                return;
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null && importer.sRGBTexture)
            {
                importer.sRGBTexture = false;
                importer.SaveAndReimport();
            }
        }
    }

    public sealed class CreatePbrMaterialHandler : ICommandHandler
    {
        public async Task<object> HandleAsync(JObject parameters)
        {
            string matName = parameters?["material_name"]?.Value<string>();
            if (string.IsNullOrEmpty(matName))
                throw new ArgumentException("material_name is required.");
            string folder = parameters?["save_folder"]?.Value<string>() ?? "Assets/Materials";
            string shaderOverride = parameters?["shader_name"]?.Value<string>();
            JToken baseColorTok = parameters?["base_color"];
            string albedoPath = parameters?["albedo_path"]?.Value<string>();
            string normalPath = parameters?["normal_path"]?.Value<string>();
            float normalScale = parameters?["normal_scale"]?.Value<float>() ?? 1.0f;
            float metallic = parameters?["metallic"]?.Value<float>() ?? 0.0f;
            float smoothness = parameters?["smoothness"]?.Value<float>() ?? 0.35f;
            string metallicMapPath = parameters?["metallic_map_path"]?.Value<string>();
            string occlusionPath = parameters?["occlusion_path"]?.Value<string>();
            JToken emissionColorTok = parameters?["emission_color"];
            string emissionPath = parameters?["emission_path"]?.Value<string>();
            Vector2 tiling = ProHelpers.ReadVec2(parameters?["tiling"], Vector2.one);
            string surface = (parameters?["surface"]?.Value<string>() ?? "opaque").ToLowerInvariant();
            float alphaCutoff = parameters?["alpha_cutoff"]?.Value<float>() ?? 0f;
            string assignTo = parameters?["assign_to"]?.Value<string>();

            return await MainThreadQueue.EnqueueAsync(() =>
                BuildPbrMaterial(
                    matName,
                    folder,
                    shaderOverride,
                    baseColorTok,
                    albedoPath,
                    normalPath,
                    normalScale,
                    metallic,
                    smoothness,
                    metallicMapPath,
                    occlusionPath,
                    emissionColorTok,
                    emissionPath,
                    tiling,
                    surface,
                    alphaCutoff,
                    assignTo
                )
            );
        }

        public static JObject BuildPbrMaterial(
            string matName,
            string folder,
            string shaderOverride,
            JToken baseColorTok,
            string albedoPath,
            string normalPath,
            float normalScale,
            float metallic,
            float smoothness,
            string metallicMapPath,
            string occlusionPath,
            JToken emissionColorTok,
            string emissionPath,
            Vector2 tiling,
            string surface,
            float alphaCutoff,
            string assignTo
        )
        {
            ProHelpers.EnsureFolder(folder);
            Shader shader = ProHelpers.FindBestLitShader(shaderOverride);
            if (shader == null)
                throw new InvalidOperationException("No suitable Lit shader found.");

            string assetPath = $"{folder.TrimEnd('/')}/{matName}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                mat.shader = shader;
            }

            bool isUrp = shader.name.Contains("Universal Render Pipeline");
            string colorProp = mat.HasProperty("_BaseColor") ? "_BaseColor" : "_Color";
            string mainTexProp = mat.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";

            if (baseColorTok != null && mat.HasProperty(colorProp))
                mat.SetColor(colorProp, ProHelpers.ReadColor(baseColorTok, Color.white));

            if (!string.IsNullOrEmpty(albedoPath))
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
                if (tex != null && mat.HasProperty(mainTexProp))
                {
                    mat.SetTexture(mainTexProp, tex);
                    mat.SetTextureScale(mainTexProp, tiling);
                }
            }
            if (!string.IsNullOrEmpty(normalPath))
            {
                PbrTextureHelper.EnsureNormalMapImporter(normalPath);
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
                if (tex != null && mat.HasProperty("_BumpMap"))
                {
                    mat.SetTexture("_BumpMap", tex);
                    mat.SetTextureScale("_BumpMap", tiling);
                    if (mat.HasProperty("_BumpScale"))
                        mat.SetFloat("_BumpScale", normalScale);
                    mat.EnableKeyword("_NORMALMAP");
                }
            }
            if (mat.HasProperty("_Metallic"))
                mat.SetFloat("_Metallic", Mathf.Clamp01(metallic));
            if (mat.HasProperty("_Smoothness"))
                mat.SetFloat("_Smoothness", Mathf.Clamp01(smoothness));
            if (mat.HasProperty("_Glossiness"))
                mat.SetFloat("_Glossiness", Mathf.Clamp01(smoothness));

            if (!string.IsNullOrEmpty(metallicMapPath))
            {
                PbrTextureHelper.SetLinearIfNeeded(metallicMapPath);
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(metallicMapPath);
                if (tex != null && mat.HasProperty("_MetallicGlossMap"))
                {
                    mat.SetTexture("_MetallicGlossMap", tex);
                    mat.SetTextureScale("_MetallicGlossMap", tiling);
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    mat.EnableKeyword("_METALLICGLOSSMAP");
                }
            }
            if (!string.IsNullOrEmpty(occlusionPath))
            {
                PbrTextureHelper.SetLinearIfNeeded(occlusionPath);
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(occlusionPath);
                if (tex != null && mat.HasProperty("_OcclusionMap"))
                {
                    mat.SetTexture("_OcclusionMap", tex);
                    mat.SetTextureScale("_OcclusionMap", tiling);
                }
            }
            if (emissionColorTok != null || !string.IsNullOrEmpty(emissionPath))
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                if (mat.HasProperty("_EmissionColor"))
                {
                    Color ec = ProHelpers.ReadColor(emissionColorTok, Color.white);
                    mat.SetColor("_EmissionColor", ec);
                }
                if (!string.IsNullOrEmpty(emissionPath))
                {
                    var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(emissionPath);
                    if (tex != null && mat.HasProperty("_EmissionMap"))
                        mat.SetTexture("_EmissionMap", tex);
                }
            }

            if (isUrp && surface == "transparent")
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_ZWrite", 0f);
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            if (alphaCutoff > 0f && mat.HasProperty("_Cutoff"))
            {
                mat.SetFloat("_Cutoff", Mathf.Clamp01(alphaCutoff));
                if (mat.HasProperty("_AlphaClip"))
                    mat.SetFloat("_AlphaClip", 1f);
                mat.EnableKeyword("_ALPHATEST_ON");
            }

            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();

            string assignedObject = null;
            if (!string.IsNullOrEmpty(assignTo))
            {
                var go = GameObjectFinder.Find(assignTo);
                if (go != null)
                {
                    var r = go.GetComponent<Renderer>();
                    if (r != null)
                    {
                        Undo.RecordObject(r, "Assign PBR Material");
                        r.sharedMaterial = mat;
                        assignedObject = go.name;
                    }
                }
            }

            return new JObject
            {
                ["path"] = assetPath,
                ["shader"] = shader.name,
                ["pipeline"] = ProHelpers.DetectRenderPipeline(),
                ["assignedTo"] = assignedObject,
                ["success"] = true,
            };
        }
    }

    public sealed class CreateShaderHandler : ICommandHandler
    {
        public async Task<object> HandleAsync(JObject parameters)
        {
            string relPath = ProHelpers.EnsureAssetsRelativePath(
                parameters?["path"]?.Value<string>(),
                "path"
            );
            string content = parameters?["content"]?.Value<string>();
            bool overwrite = parameters?["overwrite"]?.Value<bool>() ?? true;
            if (string.IsNullOrEmpty(content))
                throw new ArgumentException("content is required.");

            return await MainThreadQueue.EnqueueAsync(() =>
            {
                string abs = ProHelpers.ToAbsoluteProjectPath(relPath);
                string dir = Path.GetDirectoryName(abs);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                if (File.Exists(abs) && !overwrite)
                    throw new InvalidOperationException($"Shader already exists: {relPath}");

                File.WriteAllText(abs, content);
                AssetDatabase.ImportAsset(relPath, ImportAssetOptions.ForceUpdate);

                var shader = AssetDatabase.LoadAssetAtPath<Shader>(relPath);
                var msgs = new JArray();
                bool hasErrors = false;
                if (shader != null)
                {
                    var shaderMsgs = ShaderUtil.GetShaderMessages(shader);
                    foreach (var m in shaderMsgs)
                    {
                        if (m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                            hasErrors = true;
                        msgs.Add(
                            new JObject
                            {
                                ["severity"] = m.severity.ToString(),
                                ["line"] = m.line,
                                ["message"] = m.message,
                            }
                        );
                    }
                }

                return new JObject
                {
                    ["path"] = relPath,
                    ["shaderName"] = shader != null ? shader.name : null,
                    ["hasErrors"] = hasErrors,
                    ["messages"] = msgs,
                    ["success"] = !hasErrors,
                };
            });
        }
    }

    public sealed class GenerateTextureHandler : ICommandHandler
    {
        public async Task<object> HandleAsync(JObject parameters)
        {
            string name = parameters?["name"]?.Value<string>();
            if (string.IsNullOrEmpty(name))
                throw new ArgumentException("name is required.");
            string folder = parameters?["save_folder"]?.Value<string>() ?? "Assets/Textures";
            string pattern = (parameters?["pattern"]?.Value<string>() ?? "noise_fbm").ToLowerInvariant();
            int size = Mathf.Clamp(parameters?["size"]?.Value<int>() ?? 512, 64, 2048);
            float scale = parameters?["scale"]?.Value<float>() ?? 8.0f;
            int seed = parameters?["seed"]?.Value<int>() ?? 17;
            Color colA = ProHelpers.ReadColor(
                parameters?["color_a"],
                new Color(0.22f, 0.22f, 0.24f, 1f)
            );
            Color colB = ProHelpers.ReadColor(
                parameters?["color_b"],
                new Color(0.68f, 0.66f, 0.62f, 1f)
            );
            float strength = parameters?["strength"]?.Value<float>() ?? 2.5f;

            return await MainThreadQueue.EnqueueAsync(() =>
            {
                ProHelpers.EnsureFolder(folder);
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                var pixels = new Color[size * size];
                var rng = new System.Random(seed);
                float ox = (float)(rng.NextDouble() * 500.0);
                float oy = (float)(rng.NextDouble() * 500.0);

                float Fbm(float u, float v)
                {
                    float sum = 0f;
                    float amp = 1f;
                    float norm = 0f;
                    float f = scale;
                    for (int o = 0; o < 5; o++)
                    {
                        sum += Mathf.PerlinNoise(u * f + ox, v * f + oy) * amp;
                        norm += amp;
                        amp *= 0.5f;
                        f *= 2.0f;
                    }
                    return sum / norm;
                }

                for (int y = 0; y < size; y++)
                {
                    float v = (float)y / size;
                    for (int x = 0; x < size; x++)
                    {
                        float u = (float)x / size;
                        Color c;
                        switch (pattern)
                        {
                            case "checker":
                                int cx = Mathf.FloorToInt(u * scale);
                                int cy = Mathf.FloorToInt(v * scale);
                                c = ((cx + cy) & 1) == 0 ? colA : colB;
                                break;
                            case "grid_prototype":
                                float gx = (u * scale) % 1f;
                                float gy = (v * scale) % 1f;
                                bool line = gx < 0.04f || gy < 0.04f;
                                bool border = u < 0.015f || v < 0.015f || u > 0.985f || v > 0.985f;
                                c = border ? Color.white : (line ? colB : colA);
                                break;
                            case "gradient":
                                c = Color.Lerp(colA, colB, v);
                                break;
                            case "radial_glow":
                                float d = Mathf.Clamp01(Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f);
                                c = Color.Lerp(colB, colA, d * d);
                                break;
                            case "grime":
                                float n1 = Fbm(u, v);
                                float n2 = Fbm(u * 2.3f + 13.7f, v * 2.3f + 9.2f);
                                float g = Mathf.Clamp01(n1 * 0.65f + n2 * 0.35f);
                                g = Mathf.SmoothStep(0.25f, 0.85f, g);
                                c = Color.Lerp(colA, colB, g);
                                break;
                            case "normal_from_noise":
                                float hL = Fbm(u - 1f / size, v);
                                float hR = Fbm(u + 1f / size, v);
                                float hD = Fbm(u, v - 1f / size);
                                float hU = Fbm(u, v + 1f / size);
                                Vector3 n = new Vector3((hL - hR) * strength, (hD - hU) * strength, 1f).normalized;
                                c = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                                break;
                            default:
                                float fbm = Fbm(u, v);
                                c = Color.Lerp(colA, colB, fbm);
                                break;
                        }
                        pixels[y * size + x] = c;
                    }
                }
                tex.SetPixels(pixels);
                tex.Apply();
                byte[] png = tex.EncodeToPNG();
                UnityEngine.Object.DestroyImmediate(tex);

                string relPath = $"{folder.TrimEnd('/')}/{name}.png";
                File.WriteAllBytes(ProHelpers.ToAbsoluteProjectPath(relPath), png);
                AssetDatabase.ImportAsset(relPath, ImportAssetOptions.ForceUpdate);
                if (pattern == "normal_from_noise")
                    PbrTextureHelper.EnsureNormalMapImporter(relPath);

                return new JObject
                {
                    ["path"] = relPath,
                    ["pattern"] = pattern,
                    ["size"] = size,
                    ["bytes"] = png.Length,
                    ["isNormalMap"] = pattern == "normal_from_noise",
                    ["success"] = true,
                };
            });
        }
    }
}
