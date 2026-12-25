using System;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace Patina.Editor.Commands.Pro
{
    internal static class UiReflectHelper
    {
        public static Type FindUi(string fullName) => ProHelpers.FindTypeByName(fullName);

        public static void ApplyAnchorPreset(RectTransform rt, string preset, Vector2 size, Vector2 pos)
        {
            switch ((preset ?? "center").Trim().ToLowerInvariant())
            {
                case "stretch":
                    rt.anchorMin = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                    return;
                case "top_left":
                    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                    break;
                case "top_center":
                    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
                    break;
                case "top_right":
                    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
                    break;
                case "bottom_left":
                    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 0f);
                    break;
                case "bottom_center":
                    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f);
                    break;
                case "bottom_right":
                    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f);
                    break;
                default:
                    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                    break;
            }
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
        }
    }

    public sealed class CreateUiCanvasHandler : ICommandHandler
    {
        public async Task<object> HandleAsync(JObject parameters)
        {
            string name = parameters?["name"]?.Value<string>() ?? "Canvas";
            string renderModeStr = parameters?["render_mode"]?.Value<string>() ?? "ScreenSpaceOverlay";
            Vector2 refRes = ProHelpers.ReadVec2(
                parameters?["reference_resolution"],
                new Vector2(1920f, 1080f)
            );
            bool ensureEs = parameters?["ensure_event_system"]?.Value<bool>() ?? true;

            return await MainThreadQueue.EnqueueAsync(() =>
            {
                var go = new GameObject(name);
                Undo.RegisterCreatedObjectUndo(go, "Create UI Canvas");
                var canvas = go.AddComponent<Canvas>();
                if (Enum.TryParse(renderModeStr, true, out RenderMode rm))
                    canvas.renderMode = rm;
                else
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;

                var scalerType = UiReflectHelper.FindUi("UnityEngine.UI.CanvasScaler");
                if (scalerType != null)
                {
                    var scaler = go.AddComponent(scalerType);
                    var modeProp = scalerType.GetProperty("uiScaleMode");
                    if (modeProp != null && modeProp.PropertyType.IsEnum)
                        modeProp.SetValue(
                            scaler,
                            Enum.Parse(modeProp.PropertyType, "ScaleWithScreenSize")
                        );
                    ProHelpers.SetReflectedMember(scaler, "referenceResolution", refRes);
                    ProHelpers.SetReflectedMember(scaler, "matchWidthOrHeight", 0.5f);
                }

                var raycasterType = UiReflectHelper.FindUi("UnityEngine.UI.GraphicRaycaster");
                if (raycasterType != null)
                    go.AddComponent(raycasterType);

                string esName = null;
                if (ensureEs)
                {
                    var esType = UiReflectHelper.FindUi("UnityEngine.EventSystems.EventSystem");
                    if (
                        esType != null
                        && UnityEngine.Object.FindFirstObjectByType(esType) == null
                    )
                    {
                        var esGo = new GameObject("EventSystem");
                        Undo.RegisterCreatedObjectUndo(esGo, "Create EventSystem");
                        esGo.AddComponent(esType);
                        var inputSysMod = UiReflectHelper.FindUi(
                            "UnityEngine.InputSystem.UI.InputSystemUIInputModule"
                        );
                        var standaloneMod = UiReflectHelper.FindUi(
                            "UnityEngine.EventSystems.StandaloneInputModule"
                        );
                        if (inputSysMod != null)
                            esGo.AddComponent(inputSysMod);
                        else if (standaloneMod != null)
                            esGo.AddComponent(standaloneMod);
                        esName = esGo.name;
                    }
                }

                return new JObject
                {
                    ["canvas"] = go.name,
                    ["renderMode"] = canvas.renderMode.ToString(),
                    ["referenceResolution"] = new JArray(refRes.x, refRes.y),
                    ["eventSystemCreated"] = esName,
                    ["uGuiPresent"] = scalerType != null,
                    ["success"] = true,
                };
            });
        }
    }

    public sealed class AddUiElementHandler : ICommandHandler
    {
        public async Task<object> HandleAsync(JObject parameters)
        {
            string elType = (parameters?["element_type"]?.Value<string>() ?? "panel")
                .Trim()
                .ToLowerInvariant();
            string name = parameters?["name"]?.Value<string>();
            if (string.IsNullOrEmpty(name))
                throw new ArgumentException("name is required.");
            string parentName = parameters?["parent_name"]?.Value<string>();
            string textContent = parameters?["text"]?.Value<string>() ?? name;
            Vector2 size = ProHelpers.ReadVec2(
                parameters?["size"],
                elType == "panel" ? new Vector2(400f, 300f) : new Vector2(220f, 48f)
            );
            Vector2 pos = ProHelpers.ReadVec2(parameters?["anchored_position"], Vector2.zero);
            string anchor = parameters?["anchor_preset"]?.Value<string>()
                ?? (elType == "panel" ? "stretch" : "center");
            Color color = ProHelpers.ReadColor(
                parameters?["color"],
                elType == "panel"
                    ? new Color(0.08f, 0.1f, 0.14f, 0.72f)
                    : new Color(0.2f, 0.55f, 0.95f, 1f)
            );
            Color textColor = ProHelpers.ReadColor(parameters?["text_color"], Color.white);
            float fontSize = parameters?["font_size"]?.Value<float>() ?? 24f;
            string spritePath = parameters?["sprite_path"]?.Value<string>();

            return await MainThreadQueue.EnqueueAsync(() =>
            {
                GameObject parentGo = !string.IsNullOrEmpty(parentName)
                    ? GameObjectFinder.Find(parentName)
                    : null;
                if (parentGo == null)
                {
                    var canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
                    if (canvas == null)
                    {
                        var cg = new GameObject("Canvas");
                        Undo.RegisterCreatedObjectUndo(cg, "Create Canvas");
                        canvas = cg.AddComponent<Canvas>();
                        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                        var scalerT = UiReflectHelper.FindUi("UnityEngine.UI.CanvasScaler");
                        if (scalerT != null)
                            cg.AddComponent(scalerT);
                        var rayT = UiReflectHelper.FindUi("UnityEngine.UI.GraphicRaycaster");
                        if (rayT != null)
                            cg.AddComponent(rayT);
                    }
                    parentGo = canvas.gameObject;
                }

                var go = new GameObject(name, typeof(RectTransform));
                Undo.RegisterCreatedObjectUndo(go, "Add UI Element");
                go.transform.SetParent(parentGo.transform, false);
                var rt = go.GetComponent<RectTransform>();
                UiReflectHelper.ApplyAnchorPreset(rt, anchor, size, pos);

                var imageType = UiReflectHelper.FindUi("UnityEngine.UI.Image");
                var rawImageType = UiReflectHelper.FindUi("UnityEngine.UI.RawImage");
                var buttonType = UiReflectHelper.FindUi("UnityEngine.UI.Button");
                var sliderType = UiReflectHelper.FindUi("UnityEngine.UI.Slider");
                var toggleType = UiReflectHelper.FindUi("UnityEngine.UI.Toggle");
                var inputType = UiReflectHelper.FindUi("UnityEngine.UI.InputField");
                var scrollType = UiReflectHelper.FindUi("UnityEngine.UI.ScrollRect");
                var textType = UiReflectHelper.FindUi("UnityEngine.UI.Text");
                var tmpType = UiReflectHelper.FindUi("TMPro.TextMeshProUGUI");

                Sprite loadedSprite = null;
                if (!string.IsNullOrEmpty(spritePath))
                    loadedSprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);

                void AttachText(GameObject targetGo, string txt)
                {
                    if (tmpType != null)
                    {
                        var t = targetGo.AddComponent(tmpType);
                        ProHelpers.SetReflectedMember(t, "text", txt);
                        ProHelpers.SetReflectedMember(t, "fontSize", fontSize);
                        ProHelpers.SetReflectedMember(t, "color", textColor);
                        var alignProp = tmpType.GetProperty("alignment");
                        if (alignProp != null && alignProp.PropertyType.IsEnum)
                        {
                            try
                            {
                                alignProp.SetValue(t, Enum.Parse(alignProp.PropertyType, "Center"));
                            }
                            catch { }
                        }
                    }
                    else if (textType != null)
                    {
                        var t = targetGo.AddComponent(textType);
                        ProHelpers.SetReflectedMember(t, "text", txt);
                        ProHelpers.SetReflectedMember(t, "fontSize", Mathf.RoundToInt(fontSize));
                        ProHelpers.SetReflectedMember(t, "color", textColor);
                        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                        if (font != null)
                            ProHelpers.SetReflectedMember(t, "font", font);
                        var alignProp = textType.GetProperty("alignment");
                        if (alignProp != null && alignProp.PropertyType.IsEnum)
                            alignProp.SetValue(
                                t,
                                Enum.Parse(alignProp.PropertyType, "MiddleCenter")
                            );
                    }
                }

                switch (elType)
                {
                    case "panel":
                    case "image":
                        if (imageType != null)
                        {
                            var img = go.AddComponent(imageType);
                            ProHelpers.SetReflectedMember(img, "color", color);
                            if (loadedSprite != null)
                                ProHelpers.SetReflectedMember(img, "sprite", loadedSprite);
                        }
                        break;
                    case "rawimage":
                        if (rawImageType != null)
                        {
                            var raw = go.AddComponent(rawImageType);
                            ProHelpers.SetReflectedMember(raw, "color", color);
                        }
                        break;
                    case "text":
                        AttachText(go, textContent);
                        break;
                    case "button":
                        if (imageType != null)
                        {
                            var img = go.AddComponent(imageType);
                            ProHelpers.SetReflectedMember(img, "color", color);
                            if (loadedSprite != null)
                                ProHelpers.SetReflectedMember(img, "sprite", loadedSprite);
                        }
                        if (buttonType != null)
                            go.AddComponent(buttonType);
                        var lbl = new GameObject("Label", typeof(RectTransform));
                        lbl.transform.SetParent(go.transform, false);
                        UiReflectHelper.ApplyAnchorPreset(
                            lbl.GetComponent<RectTransform>(),
                            "stretch",
                            Vector2.zero,
                            Vector2.zero
                        );
                        AttachText(lbl, textContent);
                        break;
                    case "slider":
                        if (imageType != null)
                        {
                            var bg = go.AddComponent(imageType);
                            ProHelpers.SetReflectedMember(bg, "color", color);
                        }
                        if (sliderType != null)
                            go.AddComponent(sliderType);
                        break;
                    case "toggle":
                        if (toggleType != null)
                            go.AddComponent(toggleType);
                        var tl = new GameObject("Label", typeof(RectTransform));
                        tl.transform.SetParent(go.transform, false);
                        UiReflectHelper.ApplyAnchorPreset(
                            tl.GetComponent<RectTransform>(),
                            "stretch",
                            Vector2.zero,
                            Vector2.zero
                        );
                        AttachText(tl, textContent);
                        break;
                    case "inputfield":
                        if (imageType != null)
                        {
                            var bg = go.AddComponent(imageType);
                            ProHelpers.SetReflectedMember(bg, "color", color);
                        }
                        if (inputType != null)
                            go.AddComponent(inputType);
                        break;
                    case "scrollview":
                        if (imageType != null)
                        {
                            var bg = go.AddComponent(imageType);
                            ProHelpers.SetReflectedMember(bg, "color", color);
                        }
                        if (scrollType != null)
                            go.AddComponent(scrollType);
                        break;
                    default:
                        throw new ArgumentException($"Unsupported UI element_type: '{elType}'");
                }

                return new JObject
                {
                    ["name"] = go.name,
                    ["parent"] = parentGo.name,
                    ["elementType"] = elType,
                    ["anchorPreset"] = anchor,
                    ["usedTMP"] = tmpType != null,
                    ["success"] = true,
                };
            });
        }
    }

    public sealed class ConfigurePhysicsHandler : ICommandHandler
    {
        public async Task<object> HandleAsync(JObject parameters)
        {
            JToken gravityTok = parameters?["gravity"];
            int? solverIter = parameters?["default_solver_iterations"]?.Value<int>();
            JObject layerCol = parameters?["layer_collision"] as JObject;

            return await MainThreadQueue.EnqueueAsync(() =>
            {
                if (gravityTok != null)
                    Physics.gravity = ProHelpers.ReadVec3(gravityTok, Physics.gravity);
                if (solverIter.HasValue)
                    Physics.defaultSolverIterations = Mathf.Clamp(solverIter.Value, 1, 255);
                if (layerCol != null)
                {
                    string a = layerCol["layerA"]?.Value<string>();
                    string b = layerCol["layerB"]?.Value<string>();
                    bool ignore = layerCol["ignore"]?.Value<bool>() ?? false;
                    int la = LayerMask.NameToLayer(a);
                    int lb = LayerMask.NameToLayer(b);
                    if (la < 0 || lb < 0)
                        throw new ArgumentException($"Invalid layer name(s): '{a}', '{b}'.");
                    Physics.IgnoreLayerCollision(la, lb, ignore);
                }

                return new JObject
                {
                    ["gravity"] = ProHelpers.Vec3Json(Physics.gravity),
                    ["defaultSolverIterations"] = Physics.defaultSolverIterations,
                    ["success"] = true,
                };
            });
        }
    }

    public sealed class RaycastSceneHandler : ICommandHandler
    {
        public async Task<object> HandleAsync(JObject parameters)
        {
            Vector3 origin = ProHelpers.ReadVec3(parameters?["origin"], Vector3.zero);
            Vector3 direction = ProHelpers.ReadVec3(parameters?["direction"], Vector3.down).normalized;
            float maxDist = parameters?["max_distance"]?.Value<float>() ?? 1000f;
            float radius = parameters?["radius"]?.Value<float>() ?? 0f;
            bool allHits = parameters?["all_hits"]?.Value<bool>() ?? false;

            return await MainThreadQueue.EnqueueAsync(() =>
            {
                var hitsJson = new JArray();
                if (allHits)
                {
                    RaycastHit[] hits = radius > 0f
                        ? Physics.SphereCastAll(origin, radius, direction, maxDist)
                        : Physics.RaycastAll(origin, direction, maxDist);
                    Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
                    foreach (var h in hits)
                    {
                        hitsJson.Add(
                            new JObject
                            {
                                ["gameObject"] = h.collider != null ? h.collider.gameObject.name : null,
                                ["path"] = h.collider != null ? GameObjectFinder.GetScenePath(h.collider.gameObject) : null,
                                ["distance"] = h.distance,
                                ["point"] = ProHelpers.Vec3Json(h.point),
                                ["normal"] = ProHelpers.Vec3Json(h.normal),
                            }
                        );
                    }
                    return new JObject { ["hitCount"] = hitsJson.Count, ["hits"] = hitsJson };
                }

                bool didHit = radius > 0f
                    ? Physics.SphereCast(origin, radius, direction, out RaycastHit hit, maxDist)
                    : Physics.Raycast(origin, direction, out hit, maxDist);
                if (!didHit)
                    return new JObject { ["hit"] = false };

                return new JObject
                {
                    ["hit"] = true,
                    ["gameObject"] = hit.collider != null ? hit.collider.gameObject.name : null,
                    ["path"] = hit.collider != null ? GameObjectFinder.GetScenePath(hit.collider.gameObject) : null,
                    ["distance"] = hit.distance,
                    ["point"] = ProHelpers.Vec3Json(hit.point),
                    ["normal"] = ProHelpers.Vec3Json(hit.normal),
                };
            });
        }
    }

    public sealed class MeasureBoundsHandler : ICommandHandler
    {
        public async Task<object> HandleAsync(JObject parameters)
        {
            string targetName = parameters?["target_name"]?.Value<string>();
            string otherName = parameters?["other_name"]?.Value<string>();
            bool checkGround = parameters?["check_ground_gap"]?.Value<bool>() ?? true;

            if (string.IsNullOrEmpty(targetName))
                throw new ArgumentException("target_name is required.");

            return await MainThreadQueue.EnqueueAsync(() =>
            {
                var target = GameObjectFinder.Find(targetName);
                if (target == null)
                    throw new ArgumentException($"Target '{targetName}' not found.");
                bool hasBounds = ProHelpers.TryComputeBounds(target, out Bounds tb);

                var res = new JObject
                {
                    ["target"] = target.name,
                    ["hasBounds"] = hasBounds,
                    ["center"] = ProHelpers.Vec3Json(tb.center),
                    ["size"] = ProHelpers.Vec3Json(tb.size),
                    ["min"] = ProHelpers.Vec3Json(tb.min),
                    ["max"] = ProHelpers.Vec3Json(tb.max),
                };

                if (checkGround && hasBounds)
                {
                    Vector3 start = new Vector3(tb.center.x, tb.min.y + 0.05f, tb.center.z);
                    if (Physics.Raycast(start, Vector3.down, out RaycastHit hit, 500f))
                    {
                        float gap = tb.min.y - hit.point.y;
                        res["groundObject"] = hit.collider.gameObject.name;
                        res["groundY"] = hit.point.y;
                        res["groundGapMeters"] = gap;
                        res["isFloating"] = gap > 0.05f;
                        res["isSunk"] = gap < -0.05f;
                    }
                }

                if (!string.IsNullOrEmpty(otherName))
                {
                    var other = GameObjectFinder.Find(otherName);
                    if (other != null)
                    {
                        ProHelpers.TryComputeBounds(other, out Bounds ob);
                        res["other"] = other.name;
                        res["centerDistance"] = Vector3.Distance(tb.center, ob.center);
                        res["intersects"] = tb.Intersects(ob);
                    }
                }

                return res;
            });
        }
    }
}
