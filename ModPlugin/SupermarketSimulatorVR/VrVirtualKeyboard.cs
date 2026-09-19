using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace SupermarketSimulatorVR;

/// <summary>
/// A VR-only keyboard for the computer's native TMP input fields. The panel is
/// ray-tested directly so pressing its keys never changes EventSystem focus or
/// clicks through to the computer screen behind it.
/// </summary>
public sealed class VrVirtualKeyboard : MonoBehaviour
{
    private sealed class Key
    {
        internal string Normal;
        internal string Shifted;
        internal string Action;
        internal Rect Bounds;
        internal Image Background;
        internal TMP_Text Label;
    }

    private const int SourceLayer = 27;
    private const int PanelLayer = 30;
    private const float CanvasWidth = 1600f;
    private const float CanvasHeight = 700f;
    private const int CaptureWidth = 2048;
    private const int CaptureHeight = 896;
    private static readonly Color Navy =
        new(0.025f, 0.10f, 0.19f, 0.98f);
    private static readonly Color KeyBlue =
        new(0.045f, 0.25f, 0.43f, 1f);
    private static readonly Color HoverBlue =
        new(0.10f, 0.58f, 0.94f, 1f);
    private static readonly Color White =
        new(0.97f, 0.99f, 1f, 1f);

    private readonly List<Key> _keys = new();
    private GameObject _root;
    private Camera _captureCamera;
    private RenderTexture _captureTexture;
    private GameObject _panelObject;
    private Mesh _panelMesh;
    private Material _panelMaterial;
    private GameObject _cursorObject;
    private Material _cursorMaterial;
    private TMP_InputField _target;
    private Key _hoveredKey;
    private bool _uppercase;
    private bool _triggerPressed;
    private bool _captureDirty;
    private bool _openLogged;
    private bool _dragging;
    private Plane _dragPlane;
    private Vector3 _dragOffset;
    private bool _firstKeyLogged;

    internal static VrVirtualKeyboard Active { get; private set; }
    internal bool IsOpen => _panelObject != null && _panelObject.activeSelf;

    public void Awake()
    {
        Active = this;
        DontDestroyOnLoad(gameObject);
        BuildVisuals();
        SetVisible(false, Vector3.zero, Quaternion.identity);
    }

    internal bool ProcessInput(
        bool computerOpen,
        Ray aimRay,
        bool aimValid,
        float trigger,
        Vector3 headPosition,
        Quaternion headRotation,
        out Vector3 hitPosition,
        out Vector3 hitNormal,
        out float hitDistance)
    {
        hitPosition = default;
        hitNormal = default;
        hitDistance = 0f;

        UpdateTarget(computerOpen, headPosition, headRotation);
        bool triggerNow = trigger >= 0.75f;
        bool triggerRising = triggerNow && !_triggerPressed;
        if (trigger <= 0.25f)
        {
            _triggerPressed = false;
            _dragging = false;
        }
        else if (triggerNow)
        {
            _triggerPressed = true;
        }

        if (!IsOpen || !aimValid)
        {
            SetHoveredKey(null);
            SetCursorVisible(false);
            CaptureIfDirty();
            return false;
        }

        if (_dragging)
        {
            if (_dragPlane.Raycast(aimRay, out float dragDistance))
            {
                Vector3 dragHit = aimRay.GetPoint(dragDistance);
                _panelObject.transform.position = dragHit + _dragOffset;
                UpdateCursor(dragHit);
                hitPosition = dragHit;
                hitNormal = -_panelObject.transform.forward;
                hitDistance = dragDistance;
                return true;
            }
            SetCursorVisible(false);
            return false;
        }

        var plane = new Plane(-_panelObject.transform.forward,
            _panelObject.transform.position);
        if (!plane.Raycast(aimRay, out float distance) ||
            distance < 0.02f || distance > 4f)
        {
            SetHoveredKey(null);
            SetCursorVisible(false);
            CaptureIfDirty();
            return false;
        }

        Vector3 worldHit = aimRay.GetPoint(distance);
        Vector3 localHit = _panelObject.transform.InverseTransformPoint(worldHit);
        Vector2 normalized = new(localHit.x + 0.5f, localHit.y + 0.5f);
        if (normalized.x < 0f || normalized.x > 1f ||
            normalized.y < 0f || normalized.y > 1f)
        {
            SetHoveredKey(null);
            SetCursorVisible(false);
            CaptureIfDirty();
            return false;
        }
        UpdateCursor(worldHit);

        bool titleBarHit = normalized.y >= 0.90f;
        if (triggerRising && titleBarHit)
        {
            _dragPlane = new Plane(
                -_panelObject.transform.forward,
                _panelObject.transform.position);
            _dragOffset = _panelObject.transform.position - worldHit;
            _dragging = true;
            Plugin.Logger.LogInfo(
                "[VRKeyboard] drag started from title bar.");
        }

        Key hitKey = null;
        if (!titleBarHit)
        {
            foreach (Key key in _keys)
            {
                if (key.Bounds.Contains(normalized))
                {
                    hitKey = key;
                    break;
                }
            }
        }
        SetHoveredKey(hitKey);
        if (triggerRising && hitKey != null)
        {
            ActivateKey(hitKey);
        }
        CaptureIfDirty();

        hitPosition = worldHit;
        hitNormal = -_panelObject.transform.forward;
        hitDistance = distance;
        return true;
    }

