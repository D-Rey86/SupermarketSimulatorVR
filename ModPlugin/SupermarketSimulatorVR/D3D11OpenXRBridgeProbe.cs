using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SupermarketSimulatorVR;

/// <summary>
/// Owns the persistent OpenXR session and renders true stereo Unity cameras
/// from the runtime's latest eye poses and asymmetric fields of view.
/// </summary>
public sealed class D3D11OpenXRBridgeProbe : MonoBehaviour
{
    private sealed class WorldSpaceCanvasMirror
    {
        internal CanvasRenderer Source;
        internal GameObject GameObject;
        internal MeshFilter MeshFilter;
        internal MeshRenderer MeshRenderer;
        internal Material Material;
        internal int SourceMaterialId;
        internal int SourceTextureId;
    }

    private sealed class HeldToolAttachment
    {
        internal Transform Target;
        internal int Hand;
        internal Quaternion UserRotation = Quaternion.identity;
        internal Vector3 UserPosition;
        internal Transform OriginalParent;
        internal Vector3 OriginalLocalPosition;
        internal Quaternion OriginalLocalRotation;
        internal Vector3 OriginalLocalScale;
        internal bool Attached;
    }

    private sealed class WorldSpaceCanvasPanel
    {
        internal Canvas Source;
        internal RenderTexture Texture;
        internal GameObject GameObject;
        internal Material Material;
        internal float NextCaptureAt;
        internal bool HasLocalBounds;
        internal Vector3 LocalCenter;
        internal float LocalWidth;
        internal float LocalHeight;
    }

    private const string NativeLibraryName = "SupermarketSimulatorVR.OpenXR.dll";
    private const int ReportBufferCapacity = 64 * 1024;
    private const int StereoViewFloatCount = 22;
    private const int ControllerStateFloatCount = 50;
    private const int ControllerHandStride = 25;
    private const float StatusPollIntervalSeconds = 1f;
    private const float StartupDelaySeconds = 3f;
    private const int EyeTextureWidth = 2212;
    private const int EyeTextureHeight = 2352;
    private const float EyeRenderScale = 0.70f;
    private const float UiViewportScale = 0.85f;
    private const int VrUiLayer = 5;
    private const int VrUiLayerMask = 1 << VrUiLayer;
    private const int VrUiPanelLayer = 30;
    private const int VrUiPanelLayerMask = 1 << VrUiPanelLayer;
    private const int VrToolLayer = 29;
    private const int VrToolLayerMask = 1 << VrToolLayer;
    private const int GameplayUiTextureWidth = 1920;
    private const int GameplayUiTextureHeight = 1080;
    private const float ControllerAimRayLength = 3.0f;
    private const float ControllerAimRayWidth = 0.004f;
    // Runtime tool calibration is intentionally disabled during normal play.
    // Re-enable when a new calibration session is needed.
    private static readonly bool EnableRuntimeToolCalibration = false;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int StartFrameLoopDelegate(
        IntPtr leftNativeTexture,
        IntPtr rightNativeTexture,
        IntPtr output,
        uint capacity);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int GetLatestStereoViewsDelegate(
        IntPtr values,
        uint valueCapacity,
        out ulong sequence);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int GetLatestControllerStateDelegate(
        IntPtr values,
        uint valueCapacity,
        out ulong sequence);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int GetFrameLoopStatusDelegate(IntPtr output, uint capacity);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void NotifyUnityStereoFrameDelegate(ulong viewSequence);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr GetRenderEventFuncDelegate();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int GetFrameTimingStatsDelegate(
        out ulong openXRFrames,
        out ulong unityRenders,
        out ulong repeatedUnityFrames,
        out long predictedDisplayPeriodNs);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void StopFrameLoopDelegate();

    private readonly RenderTexture[] _cameraRenderTextures = new RenderTexture[2];
    private readonly GameObject[] _sourceCameraObjects = new GameObject[2];
    private readonly Camera[] _sourceCameras = new Camera[2];
    private readonly float[] _viewValues = new float[StereoViewFloatCount];
    private readonly float[] _controllerValues = new float[ControllerStateFloatCount];
    private readonly GameObject[] _controllerGripObjects = new GameObject[2];
    private readonly GameObject[] _controllerAimObjects = new GameObject[2];
    private readonly List<HeldToolAttachment> _heldToolAttachments = new();
    private readonly float[] _rotationHoldStartedAt = { -1f, -1f };
    private readonly bool[] _rotationHoldLatched = new bool[2];
    private readonly bool[] _rotationMode = new bool[2];
    private readonly float[] _nextRotationLogAt = new float[2];
    private int _lastCalibrationProcessFrame = -1;
    private readonly LineRenderer[] _controllerAimLines = new LineRenderer[2];
    private readonly Material[] _controllerMaterials = new Material[2];
    private Mesh _controllerGripMesh;
    private GameObject _controllerUiReticleObject;
    private Material _controllerUiReticleMaterial;
    private GameObject _controllerUiReticleOutlineObject;
    private Material _controllerUiReticleOutlineMaterial;

    private IntPtr _library;
    private IntPtr _viewBuffer;
    private IntPtr _controllerBuffer;
    private GetLatestStereoViewsDelegate _getLatestViews;
    private GetLatestControllerStateDelegate _getLatestControllerState;
    private GetFrameLoopStatusDelegate _getStatus;
    private NotifyUnityStereoFrameDelegate _notifyUnityFrame;
    private GetFrameTimingStatsDelegate _getTimingStats;
    private StopFrameLoopDelegate _stop;
    private IntPtr _renderEventFunc;
    private float _nextStatusPoll;
    private float _timingLogAt;
    private float _startAt;
    private bool _started;
    private bool _trackingOriginCaptured;
    private bool _firstStereoRenderLogged;
    private bool _frameTimingLogged;
    private long _eyeTimingWindowStartedAt;
    private long _leftEyeRenderTicks;
    private long _rightEyeRenderTicks;
    private long _pipelineRenderTicks;
    private int _eyeTimingSamples;
    private ulong _scheduledViewSequence;
    private Camera _timingMainCamera;
    private int _scheduledSceneHandle = -1;
    private bool _renderingScheduledEyes;
    private bool _suppressPipelineHooks;
    private bool _pipelineEyesReady;
    private bool _contextRenderFailureLogged;
    private bool _instancedRendererLogged;
    private int _lastEyeRenderFrame = -1;
    private int _lastQueuedOpenXRFrame = -1;
    private int _lastObservedRenderInterval = -1;
    private int _lastFramePacingSceneHandle = -1;
    private int _overlaySceneHandle = -1;
    private float _nextOverlayRefreshAt;
    private bool _lastComputerDesktopOpen;
    private readonly HashSet<int> _loggedAuxiliaryCanvasIds = new();
    private bool _worldSpaceMirrorDiagnosticsLogged;
    private int _lastUiPassLoggedSceneHandle = -1;
    private bool _lastGameplayMenuOpen;
    private Canvas[] _overlayCanvases = Array.Empty<Canvas>();
    private Transform[] _overlayTransforms = Array.Empty<Transform>();
    private int[] _overlayOriginalLayers = Array.Empty<int>();
    private RenderMode[] _overlayOriginalModes = Array.Empty<RenderMode>();
    private Camera[] _overlayOriginalCameras = Array.Empty<Camera>();
    private float[] _overlayOriginalPlaneDistances = Array.Empty<float>();
    private Canvas[] _worldSpaceCanvases = Array.Empty<Canvas>();
    private readonly Dictionary<int, WorldSpaceCanvasMirror> _worldSpaceCanvasMirrors = new();
    private readonly Dictionary<int, WorldSpaceCanvasPanel> _worldSpaceCanvasPanels = new();
    private readonly List<Canvas> _worldSpaceCanvasPanelCandidates = new();
    private readonly HashSet<int> _worldSpaceCanvasPanelSeenIds = new();
    private readonly List<int> _worldSpaceCanvasPanelStaleIds = new();
    private float _nextEquipmentDisplayDiagnosticAt;
    private string _lastEquipmentDisplayDiagnosticState;
    private GameObject _gameplayUiCaptureCameraObject;
    private Camera _gameplayUiCaptureCamera;
    private RenderTexture _gameplayUiTexture;
    private GameObject _gameplayUiPanelObject;
    private Mesh _gameplayUiPanelMesh;
    private Material _gameplayUiPanelMaterial;
    private GameObject _controllerUiOverlayCursorObject;
    private RectTransform _controllerUiOverlayCursorRect;
    private Vector2 _controllerUiNormalizedPosition;
    private bool _pricingOverlayCursorActive;
    private SettingPriceCanvas _settingPriceCanvas;
    private float _nextSettingPriceCanvasResolveAt;
    private bool _gameplayUiCaptureFailureLogged;
    private ulong _lastViewSequence;
    private ulong _lastControllerSequence;
    private bool _controllerTrackingLogged;
    private bool _controllerVisualsLogged;
    private int _lastControllerInputMask = -1;
    private bool _rightAimWorldValid;
    private Vector3 _rightAimWorldPosition;
    private Quaternion _rightAimWorldRotation;
    private PointerEventData _controllerPointerData;
    private EventSystem _controllerPointerEventSystem;
    private int _controllerPointerSceneHandle = -1;
    private GameObject _controllerHoverTarget;
    private readonly List<GameObject> _controllerHoverPath = new();
    private GameObject _controllerPressTarget;
    private bool _controllerUiTriggerPressed;
    private bool _controllerUiDirectPress;
    private bool _controllerUiDropdownStickReleased = true;
    private TMP_Dropdown _controllerUiNativeDropdown;
    private Color _controllerUiNativeDropdownCaptionColor = Color.white;
    private int _controllerUiDropdownCleanupFrames;
    private float _controllerUiPostDropdownDiagnosticUntil;
    private bool _controllerUiFirstHoverLogged;
    private bool _controllerUiFirstClickLogged;
    private bool _controllerUiFirstRaycastLogged;
    private float _nextControllerUiScrollAt;
    private bool _controllerUiScrollLogged;
    private bool _controllerUiDropdownLogged;
    private float _nextComputerUiDiagnosticAt;
    private bool _controllerUiFaulted;
    private bool _controllerUiSuppressedByToolWheel;
    private bool _controllerUiHitValid;
    private Transform _controllerUiHitEquipmentRoot;
    private WorldSpaceCanvasPanel _controllerUiHitEquipmentPanel;
    private Vector3 _controllerUiReticleViewerPosition;
    private Quaternion _controllerUiReticleViewerRotation = Quaternion.identity;
    private ScaleInteraction _scaleInteraction;
    private CheckoutInteraction _checkoutInteraction;
    private OnlineOrderInteraction _onlineOrderInteraction;
      private MopInteraction _mopInteraction;
      private Sponge _sponge;
      private TabletDevice _tabletDevice;
      private ScannerDevice _scannerDevice;
      private CrateInteraction _crateInteraction;
    private TrashbagInteraction _trashbagInteraction;
    private int _trashBagRenderLayerMask;
    private float _nextEquipmentInteractionResolveAt;
    private __Project__.Scripts.Computer.Computer[] _computers =
        Array.Empty<__Project__.Scripts.Computer.Computer>();
    private int _computerResolveSceneHandle = -1;
    private float _nextComputerResolveAt;
    private float _controllerUiHitDistance;
    private Vector3 _controllerUiHitPosition;
    private Quaternion _controllerUiHitRotation;
    private int _lastBindingVersion = -1;
    private int _lastLoggedMainRendererIndex = -1;
    private Vector3 _trackingOriginPosition;
    private Quaternion _trackingOriginRotation;
    private string _lastStatus = string.Empty;

    internal static D3D11OpenXRBridgeProbe Active { get; private set; }

    internal static bool TryGetRightAimRay(out Ray ray)
    {
        if (Active != null && Active._rightAimWorldValid)
        {
            ray = new Ray(
                Active._rightAimWorldPosition,
                Active._rightAimWorldRotation * Vector3.forward);
            return true;
        }

        ray = default;
        return false;
    }

    public void Awake()
    {
        Active = this;
        DontDestroyOnLoad(gameObject);
        _eyeTimingWindowStartedAt = System.Diagnostics.Stopwatch.GetTimestamp();
        _startAt = Time.unscaledTime + StartupDelaySeconds;
    }

