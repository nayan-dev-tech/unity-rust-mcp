using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace Patina.Editor.Commands.Pro
{
    public sealed class ImportBlenderAssetHandler : ICommandHandler
    {
        public async Task<object> HandleAsync(JObject parameters)
        {
            string sourcePath = parameters?["source_path"]?.Value<string>();
            if (string.IsNullOrEmpty(sourcePath) || !File.Exists(sourcePath))
                throw new FileNotFoundException($"Blender export file not found: '{sourcePath}'.");

            string stem = Path.GetFileNameWithoutExtension(sourcePath);
            string assetName = parameters?["asset_name"]?.Value<string>() ?? stem;
            string texturesDir = parameters?["textures_dir"]?.Value<string>();
            float globalScale = parameters?["global_scale"]?.Value<float>() ?? 1.0f;
            string rigType = (parameters?["rig_type"]?.Value<string>() ?? "none").ToLowerInvariant();
            bool genLightmapUvs = parameters?["generate_lightmap_uvs"]?.Value<bool>() ?? false;
            bool autoWirePbr = parameters?["auto_wire_pbr"]?.Value<bool>() ?? true;
            bool createPrefab = parameters?["create_prefab"]?.Value<bool>() ?? true;
            bool addCollider = parameters?["add_collider"]?.Value<bool>() ?? false;
            JToken spawnPosTok = parameters?["spawn_position"];

            return await MainThreadQueue.EnqueueAsync(() =>
            {
                string modelFolder = $"Assets/Models/{assetName}";
                string texFolder = $"{modelFolder}/Textures";
                ProHelpers.EnsureFolder(modelFolder);

                string ext = Path.GetExtension(sourcePath);
                string dstModelRel = $"{modelFolder}/{assetName}{ext}";
                File.Copy(sourcePath, ProHelpers.ToAbsoluteProjectPath(dstModelRel), true);

                string albedoRel = null, normalRel = null, metallicRel = null, aoRel = null, emissionRel = null;
                if (!string.IsNullOrEmpty(texturesDir) && Directory.Exists(texturesDir))
                {
                    ProHelpers.EnsureFolder(texFolder);
                    foreach (var file in Directory.GetFiles(texturesDir))
                    {
                        string fExt = Path.GetExtension(file).ToLowerInvariant();
                        if (fExt != ".png" && fExt != ".jpg" && fExt != ".jpeg" && fExt != ".tga" && fExt != ".exr")
                            continue;
                        string fn = Path.GetFileName(file);
                        string rel = $"{texFolder}/{fn}";
                        File.Copy(file, ProHelpers.ToAbsoluteProjectPath(rel), true);
                        string lower = fn.ToLowerInvariant();
                        if (albedoRel == null && (lower.Contains("albedo") || lower.Contains("basecolor") || lower.Contains("base_color") || lower.Contains("diffuse")))
                            albedoRel = rel;
                        else if (normalRel == null && (lower.Contains("normal") || lower.Contains("_nrm") || lower.Contains("_nor")))
                            normalRel = rel;
                        else if (metallicRel == null && (lower.Contains("metallic") || lower.Contains("_metal") || lower.Contains("_orm")))
                            metallicRel = rel;
                        else if (aoRel == null && (lower.Contains("_ao") || lower.Contains("occlusion")))
                            aoRel = rel;
                        else if (emissionRel == null && (lower.Contains("emiss") || lower.Contains("_emit")))
                            emissionRel = rel;
                    }
                }

                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

                var importer = AssetImporter.GetAtPath(dstModelRel) as ModelImporter;
                if (importer != null)
                {
                    importer.globalScale = globalScale;
                    importer.generateSecondaryUV = genLightmapUvs;
                    importer.animationType = rigType switch
                    {
                        "humanoid" => ModelImporterAnimationType.Human,
                        "generic" => ModelImporterAnimationType.Generic,
                        _ => ModelImporterAnimationType.None,
                    };
                    importer.SaveAndReimport();
                }

                string matPath = null;
                if (autoWirePbr && (albedoRel != null || normalRel != null || metallicRel != null || aoRel != null))
                {
                    var matRes = CreatePbrMaterialHandler.BuildPbrMaterial(
                        $"{assetName}_PBR",
                        $"{modelFolder}/Materials",
                        null,
                        null,
                        albedoRel,
                        normalRel,
                        1.0f,
                        metallicRel != null ? 1.0f : 0.0f,
                        0.45f,
                        metallicRel,
                        aoRel,
                        emissionRel != null ? new JArray(1f, 1f, 1f, 1f) : null,
                        emissionRel,
                        Vector2.one,
                        "opaque",
                        0f,
                        null
                    );
                    matPath = matRes["path"]?.Value<string>();
                }

                var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(dstModelRel);
                string prefabPath = null;
                string spawnedName = null;
                if (modelAsset != null && (createPrefab || spawnPosTok != null))
                {
                    var inst = PrefabUtility.InstantiatePrefab(modelAsset) as GameObject;
                    if (inst != null)
                    {
                        if (!string.IsNullOrEmpty(matPath))
                        {
                            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                            if (mat != null)
                            {
                                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                                    r.sharedMaterial = mat;
                            }
                        }
                        if (addCollider)
                        {
                            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
                            {
                                if (mf.GetComponent<Collider>() == null && mf.sharedMesh != null)
                                    mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                            }
                        }
                        if (createPrefab)
                        {
                            ProHelpers.EnsureFolder("Assets/Prefabs");
                            prefabPath = $"Assets/Prefabs/{assetName}.prefab";
                            PrefabUtility.SaveAsPrefabAsset(inst, prefabPath);
                        }
                        if (spawnPosTok != null)
                        {
                            inst.name = assetName;
                            inst.transform.position = ProHelpers.ReadVec3(spawnPosTok, Vector3.zero);
                            Undo.RegisterCreatedObjectUndo(inst, "Spawn Blender Asset");
                            spawnedName = inst.name;
                        }
                        else
                        {
                            UnityEngine.Object.DestroyImmediate(inst);
                        }
                    }
                }

                return new JObject
                {
                    ["modelPath"] = dstModelRel,
                    ["materialPath"] = matPath,
                    ["prefabPath"] = prefabPath,
                    ["spawnedObject"] = spawnedName,
                    ["textures"] = new JObject
                    {
                        ["albedo"] = albedoRel,
                        ["normal"] = normalRel,
                        ["metallic"] = metallicRel,
                        ["ao"] = aoRel,
                        ["emission"] = emissionRel,
                    },
                    ["success"] = modelAsset != null,
                };
            });
        }
    }

    public sealed class InspectModelAssetHandler : ICommandHandler
    {
        public async Task<object> HandleAsync(JObject parameters)
        {
            string assetPath = ProHelpers.EnsureAssetsRelativePath(
                parameters?["asset_path"]?.Value<string>(),
                "asset_path"
            );

            return await MainThreadQueue.EnqueueAsync(() =>
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (go == null)
                    throw new ArgumentException($"Model asset not found at '{assetPath}'.");

                long verts = 0, tris = 0;
                int submeshes = 0;
                var materials = new JArray();
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null)
                        continue;
                    verts += mf.sharedMesh.vertexCount;
                    tris += mf.sharedMesh.triangles.Length / 3;
                    submeshes += mf.sharedMesh.subMeshCount;
                }
                foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (smr.sharedMesh == null)
                        continue;
                    verts += smr.sharedMesh.vertexCount;
                    tris += smr.sharedMesh.triangles.Length / 3;
                    submeshes += smr.sharedMesh.subMeshCount;
                }
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    foreach (var m in r.sharedMaterials)
                    {
                        if (m != null)
                            materials.Add(m.name);
                    }
                }
                var clips = AssetDatabase
                    .LoadAllAssetsAtPath(assetPath)
                    .OfType<AnimationClip>()
                    .Where(c => !c.name.StartsWith("__preview__"))
                    .Select(c => c.name)
                    .ToArray();

                var imp = AssetImporter.GetAtPath(assetPath) as ModelImporter;
                return new JObject
                {
                    ["assetPath"] = assetPath,
                    ["vertices"] = verts,
                    ["triangles"] = tris,
                    ["submeshes"] = submeshes,
                    ["materials"] = materials,
                    ["animationClips"] = new JArray(clips),
                    ["rigType"] = imp != null ? imp.animationType.ToString() : null,
                    ["globalScale"] = imp != null ? imp.globalScale : 1f,
                };
            });
        }
    }
}