    private void UpdateTarget(
        bool computerOpen,
        Vector3 headPosition,
        Quaternion headRotation)
    {
        TMP_InputField selectedInput = null;
        if (computerOpen && EventSystem.current != null)
        {
            GameObject selected = EventSystem.current.currentSelectedGameObject;
            selectedInput = selected == null
                ? null
                : selected.GetComponent<TMP_InputField>() ??
                    selected.GetComponentInParent<TMP_InputField>(true);
            if (selectedInput != null &&
                GetTransformPath(selectedInput.transform).IndexOf(
                    "/Computer &&/Screen/",
                    StringComparison.OrdinalIgnoreCase) < 0)
            {
                selectedInput = null;
            }
            if (selectedInput != null &&
                (!selectedInput.interactable || selectedInput.readOnly ||
                 !selectedInput.gameObject.activeInHierarchy))
            {
                selectedInput = null;
            }
        }

        if (selectedInput == null)
        {
            _target = null;
            SetVisible(false, headPosition, headRotation);
            return;
        }
        if (_target == selectedInput && IsOpen)
        {
            return;
        }

        _target = selectedInput;
        _target.ActivateInputField();
        _uppercase = false;
        RefreshKeyLabels();
        SetVisible(true, headPosition, headRotation);
        Plugin.Logger.LogInfo(
            $"[VRKeyboard] opened for '{GetTransformPath(_target.transform)}'.");
        _openLogged = true;
    }