    private void StartPersistentSession()
    {
        _started = true;

        try
        {
            for (int eye = 0; eye < 2; ++eye)
            {
                _cameraRenderTextures[eye] = new RenderTexture(
                    EyeTextureWidth,
                    EyeTextureHeight,
                    24,
                    RenderTextureFormat.ARGB32,
                    RenderTextureReadWrite.sRGB)
                {
                    antiAliasing = 1,
                    useMipMap = false,
                    autoGenerateMips = false,
                    name = eye == 0 ? "SSVR Left Eye Camera" : "SSVR Right Eye Camera"
                };
                if (!_cameraRenderTextures[eye].Create())
                {
                    Plugin.Logger.LogError($"[D3D11Bridge] Unity failed to create eye {eye} texture.");
                    Shutdown();
                    return;
                }

                _sourceCameraObjects[eye] =
                    new GameObject(eye == 0 ? "SSVR Left Eye Camera" : "SSVR Right Eye Camera");
                DontDestroyOnLoad(_sourceCameraObjects[eye]);
                _sourceCameras[eye] = _sourceCameraObjects[eye].AddComponent<Camera>();
                _sourceCameraObjects[eye].AddComponent<UniversalAdditionalCameraData>();
                _sourceCameraObjects[eye].AddComponent<InstancedRendererCamera>();
                _sourceCameras[eye].enabled = false;
                _sourceCameras[eye].targetTexture = _cameraRenderTextures[eye];
            }

            CreateGameplayUiPanelResources();
            CreateControllerVisuals();

            IntPtr leftTexture = _cameraRenderTextures[0].GetNativeTexturePtr();
            IntPtr rightTexture = _cameraRenderTextures[1].GetNativeTexturePtr();
            if (leftTexture == IntPtr.Zero || rightTexture == IntPtr.Zero)
            {
                Plugin.Logger.LogError("[D3D11Bridge] An eye texture has no native pointer.");
                Shutdown();
                return;
            }

            string pluginDirectory = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)
                ?? AppContext.BaseDirectory;
            _library = NativeLibrary.Load(Path.Combine(pluginDirectory, NativeLibraryName));

            var start = Marshal.GetDelegateForFunctionPointer<StartFrameLoopDelegate>(
                NativeLibrary.GetExport(_library, "SSVR_StartD3D11FrameLoop"));
            _getLatestViews = Marshal.GetDelegateForFunctionPointer<GetLatestStereoViewsDelegate>(
                NativeLibrary.GetExport(_library, "SSVR_GetLatestStereoViews"));
            _getLatestControllerState =
                Marshal.GetDelegateForFunctionPointer<GetLatestControllerStateDelegate>(
                    NativeLibrary.GetExport(_library, "SSVR_GetLatestControllerState"));
            _getStatus = Marshal.GetDelegateForFunctionPointer<GetFrameLoopStatusDelegate>(
                NativeLibrary.GetExport(_library, "SSVR_GetD3D11FrameLoopStatus"));
            _notifyUnityFrame = Marshal.GetDelegateForFunctionPointer<NotifyUnityStereoFrameDelegate>(
                NativeLibrary.GetExport(_library, "SSVR_NotifyUnityStereoFrame"));
            var getRenderEventFunc =
                Marshal.GetDelegateForFunctionPointer<GetRenderEventFuncDelegate>(
                    NativeLibrary.GetExport(_library, "SSVR_GetRenderEventFunc"));
            _renderEventFunc = getRenderEventFunc();
            if (_renderEventFunc == IntPtr.Zero)
            {
                throw new InvalidOperationException(
                    "Native OpenXR render-thread frame callback is unavailable.");
            }
            _getTimingStats = Marshal.GetDelegateForFunctionPointer<GetFrameTimingStatsDelegate>(
                NativeLibrary.GetExport(_library, "SSVR_GetFrameTimingStats"));
            _stop = Marshal.GetDelegateForFunctionPointer<StopFrameLoopDelegate>(
                NativeLibrary.GetExport(_library, "SSVR_StopD3D11FrameLoop"));
            _viewBuffer = Marshal.AllocHGlobal(sizeof(float) * StereoViewFloatCount);
            _controllerBuffer = Marshal.AllocHGlobal(sizeof(float) * ControllerStateFloatCount);

            LogNativeReport(
                "[D3D11Bridge]",
                (buffer, capacity) =>
                    start(leftTexture, rightTexture, buffer, capacity));
            _nextStatusPoll = Time.unscaledTime + StatusPollIntervalSeconds;
            _timingLogAt = Time.unscaledTime + 10f;
        }
        catch (Exception exception)
        {
            Plugin.Logger.LogError($"[D3D11Bridge] Persistent session startup failed: {exception}");
            Shutdown();
        }
    }

    private void CreateGameplayUiPanelResources()
    {
        _gameplayUiTexture = new RenderTexture(
            GameplayUiTextureWidth,
            GameplayUiTextureHeight,
            24,
            RenderTextureFormat.ARGB32,
            RenderTextureReadWrite.sRGB)
        {
            antiAliasing = 1,
            useMipMap = false,
            autoGenerateMips = false,
            name = "SSVR Gameplay UI Capture"
        };
        if (!_gameplayUiTexture.Create())
        {
            throw new InvalidOperationException("Unity failed to create the gameplay UI texture.");
        }

        _gameplayUiCaptureCameraObject = new GameObject("SSVR Gameplay UI Capture Camera");
        DontDestroyOnLoad(_gameplayUiCaptureCameraObject);
        _gameplayUiCaptureCamera =
            _gameplayUiCaptureCameraObject.AddComponent<Camera>();
        UniversalAdditionalCameraData cameraData =
            _gameplayUiCaptureCameraObject.AddComponent<UniversalAdditionalCameraData>();
        cameraData.renderPostProcessing = false;
        _gameplayUiCaptureCamera.enabled = false;
        _gameplayUiCaptureCamera.orthographic = true;
        _gameplayUiCaptureCamera.orthographicSize = 5f;
        _gameplayUiCaptureCamera.nearClipPlane = 0.01f;
        _gameplayUiCaptureCamera.farClipPlane = 100f;
        _gameplayUiCaptureCamera.aspect =
            (float)GameplayUiTextureWidth / GameplayUiTextureHeight;
        _gameplayUiCaptureCamera.clearFlags = CameraClearFlags.SolidColor;
        _gameplayUiCaptureCamera.backgroundColor = Color.clear;
        _gameplayUiCaptureCamera.cullingMask = VrUiLayerMask;
        _gameplayUiCaptureCamera.allowHDR = false;
        _gameplayUiCaptureCamera.allowMSAA = false;
        _gameplayUiCaptureCamera.useOcclusionCulling = false;
        _gameplayUiCaptureCamera.targetTexture = _gameplayUiTexture;

        _gameplayUiPanelObject = new GameObject("SSVR Gameplay UI Panel");
        DontDestroyOnLoad(_gameplayUiPanelObject);
        _gameplayUiPanelObject.layer = VrUiPanelLayer;
        MeshFilter meshFilter = _gameplayUiPanelObject.AddComponent<MeshFilter>();
        MeshRenderer meshRenderer = _gameplayUiPanelObject.AddComponent<MeshRenderer>();
        _gameplayUiPanelMesh = new Mesh { name = "SSVR Gameplay UI Quad" };
        _gameplayUiPanelMesh.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f),
            new Vector3(0.5f, -0.5f, 0f),
            new Vector3(-0.5f, 0.5f, 0f),
            new Vector3(0.5f, 0.5f, 0f)
        };
        _gameplayUiPanelMesh.uv = new[]
        {
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(0f, 1f),
            new Vector2(1f, 1f)
        };
        _gameplayUiPanelMesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        _gameplayUiPanelMesh.RecalculateBounds();
        meshFilter.sharedMesh = _gameplayUiPanelMesh;

        Shader panelShader = Shader.Find("UI/Default");
        if (panelShader == null)
        {
            throw new InvalidOperationException("No transparent Unity shader is available.");
        }
        _gameplayUiPanelMaterial = new Material(panelShader)
        {
            name = "SSVR Gameplay UI Panel Material",
            mainTexture = _gameplayUiTexture
        };
        if (_gameplayUiPanelMaterial.HasProperty("_Cull"))
        {
            _gameplayUiPanelMaterial.SetInt("_Cull", 0);
        }
        if (_gameplayUiPanelMaterial.HasProperty("_ZWrite"))
        {
            _gameplayUiPanelMaterial.SetInt("_ZWrite", 0);
        }
        _gameplayUiPanelMaterial.renderQueue = 4000;
        Shader.SetGlobalInt("unity_GUIZTestMode", (int)CompareFunction.Always);
        meshRenderer.sharedMaterial = _gameplayUiPanelMaterial;
        meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
        _gameplayUiPanelObject.SetActive(false);

        _controllerUiOverlayCursorObject =
            new GameObject("SSVR Controller Overlay Cursor");
        DontDestroyOnLoad(_controllerUiOverlayCursorObject);
        Canvas cursorCanvas =
            _controllerUiOverlayCursorObject.AddComponent<Canvas>();
        cursorCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        cursorCanvas.sortingOrder = short.MaxValue;
        GameObject cursor = new("Cursor");
        cursor.transform.SetParent(
            _controllerUiOverlayCursorObject.transform, false);
        _controllerUiOverlayCursorRect = cursor.AddComponent<RectTransform>();
        _controllerUiOverlayCursorRect.sizeDelta = new Vector2(12f, 12f);
        Image cursorImage = cursor.AddComponent<Image>();
        cursorImage.color = Color.white;
        cursorImage.raycastTarget = false;
        Outline cursorOutline = cursor.AddComponent<Outline>();
        cursorOutline.effectColor = Color.black;
        cursorOutline.effectDistance = new Vector2(2f, -2f);
        cursorOutline.useGraphicAlpha = true;
        _controllerUiOverlayCursorObject.SetActive(false);
    }

    public void Update()
    {
        EnforceFullRateRendering();

        if (!_started)
        {
            if (Time.unscaledTime >= _startAt)
            {
                StartPersistentSession();
            }
            return;
        }

        if (_getStatus == null || Time.unscaledTime < _nextStatusPoll)
        {
            return;
        }

        _nextStatusPoll = Time.unscaledTime + StatusPollIntervalSeconds;
        IntPtr buffer = Marshal.AllocHGlobal(ReportBufferCapacity);
        try
        {
            int requiredCapacity = _getStatus(buffer, (uint)ReportBufferCapacity);
            if (requiredCapacity <= 1 || requiredCapacity > ReportBufferCapacity)
            {
                return;
            }

            string status = Marshal.PtrToStringUTF8(buffer) ?? string.Empty;
            if (!string.Equals(status, _lastStatus, StringComparison.Ordinal))
            {
                bool firstStatus = string.IsNullOrEmpty(_lastStatus);
                _lastStatus = status;
                // The native status contains rolling counters and therefore changes
                // every poll. Logging the full multi-line report once per second can
                // produce thousands of synchronous log writes in a play session.
                if (firstStatus ||
                    status.IndexOf("error", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    status.IndexOf("failed", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    LogReportLines("[D3D11Frame]", status);
                }
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }

        if (!_frameTimingLogged &&
            _getTimingStats != null &&
            Time.unscaledTime >= _timingLogAt &&
            _getTimingStats(
                out ulong openXRFrames,
                out ulong unityRenders,
                out ulong repeatedUnityFrames,
                out long predictedDisplayPeriodNs) != 0)
        {
            _frameTimingLogged = true;
            double refreshHz = predictedDisplayPeriodNs > 0
                ? 1_000_000_000.0 / predictedDisplayPeriodNs
                : 0.0;
            double repeatedPercent = openXRFrames > 0
                ? repeatedUnityFrames * 100.0 / openXRFrames
                : 0.0;
            Plugin.Logger.LogInfo(
                $"[FrameTiming] runtimeHz={refreshHz:F2}; openXRFrames={openXRFrames}; " +
                $"unityStereoRenders={unityRenders}; repeatedUnityFrames={repeatedUnityFrames}; " +
                $"repeatedPercent={repeatedPercent:F1}.");
        }
    }

    private void EnforceFullRateRendering()
    {
        int observedInterval = OnDemandRendering.renderFrameInterval;
        Scene scene = SceneManager.GetActiveScene();
        bool shouldLog =
            observedInterval != _lastObservedRenderInterval ||
            scene.handle != _lastFramePacingSceneHandle;

        _lastObservedRenderInterval = observedInterval;
        _lastFramePacingSceneHandle = scene.handle;
        if (observedInterval != 1)
        {
            OnDemandRendering.renderFrameInterval = 1;
        }

        if (shouldLog)
        {
            Plugin.Logger.LogInfo(
                $"[FramePacing] scene='{scene.name}'; " +
                $"observedRenderInterval={observedInterval}; " +
                $"appliedRenderInterval={OnDemandRendering.renderFrameInterval}; " +
                $"effectiveRenderFrameRate={OnDemandRendering.effectiveRenderFrameRate}; " +
                $"targetFrameRate={Application.targetFrameRate}; " +
                $"vSyncCount={QualitySettings.vSyncCount}.");
        }
    }

    private void CreateControllerVisuals()
    {
        try
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Color");
            }
            if (shader == null)
            {
                Plugin.Logger.LogWarning(
                    "[ControllerVisuals] No unlit shader was available; visuals disabled.");
                return;
            }

            _controllerGripMesh = new Mesh
            {
                name = "SSVR Controller Grip Mesh",
                vertices = new[]
                {
                    new Vector3(-0.5f, -0.5f, -0.5f),
                    new Vector3( 0.5f, -0.5f, -0.5f),
                    new Vector3( 0.5f,  0.5f, -0.5f),
                    new Vector3(-0.5f,  0.5f, -0.5f),
                    new Vector3(-0.5f, -0.5f,  0.5f),
                    new Vector3( 0.5f, -0.5f,  0.5f),
                    new Vector3( 0.5f,  0.5f,  0.5f),
                    new Vector3(-0.5f,  0.5f,  0.5f)
                },
                triangles = new[]
                {
                    0, 2, 1, 0, 3, 2,
                    4, 5, 6, 4, 6, 7,
                    0, 4, 7, 0, 7, 3,
                    1, 2, 6, 1, 6, 5,
                    0, 1, 5, 0, 5, 4,
                    3, 7, 6, 3, 6, 2
                }
            };
            _controllerGripMesh.RecalculateNormals();
            _controllerGripMesh.RecalculateBounds();

            Color[] colors =
            {
                new Color(0.10f, 0.65f, 1.00f, 1.00f),
                new Color(1.00f, 0.35f, 0.10f, 1.00f)
            };
            for (int hand = 0; hand < 2; ++hand)
            {
                string handName = hand == 0 ? "Left" : "Right";
                Material material = new(shader)
                {
                    name = $"SSVR {handName} Controller Material"
                };
                if (material.HasProperty("_BaseColor"))
                {
                    material.SetColor("_BaseColor", colors[hand]);
                }
                if (material.HasProperty("_Color"))
                {
                    material.SetColor("_Color", colors[hand]);
                }
                _controllerMaterials[hand] = material;

                GameObject grip = new($"SSVR {handName} Controller Grip");
                grip.name = $"SSVR {handName} Controller Grip";
                grip.layer = VrUiPanelLayer;
                grip.transform.SetParent(transform, false);
                grip.transform.localScale = new Vector3(0.045f, 0.035f, 0.10f);
                MeshFilter gripFilter = grip.AddComponent<MeshFilter>();
                gripFilter.sharedMesh = _controllerGripMesh;
                MeshRenderer gripRenderer = grip.AddComponent<MeshRenderer>();
                gripRenderer.sharedMaterial = material;
                gripRenderer.shadowCastingMode = ShadowCastingMode.Off;
                gripRenderer.receiveShadows = false;
                grip.SetActive(false);
                _controllerGripObjects[hand] = grip;

                GameObject aim = new($"SSVR {handName} Controller Aim");
                aim.layer = VrUiPanelLayer;
                aim.transform.SetParent(transform, false);
                LineRenderer line = aim.AddComponent<LineRenderer>();
                line.useWorldSpace = false;
                line.positionCount = 2;
                line.SetPosition(0, Vector3.zero);
                line.SetPosition(1, Vector3.forward * ControllerAimRayLength);
                line.startWidth = ControllerAimRayWidth;
                line.endWidth = ControllerAimRayWidth * 0.35f;
                line.startColor = colors[hand];
                line.endColor = new Color(
                    colors[hand].r,
                    colors[hand].g,
                    colors[hand].b,
                    0.15f);
                line.sharedMaterial = material;
                line.numCapVertices = 4;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                aim.SetActive(false);
                _controllerAimObjects[hand] = aim;
                _controllerAimLines[hand] = line;
            }

            Shader reticleShader = Shader.Find("Universal Render Pipeline/Unlit") ??
                                   Shader.Find("UI/Default");
            if (reticleShader != null && _gameplayUiPanelMesh != null)
            {
                _controllerUiReticleMaterial = new Material(reticleShader)
                {
                    name = "SSVR Controller UI Reticle Material",
                    renderQueue = 5000
                };
                if (_controllerUiReticleMaterial.HasProperty("_Color"))
                {
                    _controllerUiReticleMaterial.SetColor(
                        "_Color",
                        Color.white);
                }
                if (_controllerUiReticleMaterial.HasProperty("_BaseColor"))
                {
                    _controllerUiReticleMaterial.SetColor("_BaseColor", Color.white);
                }
                if (_controllerUiReticleMaterial.HasProperty("_Cull"))
                {
                    _controllerUiReticleMaterial.SetInt("_Cull", 0);
                }
                if (_controllerUiReticleMaterial.HasProperty("_ZWrite"))
                {
                    _controllerUiReticleMaterial.SetInt("_ZWrite", 0);
                }
                if (_controllerUiReticleMaterial.HasProperty("_ZTest"))
                {
                    _controllerUiReticleMaterial.SetInt(
                        "_ZTest",
                        (int)CompareFunction.Always);
                }

                _controllerUiReticleObject = new GameObject("SSVR Controller UI Reticle");
                _controllerUiReticleObject.layer = VrUiPanelLayer;
                _controllerUiReticleObject.transform.SetParent(transform, false);
                _controllerUiReticleObject.transform.localScale =
                    new Vector3(0.010f, 0.010f, 1f);
                MeshFilter reticleFilter =
                    _controllerUiReticleObject.AddComponent<MeshFilter>();
                reticleFilter.sharedMesh = _gameplayUiPanelMesh;
                MeshRenderer reticleRenderer =
                    _controllerUiReticleObject.AddComponent<MeshRenderer>();
                reticleRenderer.sharedMaterial = _controllerUiReticleMaterial;
                reticleRenderer.sortingOrder = short.MaxValue;
                reticleRenderer.shadowCastingMode = ShadowCastingMode.Off;
                reticleRenderer.receiveShadows = false;
                _controllerUiReticleObject.SetActive(false);

                _controllerUiReticleOutlineMaterial =
                    new Material(_controllerUiReticleMaterial)
                    {
                        name = "SSVR Controller UI Reticle Outline Material",
                        renderQueue = 4999
                    };
                if (_controllerUiReticleOutlineMaterial.HasProperty("_Color"))
                {
                    _controllerUiReticleOutlineMaterial.SetColor(
                        "_Color", Color.black);
                }
                if (_controllerUiReticleOutlineMaterial.HasProperty("_BaseColor"))
                {
                    _controllerUiReticleOutlineMaterial.SetColor(
                        "_BaseColor", Color.black);
                }
                _controllerUiReticleOutlineObject =
                    new GameObject("SSVR Controller UI Reticle Outline");
                _controllerUiReticleOutlineObject.layer = VrUiPanelLayer;
                _controllerUiReticleOutlineObject.transform.SetParent(
                    transform, false);
                _controllerUiReticleOutlineObject.transform.localScale =
                    new Vector3(0.016f, 0.016f, 1f);
                MeshFilter outlineFilter =
                    _controllerUiReticleOutlineObject.AddComponent<MeshFilter>();
                outlineFilter.sharedMesh = _gameplayUiPanelMesh;
                MeshRenderer outlineRenderer =
                    _controllerUiReticleOutlineObject.AddComponent<MeshRenderer>();
                outlineRenderer.sharedMaterial =
                    _controllerUiReticleOutlineMaterial;
                outlineRenderer.sortingOrder = short.MaxValue - 1;
                outlineRenderer.shadowCastingMode = ShadowCastingMode.Off;
                outlineRenderer.receiveShadows = false;
                _controllerUiReticleOutlineObject.SetActive(false);
            }

            Plugin.Logger.LogInfo(
                "[ControllerVisuals] created=true; mode=pose-only; gameplayInput=unchanged.");
        }
        catch (Exception exception)
        {
            Plugin.Logger.LogError(
                $"[ControllerVisuals] Creation failed; visuals disabled: {exception}");
            SetControllerVisualsActive(false);
        }
    }

    private void SetControllerVisualsActive(bool active)
    {
        if (!active)
        {
            RestoreHeldToolAttachments();
            _rightAimWorldValid = false;
            _controllerUiHitValid = false;
            UpdateControllerUiPointerVisual(false);
        }
        for (int hand = 0; hand < 2; ++hand)
        {
            if (_controllerGripObjects[hand] != null)
            {
                _controllerGripObjects[hand].SetActive(active);
            }
            if (_controllerAimObjects[hand] != null)
            {
                _controllerAimObjects[hand].SetActive(active);
            }
        }
    }

    private void DestroyControllerVisuals()
    {
        for (int hand = 0; hand < 2; ++hand)
        {
            if (_controllerGripObjects[hand] != null)
            {
                Destroy(_controllerGripObjects[hand]);
                _controllerGripObjects[hand] = null;
            }
            if (_controllerAimObjects[hand] != null)
            {
                Destroy(_controllerAimObjects[hand]);
                _controllerAimObjects[hand] = null;
                _controllerAimLines[hand] = null;
            }
            if (_controllerMaterials[hand] != null)
            {
                Destroy(_controllerMaterials[hand]);
                _controllerMaterials[hand] = null;
            }
        }
        if (_controllerGripMesh != null)
        {
            Destroy(_controllerGripMesh);
            _controllerGripMesh = null;
        }
        if (_controllerUiReticleObject != null)
        {
            Destroy(_controllerUiReticleObject);
            _controllerUiReticleObject = null;
        }
        if (_controllerUiReticleMaterial != null)
        {
            Destroy(_controllerUiReticleMaterial);
            _controllerUiReticleMaterial = null;
        }
        if (_controllerUiReticleOutlineObject != null)
        {
            Destroy(_controllerUiReticleOutlineObject);
            _controllerUiReticleOutlineObject = null;
        }
        if (_controllerUiReticleOutlineMaterial != null)
        {
            Destroy(_controllerUiReticleOutlineMaterial);
            _controllerUiReticleOutlineMaterial = null;
        }
    }

    private void UpdateControllerVisuals(
        Quaternion inverseOriginRotation,
        Vector3 viewBasePosition,
        Quaternion viewBaseRotation,
        bool gameplayViewBaseAvailable)
    {
        int sceneBuildIndex = SceneManager.GetActiveScene().buildIndex;
        bool supportedScene = sceneBuildIndex == 1 || sceneBuildIndex == 3;
        bool poseBaseAvailable = gameplayViewBaseAvailable || sceneBuildIndex == 1;
        _rightAimWorldValid = false;
        if (!supportedScene || !poseBaseAvailable || !_trackingOriginCaptured ||
            _lastControllerSequence == 0)
        {
            SetControllerVisualsActive(false);
            return;
        }

        bool anyVisible = false;
        for (int hand = 0; hand < 2; ++hand)
        {
            int offset = hand * ControllerHandStride;
            int gripFlags = Mathf.RoundToInt(_controllerValues[offset + 7]);
            bool gripValid = (gripFlags & 3) == 3;
            GameObject grip = _controllerGripObjects[hand];
            if (grip != null)
            {
                grip.SetActive(gripValid);
                if (gripValid)
                {
                    Vector3 trackingPosition = new(
                        _controllerValues[offset + 0],
                        _controllerValues[offset + 1],
                        -_controllerValues[offset + 2]);
                    Quaternion trackingRotation = new(
                        -_controllerValues[offset + 3],
                        -_controllerValues[offset + 4],
                        _controllerValues[offset + 5],
                        _controllerValues[offset + 6]);
                    Vector3 relativePosition =
                        inverseOriginRotation * (trackingPosition - _trackingOriginPosition);
                    Quaternion relativeRotation =
                        inverseOriginRotation * trackingRotation;
                    grip.transform.SetPositionAndRotation(
                        viewBasePosition + viewBaseRotation * relativePosition,
                        viewBaseRotation * relativeRotation);
                    anyVisible = true;
                }
            }

            int aimFlags = Mathf.RoundToInt(_controllerValues[offset + 15]);
            bool aimValid = (aimFlags & 3) == 3;
            GameObject aim = _controllerAimObjects[hand];
            if (aim != null)
            {
                aim.SetActive(aimValid);
                if (aimValid)
                {
                    Vector3 trackingPosition = new(
                        _controllerValues[offset + 8],
                        _controllerValues[offset + 9],
                        -_controllerValues[offset + 10]);
                    Quaternion trackingRotation = new(
                        -_controllerValues[offset + 11],
                        -_controllerValues[offset + 12],
                        _controllerValues[offset + 13],
                        _controllerValues[offset + 14]);
                    Vector3 relativePosition =
                        inverseOriginRotation * (trackingPosition - _trackingOriginPosition);
                    Quaternion relativeRotation =
                        inverseOriginRotation * trackingRotation;
                    aim.transform.SetPositionAndRotation(
                        viewBasePosition + viewBaseRotation * relativePosition,
                        viewBaseRotation * relativeRotation);
                    if (hand == 1)
                    {
                        _rightAimWorldValid = true;
                        _rightAimWorldPosition = aim.transform.position;
                        _rightAimWorldRotation = aim.transform.rotation;
                    }
                    anyVisible = true;
                }
            }
        }

        UpdateHeldToolAttachments();

        if (anyVisible && !_controllerVisualsLogged)
        {
            _controllerVisualsLogged = true;
            Plugin.Logger.LogInfo(
                "[ControllerVisuals] firstPoseApplied=true; " +
                "coordinates=openxr-local-to-view-base; " +
                "uiPointer=enabled; worldInteraction=disabled.");
        }
    }

    private void UpdateHeldToolAttachments()
    {
        Transform leftGrip = _controllerGripObjects[0] == null
            ? null
            : _controllerGripObjects[0].transform;
        Transform rightGrip = _controllerGripObjects[1] == null
            ? null
            : _controllerGripObjects[1].transform;
        PlayerInstance player = _mopInteraction != null
            ? _mopInteraction.m_PlayerInstance
            : _trashbagInteraction == null
                ? null
                : _trashbagInteraction.m_PlayerInstance;
        if (player == null)
        {
            RestoreHeldToolAttachments();
            return;
        }

        Transform cameraPivot = player.transform.Find("Camera Pivot");
        Transform bat = cameraPivot == null
            ? null
            : cameraPivot.Find("BaseballBatHolder/SM_BaseballBat");
        Mop localMop = cameraPivot == null
            ? null
            : cameraPivot.Find("Mop")?.GetComponent<Mop>();
        Sponge localSponge = cameraPivot == null
            ? null
            : cameraPivot.Find("Sponge")?.GetComponent<Sponge>();
        Crate localCrate = cameraPivot == null
            ? null
            : cameraPivot.Find("Crate")?.GetComponent<Crate>();
        Transform mop = localMop == null || localMop.MobModel == null
            ? null
            : localMop.MobModel.transform;
        Transform sponge = localSponge == null || localSponge.SqueegeeModel == null
            ? null
            : localSponge.SqueegeeModel.transform;
        Transform crate = localCrate == null || localCrate.CrateModel == null
            ? null
            : localCrate.CrateModel.transform;
        Transform onlineTools = cameraPivot == null
            ? null
            : cameraPivot.Find("OnlineOrderToolsContainer");
        Transform tablet = _tabletDevice == null ? null : _tabletDevice.m_Tablet;
        Transform scanner = _scannerDevice == null ? null : _scannerDevice.m_Scanner;
        bool tabletOpen = _tabletDevice != null && _tabletDevice.m_IsOpen;
        PlayerObjectHolder objectHolder = player.PlayerObjectHolder;
        GameObject currentObject = objectHolder == null
            ? null
            : objectHolder.CurrentObject;
        bool hasHeldCrate = _crateInteraction != null &&
            _crateInteraction.m_PlayerInstance != null &&
            _crateInteraction.m_PlayerInstance.Pointer == player.Pointer &&
            _crateInteraction.m_CurrentCrate != null;
        Transform heldObjectCarrier = objectHolder == null
            ? null
            : objectHolder.m_ObjectHolder;
        bool hasHeldObject = currentObject != null || hasHeldCrate;

        ApplyHeldToolAttachment(
            bat,
            rightGrip,
            bat != null && bat.gameObject.activeInHierarchy,
            // Persist the last confirmed bat position calibration from the
            // previous session; runtime calibration is otherwise reset on
            // restart.
            new Vector3(-0.04f, -0.05f, 0.22f),
            Quaternion.identity);
        ApplyHeldToolAttachment(
            mop,
            rightGrip,
            mop != null && mop.gameObject.activeInHierarchy,
            new Vector3(0f, -0.05f, 0.22f),
            Quaternion.identity);
        ApplyHeldToolAttachment(
            sponge,
            rightGrip,
            sponge != null && localSponge != null && localSponge.IsEnabled,
            new Vector3(0f, 0f, 0.10f),
            Quaternion.identity);
        ApplyHeldToolAttachment(
            tablet,
            leftGrip,
            tablet != null && tabletOpen,
            new Vector3(0f, 0f, 0.18f),
            Quaternion.Euler(0f, 270f, 0f));
        ApplyHeldToolAttachment(
            scanner,
            rightGrip,
            scanner != null && tabletOpen &&
            (_scannerDevice == null || _scannerDevice.isOpened),
            new Vector3(0f, -0.04f, 0.18f),
            Quaternion.Euler(90f, 0f, 0f));
        ApplyHeldToolAttachment(
            onlineTools,
            leftGrip,
            onlineTools != null && onlineTools.gameObject.activeInHierarchy,
            new Vector3(0f, 0f, 0.20f),
            Quaternion.identity);
        ApplyHeldToolAttachment(
            crate,
            leftGrip,
            crate != null && localCrate != null && localCrate.IsEnabled,
            new Vector3(0f, 0f, 0.28f),
            Quaternion.identity);
        ApplyHeldToolAttachment(
            heldObjectCarrier,
            leftGrip,
            heldObjectCarrier != null && hasHeldObject,
            new Vector3(0f, 0f, 0.35f),
            Quaternion.identity);

        ProcessAttachmentCalibration();
    }

    private void ProcessAttachmentCalibration()
    {
        if (!EnableRuntimeToolCalibration)
        {
            _rotationMode[0] = false;
            _rotationMode[1] = false;
            _rotationHoldStartedAt[0] = -1f;
            _rotationHoldStartedAt[1] = -1f;
            _rotationHoldLatched[0] = false;
            _rotationHoldLatched[1] = false;
            return;
        }

        if (_lastCalibrationProcessFrame == Time.frameCount)
        {
            return;
        }
        _lastCalibrationProcessFrame = Time.frameCount;

        // Both thumbstick clicks together are reserved for the end-day chord.
        // Do not treat that deliberate chord as two independent calibration
        // holds.
        if (_controllerValues[24] > 0.5f &&
            _controllerValues[ControllerHandStride + 24] > 0.5f)
        {
            _rotationHoldStartedAt[0] = -1f;
            _rotationHoldStartedAt[1] = -1f;
            _rotationHoldLatched[0] = false;
            _rotationHoldLatched[1] = false;
            return;
        }

        for (int hand = 0; hand < 2; hand++)
        {
            int offset = hand * ControllerHandStride;
            bool clicked = _controllerValues[offset + 24] > 0.5f;
            if (!clicked)
            {
                _rotationHoldStartedAt[hand] = -1f;
                _rotationHoldLatched[hand] = false;
            }
            else if (_rotationHoldStartedAt[hand] < 0f)
            {
                _rotationHoldStartedAt[hand] = Time.unscaledTime;
            }

            if (clicked && !_rotationHoldLatched[hand] &&
                Time.unscaledTime - _rotationHoldStartedAt[hand] >= 1f)
            {
                _rotationHoldLatched[hand] = true;
                _rotationMode[hand] = !_rotationMode[hand];
                Plugin.Logger.LogInfo(
                    $"[ControllerCalibration] hand={(hand == 0 ? "left" : "right")}; " +
                    $"mode={(_rotationMode[hand]
                        ? (hand == 0 ? "rotate-right-tools" : "position-right-tools")
                        : "locked")}; " +
                    "hold-thumbstick-click=1s.");
            }

            if (!_rotationMode[hand])
            {
                continue;
            }

            Vector2 stick = new Vector2(
                _controllerValues[offset + 16],
                _controllerValues[offset + 17]);
            if (stick.sqrMagnitude < 0.01f)
            {
                continue;
            }

            bool positionMode = hand == 1;
            bool depthMode = positionMode &&
                _controllerValues[offset + 18] > 0.5f;
            float movementPerSecond = 0.25f;
            Vector3 positionDelta = positionMode
                ? new Vector3(
                    stick.x * movementPerSecond * Time.unscaledDeltaTime,
                    depthMode ? 0f : stick.y * movementPerSecond * Time.unscaledDeltaTime,
                    depthMode ? stick.y * movementPerSecond * Time.unscaledDeltaTime : 0f)
                : Vector3.zero;
            float degreesPerSecond = 120f;
            Quaternion delta = positionMode
                ? Quaternion.identity
                : Quaternion.Euler(
                    -stick.y * degreesPerSecond * Time.unscaledDeltaTime,
                    stick.x * degreesPerSecond * Time.unscaledDeltaTime,
                    0f);
            for (int index = 0; index < _heldToolAttachments.Count; index++)
            {
                HeldToolAttachment state = _heldToolAttachments[index];
                if (state.Attached && state.Hand == 1)
                {
                    if (positionMode)
                    {
                        state.UserPosition += positionDelta;
                        // Keep a safety bound now that calibration is processed once per
                        // frame, while allowing enough travel to position long tools such
                        // Keep a very generous safety bound while allowing long tools
                        // such as the mop to be positioned well below the controller.
                        state.UserPosition = new Vector3(
                            Mathf.Clamp(state.UserPosition.x, -20f, 20f),
                            Mathf.Clamp(state.UserPosition.y, -20f, 20f),
                            Mathf.Clamp(state.UserPosition.z, -20f, 20f));
                    }
                    else
                    {
                        state.UserRotation = delta * state.UserRotation;
                    }
                    if (Time.unscaledTime >= _nextRotationLogAt[hand])
                    {
                        _nextRotationLogAt[hand] = Time.unscaledTime + 0.5f;
                        Plugin.Logger.LogInfo(
                            $"[ControllerCalibration] hand={(hand == 0 ? "left" : "right")}; " +
                            $"target='{GetTransformPath(state.Target)}'; " +
                            $"rotation={state.UserRotation.eulerAngles}; " +
                            $"position={state.UserPosition}.");
                    }
                }
            }
        }
    }

    private void ApplyHeldToolAttachment(
        Transform target,
        Transform grip,
        bool shouldAttach,
        Vector3 localPosition,
        Quaternion localRotation)
    {
        HeldToolAttachment state = null;
        for (int i = 0; i < _heldToolAttachments.Count; i++)
        {
            if (_heldToolAttachments[i].Target == target ||
                (target == null && !_heldToolAttachments[i].Attached))
            {
                state = _heldToolAttachments[i];
                break;
            }
        }

        if (target == null || !shouldAttach || grip == null ||
            !grip.gameObject.activeInHierarchy)
        {
            if (state != null && state.Attached)
            {
                RestoreHeldToolAttachment(state);
            }
            return;
        }

        if (state == null)
        {
            state = new HeldToolAttachment
            {
                Target = target,
                Hand = grip == _controllerGripObjects[0]?.transform ? 0 : 1,
                UserRotation = GetBakedToolRotation(target),
                OriginalParent = target.parent,
                OriginalLocalPosition = target.localPosition,
                OriginalLocalRotation = target.localRotation,
                OriginalLocalScale = target.localScale
            };
            _heldToolAttachments.Add(state);
        }

        if (!state.Attached)
        {
            state.Attached = true;
            Plugin.Logger.LogInfo(
                $"[ControllerAttachment] attached='{GetTransformPath(target)}'; " +
                $"grip='{grip.name}'; offset={localPosition}.");
        }

        // Keep the game's hierarchy intact. Several tool canvases and native
        // interaction scripts assume their original parents; moving the model
        // in world space gives the same controller attachment without breaking
        // those assumptions.
        target.SetPositionAndRotation(
            grip.TransformPoint(localPosition + state.UserPosition),
            grip.rotation * localRotation * state.UserRotation);
    }

    private static Quaternion GetBakedToolRotation(Transform target)
    {
        string path = GetTransformPath(target);
        if (path.IndexOf("/Scanner", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return Quaternion.Euler(10.01f, 175.35f, 0.68f);
        }
        if (path.IndexOf("BaseballBat", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return Quaternion.Euler(75.37f, 0f, 0f);
        }
        if (path.IndexOf("/Tablet", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return Quaternion.Euler(31.93f, 315.61f, 209.20f);
        }
        return Quaternion.identity;
    }

    private void RestoreHeldToolAttachment(HeldToolAttachment state)
    {
        if (state == null || state.Target == null)
        {
            return;
        }

        state.Target.SetParent(state.OriginalParent, false);
        state.Target.localPosition = state.OriginalLocalPosition;
        state.Target.localRotation = state.OriginalLocalRotation;
        state.Target.localScale = state.OriginalLocalScale;
        Plugin.Logger.LogInfo(
            $"[ControllerAttachment] restored='{GetTransformPath(state.Target)}'.");
        state.Attached = false;
    }

    private void RestoreHeldToolAttachments()
    {
        foreach (HeldToolAttachment state in _heldToolAttachments)
        {
            RestoreHeldToolAttachment(state);
        }
        _heldToolAttachments.Clear();
    }

    private void PollControllerState()
    {
        if (_getLatestControllerState == null || _controllerBuffer == IntPtr.Zero ||
            _getLatestControllerState(
                _controllerBuffer,
                (uint)ControllerStateFloatCount,
                out ulong sequence) == 0 ||
            sequence == 0 || sequence == _lastControllerSequence)
        {
            return;
        }

        _lastControllerSequence = sequence;
        Marshal.Copy(
            _controllerBuffer,
            _controllerValues,
            0,
            ControllerStateFloatCount);

        bool gameplayScene = SceneManager.GetActiveScene().buildIndex == 3;
        GameplayVrBinding.SetOpenXrPauseButton(
            _controllerValues[ControllerHandStride + 21] > 0.5f,
            gameplayScene);

        int inputMask = 0;
        bool anyTracked = false;
        for (int hand = 0; hand < 2; ++hand)
        {
            int offset = hand * ControllerHandStride;
            int gripLocationFlags = Mathf.RoundToInt(_controllerValues[offset + 7]);
            int activeFlags = Mathf.RoundToInt(_controllerValues[offset + 23]);
            anyTracked |= (gripLocationFlags & 3) == 3 && activeFlags != 0;
            int shift = hand * 5;
            inputMask |= _controllerValues[offset + 20] > 0.5f ? 1 << shift : 0;
            inputMask |= _controllerValues[offset + 21] > 0.5f ? 1 << (shift + 1) : 0;
            inputMask |= _controllerValues[offset + 22] > 0.5f ? 1 << (shift + 2) : 0;
            inputMask |= _controllerValues[offset + 18] > 0.5f ? 1 << (shift + 3) : 0;
            inputMask |= _controllerValues[offset + 19] > 0.5f ? 1 << (shift + 4) : 0;
            inputMask |= _controllerValues[offset + 24] > 0.5f
                ? 1 << (10 + hand)
                : 0;
        }

        if (!_controllerTrackingLogged && anyTracked)
        {
            _controllerTrackingLogged = true;
            Vector3 leftGrip = new(
                _controllerValues[0],
                _controllerValues[1],
                -_controllerValues[2]);
            Vector3 rightGrip = new(
                _controllerValues[ControllerHandStride],
                _controllerValues[ControllerHandStride + 1],
                -_controllerValues[ControllerHandStride + 2]);
            Plugin.Logger.LogInfo(
                $"[Controllers] tracking=active-read-only; sequence={sequence}; " +
                $"leftGrip={leftGrip}; rightGrip={rightGrip}; " +
                "gameplayInput=unchanged.");
        }

        // Input-transition logging was useful while bindings were being mapped,
        // but normal trigger use can otherwise generate thousands of synchronous
        // log writes over a gameplay session.
        _lastControllerInputMask = inputMask;
    }

    private bool TryGetControllerUiScreenPosition(
        Vector3 headPosition,
        Quaternion headRotation,
        out Vector2 screenPosition)
    {
        screenPosition = default;
        _controllerUiHitValid = false;
        _controllerUiHitEquipmentRoot = null;
        _controllerUiHitEquipmentPanel = null;
        if (!_rightAimWorldValid || Screen.width <= 0 || Screen.height <= 0)
        {
            return false;
        }

        Vector3 rayOrigin = _rightAimWorldPosition;
        Vector3 rayDirection = _rightAimWorldRotation * Vector3.forward;
        float normalizedX;
        float normalizedY;
        float hitDistance;
        Vector3 hitPosition;
        Quaternion hitRotation;
        WorldSpaceCanvasPanel equipmentPanel = null;
        float equipmentHitDistance = float.MaxValue;
        Vector3 equipmentLocalHit = default;
        foreach (WorldSpaceCanvasPanel candidate in _worldSpaceCanvasPanels.Values)
        {
            if (candidate?.Source == null || candidate.GameObject == null ||
                !candidate.GameObject.activeSelf)
            {
                continue;
            }
            Transform candidateTransform = candidate.GameObject.transform;
            float denominator = Vector3.Dot(rayDirection, candidateTransform.forward);
            if (Mathf.Abs(denominator) < 0.0001f)
            {
                continue;
            }
            float distance = Vector3.Dot(
                candidateTransform.position - rayOrigin,
                candidateTransform.forward) / denominator;
            if (distance <= 0f || distance > ControllerAimRayLength ||
                distance >= equipmentHitDistance)
            {
                continue;
            }
            Vector3 localHit = candidateTransform.InverseTransformPoint(
                rayOrigin + rayDirection * distance);
            if (Mathf.Abs(localHit.x) > 0.505f || Mathf.Abs(localHit.y) > 0.505f)
            {
                continue;
            }
            equipmentPanel = candidate;
            equipmentHitDistance = distance;
            equipmentLocalHit = localHit;
        }

        if (equipmentPanel != null)
        {
            Transform panel = equipmentPanel.GameObject.transform;
            normalizedX = equipmentLocalHit.x + 0.5f;
            normalizedY = equipmentLocalHit.y + 0.5f;
            hitDistance = equipmentHitDistance;
            hitPosition = rayOrigin + rayDirection * hitDistance;
            hitRotation = panel.rotation;
            Camera eventCamera = Camera.main;
            if (eventCamera == null)
            {
                return false;
            }
            Vector3 projected = eventCamera.WorldToScreenPoint(hitPosition);
            if (projected.z <= 0f)
            {
                return false;
            }
            _controllerUiHitEquipmentRoot =
                equipmentPanel.Source.name == "Desktop Canvas" &&
                equipmentPanel.Source.transform.parent != null
                    ? equipmentPanel.Source.transform.parent
                    : equipmentPanel.Source.transform;
            _controllerUiHitEquipmentPanel = equipmentPanel;
            screenPosition = new Vector2(projected.x, projected.y);
        }
        else if (_gameplayUiPanelObject != null && _gameplayUiPanelObject.activeSelf)
        {
            Transform panel = _gameplayUiPanelObject.transform;
            Vector3 normal = panel.forward;
            float denominator = Vector3.Dot(rayDirection, normal);
            if (Mathf.Abs(denominator) < 0.0001f)
            {
                return false;
            }

            float distance =
                Vector3.Dot(panel.position - rayOrigin, normal) / denominator;
            if (distance <= 0f || distance > ControllerAimRayLength)
            {
                return false;
            }

            Vector3 localHit =
                panel.InverseTransformPoint(rayOrigin + rayDirection * distance);
            normalizedX = localHit.x + 0.5f;
            normalizedY = localHit.y + 0.5f;
            hitDistance = distance;
            hitPosition = rayOrigin + rayDirection * distance;
            hitRotation = panel.rotation;
        }
        else
        {
            Quaternion inverseHeadRotation = Quaternion.Inverse(headRotation);
            Vector3 localOrigin = inverseHeadRotation * (rayOrigin - headPosition);
            Vector3 localDirection = inverseHeadRotation * rayDirection;
            if (localDirection.z <= 0.0001f)
            {
                return false;
            }

            const float planeDistance = 2f;
            float distance = (planeDistance - localOrigin.z) / localDirection.z;
            if (distance <= 0f || distance > ControllerAimRayLength)
            {
                return false;
            }
            Vector3 localHit = localOrigin + localDirection * distance;
            float leftSlope =
                (Mathf.Tan(_viewValues[7]) + Mathf.Tan(_viewValues[18])) * 0.5f;
            float rightSlope =
                (Mathf.Tan(_viewValues[8]) + Mathf.Tan(_viewValues[19])) * 0.5f;
            float upSlope =
                (Mathf.Tan(_viewValues[9]) + Mathf.Tan(_viewValues[20])) * 0.5f;
            float downSlope =
                (Mathf.Tan(_viewValues[10]) + Mathf.Tan(_viewValues[21])) * 0.5f;
            float horizontalSlope = localHit.x / planeDistance;
            float verticalSlope = localHit.y / planeDistance;
            normalizedX = Mathf.InverseLerp(leftSlope, rightSlope, horizontalSlope);
            normalizedY = Mathf.InverseLerp(downSlope, upSlope, verticalSlope);
            hitDistance = distance;
            hitPosition = rayOrigin + rayDirection * distance;
            hitRotation = headRotation;
        }

        if (normalizedX < 0f || normalizedX > 1f ||
            normalizedY < 0f || normalizedY > 1f)
        {
            return false;
        }

        _controllerUiHitValid = true;
        _controllerUiNormalizedPosition =
            new Vector2(normalizedX, normalizedY);
        _controllerUiHitDistance = hitDistance;
        _controllerUiHitPosition = hitPosition;
        _controllerUiHitRotation = hitRotation;
        if (_controllerUiHitEquipmentRoot == null)
        {
            bool capturedOverlay = _gameplayUiPanelObject != null &&
                _gameplayUiPanelObject.activeSelf;
            screenPosition = capturedOverlay
                ? new Vector2(
                    normalizedX * GameplayUiTextureWidth,
                    normalizedY * GameplayUiTextureHeight)
                : new Vector2(
                    normalizedX * Screen.width,
                    normalizedY * Screen.height);
        }
        return true;
    }

    private void UpdateControllerUiPointerVisual(bool visible)
    {
        bool showHit = visible && _controllerUiHitValid;
        bool checkoutScanning = _checkoutInteraction != null &&
            _checkoutInteraction.State == Checkout.State.SCANNING;
        bool checkoutPaymentHandoff = _checkoutInteraction != null &&
            (_checkoutInteraction.State ==
                Checkout.State.CUSTOMER_HANDING_CASH ||
             _checkoutInteraction.State ==
                Checkout.State.CUSTOMER_HANDING_CARD);
        bool checkoutPaymentChange = _checkoutInteraction != null &&
            (_checkoutInteraction.State == Checkout.State.PAYMENT_CASH ||
             _checkoutInteraction.State == Checkout.State.CASHIER);
        LayerMask checkoutHitLayer = checkoutScanning
            ? _checkoutInteraction.m_ProductLayer
            : (_checkoutInteraction == null
                ? default
                : _checkoutInteraction.m_MoneyLayer);
        if (_rightAimWorldValid && _checkoutInteraction != null &&
            _checkoutInteraction.Enable && _checkoutInteraction.Checkout != null &&
            (checkoutScanning || checkoutPaymentHandoff || checkoutPaymentChange) &&
            Physics.Raycast(
                _rightAimWorldPosition,
                _rightAimWorldRotation * Vector3.forward,
                out RaycastHit productHit,
                _checkoutInteraction.m_MaxRaycastDistance_ForScanning,
                checkoutHitLayer,
                QueryTriggerInteraction.Collide))
        {
            showHit = true;
            _controllerUiHitValid = true;
            _controllerUiHitDistance = productHit.distance;
            _controllerUiHitPosition = productHit.point;
            _controllerUiHitRotation = Quaternion.LookRotation(
                productHit.normal.sqrMagnitude > 0.001f
                    ? productHit.normal
                    : -(_rightAimWorldRotation * Vector3.forward),
                _controllerUiReticleViewerRotation * Vector3.up);
        }
        // The captured-canvas cursor is necessarily one render behind a moving
        // controller/headset. Keep it disabled and use the world-space reticle
        // located at the actual laser-plane intersection for every UI surface.
        bool showOverlayCursor = showHit && _pricingOverlayCursorActive &&
            _controllerUiOverlayCursorObject != null;
        if (_controllerUiOverlayCursorObject != null)
        {
            _controllerUiOverlayCursorObject.SetActive(showOverlayCursor);
            if (showOverlayCursor && _controllerUiOverlayCursorRect != null)
            {
                _controllerUiOverlayCursorRect.anchorMin =
                    _controllerUiNormalizedPosition;
                _controllerUiOverlayCursorRect.anchorMax =
                    _controllerUiNormalizedPosition;
                _controllerUiOverlayCursorRect.anchoredPosition = Vector2.zero;
            }
        }
        LineRenderer rightAimLine = _controllerAimLines[1];
        if (rightAimLine != null)
        {
            float length = showHit
                ? Mathf.Max(0.02f, _controllerUiHitDistance - 0.006f)
                : ControllerAimRayLength;
            rightAimLine.SetPosition(1, Vector3.forward * length);
        }

        if (_controllerUiReticleObject != null)
        {
            _controllerUiReticleObject.SetActive(
                showHit && !showOverlayCursor);
            if (_controllerUiReticleOutlineObject != null)
            {
                _controllerUiReticleOutlineObject.SetActive(
                    showHit && !showOverlayCursor);
            }
            if (showHit && !showOverlayCursor)
            {
                Vector3 toViewer =
                    _controllerUiReticleViewerPosition - _controllerUiHitPosition;
                Vector3 viewerDirection = toViewer.sqrMagnitude > 0.0001f
                    ? toViewer.normalized
                    : -(_rightAimWorldRotation * Vector3.forward);
                Quaternion reticleRotation = toViewer.sqrMagnitude > 0.0001f
                    ? Quaternion.LookRotation(
                        -viewerDirection,
                        _controllerUiReticleViewerRotation * Vector3.up)
                    : _controllerUiHitRotation;
                _controllerUiReticleObject.transform.SetPositionAndRotation(
                    _controllerUiHitPosition + viewerDirection * 0.020f,
                    reticleRotation);
                if (_controllerUiReticleOutlineObject != null)
                {
                    _controllerUiReticleOutlineObject.transform
                        .SetPositionAndRotation(
                            _controllerUiHitPosition +
                                viewerDirection * 0.019f,
                            reticleRotation);
                }
            }
        }
    }

    private void ClearControllerUiPointer(bool sendRelease)
    {
        if (_controllerPointerData != null)
        {
            if (sendRelease && _controllerPressTarget != null)
            {
                ExecuteEvents.Execute(
                    _controllerPressTarget,
                    _controllerPointerData,
                    ExecuteEvents.pointerUpHandler);
            }
            for (int index = 0; index < _controllerHoverPath.Count; ++index)
            {
                GameObject hovered = _controllerHoverPath[index];
                if (hovered != null)
                {
                    ExecuteEvents.Execute(
                        hovered,
                        _controllerPointerData,
                        ExecuteEvents.pointerExitHandler);
                }
            }
        }
        _controllerHoverPath.Clear();
        _controllerHoverTarget = null;
        _controllerPressTarget = null;
        _controllerUiTriggerPressed = false;
        _controllerUiDirectPress = false;
        _controllerUiNativeDropdown = null;
    }

    private void ResetControllerUiPointerWithoutDispatch()
    {
        // Scene changes destroy the old menu targets before the persistent VR
        // bridge observes the new scene. Never send exit/up events through
        // wrappers that may now point at destroyed IL2CPP objects.
        _controllerHoverPath.Clear();
        _controllerHoverTarget = null;
        _controllerPressTarget = null;
        _controllerUiTriggerPressed = false;
        _controllerUiDirectPress = false;
        _controllerUiNativeDropdown = null;
        _controllerPointerData = null;
        _controllerPointerEventSystem = null;
    }

    private void SetControllerUiHover(GameObject hoverTarget)
    {
        if (_controllerHoverTarget == hoverTarget)
        {
            return;
        }

        var newPath = new List<GameObject>();
        Transform current = hoverTarget == null ? null : hoverTarget.transform;
        while (current != null)
        {
            newPath.Add(current.gameObject);
            current = current.parent;
        }

        GameObject commonRoot = null;
        for (int oldIndex = 0;
             oldIndex < _controllerHoverPath.Count && commonRoot == null;
             ++oldIndex)
        {
            GameObject oldObject = _controllerHoverPath[oldIndex];
            for (int newIndex = 0; newIndex < newPath.Count; ++newIndex)
            {
                if (oldObject == newPath[newIndex])
                {
                    commonRoot = oldObject;
                    break;
                }
            }
        }

        for (int index = 0; index < _controllerHoverPath.Count; ++index)
        {
            GameObject oldObject = _controllerHoverPath[index];
            if (oldObject == commonRoot)
            {
                break;
            }
            if (oldObject != null)
            {
                ExecuteEvents.Execute(
                    oldObject,
                    _controllerPointerData,
                    ExecuteEvents.pointerExitHandler);
            }
        }

        for (int index = 0; index < newPath.Count; ++index)
        {
            GameObject newObject = newPath[index];
            if (newObject == commonRoot)
            {
                break;
            }
            if (newObject != null)
            {
                ExecuteEvents.Execute(
                    newObject,
                    _controllerPointerData,
                    ExecuteEvents.pointerEnterHandler);
            }
        }

        _controllerHoverPath.Clear();
        _controllerHoverPath.AddRange(newPath);
        _controllerHoverTarget = hoverTarget;
    }

    private void ProcessControllerUiPointer(
        Vector3 headPosition,
        Quaternion headRotation)
    {
        _controllerUiReticleViewerPosition = headPosition;
        _controllerUiReticleViewerRotation = headRotation;
        Scene scene = SceneManager.GetActiveScene();
        if (_controllerPointerSceneHandle != scene.handle)
        {
            ResetControllerUiPointerWithoutDispatch();
            _controllerPointerSceneHandle = scene.handle;
        }
        bool interactionActive = scene.buildIndex == 1 || scene.buildIndex == 3;
        EventSystem eventSystem = EventSystem.current;
        if (!interactionActive || eventSystem == null ||
            !TryGetControllerUiScreenPosition(
                headPosition,
                headRotation,
                out Vector2 pointerPosition))
        {
            UpdateControllerUiPointerVisual(false);
            ClearControllerUiPointer(true);
            return;
        }

        UpdateControllerUiPointerVisual(true);

        if (_controllerPointerData == null ||
            _controllerPointerEventSystem != eventSystem)
        {
            // A replaced EventSystem can invalidate all of its previous
            // pointer targets even when Unity keeps the same scene handle.
            ResetControllerUiPointerWithoutDispatch();
            _controllerPointerEventSystem = eventSystem;
            _controllerPointerData = new PointerEventData(eventSystem)
            {
                pointerId = -101,
                button = PointerEventData.InputButton.Left
            };
        }

        Vector2 previousPosition = _controllerPointerData.position;
        _controllerPointerData.delta = pointerPosition - previousPosition;
        _controllerPointerData.position = pointerPosition;
        var results = new Il2CppSystem.Collections.Generic.List<RaycastResult>();
        bool preparedCapturedOverlay =
            _controllerUiHitEquipmentRoot == null &&
            _gameplayUiPanelObject != null &&
            _gameplayUiPanelObject.activeSelf;
        if (preparedCapturedOverlay)
        {
            PrepareCapturedOverlayForPointerRaycast();
        }
        try
        {
            eventSystem.RaycastAll(_controllerPointerData, results);
        }
        finally
        {
            if (preparedCapturedOverlay)
            {
                RestoreOverlayCanvases();
                Canvas.ForceUpdateCanvases();
            }
        }

        GameObject hoverTarget = null;
        RaycastResult currentRaycast = null;
        for (int index = 0; index < results.Count; ++index)
        {
            RaycastResult candidate = results[index];
            if (candidate != null && candidate.gameObject != null &&
                IsAllowedControllerUiRaycastTarget(candidate.gameObject))
            {
                hoverTarget = candidate.gameObject;
                currentRaycast = candidate;
                break;
            }
        }
        if (!_controllerUiFirstRaycastLogged)
        {
            _controllerUiFirstRaycastLogged = true;
            Plugin.Logger.LogInfo(
                $"[ControllerUI] firstRaycast; screen={pointerPosition}; " +
                $"resultCount={results.Count}; " +
                $"target='{(hoverTarget == null ? "<none>" : hoverTarget.name)}'.");
        }
        if (currentRaycast != null)
        {
            _controllerPointerData.pointerCurrentRaycast = currentRaycast;
        }

        LogComputerUiDiagnostics(results, pointerPosition, hoverTarget);

        if (_controllerHoverTarget != hoverTarget)
        {
            SetControllerUiHover(hoverTarget);
            if (_controllerHoverTarget != null)
            {
                if (!_controllerUiFirstHoverLogged)
                {
                    _controllerUiFirstHoverLogged = true;
                    Plugin.Logger.LogInfo(
                        $"[ControllerUI] firstHover='{_controllerHoverTarget.name}'; " +
                        $"screen={pointerPosition}; hand=right; " +
                        "interaction=ui-click-handlers-only.");
                }
            }
        }

        if (!ProcessComputerDropdownNavigation())
        {
            ProcessComputerThumbstickScroll();
        }

        float trigger = _controllerValues[ControllerHandStride + 18];
        if (!_controllerUiTriggerPressed && trigger >= 0.75f)
        {
            _controllerUiTriggerPressed = true;
            _controllerPointerData.pressPosition = pointerPosition;
            if (currentRaycast != null)
            {
                _controllerPointerData.pointerPressRaycast = currentRaycast;
            }
            _controllerPressTarget = _controllerHoverTarget == null
                ? null
                : ExecuteEvents.GetEventHandler<IPointerClickHandler>(
                    _controllerHoverTarget);
            _controllerUiDirectPress =
                TryInvokeComputerDropdownControl(pointerPosition) ||
                TryBeginComputerDropdownNavigation(_controllerPressTarget) ||
                TryInvokeNativePricingControl(_controllerHoverTarget);
            if (Time.unscaledTime < _controllerUiPostDropdownDiagnosticUntil)
            {
                Plugin.Logger.LogInfo(
                    $"[ControllerUI][PostDropdown] press hover=" +
                    $"'{GetTransformPath(_controllerHoverTarget == null ? null : _controllerHoverTarget.transform)}'; " +
                    $"handler='{GetTransformPath(_controllerPressTarget == null ? null : _controllerPressTarget.transform)}'; " +
                    $"direct={_controllerUiDirectPress}.");
            }
            if (_controllerUiDirectPress)
            {
                _controllerPressTarget = null;
            }
            else if (_controllerPressTarget != null)
            {
                ExecuteEvents.Execute(
                    _controllerPressTarget,
                    _controllerPointerData,
                    ExecuteEvents.pointerDownHandler);
            }
        }
        else if (_controllerUiTriggerPressed && trigger <= 0.25f)
        {
            _controllerUiTriggerPressed = false;
            if (_controllerPressTarget != null)
            {
                ExecuteEvents.Execute(
                    _controllerPressTarget,
                    _controllerPointerData,
                    ExecuteEvents.pointerUpHandler);
                GameObject clickTarget = _controllerHoverTarget == null
                    ? null
                    : ExecuteEvents.GetEventHandler<IPointerClickHandler>(
                        _controllerHoverTarget);
                if (clickTarget == _controllerPressTarget)
                {
                    bool externalComputerClick = IsComputerDesktopOpen() &&
                        _controllerUiHitEquipmentRoot != null &&
                        !clickTarget.transform.IsChildOf(
                            _controllerUiHitEquipmentRoot);
                    __Project__.Scripts.UI.Popups.GridSystemInfoCanvas
                        tutorialCanvas =
                            GridTutorialPopupGuard.PermitControllerClick(
                                clickTarget);
                    if (tutorialCanvas != null)
                    {
                        // The generic IL2CPP pointer-click dispatcher asserts
                        // on this popup's Close listener. Its native Close
                        // operation resolves to the guarded Show state, so
                        // perform that exact state transition directly after
                        // the already-completed pointer-up.
                        tutorialCanvas.Show = false;
                        Plugin.Logger.LogInfo(
                            "[TutorialVR] explicit controller OK applied " +
                            "through GridSystemInfoCanvas.Show=false.");
                    }
                    else
                    {
                        ExecuteEvents.Execute(
                            clickTarget,
                            _controllerPointerData,
                            ExecuteEvents.pointerClickHandler);
                    }
                    if (!_controllerUiFirstClickLogged)
                    {
                        _controllerUiFirstClickLogged = true;
                        Plugin.Logger.LogInfo(
                            $"[ControllerUI] firstClick='{clickTarget.name}'; " +
                            "trigger=right; dispatch=pointer-down-up-click.");
                    }
                    if (externalComputerClick)
                    {
                        // Dropdown selection/collapse can destroy or hide the
                        // temporary popup hierarchy during its click callback.
                        // Drop every cached wrapper without dispatching into
                        // those stale IL2CPP objects; the next frame rebuilds
                        // the pointer against the normal computer canvas.
                        ResetControllerUiPointerWithoutDispatch();
                    }
                }
            }
            _controllerPressTarget = null;
            _controllerUiDirectPress = false;
            if (Time.unscaledTime < _controllerUiPostDropdownDiagnosticUntil)
            {
                Plugin.Logger.LogInfo(
                    "[ControllerUI][PostDropdown] trigger release completed.");
            }
        }
    }

    private void LogComputerUiDiagnostics(
        Il2CppSystem.Collections.Generic.List<RaycastResult> results,
        Vector2 pointerPosition,
        GameObject hoverTarget)
    {
        // Full dropdown/raycast enumeration is intentionally disabled in normal
        // builds now that the popup-free computer selectors are working.
        const bool diagnosticsEnabled = false;
        if (!diagnosticsEnabled || !IsComputerDesktopOpen() ||
            Time.unscaledTime < _nextComputerUiDiagnosticAt)
        {
            return;
        }
        _nextComputerUiDiagnosticAt = Time.unscaledTime + 0.5f;

        try
        {
            int resultCount = results == null ? 0 : results.Count;
            int loggedCount = Mathf.Min(resultCount, 8);
            var hitDescriptions = new List<string>();
            for (int index = 0; index < loggedCount; ++index)
            {
                RaycastResult result = results[index];
                GameObject target = result == null ? null : result.gameObject;
                if (target == null)
                {
                    hitDescriptions.Add($"{index}:<null>");
                    continue;
                }

                GameObject clickHandler =
                    ExecuteEvents.GetEventHandler<IPointerClickHandler>(target);
                GameObject downHandler =
                    ExecuteEvents.GetEventHandler<IPointerDownHandler>(target);
                hitDescriptions.Add(
                    $"{index}:'{GetTransformPath(target.transform)}'" +
                    $"/click='{(clickHandler == null ? "<none>" : GetTransformPath(clickHandler.transform))}'" +
                    $"/down='{(downHandler == null ? "<none>" : GetTransformPath(downHandler.transform))}'" +
                    $"/allowed={IsAllowedControllerUiRaycastTarget(target)}" +
                    $"/depth={result.depth}/order={result.sortingOrder}");
            }

            TMP_Dropdown[] dropdowns = FindObjectsOfType<TMP_Dropdown>(true);
            var dropdownDescriptions = new List<string>();
            foreach (TMP_Dropdown dropdown in dropdowns)
            {
                if (dropdown == null ||
                    (!dropdown.gameObject.activeInHierarchy && !dropdown.IsExpanded))
                {
                    continue;
                }
                dropdownDescriptions.Add(
                    $"'{GetTransformPath(dropdown.transform)}'" +
                    $"/expanded={dropdown.IsExpanded}" +
                    $"/interactable={dropdown.interactable}" +
                    $"/value={dropdown.value}" +
                    $"/templateActive={(dropdown.template != null && dropdown.template.gameObject.activeInHierarchy)}");
            }

            Plugin.Logger.LogInfo(
                $"[ControllerUI][ComputerDiag] pointer={pointerPosition}; " +
                $"equipmentRoot='{GetTransformPath(_controllerUiHitEquipmentRoot)}'; " +
                $"hover='{GetTransformPath(hoverTarget == null ? null : hoverTarget.transform)}'; " +
                $"press='{GetTransformPath(_controllerPressTarget == null ? null : _controllerPressTarget.transform)}'; " +
                $"trigger={_controllerValues[ControllerHandStride + 18]:F2}; " +
                $"results={resultCount}; hits=[{string.Join(" | ", hitDescriptions)}]; " +
                $"dropdowns=[{string.Join(" | ", dropdownDescriptions)}].");
        }
        catch (Exception exception)
        {
            Plugin.Logger.LogWarning(
                $"[ControllerUI][ComputerDiag] trace failed: {exception.Message}");
        }
    }

    private void CleanupComputerDropdownArtifacts()
    {
        if (_controllerUiDropdownCleanupFrames <= 0)
        {
            return;
        }

        bool anyExpanded = false;
        foreach (TMP_Dropdown dropdown in FindObjectsOfType<TMP_Dropdown>(true))
        {
            if (dropdown != null && dropdown.IsExpanded)
            {
                anyExpanded = true;
                break;
            }
        }
        if (anyExpanded)
        {
            // TMP_Dropdown.Hide uses a fade/close transition and continues to
            // report IsExpanded during that interval. Preserve the cleanup
            // budget until the generated hierarchy is genuinely closed.
            return;
        }

        --_controllerUiDropdownCleanupFrames;

        int disabledArtifacts = 0;
        foreach (Transform candidate in FindObjectsOfType<Transform>(true))
        {
            if (candidate == null || !candidate.gameObject.activeSelf)
            {
                continue;
            }
            string path = GetTransformPath(candidate);
            bool marketComputerPath = path.IndexOf(
                "/Computer &&/Screen/Market App/",
                StringComparison.OrdinalIgnoreCase) >= 0;
            bool dropdownArtifact =
                candidate.name.Equals(
                    "Blocker", StringComparison.OrdinalIgnoreCase) ||
                candidate.name.Equals(
                    "Dropdown List", StringComparison.OrdinalIgnoreCase);
            if (!marketComputerPath || !dropdownArtifact)
            {
                continue;
            }
            candidate.gameObject.SetActive(false);
            ++disabledArtifacts;
        }

        EventSystem currentEventSystem = EventSystem.current;
        if (currentEventSystem != null &&
            currentEventSystem.currentSelectedGameObject != null)
        {
            string selectedPath = GetTransformPath(
                currentEventSystem.currentSelectedGameObject.transform);
            if (selectedPath.IndexOf(
                    "Dropdown", StringComparison.OrdinalIgnoreCase) >= 0 ||
                selectedPath.IndexOf(
                    "/Blocker", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                currentEventSystem.SetSelectedGameObject(null);
            }
        }

        if (disabledArtifacts > 0 || _controllerUiDropdownCleanupFrames == 0)
        {
            Plugin.Logger.LogInfo(
                $"[ControllerUI][DropdownNative] post-close cleanup; " +
                $"disabledArtifacts={disabledArtifacts}; " +
                $"framesRemaining={_controllerUiDropdownCleanupFrames}.");
        }
    }

    private bool TryInvokeComputerDropdownControl(Vector2 pointerPosition)
    {
        if (!IsComputerDesktopOpen())
        {
            return false;
        }

        if (_controllerUiNativeDropdown != null)
        {
            TMP_Dropdown confirmedDropdown = _controllerUiNativeDropdown;
            SetComputerDropdownSelectorCaption(confirmedDropdown, false);
            _controllerUiNativeDropdown = null;
            _controllerUiDropdownStickReleased = true;
            Plugin.Logger.LogInfo(
                $"[ControllerUI][DropdownNative] selector confirmed " +
                $"'{GetTransformPath(confirmedDropdown.transform)}'; " +
                $"value={confirmedDropdown.value}; pointer={pointerPosition}.");
            return true;
        }

        foreach (TMP_Dropdown dropdown in FindObjectsOfType<TMP_Dropdown>(true))
        {
            if (dropdown == null || !dropdown.IsExpanded)
            {
                continue;
            }

            // Generated TMP option geometry is not in the computer panel's
            // pointer coordinate system. Right-stick navigation has already
            // written the intended native value; trigger is confirmation only.
            int confirmedValue = dropdown.value;
            dropdown.Hide();
            Canvas.ForceUpdateCanvases();
            _controllerUiDropdownCleanupFrames = 4;
            _controllerUiPostDropdownDiagnosticUntil =
                Time.unscaledTime + 15f;
            Plugin.Logger.LogInfo(
                $"[ControllerUI][DropdownNative] confirmed " +
                $"'{GetTransformPath(dropdown.transform)}'; " +
                $"value={confirmedValue}; pointer={pointerPosition}.");
            return true;
        }
        return false;
    }

    private bool TryBeginComputerDropdownNavigation(GameObject pressTarget)
    {
        if (!IsComputerDesktopOpen() || pressTarget == null ||
            _controllerUiNativeDropdown != null)
        {
            return false;
        }

        TMP_Dropdown dropdown = pressTarget.GetComponent<TMP_Dropdown>() ??
            pressTarget.GetComponentInParent<TMP_Dropdown>(true);
        if (dropdown == null || !dropdown.interactable ||
            dropdown.IsExpanded)
        {
            return false;
        }

        string path = GetTransformPath(dropdown.transform);
        bool supportedComputerApp =
            path.IndexOf(
                "/Computer &&/Screen/Market App/",
                StringComparison.OrdinalIgnoreCase) >= 0 ||
            path.IndexOf(
                "/Computer &&/Screen/Management App/",
                StringComparison.OrdinalIgnoreCase) >= 0 ||
            path.IndexOf(
                "/Computer &&/Screen/Pricing App/",
                StringComparison.OrdinalIgnoreCase) >= 0;
        if (!supportedComputerApp)
        {
            return false;
        }

        _controllerUiNativeDropdown = dropdown;
        _controllerUiDropdownStickReleased = true;
        if (dropdown.captionText != null)
        {
            _controllerUiNativeDropdownCaptionColor =
                dropdown.captionText.color;
        }
        SetComputerDropdownSelectorCaption(dropdown, true);
        Plugin.Logger.LogInfo(
            $"[ControllerUI][DropdownNative] selector entered " +
            $"'{path}'; value={dropdown.value}; generated popup suppressed.");
        return true;
    }

    private void SetComputerDropdownSelectorCaption(
        TMP_Dropdown dropdown,
        bool selectorActive)
    {
        if (dropdown?.captionText == null)
        {
            return;
        }

        dropdown.RefreshShownValue();
        if (!selectorActive)
        {
            dropdown.captionText.color =
                _controllerUiNativeDropdownCaptionColor;
            return;
        }

        string optionText = dropdown.value >= 0 &&
            dropdown.value < dropdown.options.Count
                ? dropdown.options[dropdown.value]?.text ??
                    $"option {dropdown.value}"
                : $"option {dropdown.value}";
        dropdown.captionText.text = $"< {optionText} >";
        dropdown.captionText.color = Color.black;
    }

    // Retained temporarily as diagnostic evidence for the generated TMP list;
    // it is deliberately not used for controller interaction.
    private bool TryInvokeComputerDropdownControlLegacy(Vector2 pointerPosition)
    {
        if (!IsComputerDesktopOpen())
        {
            return false;
        }

        TMP_Dropdown expandedDropdown = null;
        TMP_Dropdown[] dropdowns = FindObjectsOfType<TMP_Dropdown>(true);
        foreach (TMP_Dropdown dropdown in dropdowns)
        {
            if (dropdown != null && dropdown.IsExpanded)
            {
                expandedDropdown = dropdown;
                break;
            }
        }
        if (expandedDropdown == null)
        {
            return false;
        }

        // The computer is a captured texture on a world panel. Map generated
        // dropdown rows into that panel's normalized plane instead of asking
        // the restored source canvas/event camera for screen coordinates.
        WorldSpaceCanvasPanel equipmentPanel = _controllerUiHitEquipmentPanel;
        if (equipmentPanel?.GameObject == null)
        {
            return true;
        }
        Transform panelTransform = equipmentPanel.GameObject.transform;
        Vector2 panelPointer = _controllerUiNormalizedPosition;
        string dropdownPath = GetTransformPath(expandedDropdown.transform);
        Toggle selectedToggle = null;
        float selectedArea = float.MaxValue;
        Toggle nearestToggle = null;
        Vector2 nearestCenter = default;
        float nearestDistanceSquared = float.MaxValue;
        int activeToggleCount = 0;
        Canvas.ForceUpdateCanvases();
        Toggle[] toggles = FindObjectsOfType<Toggle>(true);
        foreach (Toggle toggle in toggles)
        {
            if (toggle == null || !toggle.isActiveAndEnabled ||
                !toggle.gameObject.activeInHierarchy)
            {
                continue;
            }

            string path = GetTransformPath(toggle.transform);
            if (!path.StartsWith(
                    dropdownPath + "/Dropdown List/",
                    StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            ++activeToggleCount;

            // IL2CPP exposes toggle.transform through a base Transform wrapper;
            // a managed `as RectTransform` cast returns null even though these
            // generated option objects do have RectTransforms.
            RectTransform rect = toggle.GetComponent<RectTransform>();
            if (rect == null)
            {
                continue;
            }
            var worldCorners = new Vector3[4];
            rect.GetWorldCorners(worldCorners);
            Vector2 minimum = new(float.MaxValue, float.MaxValue);
            Vector2 maximum = new(float.MinValue, float.MinValue);
            for (int cornerIndex = 0; cornerIndex < worldCorners.Length;
                 ++cornerIndex)
            {
                Vector3 localCorner = panelTransform.InverseTransformPoint(
                    worldCorners[cornerIndex]);
                Vector2 normalizedCorner = new(
                    localCorner.x + 0.5f,
                    localCorner.y + 0.5f);
                minimum = Vector2.Min(minimum, normalizedCorner);
                maximum = Vector2.Max(maximum, normalizedCorner);
            }
            Vector2 panelCenter = (minimum + maximum) * 0.5f;
            float distanceSquared = (panelCenter - panelPointer).sqrMagnitude;
            if (distanceSquared < nearestDistanceSquared)
            {
                nearestDistanceSquared = distanceSquared;
                nearestToggle = toggle;
                nearestCenter = panelCenter;
            }

            if (panelPointer.x < minimum.x || panelPointer.x > maximum.x ||
                panelPointer.y < minimum.y || panelPointer.y > maximum.y)
            {
                continue;
            }

            float area = Mathf.Abs(
                (maximum.x - minimum.x) * (maximum.y - minimum.y));
            if (area < selectedArea)
            {
                selectedArea = area;
                selectedToggle = toggle;
            }
        }

        // The game's generated TMP option list is visible in the computer's
        // render texture but its option rectangles never contain either valid
        // pointer coordinate and never enter EventSystem.RaycastAll. Its live
        // option centers are still ordered and spatially distinct, so use the
        // closest generated row as the deterministic fallback.
        if (selectedToggle == null)
        {
            selectedToggle = nearestToggle;
        }

        if (selectedToggle != null)
        {
            string optionName = selectedToggle.gameObject.name;
            int optionIndex = -1;
            int itemPrefix = optionName.IndexOf(
                "Item ", StringComparison.OrdinalIgnoreCase);
            int itemSuffix = itemPrefix < 0
                ? -1
                : optionName.IndexOf(':', itemPrefix + 5);
            if (itemPrefix >= 0 && itemSuffix > itemPrefix + 5)
            {
                if (!int.TryParse(
                    optionName.Substring(
                        itemPrefix + 5,
                        itemSuffix - itemPrefix - 5),
                    out optionIndex))
                {
                    optionIndex = -1;
                }
            }
            if (optionIndex < 0 || optionIndex >= expandedDropdown.options.Count)
            {
                Plugin.Logger.LogWarning(
                    $"[ControllerUI][DropdownDirect] invalid option index for " +
                    $"'{optionName}'; leaving dropdown open.");
                return true;
            }

            // Write the real dropdown value rather than toggling the generated
            // row object. The value setter invokes the game's filter callback;
            // Hide then owns generated-list/blocker cleanup exactly once.
            expandedDropdown.value = optionIndex;
            expandedDropdown.RefreshShownValue();
            expandedDropdown.Hide();
            Plugin.Logger.LogInfo(
                $"[ControllerUI][DropdownDirect] selected=" +
                $"'{GetTransformPath(selectedToggle.transform)}'; " +
                $"optionIndex={optionIndex}; panelPointer={panelPointer}; " +
                $"nearestCenter={nearestCenter}; " +
                $"nearestDistance={Mathf.Sqrt(nearestDistanceSquared):F4}; " +
                $"activeToggles={activeToggleCount}.");
            Canvas.ForceUpdateCanvases();
        }
        else
        {
            Plugin.Logger.LogInfo(
                $"[ControllerUI][DropdownDirect] no option rect contained " +
                $"panelPointer={panelPointer}; " +
                $"activeToggles={activeToggleCount}; leaving dropdown open.");
        }
        return true;
    }

    private bool IsAllowedControllerUiRaycastTarget(GameObject target)
    {
        if (target == null || _controllerUiHitEquipmentRoot == null ||
            target.transform.IsChildOf(_controllerUiHitEquipmentRoot))
        {
            return target != null;
        }

        if (IsComputerDesktopOpen())
        {
            // Expanded computer dropdowns and their blockers are placed on a
            // root canvas outside the equipment hierarchy. During computer
            // use, EventSystem ordering is the authoritative source: accept
            // its top result even when the game uses unexpected object names.
            if (!_controllerUiDropdownLogged)
            {
                _controllerUiDropdownLogged = true;
                Plugin.Logger.LogInfo(
                    $"[ControllerUI] external computer UI target admitted: " +
                    $"'{GetTransformPath(target.transform)}'.");
            }
            return true;
        }

        return false;
    }

    private bool ProcessComputerDropdownNavigation()
    {
        if (!IsComputerDesktopOpen())
        {
            _controllerUiDropdownStickReleased = true;
            return false;
        }

        TMP_Dropdown expandedDropdown = _controllerUiNativeDropdown;
        if (expandedDropdown == null || !expandedDropdown.interactable ||
            !expandedDropdown.gameObject.activeInHierarchy)
        {
            _controllerUiNativeDropdown = null;
            _controllerUiDropdownStickReleased = true;
            return false;
        }

        float vertical = _controllerValues[ControllerHandStride + 17];
        if (Mathf.Abs(vertical) <= 0.35f)
        {
            _controllerUiDropdownStickReleased = true;
            return true;
        }
        if (!_controllerUiDropdownStickReleased ||
            expandedDropdown.options == null ||
            expandedDropdown.options.Count == 0)
        {
            return true;
        }

        _controllerUiDropdownStickReleased = false;
        int optionCount = expandedDropdown.options.Count;
        int direction = vertical > 0f ? -1 : 1;
        int nextValue = (expandedDropdown.value + direction + optionCount) %
            optionCount;
        expandedDropdown.value = nextValue;
        expandedDropdown.RefreshShownValue();
        SetComputerDropdownSelectorCaption(expandedDropdown, true);
        Canvas.ForceUpdateCanvases();
        string optionText = expandedDropdown.options[nextValue]?.text ??
            $"option {nextValue}";
        Plugin.Logger.LogInfo(
            $"[ControllerUI][DropdownNative] navigated " +
            $"'{GetTransformPath(expandedDropdown.transform)}'; " +
            $"value={nextValue}; label='{optionText}'.");
        return true;
    }

    private void ProcessComputerThumbstickScroll()
    {
        float vertical = _controllerValues[ControllerHandStride + 17];
        const float deadzone = 0.25f;
        if (!IsComputerDesktopOpen() || Mathf.Abs(vertical) <= deadzone ||
            _controllerPointerData == null || _controllerHoverTarget == null)
        {
            _nextControllerUiScrollAt = 0f;
            return;
        }

        GameObject scrollTarget = ExecuteEvents.GetEventHandler<IScrollHandler>(
            _controllerHoverTarget);
        if (scrollTarget == null)
        {
            return;
        }

        float normalized = Mathf.InverseLerp(deadzone, 1f, Mathf.Abs(vertical));
        ScrollRect scrollRect = scrollTarget.GetComponent<ScrollRect>() ??
            scrollTarget.GetComponentInParent<ScrollRect>(true);
        if (scrollRect != null && scrollRect.vertical)
        {
            const float normalizedUnitsPerSecond = 0.35f;
            scrollRect.verticalNormalizedPosition = Mathf.Clamp01(
                scrollRect.verticalNormalizedPosition +
                vertical * normalizedUnitsPerSecond * Time.unscaledDeltaTime);
            scrollRect.StopMovement();
            _nextControllerUiScrollAt = 0f;
        }
        else
        {
            // Some computer apps expose a custom scroll handler instead of a
            // ScrollRect. Keep that fallback deliberately small and slow.
            if (_nextControllerUiScrollAt > 0f &&
                Time.unscaledTime < _nextControllerUiScrollAt)
            {
                return;
            }
            _nextControllerUiScrollAt = Time.unscaledTime + 0.12f;
            _controllerPointerData.scrollDelta = new Vector2(
                0f,
                Mathf.Sign(vertical) * Mathf.Lerp(0.05f, 0.15f, normalized));
            ExecuteEvents.Execute(
                scrollTarget,
                _controllerPointerData,
                ExecuteEvents.scrollHandler);
            _controllerPointerData.scrollDelta = Vector2.zero;
        }

        if (!_controllerUiScrollLogged)
        {
            _controllerUiScrollLogged = true;
            Plugin.Logger.LogInfo(
                $"[ControllerUI] right-stick scrolling dispatched to " +
                $"'{GetTransformPath(scrollTarget.transform)}'.");
        }
    }

    private static bool TryInvokeNativePricingControl(GameObject clickTarget)
    {
        if (clickTarget == null)
        {
            return false;
        }

        TerminalButton terminalButton =
            clickTarget.GetComponentInParent<TerminalButton>(true);
        if (terminalButton != null && terminalButton.isActiveAndEnabled)
        {
            PosTerminal terminal = terminalButton.m_PosTerminal;
            OnboardingManager onboarding =
                FindObjectOfType<OnboardingManager>(true);
            if (onboarding != null &&
                onboarding.Step == OnboardingManager.InteractWithCardReader)
            {
                onboarding.FinishStep(OnboardingManager.InteractWithCardReader);
                Plugin.Logger.LogInfo(
                    "[TutorialVR] native InteractWithCardReader onboarding " +
                    "step completed from controller POS input.");
            }

            if (terminal != null && !terminal.m_isPosInteracted)
            {
                CheckoutInteraction checkout =
                    FindObjectOfType<CheckoutInteraction>(true);
                if (checkout != null && checkout.Enable &&
                    checkout.Checkout != null)
                {
                    checkout.InteractWithPosTerminal();
                    // The mirrored card-reader canvas does not pass through the
                    // terminal's physical collider, so the game's native method
                    // can leave this tutorial state unset even though the POS is
                    // visibly active and accepting input.
                    terminal.m_isPosInteracted = true;
                    checkout.Checkout.PosInteraction = true;
                    Plugin.Logger.LogInfo(
                        "[CheckoutVR] native POS-terminal interaction invoked " +
                        "before controller keypad input.");
                }
            }

            TMP_Text terminalLabel =
                terminalButton.GetComponentInChildren<TMP_Text>(true);
            string terminalText =
                terminalLabel == null || terminalLabel.text == null
                    ? string.Empty
                    : terminalLabel.text.Trim();
            bool numericCharacter = terminalText.Length == 1 &&
                (char.IsDigit(terminalText[0]) || terminalText[0] == '.' ||
                 terminalText[0] == ',');
            if (numericCharacter)
            {
                string character = terminalText == "," ? "." : terminalText;
                terminalButton.AddChar(character);
                Plugin.Logger.LogInfo(
                    $"[CheckoutVR] POS character '{character}' dispatched " +
                    $"through TerminalButton.AddChar from '{clickTarget.name}'.");
                return true;
            }
        }

        NumpadKey key = clickTarget.GetComponentInParent<NumpadKey>(true);
        if (key != null && key.isActiveAndEnabled)
        {
            NumpadSystem numpad = key.m_Numpad;
            string keyName = key.name.ToLowerInvariant();
            if (numpad != null &&
                (keyName.Contains("point") || keyName.Contains("dot") ||
                 keyName.Contains("decimal")))
            {
                numpad.PressPoint();
            }
            else if (numpad != null &&
                     (keyName.Contains("back") || keyName.Contains("delete")))
            {
                numpad.Backspace();
            }
            else if (numpad != null)
            {
                numpad.PressNumber(key.m_Value);
            }
            else
            {
                key.CallEvent();
            }
            Plugin.Logger.LogInfo(
                $"[PricingVR] native keypad input applied for " +
                $"'{clickTarget.name}'; value={key.m_Value}.");
            return true;
        }

        NumpadKeyButton keyButton =
            clickTarget.GetComponentInParent<NumpadKeyButton>(true);
        if (keyButton != null && keyButton.isActiveAndEnabled)
        {
            keyButton.OnButtonClicked();
            Plugin.Logger.LogInfo(
                $"[PricingVR] native NumpadKeyButton event invoked for " +
                $"'{clickTarget.name}'.");
            return true;
        }


        SettingPriceCanvas priceCanvas =
            FindObjectOfType<SettingPriceCanvas>(true);
        Button button = clickTarget.GetComponentInParent<Button>(true);
        if (priceCanvas != null && priceCanvas.Show &&
            priceCanvas.m_Menu != null && button != null &&
            button.transform.IsChildOf(priceCanvas.m_Menu.transform))
        {
            priceCanvas.SetPriceGamepad();
            if (priceCanvas.Show)
            {
                priceCanvas.CloseMenu();
            }
            Plugin.Logger.LogInfo(
                $"[PricingVR] native price commit invoked from " +
                $"'{clickTarget.name}'.");
            return true;
        }
        return false;
    }

    private bool TryInvokeNativePosTerminalControl()
    {
        if (!_rightAimWorldValid || _checkoutInteraction == null ||
            !_checkoutInteraction.Enable ||
            _checkoutInteraction.State != Checkout.State.PAYMENT_CREDIT_CARD)
        {
            return false;
        }

        PosTerminal terminal = FindObjectOfType<PosTerminal>(true);
        if (terminal == null || terminal.m_Buttons == null)
        {
            return false;
        }

        Vector3 rayOrigin = _rightAimWorldPosition;
        Vector3 rayDirection = _rightAimWorldRotation * Vector3.forward;
        Button nearestButton = null;
        float nearestPerpendicular = 0.10f;
        float nearestAlongRay = float.MaxValue;
        int nearestIndex = -1;
        for (int index = 0; index < terminal.m_Buttons.Length; ++index)
        {
            Button button = terminal.m_Buttons[index];
            if (button == null || !button.isActiveAndEnabled ||
                !button.gameObject.activeInHierarchy)
            {
                continue;
            }

            Vector3 toButton = button.transform.position - rayOrigin;
            float alongRay = Vector3.Dot(toButton, rayDirection);
            if (alongRay <= 0f || alongRay > ControllerAimRayLength)
            {
                continue;
            }

            float perpendicular = Vector3.Distance(
                button.transform.position,
                rayOrigin + rayDirection * alongRay);
            if (perpendicular < nearestPerpendicular ||
                (Mathf.Approximately(perpendicular, nearestPerpendicular) &&
                 alongRay < nearestAlongRay))
            {
                nearestPerpendicular = perpendicular;
                nearestAlongRay = alongRay;
                nearestButton = button;
                nearestIndex = index;
            }
        }

        if (nearestButton == null || nearestButton.onClick == null)
        {
            return false;
        }

        TMP_Text label = nearestButton.GetComponentInChildren<TMP_Text>(true);
        string labelText = label == null || label.text == null
            ? string.Empty
            : label.text.Trim();
        if (labelText.Length == 1 && char.IsDigit(labelText[0]))
        {
            terminal.AddChar(labelText);
        }
        else
        {
            nearestButton.onClick.Invoke();
        }
        Plugin.Logger.LogInfo(
            $"[CheckoutVR] POS terminal button index={nearestIndex}; " +
            $"name='{nearestButton.name}'; label='{labelText}'; " +
            $"offset={nearestPerpendicular:F3}m; " +
            $"dispatch={(labelText.Length == 1 && char.IsDigit(labelText[0]) ? "AddChar" : "onClick")}.");
        return true;
    }

    private void PrepareCapturedOverlayForPointerRaycast()
    {
        if (_gameplayUiCaptureCamera == null)
        {
            return;
        }

        for (int index = 0; index < _overlayCanvases.Length; ++index)
        {
            Canvas canvas = _overlayCanvases[index];
            if (canvas == null)
            {
                continue;
            }
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = _gameplayUiCaptureCamera;
            canvas.planeDistance = 1f;
        }
        Canvas.ForceUpdateCanvases();
    }

    public void LateUpdate()
    {
        if (_getLatestViews == null || _viewBuffer == IntPtr.Zero)
        {
            return;
        }

        PollControllerState();

        Camera mainCamera = Camera.main;
        if (mainCamera == null ||
            mainCamera == _sourceCameras[0] ||
            mainCamera == _sourceCameras[1])
        {
            GameplayVrBinding.SetOpenXrLocomotion(
                Vector2.zero,
                Quaternion.identity,
                false);
            SetControllerVisualsActive(false);
            for (int eye = 0; eye < 2; ++eye)
            {
                if (_sourceCameras[eye] != null)
                {
                    _sourceCameras[eye].enabled = false;
                }
            }
            return;
        }

        if (_getLatestViews(
                _viewBuffer,
                (uint)StereoViewFloatCount,
                out ulong sequence) == 0 ||
            sequence == 0)
        {
            GameplayVrBinding.SetOpenXrLocomotion(
                Vector2.zero,
                Quaternion.identity,
                false);
            SetControllerVisualsActive(false);
            return;
        }

        Marshal.Copy(_viewBuffer, _viewValues, 0, StereoViewFloatCount);
        _lastViewSequence = sequence;

        int bindingVersion = GameplayVrBinding.BindingVersion;
        if (_lastBindingVersion != bindingVersion)
        {
            _lastBindingVersion = bindingVersion;
            _trackingOriginCaptured = false;
            _firstStereoRenderLogged = false;
        }

        Vector3[] positions = new Vector3[2];
        Quaternion[] rotations = new Quaternion[2];
        for (int eye = 0; eye < 2; ++eye)
        {
            int offset = eye * 11;
            positions[eye] = new Vector3(
                _viewValues[offset + 0],
                _viewValues[offset + 1],
                -_viewValues[offset + 2]);
            rotations[eye] = new Quaternion(
                -_viewValues[offset + 3],
                -_viewValues[offset + 4],
                _viewValues[offset + 5],
                _viewValues[offset + 6]);
        }

        if (!_trackingOriginCaptured)
        {
            _trackingOriginCaptured = true;
            _trackingOriginPosition = (positions[0] + positions[1]) * 0.5f;
            Quaternion centerRotation = Quaternion.Slerp(rotations[0], rotations[1], 0.5f);
            Vector3 levelForward = centerRotation * Vector3.forward;
            levelForward.y = 0.0f;
            _trackingOriginRotation = levelForward.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(levelForward.normalized, Vector3.up)
                : Quaternion.identity;
            Plugin.Logger.LogInfo(
                $"[Stereo] trackingOrigin=captured; sequence={_lastViewSequence}; rotationMode=yaw-only.");
        }

        Quaternion inverseOriginRotation = Quaternion.Inverse(_trackingOriginRotation);
        bool gameplayViewBaseAvailable = GameplayVrBinding.TryGetViewBase(
            mainCamera,
            out Vector3 viewBasePosition,
            out Quaternion viewBaseRotation);
        Quaternion levelViewBaseRotation = GetLevelRotation(viewBaseRotation);
        UpdateControllerVisuals(
            inverseOriginRotation,
            viewBasePosition,
            levelViewBaseRotation,
            gameplayViewBaseAvailable);
        _scheduledViewSequence = sequence;
        _timingMainCamera = mainCamera;
        _scheduledSceneHandle = SceneManager.GetActiveScene().handle;

        for (int eye = 0; eye < 2; ++eye)
        {
            int offset = eye * 11;
            Camera eyeCamera = _sourceCameras[eye];
            eyeCamera.CopyFrom(mainCamera);
            UniversalAdditionalCameraData mainCameraData =
                mainCamera.GetComponent<UniversalAdditionalCameraData>();
            UniversalAdditionalCameraData eyeCameraData =
                eyeCamera.GetComponent<UniversalAdditionalCameraData>();
            if (mainCameraData != null && eyeCameraData != null)
            {
                eyeCameraData.SetRenderer(mainCameraData.m_RendererIndex);
                if (_lastLoggedMainRendererIndex != mainCameraData.m_RendererIndex)
                {
                    _lastLoggedMainRendererIndex = mainCameraData.m_RendererIndex;
                    Plugin.Logger.LogInfo(
                        $"[Stereo] urpRendererIndex={mainCameraData.m_RendererIndex}; " +
                        "sourceEyeRendererMatched=true.");
                }
            }
            eyeCamera.useOcclusionCulling = false;
            eyeCamera.cullingMask |= VrUiPanelLayerMask;
            eyeCamera.cullingMask |= VrToolLayerMask;
            if (_trashbagInteraction != null &&
                _trashbagInteraction.Enable &&
                _trashbagInteraction.m_TrashBag != null &&
                _trashbagInteraction.m_TrashBag.IsEnabled)
            {
                eyeCamera.cullingMask |= _trashBagRenderLayerMask;
            }
            eyeCamera.enabled = false;
            eyeCamera.targetTexture = _cameraRenderTextures[eye];

            Vector3 relativePosition =
                inverseOriginRotation * (positions[eye] - _trackingOriginPosition);
            Quaternion relativeRotation = inverseOriginRotation * rotations[eye];
            eyeCamera.transform.SetPositionAndRotation(
                viewBasePosition + levelViewBaseRotation * relativePosition,
                levelViewBaseRotation * relativeRotation);

            float near = Mathf.Max(0.03f, mainCamera.nearClipPlane);
            float far = Mathf.Max(near + 1f, mainCamera.farClipPlane);
            Matrix4x4 projection = Matrix4x4.Frustum(
                Mathf.Tan(_viewValues[offset + 7]) * near,
                Mathf.Tan(_viewValues[offset + 8]) * near,
                Mathf.Tan(_viewValues[offset + 10]) * near,
                Mathf.Tan(_viewValues[offset + 9]) * near,
                near,
                far);
            projection.m10 = -projection.m10;
            projection.m11 = -projection.m11;
            projection.m12 = -projection.m12;
            projection.m13 = -projection.m13;
            eyeCamera.projectionMatrix = projection;
        }

        Vector3 headWorldPosition =
            (_sourceCameras[0].transform.position +
             _sourceCameras[1].transform.position) * 0.5f;
        Quaternion headWorldRotation = Quaternion.Slerp(
            _sourceCameras[0].transform.rotation,
            _sourceCameras[1].transform.rotation,
            0.5f);
        UpdatePricingOverlayCursorBeforeCapture(
            headWorldPosition, headWorldRotation);
        CaptureGameplayUiToPanel();
        UpdateWorldSpaceCanvasPanels(headWorldPosition);
        bool gameplayInputAvailable =
            SceneManager.GetActiveScene().buildIndex == 3 &&
            !IsGameplayMenuOpen();
        bool leftSecondaryPressed = _controllerValues[21] > 0.5f;
        bool checkoutOwnsLeftSecondary =
            GameplayVrBinding.SetOpenXrCheckoutOpenCloseButton(
                leftSecondaryPressed,
                gameplayInputAvailable);
        GameplayVrBinding.SetOpenXrToolWheel(
            leftSecondaryPressed && !checkoutOwnsLeftSecondary,
            new Vector2(
                _controllerValues[ControllerHandStride + 16],
                _controllerValues[ControllerHandStride + 17]),
            gameplayInputAvailable ||
            GameplayVrBinding.IsOpenXrToolWheelActive);
        bool locomotionAvailable =
            gameplayInputAvailable &&
            !GameplayVrBinding.IsOpenXrToolWheelActive;
        bool calibrationActive = _rotationMode[0] || _rotationMode[1];
        bool gameplayControlsAvailable = locomotionAvailable && !calibrationActive;
        GameplayVrBinding.SetOpenXrSprint(
            _controllerValues[24] > 0.5f && !_rotationMode[0],
            gameplayControlsAvailable);
        GameplayVrBinding.SetOpenXrJumpButton(
            _controllerValues[ControllerHandStride + 20] > 0.5f,
            gameplayControlsAvailable);
        GameplayVrBinding.SetOpenXrDropButton(
            _controllerValues[20] > 0.5f,
            gameplayControlsAvailable);
        bool takeBackMoney =
            _controllerValues[18] > 0.5f &&
            _controllerValues[ControllerHandStride + 18] > 0.5f;
        GameplayVrBinding.SetOpenXrTakeBackMoney(
            takeBackMoney,
            gameplayControlsAvailable);
        GameplayVrBinding.SetOpenXrFinishDayButton(
            _controllerValues[24] > 0.5f &&
                _controllerValues[ControllerHandStride + 24] > 0.5f,
            gameplayControlsAvailable);
        GameplayVrBinding.SetOpenXrThrowGrip(
            _controllerValues[ControllerHandStride + 19],
            gameplayControlsAvailable);
        GameplayVrBinding.SetOpenXrTakeGrip(
            _controllerValues[19],
            gameplayControlsAvailable);
        GameplayVrBinding.SetOpenXrOpenCloseTrigger(
            _controllerValues[18],
            gameplayControlsAvailable);
        GameplayVrBinding.SetOpenXrRotateMode(
            _controllerValues[19],
            _controllerValues[ControllerHandStride + 19],
            gameplayControlsAvailable);
        GameplayVrBinding.SetOpenXrLocomotion(
            _rotationMode[0]
                ? Vector2.zero
                : new Vector2(_controllerValues[16], _controllerValues[17]),
            headWorldRotation,
            gameplayControlsAvailable && !_rotationMode[0]);
        bool computerDesktopOpen = IsComputerDesktopOpen();
        GameplayVrBinding.SetOpenXrSmoothTurn(
            _rotationMode[1] || computerDesktopOpen
                ? Vector2.zero
                : new Vector2(
                    _controllerValues[ControllerHandStride + 16],
                    _controllerValues[ControllerHandStride + 17]),
            gameplayControlsAvailable &&
            !_rotationMode[1] &&
            !computerDesktopOpen &&
            !GameplayVrBinding.IsOpenXrRotateModeActive);
        GameplayVrBinding.SetOpenXrInteractionTrigger(
            _controllerValues[ControllerHandStride + 18] > 0.5f &&
                !takeBackMoney,
            gameplayControlsAvailable);
        bool toolWheelActive = GameplayVrBinding.IsOpenXrToolWheelActive;
        if (toolWheelActive)
        {
            _controllerUiSuppressedByToolWheel = true;
        }
        if (_controllerUiSuppressedByToolWheel)
        {
            UpdateControllerUiPointerVisual(false);
            ClearControllerUiPointer(true);
            if (!toolWheelActive &&
                _controllerValues[ControllerHandStride + 18] <= 0.25f)
            {
                _controllerUiSuppressedByToolWheel = false;
            }
        }
        else if (!_controllerUiFaulted)
        {
            try
            {
                ProcessControllerUiPointer(headWorldPosition, headWorldRotation);
            }
            catch (Exception exception)
            {
                _controllerUiFaulted = true;
                UpdateControllerUiPointerVisual(false);
                _controllerHoverTarget = null;
                _controllerPressTarget = null;
                Plugin.Logger.LogError(
                    $"[ControllerUI] Pointer disabled after unexpected failure: {exception}");
            }
        }
        Shader.SetGlobalInt("unity_GUIZTestMode", (int)CompareFunction.Always);
        RenderLegacyMenuEyes();

        if (!_firstStereoRenderLogged)
        {
            _firstStereoRenderLogged = true;
            float ipd = Vector3.Distance(positions[0], positions[1]);
            Plugin.Logger.LogInfo(
                $"[Stereo] firstRender=success; source='{mainCamera.name}'; " +
                $"sequence={_lastViewSequence}; ipdMeters={ipd:F4}; " +
                $"texture={EyeTextureWidth}x{EyeTextureHeight}x2; " +
                $"renderScale={EyeRenderScale:F2}; " +
                "verticalFlip=projection-with-inverted-culling; " +
                "uiPass=inline-overlay-non-gameplay; " +
                "eyeScheduling=legacy-menu-sync-plus-urp-gameplay.");
        }
    }

    private void UpdatePricingOverlayCursorBeforeCapture(
        Vector3 headPosition,
        Quaternion headRotation)
    {
        SettingPriceCanvas priceCanvas = GetSettingPriceCanvas();
        Vector2 pointerPosition = default;
        bool shouldShow = priceCanvas != null && priceCanvas.Show &&
            TryGetControllerUiScreenPosition(
                headPosition, headRotation, out pointerPosition);
        if (shouldShow != _pricingOverlayCursorActive)
        {
            _pricingOverlayCursorActive = shouldShow;
            _nextOverlayRefreshAt = 0f;
        }
        if (_controllerUiOverlayCursorObject == null)
        {
            return;
        }
        _controllerUiOverlayCursorObject.SetActive(shouldShow);
        if (shouldShow && _controllerUiOverlayCursorRect != null)
        {
            _controllerUiOverlayCursorRect.anchorMin =
                _controllerUiNormalizedPosition;
            _controllerUiOverlayCursorRect.anchorMax =
                _controllerUiNormalizedPosition;
            _controllerUiOverlayCursorRect.anchoredPosition = Vector2.zero;
        }
    }

    private SettingPriceCanvas GetSettingPriceCanvas()
    {
        if (_settingPriceCanvas == null ||
            Time.unscaledTime >= _nextSettingPriceCanvasResolveAt)
        {
            _nextSettingPriceCanvasResolveAt = Time.unscaledTime + 1f;
            _settingPriceCanvas = FindObjectOfType<SettingPriceCanvas>(true);
        }
        return _settingPriceCanvas;
    }

    internal void RenderScheduledEyes(ScriptableRenderContext context)
    {
        if (!_started ||
            _getLatestViews == null ||
            _scheduledViewSequence == 0 ||
            _timingMainCamera == null ||
            Camera.main != _timingMainCamera ||
            SceneManager.GetActiveScene().handle != _scheduledSceneHandle ||
            _sourceCameras[0] == null ||
            _sourceCameras[1] == null ||
            _renderingScheduledEyes ||
            _lastEyeRenderFrame == Time.frameCount)
        {
            return;
        }

        // Native tool animations can update after LateUpdate. Reapply the
        // controller attachment immediately before the eye render so visual
        // offsets (notably the mop) survive until they are drawn.
        UpdateHeldToolAttachments();

        _renderingScheduledEyes = true;
        _pipelineEyesReady = false;
        _lastEyeRenderFrame = Time.frameCount;
        try
        {
            for (int eye = 0; eye < 2; ++eye)
            {
                long startedAt = System.Diagnostics.Stopwatch.GetTimestamp();
                try
                {
                    // The eye projection requires inverted winding. Do not toggle
                    // relative to ambient GL state: auxiliary URP camera renders can
                    // transiently leave it true, which would make this eye render
                    // with normal winding and produce missing faces/lighting.
                    GL.invertCulling = true;
                    InstancedRenderer instancedRenderer = InstancedRenderer.Instance;
                    if (instancedRenderer != null)
                    {
                        instancedRenderer.Render(context, _sourceCameras[eye]);
                    }
                    UniversalRenderPipeline.RenderSingleCamera(
                        context,
                        _sourceCameras[eye]);
                    if (!_instancedRendererLogged)
                    {
                        _instancedRendererLogged = true;
                        int subRendererCount =
                            instancedRenderer?.m_Subrenderers?.Count ?? 0;
                        Plugin.Logger.LogInfo(
                            "[Stereo] instancedRendererCamera=eye-marker; " +
                            "batchDispatch=explicit-pre-camera; " +
                            $"subRenderers={subRendererCount}.");
                    }
                }
                finally
                {
                    // Unity's normal monitor and auxiliary camera renders expect
                    // standard winding. Restore that known state deterministically.
                    GL.invertCulling = false;
                    long renderTicks =
                        System.Diagnostics.Stopwatch.GetTimestamp() - startedAt;
                    if (eye == 0)
                    {
                        _leftEyeRenderTicks += renderTicks;
                    }
                    else
                    {
                        _rightEyeRenderTicks += renderTicks;
                    }
                }

            }
            _pipelineEyesReady = true;
        }
        catch (Exception exception)
        {
            if (!_contextRenderFailureLogged)
            {
                _contextRenderFailureLogged = true;
                Plugin.Logger.LogError(
                    $"[Stereo] URP context eye rendering failed: {exception}");
            }
        }
        finally
        {
            _renderingScheduledEyes = false;
        }
    }

    private void CaptureGameplayUiToPanel()
    {
        Scene scene = SceneManager.GetActiveScene();
        bool isMainMenu = scene.buildIndex == 1;
        bool isNormalGameplay = scene.buildIndex == 3 && !IsGameplayMenuOpen();
        if ((!isMainMenu && !isNormalGameplay) ||
            _gameplayUiCaptureCamera == null ||
            _gameplayUiPanelObject == null)
        {
            if (_gameplayUiPanelObject != null)
            {
                _gameplayUiPanelObject.SetActive(false);
            }
            return;
        }

        RefreshOverlayCanvases();
        if (_overlayCanvases.Length == 0)
        {
            _gameplayUiPanelObject.SetActive(false);
            return;
        }

        Camera uiCamera = _gameplayUiCaptureCamera;
        uiCamera.enabled = false;
        uiCamera.targetTexture = _gameplayUiTexture;
        uiCamera.rect = new Rect(0f, 0f, 1f, 1f);
        uiCamera.aspect = (float)GameplayUiTextureWidth / GameplayUiTextureHeight;
        uiCamera.cullingMask = VrUiLayerMask;
        uiCamera.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        uiCamera.ResetProjectionMatrix();

        ApplyVrUiLayer();
        try
        {
            foreach (Canvas canvas in _overlayCanvases)
            {
                if (canvas == null)
                {
                    continue;
                }

                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = uiCamera;
                canvas.planeDistance = 1f;
            }
            Canvas.ForceUpdateCanvases();

            _suppressPipelineHooks = true;
            try
            {
                uiCamera.Render();
            }
            finally
            {
                _suppressPipelineHooks = false;
            }

            Vector3 center =
                (_sourceCameras[0].transform.position +
                 _sourceCameras[1].transform.position) * 0.5f;
            Quaternion rotation = Quaternion.Slerp(
                _sourceCameras[0].transform.rotation,
                _sourceCameras[1].transform.rotation,
                0.5f);
            _gameplayUiPanelObject.transform.SetPositionAndRotation(
                center + rotation * Vector3.forward * 2f,
                rotation);
            float panelWidth = isMainMenu ? 1.45f : 1.8f;
            _gameplayUiPanelObject.transform.localScale = new Vector3(
                panelWidth,
                panelWidth * GameplayUiTextureHeight / GameplayUiTextureWidth,
                1f);
            _gameplayUiPanelObject.SetActive(true);

            if (_lastUiPassLoggedSceneHandle != scene.handle)
            {
                _lastUiPassLoggedSceneHandle = scene.handle;
                Plugin.Logger.LogInfo(
                    $"[StereoUI] gameplayWorldPanel=success; " +
                    $"overlayCanvases={_overlayCanvases.Length}; " +
                    $"uiTransforms={_overlayTransforms.Length}; " +
                    $"texture={GameplayUiTextureWidth}x{GameplayUiTextureHeight}; " +
                    $"distance=2.0m; panelWidth={panelWidth:F2}m; " +
                    "panelLayer=30; eyeCamerasOnly=true.");
            }
        }
        catch (Exception exception)
        {
            _gameplayUiPanelObject.SetActive(false);
            if (!_gameplayUiCaptureFailureLogged)
            {
                _gameplayUiCaptureFailureLogged = true;
                Plugin.Logger.LogError(
                    $"[StereoUI] gameplay world-panel capture failed: {exception}");
            }
        }
        finally
        {
            RestoreOverlayCanvases();
            RestoreOverlayLayers();
            Canvas.ForceUpdateCanvases();
        }
    }

    private void RenderLegacyMenuEyes()
    {
        Scene scene = SceneManager.GetActiveScene();
        bool gameplayMenuOpen = IsGameplayMenuOpen();
        if (scene.buildIndex == 3 && gameplayMenuOpen != _lastGameplayMenuOpen)
        {
            _lastGameplayMenuOpen = gameplayMenuOpen;
            _overlaySceneHandle = -1;
            Plugin.Logger.LogInfo(
                $"[StereoUI] gameplayMenuOpen={gameplayMenuOpen}; " +
                $"renderPath={(gameplayMenuOpen ? "legacy-menu-sync" : "smooth-urp")}.");
        }

        if ((scene.buildIndex == 3 && !gameplayMenuOpen) ||
            _sourceCameras[0] == null ||
            _sourceCameras[1] == null ||
            _renderingScheduledEyes ||
            _lastEyeRenderFrame == Time.frameCount)
        {
            return;
        }

        _renderingScheduledEyes = true;
        _suppressPipelineHooks = true;
        _pipelineEyesReady = false;
        _lastEyeRenderFrame = Time.frameCount;
        try
        {
            for (int eye = 0; eye < 2; ++eye)
            {
                bool menuUiPrepared = PrepareMenuUiForEye(eye);
                long startedAt = System.Diagnostics.Stopwatch.GetTimestamp();
                try
                {
                    GL.invertCulling = true;
                    _sourceCameras[eye].Render();
                }
                finally
                {
                    GL.invertCulling = false;
                    if (menuUiPrepared)
                    {
                        RestoreOverlayCanvases();
                        Canvas.ForceUpdateCanvases();
                    }

                    long renderTicks =
                        System.Diagnostics.Stopwatch.GetTimestamp() - startedAt;
                    if (eye == 0)
                    {
                        _leftEyeRenderTicks += renderTicks;
                    }
                    else
                    {
                        _rightEyeRenderTicks += renderTicks;
                    }
                }
            }

            _pipelineEyesReady = true;
        }
        catch (Exception exception)
        {
            Plugin.Logger.LogError(
                $"[StereoUI] synchronous menu-eye rendering failed: {exception}");
        }
        finally
        {
            _suppressPipelineHooks = false;
            _renderingScheduledEyes = false;
        }
    }

    internal bool SuppressPipelineHooks => _suppressPipelineHooks;

    private bool PrepareMenuUiForEye(int eye)
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.buildIndex == 1 &&
            _gameplayUiPanelObject != null &&
            _gameplayUiPanelObject.activeSelf)
        {
            return false;
        }

        if (scene.buildIndex == 3 && !IsGameplayMenuOpen())
        {
            return false;
        }

        RefreshOverlayCanvases();
        if (_overlayCanvases.Length == 0 || _sourceCameras[eye] == null)
        {
            return false;
        }

        bool hasActiveOverlay = false;
        foreach (Canvas canvas in _overlayCanvases)
        {
            if (canvas != null &&
                canvas.isActiveAndEnabled &&
                canvas.gameObject.activeInHierarchy)
            {
                hasActiveOverlay = true;
                break;
            }
        }
        if (!hasActiveOverlay)
        {
            return false;
        }

        Camera eyeCamera = _sourceCameras[eye];
        for (int index = 0; index < _overlayCanvases.Length; ++index)
        {
            Canvas canvas = _overlayCanvases[index];
            if (canvas == null)
            {
                continue;
            }

            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = eyeCamera;
            canvas.planeDistance = Mathf.Max(1f, eyeCamera.nearClipPlane + 0.1f);
        }
        Canvas.ForceUpdateCanvases();

        if (eye == 1 && _lastUiPassLoggedSceneHandle != scene.handle)
        {
            _lastUiPassLoggedSceneHandle = scene.handle;
            Plugin.Logger.LogInfo(
                $"[StereoUI] firstPass=prepared; scene='{scene.name}'; " +
                $"overlayCanvases={_overlayCanvases.Length}; " +
                "renderPath=inline-stereo-eye-camera; " +
                "originalLayersPreserved=true; secondCameraPass=false; " +
                "gameplayUi=disabled.");
        }

        return true;
    }

    private static bool IsGameplayMenuOpen()
    {
        try
        {
            if (!EscapeMenuManager.HasInstance)
            {
                return false;
            }

            EscapeMenuManager manager = EscapeMenuManager.Instance;
            return manager != null && manager.IsPauseMenuOpened;
        }
        catch
        {
            return false;
        }
    }

    internal void CompleteScheduledEyes(long pipelineStartedAt)
    {
        if (!_pipelineEyesReady)
        {
            return;
        }

        _pipelineEyesReady = false;
        _pipelineRenderTicks +=
            System.Diagnostics.Stopwatch.GetTimestamp() - pipelineStartedAt;
        _eyeTimingSamples++;
        _notifyUnityFrame?.Invoke(_scheduledViewSequence);
        if (_timingMainCamera != null)
        {
            LogEyeRenderTimingIfReady(_timingMainCamera);
        }
    }

    internal void QueueOpenXRFrame()
    {
        if (_started &&
            _renderEventFunc != IntPtr.Zero &&
            _lastQueuedOpenXRFrame != Time.frameCount)
        {
            _lastQueuedOpenXRFrame = Time.frameCount;
            GL.IssuePluginEvent(_renderEventFunc, 1);
        }
    }

    private void LogEyeRenderTimingIfReady(Camera mainCamera)
    {
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        double windowSeconds =
            (double)(now - _eyeTimingWindowStartedAt) /
            System.Diagnostics.Stopwatch.Frequency;
        if (windowSeconds < 5.0 || _eyeTimingSamples == 0)
        {
            return;
        }

        double ticksToMilliseconds =
            1000.0 / System.Diagnostics.Stopwatch.Frequency;
        double averageLeftMs =
            _leftEyeRenderTicks * ticksToMilliseconds / _eyeTimingSamples;
        double averageRightMs =
            _rightEyeRenderTicks * ticksToMilliseconds / _eyeTimingSamples;
        double averagePipelineMs =
            _pipelineRenderTicks * ticksToMilliseconds / _eyeTimingSamples;
        double stereoRenderHz = _eyeTimingSamples / windowSeconds;
        Plugin.Logger.LogInfo(
            $"[EyeRenderTiming] stereoHz={stereoRenderHz:F2}; " +
            $"leftMs={averageLeftMs:F2}; rightMs={averageRightMs:F2}; " +
            $"pairMs={averageLeftMs + averageRightMs:F2}; " +
            $"pipelineMs={averagePipelineMs:F2}; " +
            $"scene='{SceneManager.GetActiveScene().name}'; " +
            $"mainCameraEnabled={mainCamera.enabled}; focused={Application.isFocused}.");

        _eyeTimingWindowStartedAt = now;
        _leftEyeRenderTicks = 0;
        _rightEyeRenderTicks = 0;
        _pipelineRenderTicks = 0;
        _eyeTimingSamples = 0;
    }

    public void OnDestroy()
    {
        if (Active == this)
        {
            Active = null;
        }
        Shutdown();
    }

    private void Shutdown()
    {
        GameplayVrBinding.SetOpenXrLocomotion(
            Vector2.zero,
            Quaternion.identity,
            false);
        RestoreOverlayCanvases();
        RestoreOverlayLayers();
        ClearWorldSpaceCanvasPanels();
        ClearWorldSpaceCanvasMirrors();
        _scaleInteraction = null;
        _checkoutInteraction = null;
        _onlineOrderInteraction = null;
          _mopInteraction = null;
        _sponge = null;
        _tabletDevice = null;
        _scannerDevice = null;
        _crateInteraction = null;
        _nextEquipmentInteractionResolveAt = 0f;
        _controllerUiSuppressedByToolWheel = false;
        ResetControllerUiPointerWithoutDispatch();
        _controllerPointerSceneHandle = -1;
        _computers = Array.Empty<__Project__.Scripts.Computer.Computer>();
        _computerResolveSceneHandle = -1;
        _nextComputerResolveAt = 0f;
        Canvas.ForceUpdateCanvases();

        if (_stop != null)
        {
            try
            {
                _stop();
            }
            catch (Exception exception)
            {
                Plugin.Logger.LogError($"[D3D11Bridge] Session shutdown failed: {exception}");
            }
        }
        DestroyControllerVisuals();

        _getLatestViews = null;
        _getLatestControllerState = null;
        _getStatus = null;
        _notifyUnityFrame = null;
        _getTimingStats = null;
        _stop = null;
        _renderEventFunc = IntPtr.Zero;

        if (_viewBuffer != IntPtr.Zero)
        {
            Marshal.FreeHGlobal(_viewBuffer);
            _viewBuffer = IntPtr.Zero;
        }
        if (_controllerBuffer != IntPtr.Zero)
        {
            Marshal.FreeHGlobal(_controllerBuffer);
            _controllerBuffer = IntPtr.Zero;
        }

        if (_library != IntPtr.Zero)
        {
            NativeLibrary.Free(_library);
            _library = IntPtr.Zero;
        }

        if (_gameplayUiPanelObject != null)
        {
            Destroy(_gameplayUiPanelObject);
            _gameplayUiPanelObject = null;
        }
        if (_controllerUiOverlayCursorObject != null)
        {
            Destroy(_controllerUiOverlayCursorObject);
            _controllerUiOverlayCursorObject = null;
            _controllerUiOverlayCursorRect = null;
        }
        _settingPriceCanvas = null;
        _nextSettingPriceCanvasResolveAt = 0f;
        if (_gameplayUiPanelMaterial != null)
        {
            Destroy(_gameplayUiPanelMaterial);
            _gameplayUiPanelMaterial = null;
        }
        if (_gameplayUiPanelMesh != null)
        {
            Destroy(_gameplayUiPanelMesh);
            _gameplayUiPanelMesh = null;
        }
        if (_gameplayUiCaptureCameraObject != null)
        {
            Destroy(_gameplayUiCaptureCameraObject);
            _gameplayUiCaptureCameraObject = null;
            _gameplayUiCaptureCamera = null;
        }
        if (_gameplayUiTexture != null)
        {
            _gameplayUiTexture.Release();
            Destroy(_gameplayUiTexture);
            _gameplayUiTexture = null;
        }

        for (int eye = 0; eye < 2; ++eye)
        {
            if (_sourceCameraObjects[eye] != null)
            {
                Destroy(_sourceCameraObjects[eye]);
                _sourceCameraObjects[eye] = null;
                _sourceCameras[eye] = null;
            }

            if (_cameraRenderTextures[eye] != null)
            {
                _cameraRenderTextures[eye].Release();
                Destroy(_cameraRenderTextures[eye]);
                _cameraRenderTextures[eye] = null;
            }
        }
    }

    private static float GetUiAspect()
    {
        if (Screen.width > 0 && Screen.height > 0)
        {
            return Mathf.Clamp((float)Screen.width / Screen.height, 1f, 2.5f);
        }
        return 16f / 9f;
    }

    private static Rect CalculateFittedUiRect()
    {
        float targetAspect = (float)EyeTextureWidth / EyeTextureHeight;
        float uiAspect = GetUiAspect();
        Rect fitted;
        if (uiAspect >= targetAspect)
        {
            float height = targetAspect / uiAspect;
            fitted = new Rect(0f, (1f - height) * 0.5f, 1f, height);
        }
        else
        {
            float width = uiAspect / targetAspect;
            fitted = new Rect((1f - width) * 0.5f, 0f, width, 1f);
        }

        float scaledWidth = fitted.width * UiViewportScale;
        float scaledHeight = fitted.height * UiViewportScale;
        return new Rect(
            fitted.x + (fitted.width - scaledWidth) * 0.5f,
            fitted.y + (fitted.height - scaledHeight) * 0.5f,
            scaledWidth,
            scaledHeight);
    }

    private void ApplyVrUiLayer()
    {
        for (int index = 0; index < _overlayTransforms.Length; ++index)
        {
            Transform transform = _overlayTransforms[index];
            if (transform != null)
            {
                transform.gameObject.layer = VrUiLayer;
            }
        }
    }

    private void RestoreOverlayLayers()
    {
        for (int index = 0; index < _overlayTransforms.Length; ++index)
        {
            Transform transform = _overlayTransforms[index];
            if (transform != null)
            {
                transform.gameObject.layer = _overlayOriginalLayers[index];
            }
        }
    }

    private void RestoreOverlayCanvases()
    {
        for (int index = 0; index < _overlayCanvases.Length; ++index)
        {
            Canvas canvas = _overlayCanvases[index];
            if (canvas == null)
            {
                continue;
            }

            canvas.renderMode = _overlayOriginalModes[index];
            canvas.worldCamera = _overlayOriginalCameras[index];
            canvas.planeDistance = _overlayOriginalPlaneDistances[index];
        }
    }

    private void RefreshOverlayCanvases()
    {
        Scene scene = SceneManager.GetActiveScene();
        bool sceneChanged = scene.handle != _overlaySceneHandle;
        bool computerDesktopOpen = IsComputerDesktopOpen();
        bool computerStateChanged =
            computerDesktopOpen != _lastComputerDesktopOpen;
        if (!sceneChanged &&
            !computerStateChanged &&
            Time.unscaledTime < _nextOverlayRefreshAt)
        {
            return;
        }

        _overlaySceneHandle = scene.handle;
        _nextOverlayRefreshAt = Time.unscaledTime + 1f;
        _lastComputerDesktopOpen = computerDesktopOpen;
        if (sceneChanged)
        {
            _loggedAuxiliaryCanvasIds.Clear();
            _worldSpaceMirrorDiagnosticsLogged = false;
        }
        int previousCanvasCount = _overlayCanvases.Length;
        int previousTransformCount = _overlayTransforms.Length;
        Canvas[] canvases = FindObjectsOfType<Canvas>();
        var overlays = new List<Canvas>();
        var transforms = new List<Transform>();
        var originalLayers = new List<int>();
        var originalModes = new List<RenderMode>();
        var originalCameras = new List<Camera>();
        var originalPlaneDistances = new List<float>();
        var worldSpaceCanvases = new List<Canvas>();
        foreach (Canvas canvas in canvases)
        {
            if (canvas != null &&
                canvas.isRootCanvas &&
                canvas.isActiveAndEnabled &&
                canvas.gameObject.activeInHierarchy &&
                canvas.renderMode != RenderMode.ScreenSpaceOverlay &&
                _loggedAuxiliaryCanvasIds.Add(canvas.GetInstanceID()))
            {
                Camera assignedCamera = canvas.worldCamera;
                Plugin.Logger.LogInfo(
                    $"[StereoUI][AuxCanvas] path='{GetTransformPath(canvas.transform)}'; " +
                    $"mode={canvas.renderMode}; layer={canvas.gameObject.layer}; " +
                    $"worldCamera='{(assignedCamera != null ? assignedCamera.name : "<none>")}'; " +
                    $"sortingOrder={canvas.sortingOrder}; " +
                    $"targetDisplay={canvas.targetDisplay}.");
            }

            bool isComputerDesktop =
                canvas != null &&
                canvas.name == "Desktop Canvas" &&
                computerDesktopOpen;

            if (canvas != null &&
                canvas.isRootCanvas &&
                canvas.isActiveAndEnabled &&
                canvas.gameObject.activeInHierarchy &&
                canvas.renderMode == RenderMode.WorldSpace &&
                (canvas.name != "Desktop Canvas" || isComputerDesktop))
            {
                worldSpaceCanvases.Add(canvas);
            }

            if (canvas != null &&
                canvas.isRootCanvas &&
                canvas.isActiveAndEnabled &&
                canvas.gameObject.activeInHierarchy &&
                canvas.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                overlays.Add(canvas);
                originalModes.Add(canvas.renderMode);
                originalCameras.Add(canvas.worldCamera);
                originalPlaneDistances.Add(canvas.planeDistance);
                Transform[] descendants = canvas.GetComponentsInChildren<Transform>(true);
                foreach (Transform descendant in descendants)
                {
                    transforms.Add(descendant);
                    originalLayers.Add(descendant.gameObject.layer);
                }
            }
        }
        _overlayCanvases = overlays.ToArray();
        _overlayTransforms = transforms.ToArray();
        _overlayOriginalLayers = originalLayers.ToArray();
        _overlayOriginalModes = originalModes.ToArray();
        _overlayOriginalCameras = originalCameras.ToArray();
        _overlayOriginalPlaneDistances = originalPlaneDistances.ToArray();
        _worldSpaceCanvases = worldSpaceCanvases.ToArray();
        if (sceneChanged ||
            previousCanvasCount != _overlayCanvases.Length ||
            previousTransformCount != _overlayTransforms.Length)
        {
            Plugin.Logger.LogInfo(
                $"[StereoUI] scene='{scene.name}'; " +
                $"overlayCanvases={_overlayCanvases.Length}; " +
                $"uiTransforms={_overlayTransforms.Length}; originalLayersPreserved=true; " +
                "renderPath=inline-stereo-eye-camera; " +
                $"viewportScale={UiViewportScale:F2}.");
        }
    }

    private void UpdateWorldSpaceCanvasPanels(Vector3 headWorldPosition)
    {
        if (SceneManager.GetActiveScene().buildIndex != 3 ||
            _gameplayUiCaptureCamera == null ||
            _gameplayUiPanelMesh == null)
        {
            ClearWorldSpaceCanvasPanels();
            return;
        }

        RefreshEquipmentInteractions();
        bool computerActive = IsComputerDesktopOpen();
        bool scaleActive =
            _scaleInteraction != null && _scaleInteraction.enabled;
        bool checkoutActive =
            _checkoutInteraction != null && _checkoutInteraction.enabled &&
            _checkoutInteraction.Enable;
        if (!computerActive && !scaleActive && !checkoutActive)
        {
            DeactivateWorldSpaceCanvasPanels();
            return;
        }

        ClearWorldSpaceCanvasMirrors();
        List<Canvas> candidates = _worldSpaceCanvasPanelCandidates;
        candidates.Clear();
        foreach (Canvas canvas in _worldSpaceCanvases)
        {
            if (canvas == null || !canvas.isActiveAndEnabled ||
                !canvas.gameObject.activeInHierarchy ||
                !IsEquipmentCanvas(canvas) ||
                !ShouldCaptureEquipmentCanvas(
                    canvas, computerActive, scaleActive, checkoutActive))
            {
                continue;
            }
            if (Vector3.Distance(headWorldPosition, canvas.transform.position) <= 4f)
            {
                candidates.Add(canvas);
            }
        }
        candidates.Sort((left, right) =>
        {
            int leftPriority = left.name == "Desktop Canvas" ? 0 : 1;
            int rightPriority = right.name == "Desktop Canvas" ? 0 : 1;
            int priorityComparison = leftPriority.CompareTo(rightPriority);
            return priorityComparison != 0
                ? priorityComparison
                : Vector3.Distance(headWorldPosition, left.transform.position).CompareTo(
                    Vector3.Distance(headWorldPosition, right.transform.position));
        });

        HashSet<int> seenIds = _worldSpaceCanvasPanelSeenIds;
        seenIds.Clear();
        int desktopIndex = candidates.FindIndex(candidate =>
            candidate != null && candidate.name == "Desktop Canvas");
        if (desktopIndex >= 0)
        {
            Canvas desktop = candidates[desktopIndex];
            candidates.Clear();
            candidates.Add(desktop);
        }
        int captureCount = Mathf.Min(3, candidates.Count);
        for (int index = 0; index < captureCount; ++index)
        {
            Canvas canvas = candidates[index];
            int canvasId = canvas.GetInstanceID();
            seenIds.Add(canvasId);
            if (!_worldSpaceCanvasPanels.TryGetValue(
                    canvasId, out WorldSpaceCanvasPanel panel))
            {
                panel = CreateWorldSpaceCanvasPanel(canvas);
                if (panel == null)
                {
                    continue;
                }
                _worldSpaceCanvasPanels.Add(canvasId, panel);
            }
            UpdateWorldSpaceCanvasPanel(panel, headWorldPosition);
        }

        List<int> staleIds = _worldSpaceCanvasPanelStaleIds;
        staleIds.Clear();
        foreach (KeyValuePair<int, WorldSpaceCanvasPanel> pair in
                 _worldSpaceCanvasPanels)
        {
            if (pair.Value.Source == null)
            {
                staleIds.Add(pair.Key);
            }
            else if (!seenIds.Contains(pair.Key) && pair.Value.GameObject != null)
            {
                // Keep the texture/material allocation cached. Equipment canvases
                // move in and out of range/active state frequently during checkout.
                pair.Value.GameObject.SetActive(false);
            }
        }
        foreach (int staleId in staleIds)
        {
            DestroyWorldSpaceCanvasPanel(_worldSpaceCanvasPanels[staleId]);
            _worldSpaceCanvasPanels.Remove(staleId);
        }
    }

    private void RefreshEquipmentInteractions()
    {
        if (Time.unscaledTime < _nextEquipmentInteractionResolveAt)
        {
            return;
        }

        _nextEquipmentInteractionResolveAt = Time.unscaledTime + 2f;
        _scaleInteraction ??= FindObjectOfType<ScaleInteraction>(true);
        _checkoutInteraction ??= FindObjectOfType<CheckoutInteraction>(true);
        _onlineOrderInteraction ??= FindObjectOfType<OnlineOrderInteraction>(true);
        _mopInteraction ??= FindObjectOfType<MopInteraction>(true);
        _sponge ??= FindObjectOfType<Sponge>(true);
        _tabletDevice ??= FindObjectOfType<TabletDevice>(true);
        _scannerDevice ??= FindObjectOfType<ScannerDevice>(true);
        _crateInteraction ??= FindObjectOfType<CrateInteraction>(true);
        _trashbagInteraction ??= FindObjectOfType<TrashbagInteraction>(true);
        _trashBagRenderLayerMask = 0;
        Camera toolCamera = _mopInteraction == null
            ? null
            : _mopInteraction.m_ToolCamera;
        if (toolCamera != null)
        {
            RegisterToolRenderers(toolCamera.transform);
        }
        PlayerInstance equipmentPlayer = _mopInteraction != null
            ? _mopInteraction.m_PlayerInstance
            : _trashbagInteraction == null
                ? null
                : _trashbagInteraction.m_PlayerInstance;
        Transform equipmentCameraPivot = equipmentPlayer == null
            ? null
            : equipmentPlayer.transform.Find("Camera Pivot");
        Mop localMop = equipmentCameraPivot == null
            ? null
            : equipmentCameraPivot.Find("Mop")?.GetComponent<Mop>();
        Sponge localSponge = equipmentCameraPivot == null
            ? null
            : equipmentCameraPivot.Find("Sponge")?.GetComponent<Sponge>();
        Crate localCrate = equipmentCameraPivot == null
            ? null
            : equipmentCameraPivot.Find("Crate")?.GetComponent<Crate>();
        if (localMop != null && localMop.MobModel != null)
        {
            RegisterToolRenderers(localMop.MobModel.transform);
        }
        if (localSponge != null && localSponge.SqueegeeModel != null)
        {
            RegisterToolRenderers(localSponge.SqueegeeModel.transform);
        }
        if (localCrate != null && localCrate.CrateModel != null)
        {
            RegisterToolRenderers(localCrate.CrateModel.transform);
        }
        if (_scannerDevice != null && _scannerDevice.m_Scanner != null)
        {
            RegisterToolRenderers(_scannerDevice.m_Scanner);
        }
        Transform onlineOrderTools = equipmentPlayer == null
            ? null
            : equipmentPlayer.transform.Find(
                "Camera Pivot/OnlineOrderToolsContainer");
        if (onlineOrderTools != null)
        {
            // Resolve through the local player so inactive Paper Bag children
            // are included before the tool-wheel selection activates them.
            RegisterToolRenderers(onlineOrderTools);
        }
        if (_onlineOrderInteraction != null &&
            _onlineOrderInteraction.m_CurrentOrderPaperBag != null)
        {
            RegisterToolRenderers(
                _onlineOrderInteraction.m_CurrentOrderPaperBag.transform);
        }
        GameObject trashBagModel =
            _trashbagInteraction == null ||
            _trashbagInteraction.m_TrashBag == null
                ? null
                : _trashbagInteraction.m_TrashBag.TrashBagModel;
        if (trashBagModel != null)
        {
            foreach (Renderer renderer in
                     trashBagModel.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer != null)
                {
                    _trashBagRenderLayerMask |=
                        1 << renderer.gameObject.layer;
                }
            }
        }
    }

    private static void RegisterToolRenderers(Transform root)
    {
        if (root == null)
        {
            return;
        }

        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer != null)
            {
                renderer.gameObject.layer = VrToolLayer;
            }
        }
    }

    private static bool ShouldCaptureEquipmentCanvas(
        Canvas canvas,
        bool computerActive,
        bool scaleActive,
        bool checkoutActive)
    {
        if (canvas.name == "Desktop Canvas")
        {
            return computerActive;
        }

        string path = GetTransformPath(canvas.transform);
        if (path.IndexOf("Scale Manager", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return scaleActive;
        }
        if (path.IndexOf("Checkout Manager", StringComparison.OrdinalIgnoreCase) >= 0 ||
            path.IndexOf("Cash Register", StringComparison.OrdinalIgnoreCase) >= 0 ||
            path.IndexOf("Payment Screen", StringComparison.OrdinalIgnoreCase) >= 0 ||
            path.IndexOf("POS Terminal", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return checkoutActive;
        }

        return false;
    }

    private static bool IsEquipmentCanvas(Canvas canvas)
    {
        if (canvas.name == "Desktop Canvas")
        {
            return true;
        }
        string path = GetTransformPath(canvas.transform);
        if (path.IndexOf("/Computer &&/Screen/", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return false;
        }
        return path.IndexOf("Scale", StringComparison.OrdinalIgnoreCase) >= 0 ||
               path.IndexOf("Cash Register", StringComparison.OrdinalIgnoreCase) >= 0 ||
               path.IndexOf("Payment Screen", StringComparison.OrdinalIgnoreCase) >= 0 ||
               path.IndexOf("POS Terminal", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private WorldSpaceCanvasPanel CreateWorldSpaceCanvasPanel(Canvas canvas)
    {
        Shader shader = Shader.Find("UI/Default");
        if (shader == null)
        {
            return null;
        }
        bool computerPanel = canvas.name == "Desktop Canvas";
        int textureSize = computerPanel ? 1024 : 512;
        var texture = new RenderTexture(
            textureSize, textureSize, 24, RenderTextureFormat.ARGB32,
            RenderTextureReadWrite.sRGB)
        {
            name = $"SSVR Equipment UI {canvas.name}",
            antiAliasing = 1,
            useMipMap = false,
            autoGenerateMips = false
        };
        if (!texture.Create())
        {
            Destroy(texture);
            return null;
        }

        var panelObject = new GameObject($"SSVR Equipment UI Panel {canvas.name}");
        panelObject.layer = VrUiPanelLayer;
        panelObject.transform.SetParent(transform, false);
        MeshFilter filter = panelObject.AddComponent<MeshFilter>();
        filter.sharedMesh = _gameplayUiPanelMesh;
        MeshRenderer renderer = panelObject.AddComponent<MeshRenderer>();
        var material = new Material(shader)
        {
            name = $"SSVR Equipment UI Panel Material {canvas.name}",
            mainTexture = texture,
            renderQueue = 4990
        };
        if (material.HasProperty("_Cull"))
        {
            material.SetInt("_Cull", 0);
        }
        if (material.HasProperty("_ZWrite"))
        {
            material.SetInt("_ZWrite", 0);
        }
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        panelObject.SetActive(false);
        Plugin.Logger.LogInfo(
            $"[StereoUI][EquipmentPanel] created path='{GetTransformPath(canvas.transform)}'.");
        return new WorldSpaceCanvasPanel
        {
            Source = canvas,
            Texture = texture,
            GameObject = panelObject,
            Material = material,
            NextCaptureAt = Time.unscaledTime +
                (Math.Abs(canvas.GetInstanceID()) % 7) * 0.018f
        };
    }

    private void UpdateWorldSpaceCanvasPanel(
        WorldSpaceCanvasPanel panel,
        Vector3 headWorldPosition)
    {
        Canvas canvas = panel.Source;
        if (canvas == null)
        {
            panel.GameObject.SetActive(false);
            return;
        }
        if (!panel.HasLocalBounds)
        {
            if (!TryGetCanvasLocalBounds(
                    canvas, out panel.LocalCenter, out panel.LocalWidth,
                    out panel.LocalHeight))
            {
                panel.GameObject.SetActive(false);
                return;
            }
            panel.HasLocalBounds = true;
        }
        Vector3 localCenter = panel.LocalCenter;
        float localWidth = panel.LocalWidth;
        float localHeight = panel.LocalHeight;

        Vector3 worldCenter = canvas.transform.TransformPoint(localCenter);
        float worldWidth = Vector3.Distance(
            canvas.transform.TransformPoint(localCenter - Vector3.right * localWidth * 0.5f),
            canvas.transform.TransformPoint(localCenter + Vector3.right * localWidth * 0.5f));
        float worldHeight = Vector3.Distance(
            canvas.transform.TransformPoint(localCenter - Vector3.up * localHeight * 0.5f),
            canvas.transform.TransformPoint(localCenter + Vector3.up * localHeight * 0.5f));
        if (worldWidth <= 0.01f || worldHeight <= 0.01f)
        {
            panel.GameObject.SetActive(false);
            return;
        }

        Vector3 normal = canvas.transform.forward;
        if (Vector3.Dot(headWorldPosition - worldCenter, normal) < 0f)
        {
            normal = -normal;
        }
        Quaternion panelRotation = Quaternion.LookRotation(
            -normal,
            canvas.transform.up);
        float surfaceOffset = 0.006f +
            Mathf.Clamp(canvas.sortingOrder, 0, 20) * 0.0005f;
        panel.GameObject.transform.SetPositionAndRotation(
            worldCenter + normal * surfaceOffset,
            panelRotation);
        panel.GameObject.transform.localScale =
            new Vector3(worldWidth, worldHeight, 1f);
        panel.GameObject.SetActive(true);

        if (Time.unscaledTime < panel.NextCaptureAt)
        {
            return;
        }
        bool computerPanel = canvas.name == "Desktop Canvas";
        panel.NextCaptureAt = Time.unscaledTime +
            1f / (computerPanel ? 6f : 4f);

        Transform captureRoot = computerPanel && canvas.transform.parent != null
            ? canvas.transform.parent
            : canvas.transform;
        Transform[] descendants = captureRoot.GetComponentsInChildren<Transform>(true);
        int[] originalLayers = new int[descendants.Length];
        Canvas[] captureCanvases = captureRoot.GetComponentsInChildren<Canvas>(true);
        Camera[] originalCameras = new Camera[captureCanvases.Length];
        float[] originalPlaneDistances = new float[captureCanvases.Length];
        Camera captureCamera = _gameplayUiCaptureCamera;
        RenderTexture previousActiveTexture = RenderTexture.active;
        bool previousSuppressPipelineHooks = _suppressPipelineHooks;
        try
        {
            for (int index = 0; index < descendants.Length; ++index)
            {
                originalLayers[index] = descendants[index].gameObject.layer;
                descendants[index].gameObject.layer = VrUiLayer;
            }
            for (int index = 0; index < captureCanvases.Length; ++index)
            {
                originalCameras[index] = captureCanvases[index].worldCamera;
                originalPlaneDistances[index] = captureCanvases[index].planeDistance;
                captureCanvases[index].worldCamera = captureCamera;
            }
            captureCamera.enabled = false;
            captureCamera.targetTexture = panel.Texture;
            captureCamera.cullingMask = VrUiLayerMask;
            captureCamera.orthographic = true;
            captureCamera.orthographicSize = worldHeight * 0.51f;
            captureCamera.aspect = worldWidth / worldHeight;
            captureCamera.nearClipPlane = 0.01f;
            captureCamera.farClipPlane = 2f;
            captureCamera.clearFlags = CameraClearFlags.SolidColor;
            captureCamera.backgroundColor = Color.clear;
            captureCamera.transform.SetPositionAndRotation(
                worldCenter + normal,
                panelRotation);
            Canvas.ForceUpdateCanvases();
            _suppressPipelineHooks = true;
            captureCamera.Render();
        }
        catch (Exception exception)
        {
            panel.GameObject.SetActive(false);
            Plugin.Logger.LogError(
                $"[StereoUI][EquipmentPanel] capture failed: {exception}");
        }
        finally
        {
            _suppressPipelineHooks = previousSuppressPipelineHooks;
            captureCamera.targetTexture = null;
            RenderTexture.active = previousActiveTexture;
            for (int index = 0; index < captureCanvases.Length; ++index)
            {
                if (captureCanvases[index] != null)
                {
                    captureCanvases[index].worldCamera = originalCameras[index];
                    captureCanvases[index].planeDistance = originalPlaneDistances[index];
                }
            }
            for (int index = 0; index < descendants.Length; ++index)
            {
                if (descendants[index] != null)
                {
                    descendants[index].gameObject.layer = originalLayers[index];
                }
            }
            Canvas.ForceUpdateCanvases();
        }
    }

    private static bool TryGetCanvasLocalBounds(
        Canvas canvas,
        out Vector3 localCenter,
        out float localWidth,
        out float localHeight)
    {
        string canvasPath = GetTransformPath(canvas.transform);
        if (canvasPath.IndexOf(
                "/Computer &&/Screen/",
                StringComparison.OrdinalIgnoreCase) >= 0)
        {
            RectTransform rootRect = canvas.GetComponent<RectTransform>();
            if (rootRect != null &&
                rootRect.rect.width > 0f && rootRect.rect.height > 0f)
            {
                Rect rect = rootRect.rect;
                localCenter = new Vector3(rect.center.x, rect.center.y, 0f);
                localWidth = rect.width;
                localHeight = rect.height;
                return true;
            }
        }

        Vector3 minimum = new(float.MaxValue, float.MaxValue, float.MaxValue);
        Vector3 maximum = new(float.MinValue, float.MinValue, float.MinValue);
        bool found = false;
        foreach (CanvasRenderer renderer in
                 canvas.GetComponentsInChildren<CanvasRenderer>(false))
        {
            Mesh mesh = renderer?.GetMesh();
            if (mesh == null || mesh.vertexCount == 0)
            {
                continue;
            }
            Bounds bounds = mesh.bounds;
            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            for (int z = -1; z <= 1; z += 2)
            {
                Vector3 rendererPoint = bounds.center + Vector3.Scale(
                    bounds.extents, new Vector3(x, y, z));
                Vector3 canvasPoint = canvas.transform.InverseTransformPoint(
                    renderer.transform.TransformPoint(rendererPoint));
                minimum = Vector3.Min(minimum, canvasPoint);
                maximum = Vector3.Max(maximum, canvasPoint);
                found = true;
            }
        }
        localCenter = (minimum + maximum) * 0.5f;
        localWidth = maximum.x - minimum.x;
        localHeight = maximum.y - minimum.y;
        return found && localWidth > 0f && localHeight > 0f;
    }

    private void ClearWorldSpaceCanvasPanels()
    {
        foreach (WorldSpaceCanvasPanel panel in _worldSpaceCanvasPanels.Values)
        {
            DestroyWorldSpaceCanvasPanel(panel);
        }
        _worldSpaceCanvasPanels.Clear();
    }

    private void DeactivateWorldSpaceCanvasPanels()
    {
        foreach (WorldSpaceCanvasPanel panel in _worldSpaceCanvasPanels.Values)
        {
            if (panel?.GameObject != null)
            {
                panel.GameObject.SetActive(false);
            }
        }
    }

    private static void DestroyWorldSpaceCanvasPanel(WorldSpaceCanvasPanel panel)
    {
        if (panel.Material != null)
        {
            Destroy(panel.Material);
        }
        if (panel.Texture != null)
        {
            panel.Texture.Release();
            Destroy(panel.Texture);
        }
        if (panel.GameObject != null)
        {
            Destroy(panel.GameObject);
        }
    }

    private void UpdateWorldSpaceCanvasMirrors()
    {
        if (SceneManager.GetActiveScene().buildIndex != 3)
        {
            ClearWorldSpaceCanvasMirrors();
            return;
        }

        Canvas.ForceUpdateCanvases();
        var seenIds = new HashSet<int>();
        foreach (Canvas canvas in _worldSpaceCanvases)
        {
            if (canvas == null ||
                !canvas.isActiveAndEnabled ||
                !canvas.gameObject.activeInHierarchy)
            {
                continue;
            }

            string canvasPath = GetTransformPath(canvas.transform);
            bool diagnosticEquipmentCanvas =
                canvasPath.IndexOf("Scale", StringComparison.OrdinalIgnoreCase) >= 0 ||
                canvasPath.IndexOf("Cash Register", StringComparison.OrdinalIgnoreCase) >= 0 ||
                canvasPath.IndexOf("Payment Screen", StringComparison.OrdinalIgnoreCase) >= 0 ||
                canvasPath.IndexOf("POS Terminal", StringComparison.OrdinalIgnoreCase) >= 0;

            CanvasRenderer[] renderers =
                canvas.GetComponentsInChildren<CanvasRenderer>(false);
            foreach (CanvasRenderer source in renderers)
            {
                if (source == null)
                {
                    continue;
                }

                int sourceId = source.GetInstanceID();
                seenIds.Add(sourceId);
                if (!_worldSpaceCanvasMirrors.TryGetValue(
                        sourceId,
                        out WorldSpaceCanvasMirror mirror))
                {
                    var mirrorObject = new GameObject(
                        $"SSVR World UI {source.gameObject.name}");
                    mirrorObject.layer = VrUiPanelLayer;
                    mirrorObject.transform.SetParent(source.transform, false);
                    mirrorObject.transform.localPosition = Vector3.zero;
                    mirrorObject.transform.localRotation = Quaternion.identity;
                    mirrorObject.transform.localScale = Vector3.one;
                    MeshFilter meshFilter = mirrorObject.AddComponent<MeshFilter>();
                    MeshRenderer meshRenderer =
                        mirrorObject.AddComponent<MeshRenderer>();
                    meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
                    meshRenderer.receiveShadows = false;
                    meshRenderer.lightProbeUsage = LightProbeUsage.Off;
                    meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    mirror = new WorldSpaceCanvasMirror
                    {
                        Source = source,
                        GameObject = mirrorObject,
                        MeshFilter = meshFilter,
                        MeshRenderer = meshRenderer
                    };
                    _worldSpaceCanvasMirrors.Add(sourceId, mirror);
                }

                Mesh sourceMesh = source.GetMesh();
                Material sourceMaterial = source.materialCount > 0
                    ? source.GetMaterial(0)
                    : source.GetMaterial();
                Graphic graphic = source.GetComponent<Graphic>();
                Texture sourceTexture = graphic != null
                    ? graphic.mainTexture
                    : null;
                bool visible =
                    sourceMesh != null &&
                    sourceMaterial != null &&
                    source.gameObject.activeInHierarchy &&
                    source.GetInheritedAlpha() > 0.001f;

                mirror.MeshFilter.sharedMesh = sourceMesh;
                mirror.MeshRenderer.enabled = visible;
                mirror.GameObject.transform.position =
                    source.transform.position - source.transform.forward * 0.003f;
                mirror.MeshRenderer.sortingLayerID = canvas.sortingLayerID;
                mirror.MeshRenderer.sortingOrder =
                    canvas.sortingOrder + source.absoluteDepth;
                if (!visible)
                {
                    continue;
                }

                int materialId = sourceMaterial.GetInstanceID();
                int textureId = sourceTexture != null
                    ? sourceTexture.GetInstanceID()
                    : 0;
                if (mirror.Material == null ||
                    mirror.SourceMaterialId != materialId ||
                    mirror.SourceTextureId != textureId)
                {
                    if (mirror.Material != null)
                    {
                        Destroy(mirror.Material);
                    }
                    Shader mirrorShader = diagnosticEquipmentCanvas
                        ? Shader.Find("Universal Render Pipeline/Unlit")
                        : Shader.Find("Sprites/Default");
                    if (mirrorShader == null)
                    {
                        mirrorShader = sourceMaterial.shader;
                    }
                    mirror.Material = new Material(mirrorShader)
                    {
                        name = $"SSVR World UI Material {source.gameObject.name}"
                    };
                    mirror.Material.mainTexture = diagnosticEquipmentCanvas
                        ? null
                        : sourceTexture;
                    if (diagnosticEquipmentCanvas &&
                        mirror.Material.HasProperty("_BaseColor"))
                    {
                        mirror.Material.SetColor("_BaseColor", new Color(1f, 0f, 1f, 1f));
                    }
                    if (mirror.Material.HasProperty("_Color"))
                    {
                        mirror.Material.SetColor(
                            "_Color",
                            diagnosticEquipmentCanvas
                                ? new Color(1f, 0f, 1f, 1f)
                                : Color.white);
                    }
                    if (mirror.Material.HasProperty("_RendererColor"))
                    {
                        mirror.Material.SetColor("_RendererColor", Color.white);
                    }
                    if (mirror.Material.HasProperty("_Cull"))
                    {
                        mirror.Material.SetInt("_Cull", 0);
                    }
                    if (mirror.Material.HasProperty("_ZWrite"))
                    {
                        mirror.Material.SetInt("_ZWrite", 0);
                    }
                    if (mirror.Material.HasProperty("_ZTest"))
                    {
                        mirror.Material.SetInt("_ZTest", (int)CompareFunction.Always);
                    }
                    if (mirror.Material.HasProperty("_StencilComp"))
                    {
                        mirror.Material.SetInt("_StencilComp", (int)CompareFunction.Always);
                    }
                    if (mirror.Material.HasProperty("_Stencil"))
                    {
                        mirror.Material.SetInt("_Stencil", 0);
                    }
                    if (mirror.Material.HasProperty("_StencilOp"))
                    {
                        mirror.Material.SetInt("_StencilOp", (int)StencilOp.Keep);
                    }
                    if (mirror.Material.HasProperty("_StencilReadMask"))
                    {
                        mirror.Material.SetInt("_StencilReadMask", 255);
                    }
                    if (mirror.Material.HasProperty("_StencilWriteMask"))
                    {
                        mirror.Material.SetInt("_StencilWriteMask", 255);
                    }
                    if (mirror.Material.HasProperty("_ColorMask"))
                    {
                        mirror.Material.SetInt("_ColorMask", 15);
                    }
                    if (mirror.Material.HasProperty("_UseUIAlphaClip"))
                    {
                        mirror.Material.SetInt("_UseUIAlphaClip", 0);
                    }
                    if (mirror.Material.HasProperty("_ClipRect"))
                    {
                        mirror.Material.SetVector(
                            "_ClipRect",
                            new Vector4(-32767f, -32767f, 32767f, 32767f));
                    }
                    mirror.Material.DisableKeyword("UNITY_UI_CLIP_RECT");
                    mirror.Material.DisableKeyword("UNITY_UI_ALPHACLIP");
                    mirror.Material.renderQueue = 5000;
                    mirror.SourceMaterialId = materialId;
                    mirror.SourceTextureId = textureId;
                    mirror.MeshRenderer.sharedMaterial = mirror.Material;
                }
            }

        }

        var staleIds = new List<int>();
        foreach (KeyValuePair<int, WorldSpaceCanvasMirror> pair in
                 _worldSpaceCanvasMirrors)
        {
            if (!seenIds.Contains(pair.Key) || pair.Value.Source == null)
            {
                staleIds.Add(pair.Key);
            }
        }
        foreach (int staleId in staleIds)
        {
            DestroyWorldSpaceCanvasMirror(_worldSpaceCanvasMirrors[staleId]);
            _worldSpaceCanvasMirrors.Remove(staleId);
        }

        if (!_worldSpaceMirrorDiagnosticsLogged &&
            _worldSpaceCanvases.Length > 0)
        {
            _worldSpaceMirrorDiagnosticsLogged = true;
            foreach (Canvas canvas in _worldSpaceCanvases)
            {
                if (canvas == null)
                {
                    continue;
                }

                CanvasRenderer[] canvasRenderers =
                    canvas.GetComponentsInChildren<CanvasRenderer>(false);
                int meshCount = 0;
                int materialCount = 0;
                int vertexCount = 0;
                Bounds firstMirrorBounds = default;
                bool hasMirrorBounds = false;
                foreach (CanvasRenderer canvasRenderer in canvasRenderers)
                {
                    if (canvasRenderer == null)
                    {
                        continue;
                    }
                    Mesh mesh = canvasRenderer.GetMesh();
                    if (mesh != null && mesh.vertexCount > 0)
                    {
                        ++meshCount;
                        vertexCount += mesh.vertexCount;
                    }
                    if (canvasRenderer.materialCount > 0 &&
                        canvasRenderer.GetMaterial(0) != null)
                    {
                        ++materialCount;
                    }
                    if (_worldSpaceCanvasMirrors.TryGetValue(
                            canvasRenderer.GetInstanceID(),
                            out WorldSpaceCanvasMirror diagnosticMirror) &&
                        diagnosticMirror.MeshRenderer != null &&
                        diagnosticMirror.MeshRenderer.enabled &&
                        !hasMirrorBounds)
                    {
                        firstMirrorBounds = diagnosticMirror.MeshRenderer.bounds;
                        hasMirrorBounds = true;
                    }
                }

                RectTransform rectTransform = canvas.transform as RectTransform;
                string rectDescription = rectTransform != null
                    ? $"{rectTransform.rect.width:F2}x{rectTransform.rect.height:F2}"
                    : "<none>";
                string boundsDescription = hasMirrorBounds
                    ? $"center={firstMirrorBounds.center}; size={firstMirrorBounds.size}"
                    : "<none>";
                Plugin.Logger.LogInfo(
                    $"[StereoUI][MirrorProbe] path='{GetTransformPath(canvas.transform)}'; " +
                    $"renderers={canvasRenderers.Length}; meshes={meshCount}; " +
                    $"vertices={vertexCount}; materials={materialCount}; " +
                    $"rect={rectDescription}; position={canvas.transform.position}; " +
                    $"lossyScale={canvas.transform.lossyScale}; " +
                    $"firstMirrorBounds={boundsDescription}.");
            }
        }
    }

    private void ClearWorldSpaceCanvasMirrors()
    {
        foreach (WorldSpaceCanvasMirror mirror in _worldSpaceCanvasMirrors.Values)
        {
            DestroyWorldSpaceCanvasMirror(mirror);
        }
        _worldSpaceCanvasMirrors.Clear();
    }

    private void LogEquipmentDisplayTransitionState(Vector3 headWorldPosition)
    {
        if (SceneManager.GetActiveScene().buildIndex != 3 ||
            Time.unscaledTime < _nextEquipmentDisplayDiagnosticAt)
        {
            return;
        }
        _nextEquipmentDisplayDiagnosticAt = Time.unscaledTime + 0.20f;

        Canvas nearestCanvas = null;
        string nearestPath = null;
        float nearestDistance = float.MaxValue;
        foreach (Canvas canvas in Resources.FindObjectsOfTypeAll<Canvas>())
        {
            if (canvas == null)
            {
                continue;
            }
            string path = GetTransformPath(canvas.transform);
            bool equipment =
                path.IndexOf("Scale", StringComparison.OrdinalIgnoreCase) >= 0 ||
                path.IndexOf("Cash Register", StringComparison.OrdinalIgnoreCase) >= 0 ||
                path.IndexOf("Payment Screen", StringComparison.OrdinalIgnoreCase) >= 0 ||
                path.IndexOf("POS Terminal", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!equipment)
            {
                continue;
            }
            float distance = Vector3.Distance(headWorldPosition, canvas.transform.position);
            if (distance < nearestDistance)
            {
                nearestCanvas = canvas;
                nearestPath = path;
                nearestDistance = distance;
            }
        }
        if (nearestCanvas == null || nearestDistance > 8f)
        {
            return;
        }

        int rendererCount = 0;
        int meshCount = 0;
        int culledCount = 0;
        int transparentCount = 0;
        int enabledMirrorCount = 0;
        string firstMaterial = "<none>";
        string firstTexture = "<none>";
        int sourceGuiZTest = -1;
        int mirrorGuiZTest = -1;
        foreach (CanvasRenderer renderer in
                 nearestCanvas.GetComponentsInChildren<CanvasRenderer>(true))
        {
            if (renderer == null)
            {
                continue;
            }
            ++rendererCount;
            if (renderer.GetMesh() != null)
            {
                ++meshCount;
            }
            if (renderer.cull)
            {
                ++culledCount;
            }
            if (renderer.GetInheritedAlpha() <= 0.001f)
            {
                ++transparentCount;
            }
            Material sourceMaterial = renderer.materialCount > 0
                ? renderer.GetMaterial(0)
                : renderer.GetMaterial();
            if (firstMaterial == "<none>" && sourceMaterial != null)
            {
                firstMaterial = sourceMaterial.shader != null
                    ? sourceMaterial.shader.name
                    : sourceMaterial.name;
                Texture texture = renderer.GetComponent<Graphic>()?.mainTexture;
                firstTexture = texture != null ? texture.name : "<none>";
                if (sourceMaterial.HasProperty("unity_GUIZTestMode"))
                {
                    sourceGuiZTest = sourceMaterial.GetInt("unity_GUIZTestMode");
                }
            }
            if (_worldSpaceCanvasMirrors.TryGetValue(
                    renderer.GetInstanceID(), out WorldSpaceCanvasMirror mirror) &&
                mirror.MeshRenderer != null && mirror.MeshRenderer.enabled)
            {
                ++enabledMirrorCount;
                if (mirrorGuiZTest < 0 && mirror.Material != null &&
                    mirror.Material.HasProperty("unity_GUIZTestMode"))
                {
                    mirrorGuiZTest = mirror.Material.GetInt("unity_GUIZTestMode");
                }
            }
        }

        GenericLODGroup nearestLod = null;
        float nearestLodDistance = float.MaxValue;
        foreach (GenericLODGroup lod in FindObjectsOfType<GenericLODGroup>())
        {
            if (lod == null)
            {
                continue;
            }
            float distance = Vector3.Distance(nearestCanvas.transform.position, lod.transform.position);
            if (distance < nearestLodDistance)
            {
                nearestLod = lod;
                nearestLodDistance = distance;
            }
        }
        string lodState = nearestLod != null && nearestLodDistance < 5f
            ? $"path='{GetTransformPath(nearestLod.transform)}',distance={nearestLod.CurrentDistance},instances={nearestLod.InstanceCount},radius={nearestLod.Radius:F2}"
            : "<none>";
        int distanceDecimeters = Mathf.RoundToInt(nearestDistance * 10f);
        string state =
            $"path='{nearestPath}'; headDistance={nearestDistance:F2}; distanceDm={distanceDecimeters}; " +
            $"canvasEnabled={nearestCanvas.enabled}; activeSelf={nearestCanvas.gameObject.activeSelf}; " +
            $"activeHierarchy={nearestCanvas.gameObject.activeInHierarchy}; renderers={rendererCount}; " +
            $"meshes={meshCount}; culled={culledCount}; transparent={transparentCount}; " +
            $"mirrorsEnabled={enabledMirrorCount}; sourceShader='{firstMaterial}'; texture='{firstTexture}'; " +
            $"sourceGuiZTest={sourceGuiZTest}; mirrorGuiZTest={mirrorGuiZTest}; " +
            $"eyeNear={_sourceCameras[0].nearClipPlane:F3}; lod={lodState}";
        if (!string.Equals(state, _lastEquipmentDisplayDiagnosticState, StringComparison.Ordinal))
        {
            _lastEquipmentDisplayDiagnosticState = state;
            Plugin.Logger.LogInfo($"[StereoUI][EquipmentTransition] {state}");
        }
    }

    private static void DestroyWorldSpaceCanvasMirror(
        WorldSpaceCanvasMirror mirror)
    {
        if (mirror.Material != null)
        {
            Destroy(mirror.Material);
        }
        if (mirror.GameObject != null)
        {
            Destroy(mirror.GameObject);
        }
    }

    private static Quaternion GetLevelRotation(Quaternion rotation)
    {
        Vector3 levelForward = rotation * Vector3.forward;
        levelForward.y = 0f;
        if (levelForward.sqrMagnitude <= 0.0001f)
        {
            return Quaternion.Euler(0f, rotation.eulerAngles.y, 0f);
        }
        return Quaternion.LookRotation(levelForward.normalized, Vector3.up);
    }

    private bool IsComputerDesktopOpen()
    {
        try
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.handle != _computerResolveSceneHandle ||
                Time.unscaledTime >= _nextComputerResolveAt)
            {
                _computerResolveSceneHandle = scene.handle;
                _nextComputerResolveAt = Time.unscaledTime + 1f;
                _computers =
                    FindObjectsOfType<__Project__.Scripts.Computer.Computer>();
            }

            foreach (__Project__.Scripts.Computer.Computer computer in _computers)
            {
                if (computer != null && computer.OpenPC)
                {
                    return true;
                }
            }
        }
        catch
        {
            // Computer UI is optional; keep normal HUD capture operational.
        }

        return false;
    }

    private static string GetTransformPath(Transform transform)
    {
        if (transform == null)
        {
            return "<null>";
        }

        var names = new List<string>();
        Transform current = transform;
        while (current != null)
        {
            names.Add(current.name);
            current = current.parent;
        }
        names.Reverse();
        return string.Join("/", names);
    }

    private static void LogNativeReport(
        string prefix,
        Func<IntPtr, uint, int> nativeCall)
    {
        IntPtr buffer = Marshal.AllocHGlobal(ReportBufferCapacity);
        try
        {
            int requiredCapacity = nativeCall(buffer, (uint)ReportBufferCapacity);
            if (requiredCapacity <= 1 || requiredCapacity > ReportBufferCapacity)
            {
                Plugin.Logger.LogError(
                    $"{prefix} Native call returned invalid report size {requiredCapacity}.");
                return;
            }

            LogReportLines(prefix, Marshal.PtrToStringUTF8(buffer) ?? "<empty report>");
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static void LogReportLines(string prefix, string report)
    {
        foreach (string line in report.Split(
                     new[] { '\r', '\n' },
                     StringSplitOptions.RemoveEmptyEntries))
        {
            Plugin.Logger.LogInfo($"{prefix} {line}");
        }
    }
}

[HarmonyPatch(
    typeof(UniversalRenderPipeline),
    nameof(UniversalRenderPipeline.Render),
    new[]
    {
        typeof(ScriptableRenderContext),
        typeof(Il2CppSystem.Collections.Generic.List<Camera>)
    })]
internal static class UniversalRenderPipelineStereoPatch
{
    private static void Prefix(
        ScriptableRenderContext renderContext,
        out long __state)
    {
        D3D11OpenXRBridgeProbe bridge = D3D11OpenXRBridgeProbe.Active;
        if (bridge != null && bridge.SuppressPipelineHooks)
        {
            __state = 0;
            return;
        }

        __state = System.Diagnostics.Stopwatch.GetTimestamp();
        bridge?.RenderScheduledEyes(renderContext);
    }

    private static void Postfix(long __state)
    {
        if (__state == 0)
        {
            return;
        }

        D3D11OpenXRBridgeProbe bridge = D3D11OpenXRBridgeProbe.Active;
        bridge?.CompleteScheduledEyes(__state);
        bridge?.QueueOpenXRFrame();
    }
}
