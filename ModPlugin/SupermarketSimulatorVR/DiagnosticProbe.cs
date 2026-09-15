using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SupermarketSimulatorVR;

/// <summary>
/// Discovers the live scene, cameras, and likely player/input/interaction
/// components without depending on the game's private implementation types.
/// </summary>
public sealed class DiagnosticProbe : MonoBehaviour
{
    private const float InitialScanDelaySeconds = 5f;
    private const float SceneScanDelaySeconds = 3f;
    private const int MaximumCandidateLines = 300;

    private static readonly string[] CandidateTerms =
    {
        "player",
        "camera",
        "firstperson",
        "interaction",
        "interactor",
        "input",
        "movement",
        "character"
    };

    private string _lastSceneName = string.Empty;
    private float _scanAt;
    private bool _scanPending;
    private int _scanNumber;

    public void Awake()
    {
        DontDestroyOnLoad(gameObject);
        _scanAt = Time.unscaledTime + InitialScanDelaySeconds;
        _scanPending = true;
    }

    public void Update()
    {
        Scene scene = SceneManager.GetActiveScene();
        string sceneName = scene.name ?? "<unnamed>";

        if (!string.Equals(sceneName, _lastSceneName, StringComparison.Ordinal))
        {
            Plugin.Logger.LogInfo(
                $"[VRProbe] Active scene changed: '{_lastSceneName}' -> '{sceneName}' " +
                $"(buildIndex={scene.buildIndex}, loaded={scene.isLoaded}).");

            _lastSceneName = sceneName;
            _scanAt = Time.unscaledTime + SceneScanDelaySeconds;
            _scanPending = true;
        }

        if (_scanPending && Time.unscaledTime >= _scanAt)
        {
            _scanPending = false;
            RunScan(scene);
        }
    }

    private static string GetHierarchyPath(Transform transform)
    {
        if (transform == null)
        {
            return "<no transform>";
        }

        var names = new Stack<string>();
        Transform current = transform;

        while (current != null)
        {
            names.Push(current.name);
            current = current.parent;
        }

        return string.Join("/", names);
    }

    private void RunScan(Scene scene)
    {
        _scanNumber++;

        try
        {
            Plugin.Logger.LogInfo(
                $"[VRProbe] ===== Scan {_scanNumber} begin: scene='{scene.name}', " +
                $"buildIndex={scene.buildIndex} =====");

            LogCameras();
            LogMainCameraRig();
            LogCandidateComponents();

            Plugin.Logger.LogInfo($"[VRProbe] ===== Scan {_scanNumber} end =====");
        }
        catch (Exception exception)
        {
            Plugin.Logger.LogError($"[VRProbe] Scan {_scanNumber} failed: {exception}");
        }
    }

    private static void LogCameras()
    {
        Camera[] cameras = FindObjectsOfType<Camera>(true);
        Camera mainCamera = Camera.main;

        Plugin.Logger.LogInfo(
            $"[VRProbe] Cameras found={cameras.Length}; " +
            $"Camera.main='{(mainCamera == null ? "<null>" : GetHierarchyPath(mainCamera.transform))}'.");

        foreach (Camera camera in cameras.OrderBy(camera => GetHierarchyPath(camera.transform)))
        {
            Transform transform = camera.transform;
            string targetTexture = camera.targetTexture == null ? "<screen>" : camera.targetTexture.name;
            string mainMarker = camera == mainCamera ? " MAIN" : string.Empty;

            Plugin.Logger.LogInfo(
                $"[VRProbe][Camera{mainMarker}] path='{GetHierarchyPath(transform)}'; " +
                $"type='{camera.GetType().FullName}'; enabled={camera.enabled}; " +
                $"active={camera.gameObject.activeInHierarchy}; tag='{camera.gameObject.tag}'; " +
                $"depth={camera.depth}; target='{targetTexture}'; stereo={camera.stereoTargetEye}; " +
                $"fov={camera.fieldOfView:F2}; clip={camera.nearClipPlane:F3}-{camera.farClipPlane:F1}; " +
                $"position={transform.position}; rotation={transform.eulerAngles}; " +
                $"cullingMask=0x{camera.cullingMask:X8}.");
        }
    }

