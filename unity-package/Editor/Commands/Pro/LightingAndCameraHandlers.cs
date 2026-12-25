using System;
using System.Reflection;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Patina.Editor.Commands.Pro
{
    public sealed class SetupLightingHandler : ICommandHandler
    {
        public async Task<object> HandleAsync(JObject parameters)
        {
            string preset = (parameters?["preset"]?.Value<string>() ?? "daylight")
                .Trim()
                .ToLowerInvariant();
            float? sunIntensityOverride = parameters?["sun_intensity"]?.Value<float>();
            JToken sunColorTok = parameters?["sun_color"];
            JToken sunRotTok = parameters?["sun_rotation"];
            bool? fogOverride = parameters?["enable_fog"]?.Value<bool>();
            float? fogDensityOverride = parameters?["fog_density"]?.Value<float>();
            bool createVolume = parameters?["create_volume"]?.Value<bool>() ?? true;
            bool createProbe = parameters?["create_reflection_probe"]?.Value<bool>() ?? true;

            return await MainThreadQueue.EnqueueAsync(() =>
            {
                Color sunColor = new Color(1f, 0.96f, 0.88f);
                float sunIntensity = 2.0f;
                Vector3 sunRot = new Vector3(48f, -35f, 0f);
                Color skyColor = new Color(0.55f, 0.68f, 0.85f);
                Color eqColor = new Color(0.35f, 0.38f, 0.42f);
                Color groundColor = new Color(0.18f, 0.16f, 0.14f);
                bool fog = true;
                Color fogColor = new Color(0.68f, 0.74f, 0.82f);
                float fogDensity = 0.004f;
                float bloom = 0.25f;
                float contrast = 8f;
                float vignette = 0.18f;
                float postExp = 0.0f;

                switch (preset)
                {
                    case "golden_hour":
                        sunColor = new Color(1f, 0.68f, 0.38f);
                        sunIntensity = 2.8f;
                        sunRot = new Vector3(14f, -65f, 0f);
                        skyColor = new Color(0.55f, 0.44f, 0.56f);
                        eqColor = new Color(0.62f, 0.42f, 0.30f);
                        groundColor = new Color(0.16f, 0.12f, 0.10f);
                        fogColor = new Color(0.76f, 0.54f, 0.38f);
                        fogDensity = 0.007f;
                        bloom = 0.45f;
                        contrast = 14f;
                        vignette = 0.24f;
                        break;
                    case "night_moon":
                        sunColor = new Color(0.58f, 0.70f, 0.95f);
                        sunIntensity = 0.55f;
                        sunRot = new Vector3(40f, 120f, 0f);
                        skyColor = new Color(0.06f, 0.09f, 0.16f);
                        eqColor = new Color(0.05f, 0.06f, 0.10f);
                        groundColor = new Color(0.02f, 0.02f, 0.04f);
                        fogColor = new Color(0.05f, 0.07f, 0.12f);
                        fogDensity = 0.015f;
                        bloom = 0.5f;
                        contrast = 16f;
                        vignette = 0.35f;
                        break;
                    case "horror_dark":
                        sunColor = new Color(0.50f, 0.58f, 0.68f);
                        sunIntensity = 0.28f;
                        sunRot = new Vector3(60f, 45f, 0f);
                        skyColor = new Color(0.04f, 0.05f, 0.06f);
                        eqColor = new Color(0.03f, 0.035f, 0.04f);
                        groundColor = new Color(0.01f, 0.01f, 0.015f);
                        fogColor = new Color(0.035f, 0.04f, 0.045f);
                        fogDensity = 0.032f;
                        bloom = 0.40f;
                        contrast = 20f;
                        vignette = 0.42f;
                        break;
                    case "sci_fi_neon":
                        sunColor = new Color(0.45f, 0.78f, 1.0f);
                        sunIntensity = 0.9f;
                        sunRot = new Vector3(32f, -140f, 0f);
                        skyColor = new Color(0.05f, 0.07f, 0.18f);
                        eqColor = new Color(0.14f, 0.06f, 0.22f);
                        groundColor = new Color(0.03f, 0.04f, 0.08f);
                        fogColor = new Color(0.06f, 0.08f, 0.16f);
                        fogDensity = 0.012f;
                        bloom = 0.85f;
                        contrast = 18f;
                        vignette = 0.30f;
                        break;
                    case "studio":
                        sunColor = new Color(1f, 0.99f, 0.97f);
                        sunIntensity = 1.6f;
                        sunRot = new Vector3(38f, 35f, 0f);
                        skyColor = new Color(0.45f, 0.48f, 0.52f);
                        eqColor = new Color(0.35f, 0.35f, 0.36f);
                        groundColor = new Color(0.20f, 0.20f, 0.22f);
                        fog = false;
                        bloom = 0.15f;
                        contrast = 6f;
                        vignette = 0.12f;
                        break;
                    case "hd4000_ultra":
                        sunColor = new Color(1f, 0.95f, 0.86f);
                        sunIntensity = 1.85f;
                        sunRot = new Vector3(45f, -35f, 0f);
                        skyColor = new Color(0.50f, 0.62f, 0.78f);
                        eqColor = new Color(0.32f, 0.35f, 0.38f);
                        groundColor = new Color(0.16f, 0.15f, 0.13f);
                        fog = true;
                        fogColor = new Color(0.62f, 0.68f, 0.76f);
                        fogDensity = 0.005f;
                        createVolume = false; // Zero post-processing overhead on low-end D3D11
                        bloom = 0f;
                        break;
                }

                if (sunIntensityOverride.HasValue)
                    sunIntensity = sunIntensityOverride.Value;
                if (sunColorTok != null)
                    sunColor = ProHelpers.ReadColor(sunColorTok, sunColor);
                if (sunRotTok != null)
                    sunRot = ProHelpers.ReadVec3(sunRotTok, sunRot);
                if (fogOverride.HasValue)
                    fog = fogOverride.Value;
                if (fogDensityOverride.HasValue)
                    fogDensity = fogDensityOverride.Value;

                Light sun = RenderSettings.sun;
                if (sun == null)
                {
                    foreach (
                        var l in UnityEngine.Object.FindObjectsByType<Light>(
                            FindObjectsInactive.Include,
                            FindObjectsSortMode.None
                        )
                    )
                    {
                        if (l.type == LightType.Directional)
                        {
                            sun = l;
                            break;
                        }
                    }
                }
                if (sun == null)
                {
                    var sunGo = new GameObject("Directional Light");
                    Undo.RegisterCreatedObjectUndo(sunGo, "Setup Lighting");
                    sun = sunGo.AddComponent<Light>();
                    sun.type = LightType.Directional;
                }
                else
                {
                    Undo.RecordObject(sun, "Setup Lighting");
                    Undo.RecordObject(sun.transform, "Setup Lighting");
                }
                sun.color = sunColor;
                sun.intensity = sunIntensity;
                sun.shadows = LightShadows.Soft;
                sun.transform.eulerAngles = sunRot;
                RenderSettings.sun = sun;

                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = skyColor;
                RenderSettings.ambientEquatorColor = eqColor;
                RenderSettings.ambientGroundColor = groundColor;
                RenderSettings.fog = fog;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = fogColor;
                RenderSettings.fogDensity = fogDensity;

                string probeCreated = null;
                if (
                    createProbe
                    && UnityEngine.Object.FindObjectsByType<ReflectionProbe>(
                        FindObjectsInactive.Exclude,
                        FindObjectsSortMode.None
                    ).Length == 0
                )
                {
                    var probeGo = new GameObject("Global Reflection Probe");
                    Undo.RegisterCreatedObjectUndo(probeGo, "Create Reflection Probe");
                    var probe = probeGo.AddComponent<ReflectionProbe>();
                    probe.mode = ReflectionProbeMode.Realtime;
                    probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
                    probe.size = new Vector3(100f, 50f, 100f);
                    probe.resolution = preset == "hd4000_ultra" ? 64 : 128;
                    probeCreated = probeGo.name;
                }

                JObject volumeResult = null;
                if (createVolume)
                {
                    volumeResult = CreateVolumeProfileHandler.CreateOrUpdate(
                        "Assets/Settings/GlobalVolumeProfile.asset",
                        "Global Volume",
                        true,
                        bloom,
                        0.9f,
                        vignette,
                        postExp,
                        contrast,
                        5f
                    );
                }

                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
                return new JObject
                {
                    ["preset"] = preset,
                    ["sun"] = sun.name,
                    ["sunIntensity"] = sunIntensity,
                    ["fogEnabled"] = fog,
                    ["fogDensity"] = fogDensity,
                    ["reflectionProbeCreated"] = probeCreated,
                    ["volume"] = volumeResult,
                    ["success"] = true,
                };
            });
        }
    }

    public sealed class CreateVolumeProfileHandler : ICommandHandler
    {
        public async Task<object> HandleAsync(JObject parameters)
        {
            string profilePath =
                parameters?["profile_path"]?.Value<string>()
                ?? "Assets/Settings/GlobalVolumeProfile.asset";
            string goName = parameters?["name"]?.Value<string>() ?? "Global Volume";
            bool aces = parameters?["tonemapping_aces"]?.Value<bool>() ?? true;
            float bloom = parameters?["bloom_intensity"]?.Value<float>() ?? 0.35f;
            float bloomThreshold = parameters?["bloom_threshold"]?.Value<float>() ?? 0.9f;
            float vignette = parameters?["vignette_intensity"]?.Value<float>() ?? 0.22f;
            float postExp = parameters?["post_exposure"]?.Value<float>() ?? 0f;
            float contrast = parameters?["contrast"]?.Value<float>() ?? 10f;
            float saturation = parameters?["saturation"]?.Value<float>() ?? 5f;

            return await MainThreadQueue.EnqueueAsync(() =>
                CreateOrUpdate(
                    profilePath,
                    goName,
                    aces,
                    bloom,
                    bloomThreshold,
                    vignette,
                    postExp,
                    contrast,
                    saturation
                )
            );
        }

        public static JObject CreateOrUpdate(
            string profilePath,
            string goName,
            bool aces,
            float bloom,
            float bloomThreshold,
            float vignette,
            float postExp,
            float contrast,
            float saturation
        )
        {
            Type volumeType = ProHelpers.FindTypeByName("UnityEngine.Rendering.Volume");
            Type profileType = ProHelpers.FindTypeByName("UnityEngine.Rendering.VolumeProfile");
            if (volumeType == null || profileType == null)
            {
                return new JObject
                {
                    ["created"] = false,
                    ["reason"] = "Unity Volume API not present (install URP/HDRP package).",
                };
            }

            string rel = ProHelpers.EnsureAssetsRelativePath(profilePath, "profile_path");
            string folder = System.IO.Path.GetDirectoryName(rel)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(folder))
                ProHelpers.EnsureFolder(folder);

            var profile = AssetDatabase.LoadAssetAtPath(rel, profileType) as ScriptableObject;
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance(profileType);
                AssetDatabase.CreateAsset(profile, rel);
            }

            var addMethod = profileType.GetMethod(
                "Add",
                new[] { typeof(Type), typeof(bool) }
            );

            void ConfigureComponent(string typeFullName, Action<object> configure)
            {
                Type compType = ProHelpers.FindTypeByName(typeFullName);
                if (compType == null || addMethod == null)
                    return;
                object comp = null;
                var componentsField = profileType.GetField("components", BindingFlags.Public | BindingFlags.Instance);
                var list = componentsField?.GetValue(profile) as System.Collections.IList;
                if (list != null)
                {
                    foreach (var item in list)
                    {
                        if (item != null && compType.IsAssignableFrom(item.GetType()))
                        {
                            comp = item;
                            break;
                        }
                    }
                }
                if (comp == null)
                {
                    comp = addMethod.Invoke(profile, new object[] { compType, true });
                    if (comp is ScriptableObject so)
                    {
                        so.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                        AssetDatabase.AddObjectToAsset(so, profile);
                    }
                }
                configure?.Invoke(comp);
                if (comp is UnityEngine.Object uo)
                    EditorUtility.SetDirty(uo);
            }

            void SetParam(object comp, string fieldName, object val)
            {
                var field = comp.GetType().GetField(fieldName, BindingFlags.Public | BindingFlags.Instance);
                var param = field?.GetValue(comp);
                if (param == null)
                    return;
                ProHelpers.SetReflectedMember(param, "overrideState", true);
                var valProp = param.GetType().GetProperty("value", BindingFlags.Public | BindingFlags.Instance);
                if (valProp != null && valProp.CanWrite)
                {
                    if (valProp.PropertyType.IsEnum && val is string s)
                        valProp.SetValue(param, Enum.Parse(valProp.PropertyType, s, true));
                    else
                        valProp.SetValue(param, Convert.ChangeType(val, valProp.PropertyType));
                }
                else
                {
                    var valField = param.GetType().GetField("value", BindingFlags.Public | BindingFlags.Instance);
                    if (valField != null)
                    {
                        if (valField.FieldType.IsEnum && val is string s)
                            valField.SetValue(param, Enum.Parse(valField.FieldType, s, true));
                        else
                            valField.SetValue(param, Convert.ChangeType(val, valField.FieldType));
                    }
                }
            }

            if (aces)
            {
                ConfigureComponent("UnityEngine.Rendering.Universal.Tonemapping", c =>
                {
                    SetParam(c, "mode", "ACES");
                });
            }
            if (bloom > 0f)
            {
                ConfigureComponent("UnityEngine.Rendering.Universal.Bloom", c =>
                {
                    SetParam(c, "intensity", bloom);
                    SetParam(c, "threshold", bloomThreshold);
                });
            }
            if (vignette > 0f)
            {
                ConfigureComponent("UnityEngine.Rendering.Universal.Vignette", c =>
                {
                    SetParam(c, "intensity", vignette);
                });
            }
            ConfigureComponent("UnityEngine.Rendering.Universal.ColorAdjustments", c =>
            {
                SetParam(c, "postExposure", postExp);
                SetParam(c, "contrast", contrast);
                SetParam(c, "saturation", saturation);
            });

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var go = GameObjectFinder.Find(goName);
            if (go == null)
            {
                go = new GameObject(goName);
                Undo.RegisterCreatedObjectUndo(go, "Create Global Volume");
            }
            var vol = go.GetComponent(volumeType) ?? go.AddComponent(volumeType);
            ProHelpers.SetReflectedMember(vol, "isGlobal", true);
            ProHelpers.SetReflectedMember(vol, "sharedProfile", profile);

            return new JObject
            {
                ["created"] = true,
                ["volumeObject"] = go.name,
                ["profilePath"] = rel,
            };
        }
    }

    public sealed class BakeLightingHandler : ICommandHandler
    {
        public async Task<object> HandleAsync(JObject parameters)
        {
            string action = (parameters?["action"]?.Value<string>() ?? "bake").Trim().ToLowerInvariant();
            return await MainThreadQueue.EnqueueAsync(() =>
            {
                switch (action)
                {
                    case "status":
                        return new JObject
                        {
                            ["isRunning"] = Lightmapping.isRunning,
                            ["buildProgress"] = Lightmapping.buildProgress,
                        };
                    case "cancel":
                        Lightmapping.Cancel();
                        return new JObject { ["cancelled"] = true };
                    default:
                        bool started = Lightmapping.BakeAsync();
                        return new JObject
                        {
                            ["started"] = started,
                            ["isRunning"] = Lightmapping.isRunning,
                        };
                }
            });
        }
    }

    public sealed class GetLightingInfoHandler : ICommandHandler
    {
        public async Task<object> HandleAsync(JObject parameters)
        {
            return await MainThreadQueue.EnqueueAsync(() =>
            {
                var lights = new JArray();
                foreach (
                    var l in UnityEngine.Object.FindObjectsByType<Light>(
                        FindObjectsInactive.Exclude,
                        FindObjectsSortMode.None
                    )
                )
                {
                    lights.Add(
                        new JObject
                        {
                            ["name"] = l.name,
                            ["type"] = l.type.ToString(),
                            ["intensity"] = l.intensity,
                            ["color"] = ProHelpers.ColorJson(l.color),
                            ["shadows"] = l.shadows.ToString(),
                            ["rotation"] = ProHelpers.Vec3Json(l.transform.eulerAngles),
                        }
                    );
                }

                return new JObject
                {
                    ["sun"] = RenderSettings.sun != null ? RenderSettings.sun.name : null,
                    ["skybox"] = RenderSettings.skybox != null ? RenderSettings.skybox.name : null,
                    ["ambientMode"] = RenderSettings.ambientMode.ToString(),
                    ["ambientSky"] = ProHelpers.ColorJson(RenderSettings.ambientSkyColor),
                    ["fog"] = RenderSettings.fog,
                    ["fogMode"] = RenderSettings.fogMode.ToString(),
                    ["fogDensity"] = RenderSettings.fogDensity,
                    ["fogColor"] = ProHelpers.ColorJson(RenderSettings.fogColor),
                    ["lightCount"] = lights.Count,
                    ["lights"] = lights,
                    ["probeCount"] = UnityEngine.Object.FindObjectsByType<ReflectionProbe>(
                        FindObjectsInactive.Exclude,
                        FindObjectsSortMode.None
                    ).Length,
                };
            });
        }
    }

    public sealed class CreateCameraHandler : ICommandHandler
    {
        public async Task<object> HandleAsync(JObject parameters)
        {
            string name = parameters?["name"]?.Value<string>() ?? "Game Camera";
            Vector3 pos = ProHelpers.ReadVec3(parameters?["position"], new Vector3(0f, 3f, -8f));
            Vector3 rot = ProHelpers.ReadVec3(parameters?["rotation"], new Vector3(15f, 0f, 0f));
            string lookAt = parameters?["look_at"]?.Value<string>();
            float fov = parameters?["fov"]?.Value<float>() ?? 60f;
            float nearClip = parameters?["near_clip"]?.Value<float>() ?? 0.1f;
            float farClip = parameters?["far_clip"]?.Value<float>() ?? 1000f;
            bool setMain = parameters?["set_main"]?.Value<bool>() ?? true;
            bool postProc = parameters?["enable_post_processing"]?.Value<bool>() ?? true;

            return await MainThreadQueue.EnqueueAsync(() =>
            {
                var go = new GameObject(name);
                Undo.RegisterCreatedObjectUndo(go, "Create Camera");
                var cam = go.AddComponent<Camera>();
                go.transform.position = pos;
                go.transform.eulerAngles = rot;
                cam.fieldOfView = fov;
                cam.nearClipPlane = nearClip;
                cam.farClipPlane = farClip;
                if (setMain)
                    go.tag = "MainCamera";
                if (!string.IsNullOrEmpty(lookAt))
                {
                    var target = GameObjectFinder.Find(lookAt);
                    if (target != null)
                        go.transform.LookAt(target.transform.position);
                }

                // Enable URP post processing if URP camera data type exists
                Type urpCamType = ProHelpers.FindTypeByName(
                    "UnityEngine.Rendering.Universal.UniversalAdditionalCameraData"
                );
                if (urpCamType != null)
                {
                    var data = go.GetComponent(urpCamType) ?? go.AddComponent(urpCamType);
                    ProHelpers.SetReflectedMember(data, "renderPostProcessing", postProc);
                }

                return new JObject
                {
                    ["name"] = go.name,
                    ["position"] = ProHelpers.Vec3Json(go.transform.position),
                    ["rotation"] = ProHelpers.Vec3Json(go.transform.eulerAngles),
                    ["fov"] = cam.fieldOfView,
                    ["tag"] = go.tag,
                    ["success"] = true,
                };
            });
        }
    }

    public sealed class FrameCameraOnTargetHandler : ICommandHandler
    {
        public async Task<object> HandleAsync(JObject parameters)
        {
            string cameraName = parameters?["camera_name"]?.Value<string>();
            string targetName = parameters?["target_name"]?.Value<string>();
            float yaw = parameters?["yaw"]?.Value<float>() ?? 35f;
            float pitch = parameters?["pitch"]?.Value<float>() ?? 22f;
            float distScale = parameters?["distance_scale"]?.Value<float>() ?? 1.4f;

            if (string.IsNullOrEmpty(targetName))
                throw new ArgumentException("target_name is required.");

            return await MainThreadQueue.EnqueueAsync(() =>
            {
                var cam = CaptureUtil.FindGameCamera(cameraName);
                if (cam == null)
                    throw new InvalidOperationException("No active Camera found.");
                var target = GameObjectFinder.Find(targetName);
                if (target == null)
                    throw new ArgumentException($"Target '{targetName}' not found.");
                ProHelpers.TryComputeBounds(target, out Bounds bounds);
                Undo.RecordObject(cam.transform, "Frame Camera");
                CaptureUtil.PositionOrbitCamera(cam, bounds, yaw, pitch, distScale);
                return new JObject
                {
                    ["camera"] = cam.name,
                    ["target"] = target.name,
                    ["position"] = ProHelpers.Vec3Json(cam.transform.position),
                    ["rotation"] = ProHelpers.Vec3Json(cam.transform.eulerAngles),
                    ["success"] = true,
                };
            });
        }
    }

    public sealed class AlignSceneViewHandler : ICommandHandler
    {
        public async Task<object> HandleAsync(JObject parameters)
        {
            string targetName = parameters?["target_name"]?.Value<string>();
            JToken pivotTok = parameters?["pivot"];
            JToken rotTok = parameters?["rotation"];
            float? size = parameters?["size"]?.Value<float>();

            return await MainThreadQueue.EnqueueAsync(() =>
            {
                var sv = SceneView.lastActiveSceneView;
                if (sv == null)
                    throw new InvalidOperationException("No active SceneView window is open.");
                if (!string.IsNullOrEmpty(targetName))
                {
                    var go = GameObjectFinder.Find(targetName);
                    if (go == null)
                        throw new ArgumentException($"Target '{targetName}' not found.");
                    Selection.activeGameObject = go;
                    sv.FrameSelected();
                }
                else
                {
                    Vector3 pivot = ProHelpers.ReadVec3(pivotTok, sv.pivot);
                    Quaternion rot = rotTok != null
                        ? Quaternion.Euler(ProHelpers.ReadVec3(rotTok, sv.rotation.eulerAngles))
                        : sv.rotation;
                    float s = size ?? sv.size;
                    sv.LookAtDirect(pivot, rot, s);
                }
                sv.Repaint();
                return new JObject
                {
                    ["pivot"] = ProHelpers.Vec3Json(sv.pivot),
                    ["rotation"] = ProHelpers.Vec3Json(sv.rotation.eulerAngles),
                    ["size"] = sv.size,
                    ["success"] = true,
                };
            });
        }
    }
}
