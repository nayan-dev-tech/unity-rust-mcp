using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace Patina.Editor.Commands.Pro
{
    public sealed class CreateTerrainHandler : ICommandHandler
    {
        public async Task<object> HandleAsync(JObject parameters)
        {
            string name = parameters?["name"]?.Value<string>() ?? "Terrain";
            Vector3 size = ProHelpers.ReadVec3(parameters?["size"], new Vector3(128f, 32f, 128f));
            int res = parameters?["heightmap_resolution"]?.Value<int>() ?? 257;
            string folder = parameters?["save_folder"]?.Value<string>() ?? "Assets/Terrain";
            Vector3 pos = ProHelpers.ReadVec3(
                parameters?["position"],
                new Vector3(-size.x * 0.5f, 0f, -size.z * 0.5f)
            );

            return await MainThreadQueue.EnqueueAsync(() =>
            {
                ProHelpers.EnsureFolder(folder);
                var data = new TerrainData
                {
                    heightmapResolution = Mathf.Clamp(res, 33, 2049),
                    size = size,
                };
                string assetPath = AssetDatabase.GenerateUniqueAssetPath(
                    $"{folder.TrimEnd('/')}/{name}_Data.asset"
                );
                AssetDatabase.CreateAsset(data, assetPath);
                AssetDatabase.SaveAssets();

                var go = Terrain.CreateTerrainGameObject(data);
                go.name = name;
                go.transform.position = pos;
                Undo.RegisterCreatedObjectUndo(go, "Create Terrain");

                var t = go.GetComponent<Terrain>();
                var lit = ProHelpers.FindBestLitShader();
                if (lit != null && t != null)
                {
                    var terrainMat = new Material(
                        Shader.Find("Universal Render Pipeline/Terrain/Lit")
                            ?? Shader.Find("Nature/Terrain/Standard")
                            ?? lit
                    );
                    string matPath = AssetDatabase.GenerateUniqueAssetPath(
                        $"{folder.TrimEnd('/')}/{name}_Mat.mat"
                    );
                    AssetDatabase.CreateAsset(terrainMat, matPath);
                    t.materialTemplate = terrainMat;
                }

                return new JObject
                {
                    ["name"] = go.name,
                    ["dataPath"] = assetPath,
                    ["size"] = ProHelpers.Vec3Json(size),
                    ["heightmapResolution"] = data.heightmapResolution,
                    ["position"] = ProHelpers.Vec3Json(pos),
                    ["success"] = true,
                };
            });
        }
    }

    public sealed class SculptTerrainNoiseHandler : ICommandHandler
    {
        public async Task<object> HandleAsync(JObject parameters)
        {
            string terrainName = parameters?["terrain_name"]?.Value<string>();
            int seed = parameters?["seed"]?.Value<int>() ?? 42;
            float freq = parameters?["frequency"]?.Value<float>() ?? 3.0f;
            float amp = Mathf.Clamp01(parameters?["amplitude"]?.Value<float>() ?? 0.45f);
            int octaves = Mathf.Clamp(parameters?["octaves"]?.Value<int>() ?? 5, 1, 8);
            bool ridged = parameters?["ridged"]?.Value<bool>() ?? false;
            bool island = parameters?["island_falloff"]?.Value<bool>() ?? true;

            return await MainThreadQueue.EnqueueAsync(() =>
            {
                Terrain terrain = !string.IsNullOrEmpty(terrainName)
                    ? GameObjectFinder.Find(terrainName)?.GetComponent<Terrain>()
                    : Terrain.activeTerrain;
                if (terrain == null || terrain.terrainData == null)
                    throw new InvalidOperationException("No active Terrain found.");

                TerrainData td = terrain.terrainData;
                Undo.RegisterCompleteObjectUndo(td, "Sculpt Terrain Noise");
                int r = td.heightmapResolution;
                float[,] heights = new float[r, r];
                var rng = new System.Random(seed);
                float ox = (float)(rng.NextDouble() * 1000.0);
                float oz = (float)(rng.NextDouble() * 1000.0);

                for (int y = 0; y < r; y++)
                {
                    float ny = (float)y / (r - 1);
                    for (int x = 0; x < r; x++)
                    {
                        float nx = (float)x / (r - 1);
                        float total = 0f;
                        float norm = 0f;
                        float f = freq;
                        float a = 1f;
                        for (int o = 0; o < octaves; o++)
                        {
                            float sample = Mathf.PerlinNoise(nx * f + ox, ny * f + oz);
                            if (ridged)
                                sample = 1f - Mathf.Abs(sample * 2f - 1f);
                            total += sample * a;
                            norm += a;
                            a *= 0.5f;
                            f *= 2.02f;
                        }
                        float h = (total / Mathf.Max(0.0001f, norm)) * amp;
                        if (island)
                        {
                            float dx = nx * 2f - 1f;
                            float dy = ny * 2f - 1f;
                            float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                            float falloff = 1f - Mathf.SmoothStep(0.55f, 1.0f, d);
                            h *= falloff;
                        }
                        heights[y, x] = Mathf.Clamp01(h);
                    }
                }

                td.SetHeights(0, 0, heights);
                EditorUtility.SetDirty(td);
                return new JObject
                {
                    ["terrain"] = terrain.name,
                    ["resolution"] = r,
                    ["seed"] = seed,
                    ["octaves"] = octaves,
                    ["ridged"] = ridged,
                    ["islandFalloff"] = island,
                    ["success"] = true,
                };
            });
        }
    }

    public sealed class ScatterPrefabsHandler : ICommandHandler
    {
        public async Task<object> HandleAsync(JObject parameters)
        {
            string prefabPath = parameters?["prefab_path"]?.Value<string>();
            int count = Mathf.Clamp(parameters?["count"]?.Value<int>() ?? 40, 1, 500);
            Vector2 center = ProHelpers.ReadVec2(parameters?["center"], Vector2.zero);
            float radius = parameters?["radius"]?.Value<float>() ?? 30f;
            float minSpacing = Mathf.Max(0f, parameters?["min_spacing"]?.Value<float>() ?? 1.5f);
            float maxSlope = parameters?["max_slope_deg"]?.Value<float>() ?? 35f;
            Vector2 scaleRange = ProHelpers.ReadVec2(
                parameters?["scale_range"],
                new Vector2(0.85f, 1.25f)
            );
            bool randomYaw = parameters?["random_yaw"]?.Value<bool>() ?? true;
            string parentName = parameters?["parent_name"]?.Value<string>() ?? "ScatteredProps";
            int seed = parameters?["seed"]?.Value<int>() ?? 123;

            return await MainThreadQueue.EnqueueAsync(() =>
            {
                GameObject prefab = null;
                if (!string.IsNullOrEmpty(prefabPath))
                {
                    prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                    if (prefab == null)
                        throw new ArgumentException($"Prefab not found at '{prefabPath}'.");
                }

                var parent = GameObjectFinder.Find(parentName);
                if (parent == null)
                {
                    parent = new GameObject(parentName);
                    Undo.RegisterCreatedObjectUndo(parent, "Scatter Prefabs");
                }

                var rng = new System.Random(seed);
                var placed = new List<Vector3>();
                int attempts = 0;
                int maxAttempts = count * 12;

                while (placed.Count < count && attempts < maxAttempts)
                {
                    attempts++;
                    float ang = (float)(rng.NextDouble() * Math.PI * 2.0);
                    float dist = Mathf.Sqrt((float)rng.NextDouble()) * radius;
                    float wx = center.x + Mathf.Cos(ang) * dist;
                    float wz = center.y + Mathf.Sin(ang) * dist;

                    if (
                        !Physics.Raycast(
                            new Vector3(wx, 500f, wz),
                            Vector3.down,
                            out RaycastHit hit,
                            1000f
                        )
                    )
                    {
                        continue;
                    }

                    float slope = Vector3.Angle(hit.normal, Vector3.up);
                    if (slope > maxSlope)
                        continue;

                    bool tooClose = false;
                    for (int i = 0; i < placed.Count; i++)
                    {
                        if (Vector3.Distance(placed[i], hit.point) < minSpacing)
                        {
                            tooClose = true;
                            break;
                        }
                    }
                    if (tooClose)
                        continue;

                    GameObject inst;
                    if (prefab != null)
                        inst = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
                    else
                        inst = GameObject.CreatePrimitive(PrimitiveType.Cube);

                    if (inst == null)
                        continue;

                    Undo.RegisterCreatedObjectUndo(inst, "Scatter Prefab");
                    inst.transform.SetParent(parent.transform, true);
                    float s = Mathf.Lerp(scaleRange.x, scaleRange.y, (float)rng.NextDouble());
                    inst.transform.localScale = Vector3.one * s;
                    float yaw = randomYaw ? (float)(rng.NextDouble() * 360.0) : 0f;
                    inst.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                    inst.transform.position = hit.point;
                    placed.Add(hit.point);
                }

                return new JObject
                {
                    ["parent"] = parent.name,
                    ["requested"] = count,
                    ["placed"] = placed.Count,
                    ["attempts"] = attempts,
                    ["success"] = true,
                };
            });
        }
    }

    public sealed class BakeNavMeshHandler : ICommandHandler
    {
        public async Task<object> HandleAsync(JObject parameters)
        {
            string surfaceName = parameters?["surface_name"]?.Value<string>();
            return await MainThreadQueue.EnqueueAsync(() =>
            {
                Type surfaceType = ProHelpers.FindTypeByName("Unity.AI.Navigation.NavMeshSurface");
                if (surfaceType == null)
                {
                    return new JObject
                    {
                        ["baked"] = false,
                        ["reason"] = "Package com.unity.ai.navigation is not installed. Call manage_package with action='add', package_id='com.unity.ai.navigation' first.",
                    };
                }

                MethodInfo bakeMethod = surfaceType.GetMethod(
                    "BuildNavMesh",
                    BindingFlags.Public | BindingFlags.Instance
                );
                int count = 0;
                if (!string.IsNullOrEmpty(surfaceName))
                {
                    var go = GameObjectFinder.Find(surfaceName);
                    var comp = go?.GetComponent(surfaceType);
                    if (comp == null)
                        throw new ArgumentException($"NavMeshSurface not found on '{surfaceName}'.");
                    bakeMethod?.Invoke(comp, null);
                    count = 1;
                }
                else
                {
                    var all = UnityEngine.Object.FindObjectsByType(
                        surfaceType,
                        FindObjectsInactive.Exclude,
                        FindObjectsSortMode.None
                    );
                    foreach (var s in all)
                    {
                        bakeMethod?.Invoke(s, null);
                        count++;
                    }
                }

                return new JObject
                {
                    ["baked"] = count > 0,
                    ["surfacesBaked"] = count,
                };
            });
        }
    }
}