    private void SetVisible(
        bool visible,
        Vector3 headPosition,
        Quaternion headRotation)
    {
        if (_root == null || _panelObject == null)
        {
            return;
        }
        if (visible && !_panelObject.activeSelf)
        {
            Vector3 forward = headRotation * Vector3.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.001f)
            {
                forward = Vector3.forward;
            }
            Quaternion levelRotation = Quaternion.LookRotation(
                forward.normalized, Vector3.up);
            _panelObject.transform.SetPositionAndRotation(
                headPosition + levelRotation *
                    new Vector3(0f, -0.55f, 1.35f),
                levelRotation);
            _captureDirty = true;
        }
        else if (!visible && _panelObject.activeSelf && _openLogged)
        {
            Plugin.Logger.LogInfo("[VRKeyboard] closed.");
            _openLogged = false;
        }
        _root.SetActive(visible);
        _panelObject.SetActive(visible);
        if (!visible)
        {
            _dragging = false;
            SetCursorVisible(false);
            SetHoveredKey(null);
        }
    }

    private void ActivateKey(Key key)
    {
        if (_target == null)
        {
            return;
        }
        try
        {
            int previousLength = (_target.text ?? string.Empty).Length;
            switch (key.Action)
            {
                case "shift":
                    _uppercase = !_uppercase;
                    RefreshKeyLabels();
                    break;
                case "backspace":
                    Backspace();
                    break;
                case "space":
                    InsertCharacter(' ');
                    break;
                case "clear":
                    SetTargetText(string.Empty, 0);
                    break;
                case "enter":
                    _target.onSubmit?.Invoke(_target.text ?? string.Empty);
                    _target.DeactivateInputField();
                    if (EventSystem.current != null)
                    {
                        EventSystem.current.SetSelectedGameObject(null);
                    }
                    _target = null;
                    SetVisible(false, Vector3.zero, Quaternion.identity);
                    break;
                case "close":
                    _target.DeactivateInputField();
                    if (EventSystem.current != null)
                    {
                        EventSystem.current.SetSelectedGameObject(null);
                    }
                    _target = null;
                    SetVisible(false, Vector3.zero, Quaternion.identity);
                    break;
                default:
                    string value = _uppercase && !string.IsNullOrEmpty(key.Shifted)
                        ? key.Shifted
                        : key.Normal;
                    if (!string.IsNullOrEmpty(value))
                    {
                        InsertCharacter(value[0]);
                    }
                    break;
            }
            if (!_firstKeyLogged && _target != null)
            {
                _firstKeyLogged = true;
                Plugin.Logger.LogInfo(
                    $"[VRKeyboard] first key='{key.Label?.text}'; " +
                    $"textLength={previousLength}->{(_target.text ?? string.Empty).Length}.");
            }
            _captureDirty = true;
        }
        catch (Exception exception)
        {
            Plugin.Logger.LogError(
                $"[VRKeyboard] key '{key.Label?.text}' failed: {exception}");
        }
    }

    private void InsertCharacter(char character)
    {
        _target.Append(character);
        RefreshTargetLabel();
    }

    private void Backspace()
    {
        _target.Backspace();
        RefreshTargetLabel();
    }

    private void RefreshTargetLabel()
    {
        _target.ForceLabelUpdate();
        if (_target.textComponent != null)
        {
            _target.textComponent.SetVerticesDirty();
            _target.textComponent.SetLayoutDirty();
        }
        Canvas.ForceUpdateCanvases();
    }

    private void SetTargetText(string value, int caret)
    {
        _target.text = value;
        int clampedCaret = Mathf.Clamp(caret, 0, value.Length);
        _target.caretPosition = clampedCaret;
        _target.selectionAnchorPosition = clampedCaret;
        _target.selectionFocusPosition = clampedCaret;
        _target.ForceLabelUpdate();
    }

    private void SetHoveredKey(Key key)
    {
        if (_hoveredKey == key)
        {
            return;
        }
        if (_hoveredKey?.Background != null)
        {
            _hoveredKey.Background.color = KeyBlue;
        }
        _hoveredKey = key;
        if (_hoveredKey?.Background != null)
        {
            _hoveredKey.Background.color = HoverBlue;
        }
        _captureDirty = true;
    }

    private void RefreshKeyLabels()
    {
        foreach (Key key in _keys)
        {
            if (key.Label == null)
            {
                continue;
            }
            if (key.Action == "shift")
            {
                key.Label.text = _uppercase ? "SHIFT ON" : "SHIFT";
            }
            else if (string.IsNullOrEmpty(key.Action))
            {
                key.Label.text = _uppercase && !string.IsNullOrEmpty(key.Shifted)
                    ? key.Shifted
                    : key.Normal;
            }
        }
        _captureDirty = true;
    }

    private void BuildVisuals()
    {
        _root = new GameObject("SSVR Virtual Keyboard Source");
        DontDestroyOnLoad(_root);
        SetLayerRecursively(_root, SourceLayer);
        Canvas canvas = _root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.overrideSorting = true;
        canvas.sortingOrder = short.MaxValue;
        CanvasScaler scaler = _root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(CanvasWidth, CanvasHeight);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        RectTransform canvasRect = canvas.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(CanvasWidth, CanvasHeight);
        CreateCaptureResources(canvas);

        Image background = CreateImage("Background", canvasRect, Navy);
        Stretch(background.rectTransform, 0f, 0f, 0f, 0f);
        Outline outline = background.gameObject.AddComponent<Outline>();
        outline.effectColor = HoverBlue;
        outline.effectDistance = new Vector2(5f, -5f);
        TMP_Text title = CreateText(
            "Title", canvasRect,
            "VR KEYBOARD  •  HOLD TRIGGER HERE TO MOVE", 34f, White);
        SetRect(title.rectTransform, 45f, 635f, 1510f, 48f);
        title.alignment = TextAlignmentOptions.Center;
        title.fontStyle = FontStyles.Bold;

        AddRow(515f, 92f, new[]
        {
            Pair("1", "!"), Pair("2", "@"), Pair("3", "#"),
            Pair("4", "$"), Pair("5", "%"), Pair("6", "^"),
            Pair("7", "&"), Pair("8", "*"), Pair("9", "("),
            Pair("0", ")"), Pair("-", "_"), Pair(".", ">")
        });
        AddRow(405f, 92f, Letters("QWERTYUIOP"));
        AddRow(295f, 92f, Letters("ASDFGHJKL"), 95f, 95f);
        AddRow(185f, 92f, new[]
        {
            ActionKey("SHIFT", "shift", 1.6f),
            Pair("z", "Z"), Pair("x", "X"), Pair("c", "C"),
            Pair("v", "V"), Pair("b", "B"), Pair("n", "N"),
            Pair("m", "M"), ActionKey("BACK", "backspace", 1.6f)
        });
        AddRow(55f, 100f, new[]
        {
            ActionKey("CLOSE", "close", 1.5f),
            ActionKey("SPACE", "space", 5f),
            ActionKey("CLEAR", "clear", 1.5f),
            ActionKey("ENTER", "enter", 2f)
        });
    }

    private static Key Pair(string normal, string shifted, float weight = 1f)
    {
        return new Key { Normal = normal, Shifted = shifted,
            Bounds = new Rect(0f, 0f, weight, 0f) };
    }

    private static Key ActionKey(string label, string action, float weight)
    {
        return new Key { Normal = label, Shifted = label, Action = action,
            Bounds = new Rect(0f, 0f, weight, 0f) };
    }

    private static Key[] Letters(string letters)
    {
        var keys = new Key[letters.Length];
        for (int index = 0; index < letters.Length; ++index)
        {
            string upper = letters[index].ToString();
            keys[index] = Pair(upper.ToLowerInvariant(), upper);
        }
        return keys;
    }

    private void AddRow(
        float y, float height, Key[] keys,
        float left = 45f, float right = 45f)
    {
        const float gap = 12f;
        float totalWeight = 0f;
        foreach (Key key in keys)
        {
            totalWeight += key.Bounds.width;
        }
        float unit = (CanvasWidth - left - right - gap * (keys.Length - 1)) /
            totalWeight;
        float x = left;
        foreach (Key key in keys)
        {
            float width = unit * key.Bounds.width;
            key.Bounds = new Rect(
                x / CanvasWidth,
                y / CanvasHeight,
                width / CanvasWidth,
                height / CanvasHeight);
            key.Background = CreateImage(
                $"Key {key.Normal}", _root.transform, KeyBlue);
            SetRect(key.Background.rectTransform, x, y, width, height);
            key.Label = CreateText(
                "Label", key.Background.rectTransform,
                key.Normal, 31f, White);
            Stretch(key.Label.rectTransform, 4f, 4f, 4f, 4f);
            key.Label.alignment = TextAlignmentOptions.Center;
            key.Label.fontStyle = FontStyles.Bold;
            _keys.Add(key);
            x += width + gap;
        }
    }

    private void CreateCaptureResources(Canvas canvas)
    {
        _captureTexture = new RenderTexture(
            CaptureWidth, CaptureHeight, 24,
            RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
        {
            name = "SSVR Virtual Keyboard Capture",
            antiAliasing = 1,
            useMipMap = false,
            autoGenerateMips = false
        };
        if (!_captureTexture.Create())
        {
            throw new InvalidOperationException(
                "Unity failed to create the VR keyboard texture.");
        }

        GameObject cameraObject = new("SSVR Virtual Keyboard Camera");
        DontDestroyOnLoad(cameraObject);
        _captureCamera = cameraObject.AddComponent<Camera>();
        UniversalAdditionalCameraData cameraData =
            cameraObject.AddComponent<UniversalAdditionalCameraData>();
        cameraData.renderPostProcessing = false;
        _captureCamera.enabled = false;
        _captureCamera.orthographic = true;
        _captureCamera.orthographicSize = 5f;
        _captureCamera.nearClipPlane = 0.01f;
        _captureCamera.farClipPlane = 100f;
        _captureCamera.aspect = (float)CaptureWidth / CaptureHeight;
        _captureCamera.clearFlags = CameraClearFlags.SolidColor;
        _captureCamera.backgroundColor = Color.clear;
        _captureCamera.cullingMask = 1 << SourceLayer;
        _captureCamera.allowHDR = false;
        _captureCamera.allowMSAA = false;
        _captureCamera.useOcclusionCulling = false;
        canvas.worldCamera = _captureCamera;
        canvas.planeDistance = 1f;

        _panelObject = new GameObject("SSVR Virtual Keyboard Panel");
        DontDestroyOnLoad(_panelObject);
        _panelObject.layer = PanelLayer;
        MeshFilter filter = _panelObject.AddComponent<MeshFilter>();
        MeshRenderer renderer = _panelObject.AddComponent<MeshRenderer>();
        _panelMesh = new Mesh
        {
            name = "SSVR Virtual Keyboard Quad",
            vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(0.5f, -0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f)
            },
            uv = new[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 1f), new Vector2(1f, 1f)
            },
            triangles = new[] { 0, 2, 1, 2, 3, 1 }
        };
        _panelMesh.RecalculateBounds();
        filter.sharedMesh = _panelMesh;
        Shader shader = Shader.Find("UI/Default");
        _panelMaterial = new Material(shader)
        {
            name = "SSVR Virtual Keyboard Material",
            mainTexture = _captureTexture,
            renderQueue = 5000
        };
        if (_panelMaterial.HasProperty("_Cull"))
        {
            _panelMaterial.SetInt("_Cull", 0);
        }
        if (_panelMaterial.HasProperty("_ZWrite"))
        {
            _panelMaterial.SetInt("_ZWrite", 0);
        }
        if (_panelMaterial.HasProperty("_ZTest"))
        {
            _panelMaterial.SetInt("_ZTest", (int)CompareFunction.Always);
        }
        renderer.sharedMaterial = _panelMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.sortingOrder = short.MaxValue - 10;
        _panelObject.transform.localScale = new Vector3(0.90f, 0.394f, 1f);

        _cursorObject = new GameObject("SSVR Virtual Keyboard Cursor");
        DontDestroyOnLoad(_cursorObject);
        _cursorObject.layer = PanelLayer;
        MeshFilter cursorFilter = _cursorObject.AddComponent<MeshFilter>();
        cursorFilter.sharedMesh = _panelMesh;
        MeshRenderer cursorRenderer =
            _cursorObject.AddComponent<MeshRenderer>();
        _cursorMaterial = new Material(shader)
        {
            name = "SSVR Virtual Keyboard Cursor Material",
            renderQueue = 5000
        };
        if (_cursorMaterial.HasProperty("_Color"))
        {
            _cursorMaterial.SetColor("_Color", Color.white);
        }
        if (_cursorMaterial.HasProperty("_Cull"))
        {
            _cursorMaterial.SetInt("_Cull", 0);
        }
        if (_cursorMaterial.HasProperty("_ZWrite"))
        {
            _cursorMaterial.SetInt("_ZWrite", 0);
        }
        if (_cursorMaterial.HasProperty("_ZTest"))
        {
            _cursorMaterial.SetInt("_ZTest", (int)CompareFunction.Always);
        }
        cursorRenderer.sharedMaterial = _cursorMaterial;
        cursorRenderer.shadowCastingMode = ShadowCastingMode.Off;
        cursorRenderer.receiveShadows = false;
        cursorRenderer.sortingOrder = short.MaxValue;
        _cursorObject.transform.localScale = new Vector3(0.014f, 0.014f, 1f);
        _cursorObject.SetActive(false);
    }

    private void UpdateCursor(Vector3 worldPosition)
    {
        if (_cursorObject == null || _panelObject == null)
        {
            return;
        }
        Vector3 towardViewer = -_panelObject.transform.forward;
        _cursorObject.transform.SetPositionAndRotation(
            worldPosition + towardViewer * 0.006f,
            _panelObject.transform.rotation);
        _cursorObject.SetActive(true);
    }

    private void SetCursorVisible(bool visible)
    {
        if (_cursorObject != null)
        {
            _cursorObject.SetActive(visible && IsOpen);
        }
    }

    private void CaptureIfDirty()
    {
        if (!_captureDirty || !IsOpen || _captureCamera == null)
        {
            return;
        }
        RenderTexture previous = RenderTexture.active;
        try
        {
            _captureCamera.targetTexture = _captureTexture;
            Canvas.ForceUpdateCanvases();
            _captureCamera.Render();
            _captureDirty = false;
        }
        finally
        {
            _captureCamera.targetTexture = null;
            RenderTexture.active = previous;
        }
    }

    private static Image CreateImage(
        string name, Transform parent, Color color)
    {
        GameObject gameObject = new(name);
        gameObject.transform.SetParent(parent, false);
        gameObject.layer = SourceLayer;
        Image image = gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static TMP_Text CreateText(
        string name, Transform parent, string text,
        float size, Color color)
    {
        GameObject gameObject = new(name);
        gameObject.transform.SetParent(parent, false);
        gameObject.layer = SourceLayer;
        TextMeshProUGUI label = gameObject.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = size;
        label.color = color;
        label.enableWordWrapping = false;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.raycastTarget = false;
        return label;
    }

    private static void SetRect(
        RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.zero;
        rect.pivot = Vector2.zero;
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static void Stretch(
        RectTransform rect, float left, float right, float bottom, float top)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }

    private static void SetLayerRecursively(GameObject root, int layer)
    {
        root.layer = layer;
        for (int index = 0; index < root.transform.childCount; ++index)
        {
            SetLayerRecursively(root.transform.GetChild(index).gameObject, layer);
        }
    }

    private static string GetTransformPath(Transform transform)
    {
        string path = string.Empty;
        Transform current = transform;
        while (current != null)
        {
            path = "/" + current.name + path;
            current = current.parent;
        }
        return path;
    }

    public void OnDestroy()
    {
        if (Active == this)
        {
            Active = null;
        }
        if (_root != null)
        {
            Destroy(_root);
        }
        if (_captureCamera != null)
        {
            Destroy(_captureCamera.gameObject);
        }
        if (_panelMaterial != null)
        {
            Destroy(_panelMaterial);
        }
        if (_cursorMaterial != null)
        {
            Destroy(_cursorMaterial);
        }
        if (_panelMesh != null)
        {
            Destroy(_panelMesh);
        }
        if (_panelObject != null)
        {
            Destroy(_panelObject);
        }
        if (_cursorObject != null)
        {
            Destroy(_cursorObject);
        }
        if (_captureTexture != null)
        {
            _captureTexture.Release();
            Destroy(_captureTexture);
        }
    }
}
