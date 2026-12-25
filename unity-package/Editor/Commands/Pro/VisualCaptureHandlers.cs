using System;
using System.IO;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace Patina.Editor.Commands.Pro
{
    internal static class CaptureUtil
    {
        public static byte[] RenderCameraToPng(
            Camera cam,
            int width,
            int height,
            float? fovOverride = null
        )
        {
            int w = Mathf.Clamp(width, 64, 1920);
            int h = Mathf.Clamp(height, 64, 1080);

            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            float prevFov = cam.fieldOfView;

            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32)
            {
                antiAliasing = 1,
            };
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            try
            {
                if (fovOverride.HasValue)
                    cam.fieldOfView = Mathf.Clamp(fovOverride.Value, 5f, 150f);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                return tex.EncodeToPNG();
            }
            finally
            {
                cam.fieldOfView = prevFov;
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        public static string MaybeSavePng(byte[] png, string savePath)
        {
            if (string.IsNullOrWhiteSpace(savePath))
                return null;
            string abs = Path.IsPathRooted(savePath)
                ? Path.GetFullPath(savePath)
                : ProHelpers.ToAbsoluteProjectPath(savePath);
            string dir = Path.GetDirectoryName(abs);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);
            File.WriteAllBytes(abs, png);
            return abs;
        }

        public static Camera FindGameCamera(string cameraName)
        {
            if (!string.IsNullOrEmpty(cameraName))
            {
                var go = GameObjectFinder.Find(cameraName);
                if (go != null)
                {
                    var c = go.GetComponent<Camera>();
                    if (c != null)
                        return c;
                }
                throw new ArgumentException($"Camera '{cameraName}' not found.");
            }
            if (Camera.main != null)
                return Camera.main;
            var all = UnityEngine.Object.FindObjectsByType<Camera>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None
            );
            foreach (var c in all)
            {
                if (c != null && c.enabled)
                    return c;
            }
            return null;
        }

        public static void PositionOrbitCamera(
            Camera cam,
            Bounds bounds,
            float yawDeg,
            float pitchDeg,
            float distanceScale
        )
        {
            float radius = Mathf.Max(0.25f, bounds.extents.magnitude);
            float fovRad = cam.fieldOfView * Mathf.Deg2Rad;
            float dist = (radius / Mathf.Sin(fovRad * 0.5f)) * Mathf.Max(0.5f, distanceScale);
            Quaternion rot = Quaternion.Euler(pitchDeg, yawDeg, 0f);
            Vector3 pos = bounds.center + rot * new Vector3(0f, 0f, -dist);
            cam.transform.SetPositionAndRotation(pos, rot);
            cam.nearClipPlane = Mathf.Max(0.01f, dist * 0.01f);
            cam.farClipPlane = Mathf.Max(1000f, dist * 10f);
        }

        public static Camera CreateTempCamera(string name)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 50f;
            var main = Camera.main;
            if (main != null)
            {
                cam.clearFlags = main.clearFlags;
                cam.backgroundColor = main.backgroundColor;
            }
            else
            {
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.backgroundColor = new Color(0.12f, 0.14f, 0.18f, 1f);
            }
            return cam;
        }
    }

    public sealed class CaptureGameViewHandler : ICommandHandler
    {
        public async Task<object> HandleAsync(JObject parameters)
        {
            string cameraName = parameters?["camera_name"]?.Value<string>();
            int width = parameters?["width"]?.Value<int>() ?? 960;
            int height = parameters?["height"]?.Value<int>() ?? 540;
            float? fov = parameters?["fov"]?.Value<float>();
            string savePath = parameters?["save_path"]?.Value<string>();
            bool includeBase64 = parameters?["include_base64"]?.Value<bool>() ?? true;

            return await MainThreadQueue.EnqueueAsync(() =>
            {
                Camera temp = null;
                try
                {
                    Camera cam = CaptureUtil.FindGameCamera(cameraName);
                    if (cam == null)
                    {
                        temp = CaptureUtil.CreateTempCamera("__TempGameCapture");
                        CaptureUtil.PositionOrbitCamera(
                            temp,
                            ProHelpers.ComputeSceneBounds(),
                            35f,
                            22f,
                            1.2f
                        );
                        cam = temp;
                    }

                    byte[] png = CaptureUtil.RenderCameraToPng(cam, width, height, fov);
                    string saved = CaptureUtil.MaybeSavePng(png, savePath);
                    var res = new JObject
                    {
                        ["mode"] = "game",
                        ["camera"] = cam.name,
                        ["width"] = Mathf.Clamp(width, 64, 1920),
                        ["height"] = Mathf.Clamp(height, 64, 1080),
                        ["bytes"] = png.Length,
                        ["mimeType"] = "image/png",
                    };
                    if (saved != null)
                        res["savedPath"] = saved;
                    if (includeBase64)
                        res["imageBase64"] = Convert.ToBase64String(png);
                    return res;
                }
                finally
                {
                    if (temp != null)
                        UnityEngine.Object.DestroyImmediate(temp.gameObject);
                }
            });
        }
    }

    public sealed class CaptureSceneViewHandler : ICommandHandler
    {
        public async Task<object> HandleAsync(JObject parameters)
        {
            int width = parameters?["width"]?.Value<int>() ?? 960;
            int height = parameters?["height"]?.Value<int>() ?? 540;
            string savePath = parameters?["save_path"]?.Value<string>();
            bool includeBase64 = parameters?["include_base64"]?.Value<bool>() ?? true;

            return await MainThreadQueue.EnqueueAsync(() =>
            {
                var sv = SceneView.lastActiveSceneView;
                Camera temp = null;
                try
                {
                    Camera cam;
                    if (sv != null && sv.camera != null)
                    {
                        cam = sv.camera;
                    }
                    else
                    {
                        temp = CaptureUtil.CreateTempCamera("__TempSceneCapture");
                        CaptureUtil.PositionOrbitCamera(
                            temp,
                            ProHelpers.ComputeSceneBounds(),
                            35f,
                            25f,
                            1.25f
                        );
                        cam = temp;
                    }
                    byte[] png = CaptureUtil.RenderCameraToPng(cam, width, height);
                    string saved = CaptureUtil.MaybeSavePng(png, savePath);
                    var res = new JObject
                    {
                        ["mode"] = "scene",
                        ["usedSceneViewCamera"] = sv != null && sv.camera != null,
                        ["width"] = Mathf.Clamp(width, 64, 1920),
                        ["height"] = Mathf.Clamp(height, 64, 1080),
                        ["bytes"] = png.Length,
                        ["mimeType"] = "image/png",
                    };
                    if (saved != null)
                        res["savedPath"] = saved;
                    if (includeBase64)
                        res["imageBase64"] = Convert.ToBase64String(png);
                    return res;
                }
                finally
                {
                    if (temp != null)
                        UnityEngine.Object.DestroyImmediate(temp.gameObject);
                }
            });
        }
    }

    public sealed class CaptureCameraOrbitHandler : ICommandHandler
    {
        public async Task<object> HandleAsync(JObject parameters)
        {
            string targetName = parameters?["target_name"]?.Value<string>();
            int instanceId = parameters?["instance_id"]?.Value<int>() ?? 0;
            int tileSize = Mathf.Clamp(parameters?["tile_size"]?.Value<int>() ?? 480, 192, 640);
            float distScale = parameters?["distance_scale"]?.Value<float>() ?? 1.35f;
            string savePath = parameters?["save_path"]?.Value<string>();
            bool includeBase64 = parameters?["include_base64"]?.Value<bool>() ?? true;

            return await MainThreadQueue.EnqueueAsync(() =>
            {
                Bounds bounds;
                string label;
                if (!string.IsNullOrEmpty(targetName) || instanceId != 0)
                {
                    var go = GameObjectFinder.Find(targetName, instanceId);
                    if (go == null)
                        throw new ArgumentException($"Target GameObject '{targetName}' not found.");
                    ProHelpers.TryComputeBounds(go, out bounds);
                    label = go.name;
                }
                else
                {
                    bounds = ProHelpers.ComputeSceneBounds();
                    label = "SceneBounds";
                }

                // 2x2 contact sheet: Front, Right, Back, Top-3/4
                var angles = new (float yaw, float pitch, string name)[]
                {
                    (0f, 12f, "front"),
                    (90f, 12f, "right"),
                    (180f, 12f, "back"),
                    (35f, 42f, "top_3_4"),
                };

                var cam = CaptureUtil.CreateTempCamera("__TempOrbitCapture");
                var sheet = new Texture2D(tileSize * 2, tileSize * 2, TextureFormat.RGB24, false);
                var tileTex = new Texture2D(tileSize, tileSize, TextureFormat.RGB24, false);
                var rt = new RenderTexture(tileSize, tileSize, 24, RenderTextureFormat.ARGB32);
                var prevActive = RenderTexture.active;
                try
                {
                    cam.targetTexture = rt;
                    for (int i = 0; i < angles.Length; i++)
                    {
                        CaptureUtil.PositionOrbitCamera(
                            cam,
                            bounds,
                            angles[i].yaw,
                            angles[i].pitch,
                            distScale
                        );
                        cam.Render();
                        RenderTexture.active = rt;
                        tileTex.ReadPixels(new Rect(0, 0, tileSize, tileSize), 0, 0);
                        tileTex.Apply();

                        int col = i % 2;
                        int row = 1 - (i / 2); // top row first
                        sheet.SetPixels(
                            col * tileSize,
                            row * tileSize,
                            tileSize,
                            tileSize,
                            tileTex.GetPixels()
                        );
                    }
                    sheet.Apply();
                    byte[] png = sheet.EncodeToPNG();
                    string saved = CaptureUtil.MaybeSavePng(png, savePath);
                    var res = new JObject
                    {
                        ["mode"] = "orbit_2x2",
                        ["target"] = label,
                        ["tiles"] = new JArray("front(TL)", "right(TR)", "back(BL)", "top_3_4(BR)"),
                        ["boundsCenter"] = ProHelpers.Vec3Json(bounds.center),
                        ["boundsSize"] = ProHelpers.Vec3Json(bounds.size),
                        ["width"] = tileSize * 2,
                        ["height"] = tileSize * 2,
                        ["bytes"] = png.Length,
                        ["mimeType"] = "image/png",
                    };
                    if (saved != null)
                        res["savedPath"] = saved;
                    if (includeBase64)
                        res["imageBase64"] = Convert.ToBase64String(png);
                    return res;
                }
                finally
                {
                    cam.targetTexture = null;
                    RenderTexture.active = prevActive;
                    UnityEngine.Object.DestroyImmediate(rt);
                    UnityEngine.Object.DestroyImmediate(tileTex);
                    UnityEngine.Object.DestroyImmediate(sheet);
                    UnityEngine.Object.DestroyImmediate(cam.gameObject);
                }
            });
        }
    }

    public sealed class CaptureObjectCloseupHandler : ICommandHandler
    {
        public async Task<object> HandleAsync(JObject parameters)
        {
            string targetName = parameters?["target_name"]?.Value<string>();
            int instanceId = parameters?["instance_id"]?.Value<int>() ?? 0;
            float yaw = parameters?["yaw"]?.Value<float>() ?? 35f;
            float pitch = parameters?["pitch"]?.Value<float>() ?? 20f;
            float distScale = parameters?["distance_scale"]?.Value<float>() ?? 1.25f;
            int width = parameters?["width"]?.Value<int>() ?? 768;
            int height = parameters?["height"]?.Value<int>() ?? 512;
            string savePath = parameters?["save_path"]?.Value<string>();
            bool includeBase64 = parameters?["include_base64"]?.Value<bool>() ?? true;

            return await MainThreadQueue.EnqueueAsync(() =>
            {
                var go = GameObjectFinder.Find(targetName, instanceId);
                if (go == null)
                    throw new ArgumentException($"Target GameObject '{targetName}' not found.");
                ProHelpers.TryComputeBounds(go, out Bounds bounds);

                var cam = CaptureUtil.CreateTempCamera("__TempCloseupCapture");
                try
                {
                    CaptureUtil.PositionOrbitCamera(cam, bounds, yaw, pitch, distScale);
                    byte[] png = CaptureUtil.RenderCameraToPng(cam, width, height);
                    string saved = CaptureUtil.MaybeSavePng(png, savePath);
                    var res = new JObject
                    {
                        ["mode"] = "closeup",
                        ["target"] = go.name,
                        ["yaw"] = yaw,
                        ["pitch"] = pitch,
                        ["boundsCenter"] = ProHelpers.Vec3Json(bounds.center),
                        ["boundsSize"] = ProHelpers.Vec3Json(bounds.size),
                        ["width"] = Mathf.Clamp(width, 64, 1920),
                        ["height"] = Mathf.Clamp(height, 64, 1080),
                        ["bytes"] = png.Length,
                        ["mimeType"] = "image/png",
                    };
                    if (saved != null)
                        res["savedPath"] = saved;
                    if (includeBase64)
                        res["imageBase64"] = Convert.ToBase64String(png);
                    return res;
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(cam.gameObject);
                }
            });
        }
    }
}