    private static void LogMainCameraRig()
    {
        Camera mainCamera = Camera.main;
        if (mainCamera == null)
        {
            Plugin.Logger.LogWarning("[VRProbe] Cannot inspect camera rig because Camera.main is null.");
            return;
        }

        Transform rigRoot = mainCamera.transform;
        while (rigRoot.parent != null)
        {
            rigRoot = rigRoot.parent;
        }

        Component[] components = rigRoot.gameObject.GetComponentsInChildren<Component>(true);
        Plugin.Logger.LogInfo(
            $"[VRProbe] Main-camera root='{GetHierarchyPath(rigRoot)}'; " +
            $"subtree components={components.Length}.");

        foreach (Component component in components
                     .Where(component => component != null)
                     .Where(component => component is not Transform)
                     .OrderByDescending(component => component.gameObject.activeInHierarchy)
                     .ThenBy(component => GetHierarchyPath(component.transform))
                     .ThenBy(GetNativeTypeName)
                     .Take(MaximumCandidateLines))
        {
            string enabled = component is Behaviour behaviour
                ? behaviour.enabled.ToString()
                : "n/a";

            Plugin.Logger.LogInfo(
                $"[VRProbe][CameraRig] type='{GetNativeTypeName(component)}'; " +
                $"path='{GetHierarchyPath(component.transform)}'; enabled={enabled}; " +
                $"active={component.gameObject.activeInHierarchy}.");
        }

        if (components.Length > MaximumCandidateLines)
        {
            Plugin.Logger.LogWarning(
                $"[VRProbe] Camera-rig output capped at {MaximumCandidateLines} of {components.Length} components.");
        }
    }

    private static void LogCandidateComponents()
    {
        MonoBehaviour[] behaviours = FindObjectsOfType<MonoBehaviour>(true);
        var candidates = new List<CandidateComponent>();

        foreach (MonoBehaviour behaviour in behaviours)
        {
            if (behaviour == null)
            {
                continue;
            }

            string typeName = GetNativeTypeName(behaviour);
            string normalizedTypeName = typeName.Replace("_", string.Empty).ToLowerInvariant();

            if (!CandidateTerms.Any(normalizedTypeName.Contains))
            {
                continue;
            }

            candidates.Add(new CandidateComponent(
                typeName,
                GetHierarchyPath(behaviour.transform),
                behaviour.enabled,
                behaviour.gameObject.activeInHierarchy));
        }

        Plugin.Logger.LogInfo(
            $"[VRProbe] MonoBehaviours found={behaviours.Length}; " +
            $"player/camera/input/interaction candidates={candidates.Count}.");

        foreach (CandidateComponent candidate in candidates
                     .OrderByDescending(candidate => candidate.Active)
                     .ThenByDescending(candidate => candidate.Enabled)
                     .ThenBy(candidate => GetCandidatePriority(candidate.TypeName))
                     .ThenBy(candidate => candidate.Path)
                     .ThenBy(candidate => candidate.TypeName)
                     .Take(MaximumCandidateLines))
        {
            Plugin.Logger.LogInfo(
                $"[VRProbe][Component] type='{candidate.TypeName}'; path='{candidate.Path}'; " +
                $"enabled={candidate.Enabled}; active={candidate.Active}.");
        }

        if (candidates.Count > MaximumCandidateLines)
        {
            Plugin.Logger.LogWarning(
                $"[VRProbe] Candidate output capped at {MaximumCandidateLines} of {candidates.Count} lines.");
        }
    }

    private static int GetCandidatePriority(string typeName)
    {
        string normalized = typeName.Replace("_", string.Empty).ToLowerInvariant();

        if (normalized.Contains("firstperson") || normalized.Contains("playercontroller"))
        {
            return 0;
        }

        if (normalized.Contains("camera"))
        {
            return 1;
        }

        if (normalized.Contains("player"))
        {
            return 2;
        }

        if (normalized.Contains("interaction") || normalized.Contains("interactor"))
        {
            return 3;
        }

        if (normalized.Contains("movement") || normalized.Contains("character"))
        {
            return 4;
        }

        return 5;
    }

    private static string GetNativeTypeName(Component component)
    {
        IntPtr classPointer = IL2CPP.il2cpp_object_get_class(component.Pointer);
        string className = Marshal.PtrToStringAnsi(IL2CPP.il2cpp_class_get_name(classPointer))
            ?? "<unknown>";
        string namespaceName = Marshal.PtrToStringAnsi(IL2CPP.il2cpp_class_get_namespace(classPointer))
            ?? string.Empty;

        return string.IsNullOrEmpty(namespaceName)
            ? className
            : $"{namespaceName}.{className}";
    }

    private sealed class CandidateComponent
    {
        public CandidateComponent(string typeName, string path, bool enabled, bool active)
        {
            TypeName = typeName;
            Path = path;
            Enabled = enabled;
            Active = active;
        }

        public string TypeName { get; }
        public string Path { get; }
        public bool Enabled { get; }
        public bool Active { get; }
    }
}
