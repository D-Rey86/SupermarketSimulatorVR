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
    [StructLayout(LayoutKind.Sequential)]
    private struct StereoViewSizeLimits
    {
        internal uint RecommendedWidth;
        internal uint RecommendedHeight;
        internal uint MaxWidth;
        internal uint MaxHeight;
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
        internal Renderer MopGroundContactRenderer;
        internal bool Attached;
    }

    private sealed class WorldSpaceCanvasPanel
    {
        internal Canvas Source;
        internal RenderTexture Texture;
        internal GameObject GameObject;
        internal Material Material;
        internal float NextCaptureAt;
        internal bool ScannerPanel;
        internal bool TabletPanel;
        internal bool NotebookPanel;
        internal RectTransform PhysicalScreen;
        internal float NextPhysicalScreenResolveAt;
        internal int[] CaptureOriginalLayers = Array.Empty<int>();
        internal Camera[] CaptureOriginalCameras = Array.Empty<Camera>();
        internal float[] CaptureOriginalPlaneDistances = Array.Empty<float>();
        internal bool HasLocalBounds;
        internal Vector3 LocalCenter;
        internal float LocalWidth;
        internal float LocalHeight;
    }

    private sealed class WorldSpaceCanvasInfo
    {
        internal Canvas Source;
        internal string Path;
        internal bool Desktop;
        internal bool Landmark;
        internal bool Notebook;
        internal bool Tablet;
        internal bool Scanner;
        internal bool Equipment;
        internal bool ScaleInteraction;
        internal bool CheckoutInteraction;
        internal OrderNotebook NotebookInstance;
        internal OrderNotebookContainer NotebookContainer;
    }

    private const string NativeLibraryName = "SupermarketSimulatorVR.OpenXR.dll";
    private const int ReportBufferCapacity = 64 * 1024;
    private const int StereoViewFloatCount = 22;
    private const int ControllerStateFloatCount = 50;
    private const int ControllerHandStride = 25;
    private const float StatusPollIntervalSeconds = 1f;
    private const float StartupDelaySeconds = 3f;
    private const float MaximumRetryDelaySeconds = 30f;
    private const int BaseEyeTextureWidth = 2212;
    private const int BaseEyeTextureHeight = 2352;
    private const float EyeRenderScale = 0.70f;
    private const int VrUiLayer = 5;
    private const int VrUiLayerMask = 1 << VrUiLayer;
    private const int VrUiPanelLayer = 30;
    private const int VrUiPanelLayerMask = 1 << VrUiPanelLayer;
    private const int VrToolLayer = 29;
    private const int VrToolLayerMask = 1 << VrToolLayer;
    private const float ControllerAimRayLength = 3.0f;
    private const float GameplayUiAimRayLength = 6.0f;
    private const float ControllerAimRayWidth = 0.004f;
    private const float TeleportAimRayLength = 12.0f;

    private int _eyeTextureWidth = BaseEyeTextureWidth;
    private int _eyeTextureHeight = BaseEyeTextureHeight;
    private int _gameplayUiTextureWidth = 1920;
    private int _gameplayUiTextureHeight = 1080;
    private int _uiSizePercent = 100;
    private int _uiHorizontalPositionCentimeters;
    private int _uiVerticalPositionCentimeters;
    private float _uiDistanceMeters = 2f;

    internal static string CurrentVrResolution => Active == null
        ? $"{BaseEyeTextureWidth} × {BaseEyeTextureHeight} per eye"
        : $"{Active._eyeTextureWidth} × {Active._eyeTextureHeight} per eye";

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int StartFrameLoopDelegate(
        IntPtr leftNativeTexture,
        IntPtr rightNativeTexture,
        IntPtr output,
        uint capacity);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int QueryStereoViewSizeLimitsDelegate(
        out StereoViewSizeLimits limits,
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
    private delegate int SetBrightnessScaleDelegate(float scale);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int SetStereoSeparationScaleDelegate(float scale);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr GetRenderEventFuncDelegate();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void StopFrameLoopDelegate();

    private readonly RenderTexture[] _cameraRenderTextures = new RenderTexture[2];
    private readonly RenderTexture[] _submissionRenderTextures = new RenderTexture[2];
    private readonly GameObject[] _sourceCameraObjects = new GameObject[2];
    private readonly Camera[] _sourceCameras = new Camera[2];
    private readonly UniversalAdditionalCameraData[] _sourceCameraData =
        new UniversalAdditionalCameraData[2];
    private Camera _mainCameraDataSource;
    private UniversalAdditionalCameraData _mainCameraData;
    private readonly Vector3[] _eyePositions = new Vector3[2];
    private readonly Quaternion[] _eyeRotations = new Quaternion[2];
    private readonly float[] _viewValues = new float[StereoViewFloatCount];
    private readonly float[] _controllerValues = new float[ControllerStateFloatCount];
    private readonly GameObject[] _controllerGripObjects = new GameObject[2];
    private readonly GameObject[] _controllerAimObjects = new GameObject[2];
    private readonly List<HeldToolAttachment> _heldToolAttachments = new();
    private int _heldToolReferenceBindingVersion = -1;
    private float _nextHeldToolReferenceResolveAt;
    private Transform _heldToolCameraPivot;
    private Transform _heldToolBat;
    private Mop _heldToolMop;
    private Sponge _heldToolSponge;
    private Crate _heldToolCrate;
    private Transform _heldToolOnlineTools;
    private TrashbagInteraction _heldToolTrashbag;
    private PlayerObjectHolder _heldToolObjectHolder;
    private int _lastHeldObjectId;
    private bool _lastHeldObjectIsOrderPaperBag;
    private static readonly Vector3 OnlinePaperPosePosition = new(0.3313f, 0.2329f, 0.0822f);
    private static readonly Quaternion OnlinePaperPoseRotation = new(0.759766f, -0.124318f, -0.163415f, 0.616926f);
    private static readonly Vector3 OnlineBagPosePosition = new(-0.2885f, 0.0178f, -0.1015f);
    private static readonly Quaternion OnlineBagPoseRotation = new(0.499756f, -0.018204f, 0.034608f, 0.865283f);
    private static readonly Vector3 TabletPosePosition = new(0.0338f, 0.0211f, -0.0147f);
    private static readonly Quaternion TabletPoseRotation = new(0.219885f, 0.084026f, -0.648775f, 0.723659f);
    private static readonly Vector3 TrashBagPosePosition = new(0.0020f, -0.0596f, -0.4430f);
    private static readonly Quaternion TrashBagPoseRotation = new(0.585625f, 0.311538f, 0.213728f, 0.717152f);
    private readonly LineRenderer[] _controllerAimLines = new LineRenderer[2];
    private readonly Material[] _controllerMaterials = new Material[2];
    private Mesh _controllerGripMesh;
    private GameObject _controllerUiReticleObject;
    private Material _controllerUiReticleMaterial;
    private GameObject _controllerUiReticleOutlineObject;
    private Material _controllerUiReticleOutlineMaterial;
    private GameObject _teleportMarkerObject;
    private Mesh _teleportMarkerMesh;
    private Material _teleportMarkerMaterial;
    private bool _teleportAimActive;
    private bool _teleportTargetValid;
    private Vector3 _teleportRootDestination;

    private IntPtr _library;
    private IntPtr _viewBuffer;
    private IntPtr _controllerBuffer;
    private GetLatestStereoViewsDelegate _getLatestViews;
    private GetLatestControllerStateDelegate _getLatestControllerState;
    private GetFrameLoopStatusDelegate _getStatus;
    private NotifyUnityStereoFrameDelegate _notifyUnityFrame;
    private SetBrightnessScaleDelegate _setBrightnessScale;
    private SetStereoSeparationScaleDelegate _setStereoSeparationScale;
    private StopFrameLoopDelegate _stop;
    private IntPtr _renderEventFunc;
    private float _nextStatusPoll;
    private float _startAt;
    private bool _started;
    private bool _startupDisabled;
    private int _retryAttempt;
    private bool _trackingOriginCaptured;
    private bool _firstStereoRenderLogged;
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
    private int _lastUiPassLoggedSceneHandle = -1;
    private bool _lastGameplayMenuOpen;
    private Canvas[] _overlayCanvases = Array.Empty<Canvas>();
    private int[] _overlayOriginalRootLayers = Array.Empty<int>();
    private RenderMode[] _overlayOriginalModes = Array.Empty<RenderMode>();
    private Camera[] _overlayOriginalCameras = Array.Empty<Camera>();
    private float[] _overlayOriginalPlaneDistances = Array.Empty<float>();
    private readonly List<Canvas> _overlayCanvasScratch = new();
    private readonly List<RenderMode> _overlayModeScratch = new();
    private readonly List<Camera> _overlayCameraScratch = new();
    private readonly List<float> _overlayPlaneDistanceScratch = new();
    private readonly List<WorldSpaceCanvasInfo> _worldSpaceCanvasInfoScratch =
        new();
    private WorldSpaceCanvasInfo[] _worldSpaceCanvasInfos =
        Array.Empty<WorldSpaceCanvasInfo>();
    private readonly Dictionary<int, WorldSpaceCanvasPanel> _worldSpaceCanvasPanels = new();
    private readonly List<WorldSpaceCanvasInfo> _worldSpaceCanvasPanelCandidates = new();
    private Comparison<WorldSpaceCanvasInfo> _worldSpaceCanvasPanelComparison;
    private Vector3 _worldSpaceCanvasSortHeadPosition;
    private readonly HashSet<int> _worldSpaceCanvasPanelSeenIds = new();
    private readonly List<int> _worldSpaceCanvasPanelStaleIds = new();
    private GameObject _gameplayUiCaptureCameraObject;
    private Camera _gameplayUiCaptureCamera;
    private RenderTexture _gameplayUiTexture;
    private GameObject _gameplayUiPanelObject;
    private MeshRenderer _gameplayUiPanelRenderer;
    private Mesh _gameplayUiPanelMesh;
    private Material _gameplayUiPanelMaterial;
    private GameObject _controllerUiOverlayCursorObject;
    private RectTransform _controllerUiOverlayCursorRect;
    private Vector2 _controllerUiNormalizedPosition;
    private bool _capturedOverlayCursorActive;
    private SettingPriceCanvas _settingPriceCanvas;
    private float _nextSettingPriceCanvasResolveAt;
    private DailyStatisticsScreen _dailyStatisticsScreen;
    private float _nextDailyStatisticsScreenResolveAt;
    private bool _gameplayUiCaptureFailureLogged;
    private ulong _lastViewSequence;
    private ulong _lastControllerSequence;
    private bool _controllerTrackingLogged;
    private bool _controllerVisualsLogged;
    private bool _dominantAimWorldValid;
    private Vector3 _dominantAimWorldPosition;
    private Quaternion _dominantAimWorldRotation;
    private PointerEventData _controllerPointerData;
    private EventSystem _controllerPointerEventSystem;
    private int _controllerPointerSceneHandle = -1;
    private GameObject _controllerHoverTarget;
    private readonly List<GameObject> _controllerHoverPath = new();
    private readonly List<GameObject> _controllerHoverScratchPath = new();
    private readonly Il2CppSystem.Collections.Generic.List<RaycastResult>
        _controllerUiRaycastResults = new();
    private GameObject _controllerPressTarget;
    private bool _controllerUiTriggerPressed;
    private bool _controllerUiDirectPress;
    private bool _controllerUiDropdownStickReleased = true;
    private TMP_Dropdown _controllerUiNativeDropdown;
    private Color _controllerUiNativeDropdownCaptionColor = Color.white;
    private int _controllerUiDropdownCleanupFrames;
    private float _nextControllerUiScrollAt;
    private bool _controllerUiFaulted;
    private bool _virtualKeyboardFailureLogged;
    private bool _controllerUiSuppressedByToolWheel;
    private bool _controllerUiHitValid;
    private bool _controllerUiWorldBlocksUi;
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
    private int _equipmentResolveSceneHandle = -1;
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
    private Vector3 _latestTrackingCenterPosition;
    private bool _latestTrackingCenterValid;
    private string _lastStatus = string.Empty;
    private string _lastControllerCompatibility = string.Empty;
    private string _lastLoggedFailureStatus = string.Empty;

    private sealed class OpenXrStartupException : Exception
    {
        internal string Status { get; }

        internal OpenXrStartupException(string status, string message)
            : base(message)
        {
            Status = status;
        }
    }
    private VrSettingsMenu.VrAntiAliasingMode _activeAntiAliasing =
        VrSettingsMenu.VrAntiAliasingMode.Off;
    private int _msaaSamples = 1;
    private int _worldScalePercent = 100;
    private float _trackingSpaceScale = 1f;
    private int _heightOffsetCentimeters;
    private int _brightnessPercent = 100;
    private int _stereoSeparationPercent = 100;
    private int _lastResolvedFrame = -1;
    private bool _msaaResolveFailureLogged;
    private VrSettingsMenu.VrAntiAliasingMode? _lastLoggedEyeAntiAliasing;
    private readonly VrSettingsMenu.VrAntiAliasingMode?[]
        _lastConfiguredEyeAntiAliasing = new VrSettingsMenu.VrAntiAliasingMode?[2];
    private readonly MeshRenderer[] _postTaaUiRenderers = new MeshRenderer[2];
    private readonly bool[] _postTaaUiRendererWasEnabled = new bool[2];
    private CommandBuffer _postTaaUiCommandBuffer;
    private bool _postTaaUiCompositeEnabled = true;
    private bool _postTaaUiCompositeLogged;
    private bool _inlineUiTaaBypassLogged;

    internal static D3D11OpenXRBridgeProbe Active { get; private set; }

    private static int DominantHandIndex =>
        (int)VrSettingsMenu.ConfiguredDominantHand;

    private static int NonDominantHandIndex => 1 - DominantHandIndex;

    private float DominantTrigger =>
        _controllerValues[DominantHandIndex * ControllerHandStride + 18];

    private float NonDominantTrigger =>
        _controllerValues[NonDominantHandIndex * ControllerHandStride + 18];

    private LineRenderer DominantAimLine => _controllerAimLines[DominantHandIndex];

    private static Color ControllerAimColor(int hand)
    {
        return hand == 0
            ? new Color(0.10f, 0.65f, 1.00f, 1.00f)
            : new Color(1.00f, 0.35f, 0.10f, 1.00f);
    }

    internal static bool TryGetDominantAimRay(out Ray ray)
    {
        if (Active != null && Active._dominantAimWorldValid)
        {
            ray = new Ray(
                Active._dominantAimWorldPosition,
                Active._dominantAimWorldRotation * Vector3.forward);
            return true;
        }

        ray = default;
        return false;
    }

    internal static bool TryGetRightAimRay(out Ray ray)
    {
        if (Active != null &&
            (Mathf.RoundToInt(
                Active._controllerValues[ControllerHandStride + 15]) & 3) == 3 &&
            Active._controllerAimObjects[1] != null)
        {
            Transform aim = Active._controllerAimObjects[1].transform;
            ray = new Ray(aim.position, aim.forward);
            return true;
        }

        ray = default;
        return false;
    }

    internal static bool TryGetControllerAimWorldDirection(
        int handIndex,
        out Vector3 direction)
    {
        direction = default;
        D3D11OpenXRBridgeProbe active = Active;
        if (active == null || handIndex < 0 || handIndex > 1)
        {
            return false;
        }

        int flags = Mathf.RoundToInt(
            active._controllerValues[handIndex * ControllerHandStride + 15]);
        GameObject aim = active._controllerAimObjects[handIndex];
        // Both tracked aim transforms are updated every frame. Only the
        // configured dominant hand's object is active because it owns the
        // visible laser, so activeInHierarchy is not a tracking-validity test.
        if (aim == null || (flags & 3) != 3)
        {
            return false;
        }

        direction = aim.transform.forward;
        return true;
    }

    internal static bool TryGetControllerGripWorldPosition(
        int handIndex,
        out Vector3 position)
    {
        return TryGetControllerGripWorldPose(
            handIndex, out position, out _);
    }

    internal static bool TryGetControllerGripWorldPose(
        int handIndex,
        out Vector3 position,
        out Quaternion rotation)
    {
        position = default;
        rotation = default;
        D3D11OpenXRBridgeProbe active = Active;
        if (active == null || handIndex < 0 || handIndex > 1)
        {
            return false;
        }

        GameObject grip = active._controllerGripObjects[handIndex];
        int flags = Mathf.RoundToInt(
            active._controllerValues[handIndex * ControllerHandStride + 7]);
        if (grip == null || !grip.activeInHierarchy || (flags & 3) != 3)
        {
            return false;
        }

        position = grip.transform.position;
        rotation = grip.transform.rotation;
        return true;
    }

    private bool TryGetDominantAimWorldHit(
        float requestedDistance,
        out RaycastHit hit)
    {
        float distance = Mathf.Max(0.02f, requestedDistance);
        if (!_dominantAimWorldValid)
        {
            hit = default;
            return false;
        }

        return Physics.Raycast(
                _dominantAimWorldPosition,
                _dominantAimWorldRotation * Vector3.forward,
                out hit,
                distance,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
    }

    private float ClampDominantAimLineToWorld(float requestedDistance)
    {
        float distance = Mathf.Max(0.02f, requestedDistance);
        if (TryGetDominantAimWorldHit(distance, out RaycastHit hit))
        {
            return Mathf.Max(0.02f, hit.distance - 0.006f);
        }

        return distance;
    }

    private bool WorldHitBelongsToControllerUiSurface(RaycastHit hit)
    {
        Transform uiRoot = _controllerUiHitEquipmentRoot;
        Transform hitTransform = hit.collider == null
            ? null
            : hit.collider.transform;
        if (uiRoot == null || hitTransform == null)
        {
            return false;
        }

        if (hitTransform == uiRoot ||
            hitTransform.IsChildOf(uiRoot) ||
            uiRoot.IsChildOf(hitTransform))
        {
            return true;
        }

        // Computer screen canvases and their physical colliders can be siblings
        // below the same Computer root. Treat that hardware as the surface of
        // its captured UI, while unrelated geometry remains an obstruction.
        foreach (__Project__.Scripts.Computer.Computer computer in _computers)
        {
            if (computer == null)
            {
                continue;
            }
            Transform computerRoot = computer.transform;
            if ((uiRoot == computerRoot || uiRoot.IsChildOf(computerRoot)) &&
                (hitTransform == computerRoot ||
                 hitTransform.IsChildOf(computerRoot)))
            {
                return true;
            }
        }

        return false;
    }

    internal bool TryApplyPostProcessAntiAliasing(
        VrSettingsMenu.VrAntiAliasingMode mode)
    {
        bool requestedPostProcessMode =
            mode == VrSettingsMenu.VrAntiAliasingMode.Off ||
            mode == VrSettingsMenu.VrAntiAliasingMode.Fxaa ||
            mode == VrSettingsMenu.VrAntiAliasingMode.Smaa ||
            mode == VrSettingsMenu.VrAntiAliasingMode.Temporal;
        if (!requestedPostProcessMode || _msaaSamples > 1)
        {
            return false;
        }

        _activeAntiAliasing = mode;
        _lastLoggedEyeAntiAliasing = null;
        VrSettingsMenu.Active?.SetActiveAntiAliasing(mode);
        Plugin.Logger.LogInfo(
            $"[VRAA] liveSwitch={mode}; renderTargets=single-sample.");
        return true;
    }

    internal bool TryApplyWorldScale(int scalePercent)
    {
        scalePercent = Mathf.Clamp(scalePercent, 50, 150);
        float previousTrackingScale = _trackingSpaceScale;
        float nextTrackingScale = 100f / scalePercent;
        if (_trackingOriginCaptured &&
            _latestTrackingCenterValid &&
            nextTrackingScale > 0.0001f)
        {
            // Keep the current head center stationary while changing the scale.
            // Controller offsets from the head still change immediately, which
            // is required for their reach to remain consistent with world size.
            Vector3 centerOffset =
                _latestTrackingCenterPosition - _trackingOriginPosition;
            _trackingOriginPosition =
                _latestTrackingCenterPosition -
                centerOffset * (previousTrackingScale / nextTrackingScale);
        }

        _worldScalePercent = scalePercent;
        _trackingSpaceScale = nextTrackingScale;
        VrSettingsMenu.Active?.SetActiveWorldScale(scalePercent);
        Plugin.Logger.LogInfo(
            $"[VRWorldScale] active={scalePercent}%; " +
            $"trackingSpaceScale={_trackingSpaceScale:F4}; " +
            "headContinuity=preserved.");
        return true;
    }

    internal bool TryApplyHeightOffset(int centimeters)
    {
        _heightOffsetCentimeters = Mathf.Clamp(centimeters, -75, 75);
        Plugin.Logger.LogInfo(
            $"[VRHeight] activeOffset={_heightOffsetCentimeters}cm; " +
            "scope=eyes-and-tracked-controllers; collider=unchanged.");
        return true;
    }

    internal bool TryApplyBrightness(int brightnessPercent)
    {
        _brightnessPercent = Mathf.Clamp(brightnessPercent, 50, 150);
        if (_setBrightnessScale == null)
        {
            return false;
        }

        int applied;
        try
        {
            applied = _setBrightnessScale(_brightnessPercent / 100f);
        }
        catch (Exception exception)
        {
            Plugin.Logger.LogError(
                $"[VRBrightness] Native brightness update failed: {exception}");
            return false;
        }

        if (applied == 0)
        {
            Plugin.Logger.LogWarning(
                "[VRBrightness] Native shader pipeline is unavailable; " +
                "the verified 100% copy path remains active.");
            return false;
        }

        VrSettingsMenu.Active?.SetActiveBrightness(_brightnessPercent);
        Plugin.Logger.LogInfo(
            $"[VRBrightness] active={_brightnessPercent}%; " +
            $"linearScale={_brightnessPercent / 100f:F2}; " +
            "scope=complete-vr-eye-image; desktop=unchanged.");
        return true;
    }

    internal bool TryApplyStereoSeparation(int separationPercent)
    {
        _stereoSeparationPercent = Mathf.Clamp(separationPercent, 0, 200);
        if (_setStereoSeparationScale == null)
        {
            return false;
        }

        int applied;
        try
        {
            applied = _setStereoSeparationScale(_stereoSeparationPercent / 100f);
        }
        catch (Exception exception)
        {
            Plugin.Logger.LogError(
                $"[VRStereoSeparation] Native update failed: {exception}");
            return false;
        }

        if (applied == 0)
        {
            return false;
        }

        VrSettingsMenu.Active?.SetActiveStereoSeparation(_stereoSeparationPercent);
        Plugin.Logger.LogInfo(
            $"[VRStereoSeparation] active={_stereoSeparationPercent}%; " +
            "headCenter=preserved; orientations=unchanged; fov=unchanged.");
        return true;
    }

    internal bool TryApplyUiSize(int sizePercent)
    {
        _uiSizePercent = Mathf.Clamp(sizePercent, 50, 150);
        ApplyGameplayUiPanelScale(
            SceneManager.GetActiveScene().buildIndex == 1);
        VrSettingsMenu.Active?.SetActiveUiSize(_uiSizePercent);
        Plugin.Logger.LogInfo(
            $"[VRUISize] active={_uiSizePercent}%; " +
            $"physicalScale={_uiSizePercent / 100f:F2}; " +
            "aspectRatio=preserved; captureResolution=unchanged.");
        return true;
    }

    internal bool TryApplyUiPosition(
        int horizontalCentimeters,
        int verticalCentimeters)
    {
        _uiHorizontalPositionCentimeters = Mathf.Clamp(
            horizontalCentimeters, -100, 100);
        _uiVerticalPositionCentimeters = Mathf.Clamp(
            verticalCentimeters, -100, 100);
        VrSettingsMenu.Active?.SetActiveUiPosition(
            _uiHorizontalPositionCentimeters,
            _uiVerticalPositionCentimeters);
        Plugin.Logger.LogInfo(
            $"[VRUIPosition] activeHorizontal=" +
            $"{_uiHorizontalPositionCentimeters}cm; " +
            $"activeVertical={_uiVerticalPositionCentimeters}cm; " +
            "space=head-relative; panelRotation=unchanged.");
        return true;
    }

    internal bool TryApplyUiDistance(float distanceMeters)
    {
        _uiDistanceMeters = Mathf.Clamp(distanceMeters, 0.75f, 4f);
        VrSettingsMenu.Active?.SetActiveUiDistance(_uiDistanceMeters);
        Plugin.Logger.LogInfo(
            $"[VRUIDistance] active={_uiDistanceMeters:F2}m; " +
            "space=head-relative; panelScale=unchanged.");
        return true;
    }

    public void Awake()
    {
        Active = this;
        DontDestroyOnLoad(gameObject);
        _worldSpaceCanvasPanelComparison = CompareWorldSpaceCanvasCandidates;
        _eyeTextureWidth = VrSettingsMenu.ConfiguredEyeWidth;
        _eyeTextureHeight = VrSettingsMenu.ConfiguredEyeHeight;
        _gameplayUiTextureWidth = VrSettingsMenu.ConfiguredUiWidth;
        _gameplayUiTextureHeight = VrSettingsMenu.ConfiguredUiHeight;
        _uiSizePercent = VrSettingsMenu.ConfiguredUiSizePercent;
        _uiHorizontalPositionCentimeters =
            VrSettingsMenu.ConfiguredUiHorizontalPositionCentimeters;
        _uiVerticalPositionCentimeters =
            VrSettingsMenu.ConfiguredUiVerticalPositionCentimeters;
        _uiDistanceMeters = VrSettingsMenu.ConfiguredUiDistanceMeters;
        _activeAntiAliasing = VrSettingsMenu.ConfiguredAntiAliasing;
        _worldScalePercent = VrSettingsMenu.ConfiguredWorldScalePercent;
        _trackingSpaceScale = 100f / _worldScalePercent;
        _heightOffsetCentimeters =
            VrSettingsMenu.ConfiguredHeightOffsetCentimeters;
        _brightnessPercent = VrSettingsMenu.ConfiguredBrightnessPercent;
        _stereoSeparationPercent = VrSettingsMenu.ConfiguredStereoSeparationPercent;
        _msaaSamples = _activeAntiAliasing switch
        {
            VrSettingsMenu.VrAntiAliasingMode.Msaa2x => 2,
            VrSettingsMenu.VrAntiAliasingMode.Msaa4x => 4,
            _ => 1
        };
        _startAt = Time.unscaledTime + StartupDelaySeconds;
        _postTaaUiCommandBuffer = new CommandBuffer
        {
            name = "SSVR Post-TAA UI Composite"
        };
    }

    private void StartPersistentSession()
    {
        try
        {
            if (_postTaaUiCommandBuffer == null)
            {
                _postTaaUiCommandBuffer = new CommandBuffer
                {
                    name = "SSVR Post-TAA UI Composite"
                };
            }
            LogCompatibilityEnvironment();
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11)
            {
                throw new NotSupportedException(
                    $"The VR bridge requires Direct3D 11; Unity is using " +
                    $"{SystemInfo.graphicsDeviceType}. Launch the game with Direct3D 11.");
            }
            QueryRuntimeEyeSize();
            if (_msaaSamples > 1)
            {
                var descriptor = new RenderTextureDescriptor(
                    _eyeTextureWidth,
                    _eyeTextureHeight,
                    RenderTextureFormat.ARGB32,
                    24)
                {
                    msaaSamples = _msaaSamples
                };
                int supportedSamples =
                    SystemInfo.GetRenderTextureSupportedMSAASampleCount(descriptor);
                if (supportedSamples < _msaaSamples)
                {
                    Plugin.Logger.LogWarning(
                        $"[VRAA] requestedMsaa={_msaaSamples}x; " +
                        $"supportedMsaa={supportedSamples}x; using={Mathf.Max(1, supportedSamples)}x.");
                    _msaaSamples = Mathf.Max(1, supportedSamples);
                    if (_msaaSamples == 1)
                    {
                        _activeAntiAliasing = VrSettingsMenu.VrAntiAliasingMode.Off;
                    }
                    else if (_msaaSamples == 2)
                    {
                        _activeAntiAliasing = VrSettingsMenu.VrAntiAliasingMode.Msaa2x;
                    }
                }
            }

            for (int eye = 0; eye < 2; ++eye)
            {
                _cameraRenderTextures[eye] = new RenderTexture(
                    _eyeTextureWidth,
                    _eyeTextureHeight,
                    24,
                    RenderTextureFormat.ARGB32,
                    RenderTextureReadWrite.sRGB)
                {
                    antiAliasing = _msaaSamples,
                    bindTextureMS = false,
                    useMipMap = false,
                    autoGenerateMips = false,
                    name = eye == 0 ? "SSVR Left Eye Camera" : "SSVR Right Eye Camera"
                };
                if (!_cameraRenderTextures[eye].Create())
                {
                    throw new InvalidOperationException(
                        $"Unity failed to create eye {eye} texture.");
                }

                _sourceCameraObjects[eye] =
                    new GameObject(eye == 0 ? "SSVR Left Eye Camera" : "SSVR Right Eye Camera");
                DontDestroyOnLoad(_sourceCameraObjects[eye]);
                _sourceCameras[eye] = _sourceCameraObjects[eye].AddComponent<Camera>();
                _sourceCameraData[eye] = _sourceCameraObjects[eye]
                    .AddComponent<UniversalAdditionalCameraData>();
                _sourceCameraObjects[eye].AddComponent<InstancedRendererCamera>();
                _sourceCameras[eye].enabled = false;
                _sourceCameras[eye].targetTexture = _cameraRenderTextures[eye];

                if (_msaaSamples > 1)
                {
                    _submissionRenderTextures[eye] = new RenderTexture(
                        _eyeTextureWidth,
                        _eyeTextureHeight,
                        0,
                        RenderTextureFormat.ARGB32,
                        RenderTextureReadWrite.sRGB)
                    {
                        antiAliasing = 1,
                        useMipMap = false,
                        autoGenerateMips = false,
                        name = eye == 0
                            ? "SSVR Left Eye Submission"
                            : "SSVR Right Eye Submission"
                    };
                    if (!_submissionRenderTextures[eye].Create())
                    {
                        throw new InvalidOperationException(
                            $"Unity failed to create eye {eye} resolve texture.");
                    }
                }
            }

            CreateGameplayUiPanelResources();
            CreateControllerVisuals();

            RenderTexture leftSubmission =
                _submissionRenderTextures[0] ?? _cameraRenderTextures[0];
            RenderTexture rightSubmission =
                _submissionRenderTextures[1] ?? _cameraRenderTextures[1];
            IntPtr leftTexture = leftSubmission.GetNativeTexturePtr();
            IntPtr rightTexture = rightSubmission.GetNativeTexturePtr();
            if (leftTexture == IntPtr.Zero || rightTexture == IntPtr.Zero)
            {
                throw new InvalidOperationException(
                    "An eye texture has no native pointer.");
            }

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
            _setBrightnessScale =
                Marshal.GetDelegateForFunctionPointer<SetBrightnessScaleDelegate>(
                    NativeLibrary.GetExport(_library, "SSVR_SetBrightnessScale"));
            _setStereoSeparationScale =
                Marshal.GetDelegateForFunctionPointer<SetStereoSeparationScaleDelegate>(
                    NativeLibrary.GetExport(_library, "SSVR_SetStereoSeparationScale"));
            var getRenderEventFunc =
                Marshal.GetDelegateForFunctionPointer<GetRenderEventFuncDelegate>(
                    NativeLibrary.GetExport(_library, "SSVR_GetRenderEventFunc"));
            _renderEventFunc = getRenderEventFunc();
            if (_renderEventFunc == IntPtr.Zero)
            {
                throw new InvalidOperationException(
                    "Native OpenXR render-thread frame callback is unavailable.");
            }
            _stop = Marshal.GetDelegateForFunctionPointer<StopFrameLoopDelegate>(
                NativeLibrary.GetExport(_library, "SSVR_StopD3D11FrameLoop"));
            _viewBuffer = Marshal.AllocHGlobal(sizeof(float) * StereoViewFloatCount);
            _controllerBuffer = Marshal.AllocHGlobal(sizeof(float) * ControllerStateFloatCount);

            string startupReport = LogNativeReport(
                "[D3D11Bridge]",
                (buffer, capacity) =>
                    start(leftTexture, rightTexture, buffer, capacity));
            string startupStatus = FinalReportStatus(startupReport);
            if (startupStatus != "started")
            {
                throw new OpenXrStartupException(
                    startupStatus, "Native OpenXR session did not start.");
            }
            VrSettingsMenu.Active?.SetActiveResolution(
                _eyeTextureWidth, _eyeTextureHeight);
            VrSettingsMenu.Active?.SetActiveAntiAliasing(_activeAntiAliasing);
            VrSettingsMenu.Active?.SetActiveWorldScale(_worldScalePercent);
            TryApplyBrightness(_brightnessPercent);
            TryApplyStereoSeparation(_stereoSeparationPercent);
            Plugin.Logger.LogInfo(
                $"[VRAA] mode={_activeAntiAliasing}; msaaSamples={_msaaSamples}; " +
                $"resolveTarget={(_msaaSamples > 1 ? "single-sample-intermediate" : "direct")}.");
            _started = true;
            _retryAttempt = 0;
            _nextStatusPoll = Time.unscaledTime + StatusPollIntervalSeconds;
        }
        catch (OpenXrStartupException exception)
        {
            Plugin.Logger.LogWarning(
                $"[D3D11Bridge] Startup status={exception.Status}; {exception.Message}");
            Shutdown();
            ScheduleRetry(exception.Status);
        }
        catch (Exception exception)
        {
            Plugin.Logger.LogError($"[D3D11Bridge] Persistent session startup failed: {exception}");
            Shutdown();
            _startupDisabled = true;
        }
    }

    private static void LogCompatibilityEnvironment()
    {
        Plugin.Logger.LogInfo(
            $"[VRCompatibility] mod={Plugin.PluginVersion}; game={Application.version}; " +
            $"unity={Application.unityVersion}; " +
            $"bepInExAssembly={typeof(BepInEx.Unity.IL2CPP.BasePlugin).Assembly.GetName().Version}.");
        Plugin.Logger.LogInfo(
            $"[VRCompatibility] os={SystemInfo.operatingSystem}; " +
            $"cpu={SystemInfo.processorType}; cores={SystemInfo.processorCount}; " +
            $"systemMemoryMiB={SystemInfo.systemMemorySize}.");
        Plugin.Logger.LogInfo(
            $"[VRCompatibility] graphicsApi={SystemInfo.graphicsDeviceType}; " +
            $"gpu={SystemInfo.graphicsDeviceName}; deviceVersion={SystemInfo.graphicsDeviceVersion}; " +
            $"graphicsMemoryMiB={SystemInfo.graphicsMemorySize}; " +
            $"maxTextureSize={SystemInfo.maxTextureSize}.");
    }

    private static string FinalReportStatus(string report)
    {
        string status = string.Empty;
        foreach (string line in report.Split(new[] { '\r', '\n' },
                     StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.StartsWith("status=", StringComparison.Ordinal))
            {
                status = line.Substring("status=".Length);
            }
        }
        return status;
    }

    private static bool IsTransientOpenXrFailure(string status)
    {
        return status == "instance-unavailable" ||
            status == "hmd-unavailable" ||
            status == "stereo-view-limits-unavailable" ||
            status == "session-unavailable" ||
            status == "reference-space-unavailable" ||
            status == "stereo-views-unavailable" ||
            status == "system-properties-unavailable" ||
            status == "swapchain-formats-unavailable" ||
            status == "swapchain-unavailable" ||
            status == "swapchain-images-unavailable" ||
            status == "runtime-exit" ||
            status == "session-begin-error" ||
            status == "session-end-error" ||
            status == "frame-error" ||
            status == "event-error";
    }

    private void ScheduleRetry(string status)
    {
        if (!IsTransientOpenXrFailure(status))
        {
            _startupDisabled = true;
            Plugin.Logger.LogError(
                $"[D3D11Bridge] OpenXR status={status}; automatic retry disabled for this failure.");
            return;
        }

        float delaySeconds = Mathf.Min(
            MaximumRetryDelaySeconds,
            2f * Mathf.Pow(2f, Mathf.Min(_retryAttempt, 4)));
        _retryAttempt = Math.Min(_retryAttempt + 1, 32);
        _startAt = Time.unscaledTime + delaySeconds;
        Plugin.Logger.LogWarning(
            $"[D3D11Bridge] OpenXR status={status}; retry {_retryAttempt} in {delaySeconds:0}s.");
    }

    private void QueryRuntimeEyeSize()
    {
        if (_library == IntPtr.Zero)
        {
            string pluginDirectory = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)
                ?? AppContext.BaseDirectory;
            _library = NativeLibrary.Load(Path.Combine(pluginDirectory, NativeLibraryName));
        }
        var query = Marshal.GetDelegateForFunctionPointer<QueryStereoViewSizeLimitsDelegate>(
            NativeLibrary.GetExport(_library, "SSVR_QueryStereoViewSizeLimits"));

        IntPtr buffer = Marshal.AllocHGlobal(ReportBufferCapacity);
        try
        {
            int requiredCapacity = query(out StereoViewSizeLimits limits,
                buffer, (uint)ReportBufferCapacity);
            if (requiredCapacity <= 1 || requiredCapacity > ReportBufferCapacity)
            {
                throw new InvalidOperationException(
                    $"OpenXR eye-size probe returned invalid report size {requiredCapacity}.");
            }
            string report = Marshal.PtrToStringUTF8(buffer) ?? string.Empty;
            LogReportLines("[OpenXRProbe]", report);
            string status = FinalReportStatus(report);
            if (limits.RecommendedWidth == 0 || limits.RecommendedHeight == 0 ||
                limits.MaxWidth == 0 || limits.MaxHeight == 0 ||
                limits.RecommendedWidth > int.MaxValue ||
                limits.RecommendedHeight > int.MaxValue ||
                limits.MaxWidth > int.MaxValue || limits.MaxHeight > int.MaxValue)
            {
                throw new OpenXrStartupException(
                    status == "ready" ? "invalid-eye-size-limits" : status,
                    "OpenXR did not provide usable primary-stereo eye-size limits.");
            }
            int deviceMaxTextureSize = SystemInfo.maxTextureSize;
            if (deviceMaxTextureSize <= 0)
            {
                throw new InvalidOperationException(
                    "Unity did not report a usable maximum texture size.");
            }
            VrSettingsMenu.SetRuntimeEyeSizeLimits(
                (int)limits.RecommendedWidth,
                (int)limits.RecommendedHeight,
                Mathf.Min((int)limits.MaxWidth, deviceMaxTextureSize),
                Mathf.Min((int)limits.MaxHeight, deviceMaxTextureSize));
            _eyeTextureWidth = VrSettingsMenu.ConfiguredEyeWidth;
            _eyeTextureHeight = VrSettingsMenu.ConfiguredEyeHeight;
            Plugin.Logger.LogInfo(
                $"[VRResolution] runtimeRecommended={limits.RecommendedWidth}x{limits.RecommendedHeight}; " +
                $"runtimeMaximum={limits.MaxWidth}x{limits.MaxHeight}; " +
                $"deviceMaxTextureSize={deviceMaxTextureSize}; " +
                $"baselineScale={VrSettingsMenu.RuntimeRecommendedBaselinePercent}%; " +
                $"selectedScale={VrSettingsMenu.ConfiguredResolutionScalePercent}%; " +
                $"allocated={_eyeTextureWidth}x{_eyeTextureHeight} per eye.");
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private void CreateGameplayUiPanelResources()
    {
        _gameplayUiTexture = new RenderTexture(
            _gameplayUiTextureWidth,
            _gameplayUiTextureHeight,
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
        VrSettingsMenu.Active?.SetActiveUiResolution(
            _gameplayUiTextureWidth, _gameplayUiTextureHeight);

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
            (float)_gameplayUiTextureWidth / _gameplayUiTextureHeight;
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
        _gameplayUiPanelRenderer = _gameplayUiPanelObject.AddComponent<MeshRenderer>();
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
        _gameplayUiPanelRenderer.sharedMaterial = _gameplayUiPanelMaterial;
        _gameplayUiPanelRenderer.shadowCastingMode = ShadowCastingMode.Off;
        _gameplayUiPanelRenderer.receiveShadows = false;
        _gameplayUiPanelObject.SetActive(false);
        ApplyGameplayUiPanelScale(
            SceneManager.GetActiveScene().buildIndex == 1);
        VrSettingsMenu.Active?.SetActiveUiSize(_uiSizePercent);
        VrSettingsMenu.Active?.SetActiveUiPosition(
            _uiHorizontalPositionCentimeters,
            _uiVerticalPositionCentimeters);
        VrSettingsMenu.Active?.SetActiveUiDistance(_uiDistanceMeters);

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
            if (!_startupDisabled && Time.unscaledTime >= _startAt)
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
                string[] statusLines = status.Split(new[] { '\r', '\n' },
                    StringSplitOptions.RemoveEmptyEntries);
                string controllerCompatibility = string.Join("\n", Array.FindAll(
                    statusLines,
                    line => line.StartsWith("controllerProfile[", StringComparison.Ordinal) ||
                        line.StartsWith("controllerAvailableInputs[", StringComparison.Ordinal)));
                if (controllerCompatibility.Length > 0 &&
                    !string.Equals(controllerCompatibility, _lastControllerCompatibility,
                        StringComparison.Ordinal))
                {
                    _lastControllerCompatibility = controllerCompatibility;
                    LogReportLines("[VRCompatibility]", controllerCompatibility);
                }
                // Rolling counters change every poll. Log an actual session failure
                // once per distinct status, not every second or for transient
                // text such as a profile query error.
                string failureStatus = Array.Find(statusLines,
                    line => line.StartsWith("status=", StringComparison.Ordinal) &&
                        (line.IndexOf("error", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         line.IndexOf("failed", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         line.IndexOf("runtime-exit", StringComparison.OrdinalIgnoreCase) >= 0));
                if (firstStatus ||
                    (!string.IsNullOrEmpty(failureStatus) &&
                     !string.Equals(failureStatus, _lastLoggedFailureStatus,
                         StringComparison.Ordinal)))
                {
                    _lastLoggedFailureStatus = failureStatus ?? string.Empty;
                    LogReportLines("[D3D11Frame]", status);
                }
                if (!string.IsNullOrEmpty(failureStatus))
                {
                    string failure = failureStatus.Substring("status=".Length);
                    Plugin.Logger.LogWarning(
                        $"[D3D11Bridge] OpenXR session stopped: {failure}.");
                    Shutdown();
                    ScheduleRetry(failure);
                }
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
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

            const int teleportRingSegments = 48;
            const float teleportRingInnerRadius = 0.16f;
            const float teleportRingOuterRadius = 0.20f;
            Vector3[] teleportVertices = new Vector3[teleportRingSegments * 2];
            int[] teleportTriangles = new int[teleportRingSegments * 6];
            for (int segment = 0; segment < teleportRingSegments; ++segment)
            {
                float angle = segment * Mathf.PI * 2f / teleportRingSegments;
                float sin = Mathf.Sin(angle);
                float cos = Mathf.Cos(angle);
                teleportVertices[segment * 2] = new Vector3(
                    sin * teleportRingInnerRadius, 0f, cos * teleportRingInnerRadius);
                teleportVertices[segment * 2 + 1] = new Vector3(
                    sin * teleportRingOuterRadius, 0f, cos * teleportRingOuterRadius);
                int next = (segment + 1) % teleportRingSegments;
                int triangle = segment * 6;
                teleportTriangles[triangle] = segment * 2;
                teleportTriangles[triangle + 1] = segment * 2 + 1;
                teleportTriangles[triangle + 2] = next * 2 + 1;
                teleportTriangles[triangle + 3] = segment * 2;
                teleportTriangles[triangle + 4] = next * 2 + 1;
                teleportTriangles[triangle + 5] = next * 2;
            }
            _teleportMarkerMesh = new Mesh
            {
                name = "SSVR Teleport Target Ring",
                vertices = teleportVertices,
                triangles = teleportTriangles
            };
            _teleportMarkerMesh.RecalculateNormals();
            _teleportMarkerMesh.RecalculateBounds();
            _teleportMarkerMaterial = new Material(shader)
            {
                name = "SSVR Teleport Target Material",
                renderQueue = 4998
            };
            SetTeleportVisualColor(false);
            _teleportMarkerObject = new GameObject("SSVR Teleport Target");
            _teleportMarkerObject.layer = VrUiPanelLayer;
            _teleportMarkerObject.transform.SetParent(transform, false);
            MeshFilter teleportFilter = _teleportMarkerObject.AddComponent<MeshFilter>();
            teleportFilter.sharedMesh = _teleportMarkerMesh;
            MeshRenderer teleportRenderer =
                _teleportMarkerObject.AddComponent<MeshRenderer>();
            teleportRenderer.sharedMaterial = _teleportMarkerMaterial;
            teleportRenderer.shadowCastingMode = ShadowCastingMode.Off;
            teleportRenderer.receiveShadows = false;
            _teleportMarkerObject.SetActive(false);

            Plugin.Logger.LogInfo(
                $"[ControllerVisuals] created=true; shader='{shader.name}'; " +
                $"surface={_controllerMaterials[0]?.HasProperty("_Surface")}; " +
                $"baseMap={_controllerMaterials[0]?.HasProperty("_BaseMap")}; " +
                $"srcBlend={_controllerMaterials[0]?.HasProperty("_SrcBlend")}; " +
                $"zWrite={_controllerMaterials[0]?.HasProperty("_ZWrite")}; " +
                "mode=pose-only; gameplayInput=unchanged.");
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
            _dominantAimWorldValid = false;
            _controllerUiHitValid = false;
            CancelTeleportAim();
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
                _controllerAimObjects[hand].SetActive(
                    active && hand == (int)VrSettingsMenu.ConfiguredDominantHand);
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
        if (_teleportMarkerObject != null)
        {
            Destroy(_teleportMarkerObject);
            _teleportMarkerObject = null;
        }
        if (_teleportMarkerMaterial != null)
        {
            Destroy(_teleportMarkerMaterial);
            _teleportMarkerMaterial = null;
        }
        if (_teleportMarkerMesh != null)
        {
            Destroy(_teleportMarkerMesh);
            _teleportMarkerMesh = null;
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
        _dominantAimWorldValid = false;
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
                        inverseOriginRotation *
                        (trackingPosition - _trackingOriginPosition) *
                        _trackingSpaceScale;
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
                aim.SetActive(
                    aimValid && hand == (int)VrSettingsMenu.ConfiguredDominantHand);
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
                        inverseOriginRotation *
                        (trackingPosition - _trackingOriginPosition) *
                        _trackingSpaceScale;
                    Quaternion relativeRotation =
                        inverseOriginRotation * trackingRotation;
                    aim.transform.SetPositionAndRotation(
                        viewBasePosition + viewBaseRotation * relativePosition,
                        viewBaseRotation * relativeRotation);
                    if (hand == (int)VrSettingsMenu.ConfiguredDominantHand)
                    {
                        _dominantAimWorldValid = true;
                        _dominantAimWorldPosition = aim.transform.position;
                        _dominantAimWorldRotation = aim.transform.rotation;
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
        // Attachment ownership must follow the authoritative local-player
        // binding. Equipment interaction components can exist before their
        // m_PlayerInstance fields are initialized on the first day, which
        // previously left the held-object carrier at its desktop pose until a
        // later day/equipment lifecycle populated one of those fields.
        PlayerInstance player = GameplayVrBinding.LocalPlayer;
        if (player == null)
        {
            RestoreHeldToolAttachments();
            ClearHeldToolReferenceCache();
            return;
        }

        int bindingVersion = GameplayVrBinding.BindingVersion;
        bool referencesComplete =
            _heldToolCameraPivot != null &&
            _heldToolBat != null &&
            _heldToolMop != null &&
            _heldToolSponge != null &&
            _heldToolCrate != null &&
            _heldToolOnlineTools != null &&
            _heldToolTrashbag != null &&
            _heldToolObjectHolder != null;
        if (_heldToolReferenceBindingVersion != bindingVersion ||
            (!referencesComplete &&
             Time.unscaledTime >= _nextHeldToolReferenceResolveAt))
        {
            ResolveHeldToolReferences(player, bindingVersion);
        }

        Transform bat = _heldToolBat;
        Mop localMop = _heldToolMop;
        Sponge localSponge = _heldToolSponge;
        Crate localCrate = _heldToolCrate;
        Transform mop = localMop == null || localMop.MobModel == null
            ? null
            : localMop.MobModel.transform;
        Transform sponge = localSponge == null || localSponge.SqueegeeModel == null
            ? null
            : localSponge.SqueegeeModel.transform;
        Transform crate = localCrate == null || localCrate.CrateModel == null
            ? null
            : localCrate.CrateModel.transform;
        TrashbagInteraction localTrashbag = _heldToolTrashbag;
        TrashBag activeTrashBag = localTrashbag == null
            ? null
            : localTrashbag.m_TrashBag;
        Transform trashBagModel = activeTrashBag == null ||
            activeTrashBag.TrashBagModel == null
            ? null
            : activeTrashBag.TrashBagModel.transform;
        Transform onlineTools = _heldToolOnlineTools;
        Transform tablet = _tabletDevice == null ? null : _tabletDevice.m_Tablet;
        Transform scanner = _scannerDevice == null ? null : _scannerDevice.m_Scanner;
        bool tabletOpen = _tabletDevice != null && _tabletDevice.m_IsOpen;
        PlayerObjectHolder objectHolder = _heldToolObjectHolder;
        GameObject currentObject = objectHolder == null
            ? null
            : objectHolder.CurrentObject;
        int currentObjectId = currentObject == null
            ? 0
            : currentObject.GetInstanceID();
        if (currentObjectId != _lastHeldObjectId)
        {
            _lastHeldObjectId = currentObjectId;
            _lastHeldObjectIsOrderPaperBag = currentObject != null &&
                currentObject.GetComponent<OrderPaperBag>() != null;
            if (currentObject != null)
            {
                Plugin.Logger.LogInfo(
                    $"[ControllerAttachment] heldObject='{GetTransformPath(currentObject.transform)}'; " +
                    $"orderPaperBag={_lastHeldObjectIsOrderPaperBag}.");
            }
        }
        // The live OrderPaperBag is carried by Object Holder, not by
        // OnlineOrderToolsContainer/PaperBagContainer. Keep other carried
        // objects on the validated left-hand path.
        bool holdingOrderPaperBag = _lastHeldObjectIsOrderPaperBag;
        bool hasHeldCrate = _crateInteraction != null &&
            _crateInteraction.m_PlayerInstance != null &&
            _crateInteraction.m_PlayerInstance.Pointer == player.Pointer &&
            _crateInteraction.m_CurrentCrate != null;
        Transform heldObjectCarrier = objectHolder == null
            ? null
            : objectHolder.m_ObjectHolder;
        bool hasHeldObject = currentObject != null || hasHeldCrate;
        Vector3 onlinePaperOffset = new(0f, 0f, 0.20f);
        Vector3 heldObjectOffset = new(0f, 0f, 0.35f);

        ApplyHeldToolAttachment(
            bat,
            rightGrip,
            bat != null && bat.gameObject.activeInHierarchy,
            // Keep the confirmed bat base offset with its baked pose.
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
            Quaternion.Euler(0f, 270f, 0f),
            userPositionOverride: TabletPosePosition,
            userRotationOverride: TabletPoseRotation);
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
            onlinePaperOffset,
            Quaternion.identity,
            userPositionOverride: OnlinePaperPosePosition,
            userRotationOverride: OnlinePaperPoseRotation);
        ApplyHeldToolAttachment(
            crate,
            leftGrip,
            crate != null && localCrate != null && localCrate.IsEnabled,
            new Vector3(0f, 0f, 0.28f),
            Quaternion.identity);
        ApplyHeldToolAttachment(
            trashBagModel,
            leftGrip,
            trashBagModel != null && localTrashbag.Enable &&
            activeTrashBag.IsEnabled,
            new Vector3(0f, 0f, 0.18f),
            Quaternion.identity,
            userPositionOverride: TrashBagPosePosition,
            userRotationOverride: TrashBagPoseRotation);
        ApplyHeldToolAttachment(
            heldObjectCarrier,
            holdingOrderPaperBag ? rightGrip : leftGrip,
            heldObjectCarrier != null && hasHeldObject,
            heldObjectOffset,
            Quaternion.identity,
            userPositionOverride: holdingOrderPaperBag
                ? OnlineBagPosePosition
                : Vector3.zero,
            userRotationOverride: holdingOrderPaperBag
                ? OnlineBagPoseRotation
                : Quaternion.identity);
        PhysicalToolGestures.Process(player, bat, mop, sponge);
    }

    private void ResolveHeldToolReferences(
        PlayerInstance player,
        int bindingVersion)
    {
        _heldToolReferenceBindingVersion = bindingVersion;
        _nextHeldToolReferenceResolveAt = Time.unscaledTime + 1f;
        _heldToolCameraPivot = player.transform.Find("Camera Pivot");
        _heldToolBat = _heldToolCameraPivot == null
            ? null
            : _heldToolCameraPivot.Find("BaseballBatHolder/SM_BaseballBat");
        _heldToolMop = _heldToolCameraPivot == null
            ? null
            : _heldToolCameraPivot.Find("Mop")?.GetComponent<Mop>();
        _heldToolSponge = _heldToolCameraPivot == null
            ? null
            : _heldToolCameraPivot.Find("Sponge")?.GetComponent<Sponge>();
        _heldToolCrate = _heldToolCameraPivot == null
            ? null
            : _heldToolCameraPivot.Find("Crate")?.GetComponent<Crate>();
        _heldToolOnlineTools = _heldToolCameraPivot == null
            ? null
            : _heldToolCameraPivot.Find("OnlineOrderToolsContainer");
        _heldToolTrashbag = player.TrashbagInteraction;
        _heldToolObjectHolder = player.PlayerObjectHolder;
    }

    private void ClearHeldToolReferenceCache()
    {
        _heldToolReferenceBindingVersion = -1;
        _nextHeldToolReferenceResolveAt = 0f;
        _heldToolCameraPivot = null;
        _heldToolBat = null;
        _heldToolMop = null;
        _heldToolSponge = null;
        _heldToolCrate = null;
        _heldToolOnlineTools = null;
        _heldToolTrashbag = null;
        _heldToolObjectHolder = null;
    }

    private void ApplyHeldToolAttachment(
        Transform target,
        Transform grip,
        bool shouldAttach,
        Vector3 localPosition,
        Quaternion localRotation,
        Vector3? userPositionOverride = null,
        Quaternion? userRotationOverride = null)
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
                UserRotation = userRotationOverride ?? GetBakedToolRotation(target),
                UserPosition = userPositionOverride ?? GetBakedToolPosition(target),
                OriginalParent = target.parent,
                OriginalLocalPosition = target.localPosition,
                OriginalLocalRotation = target.localRotation,
                OriginalLocalScale = target.localScale,
                MopGroundContactRenderer = ResolveMopGroundContactRenderer(target)
            };
            _heldToolAttachments.Add(state);
        }

        if (userPositionOverride.HasValue)
        {
            state.UserPosition = userPositionOverride.Value;
        }
        if (userRotationOverride.HasValue)
        {
            state.UserRotation = userRotationOverride.Value;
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
            // Preserve the validated base offsets in the scaled visual-grip
            // coordinate system. Apply baked pose offsets as unscaled
            // controller-local meters.
            grip.TransformPoint(localPosition) +
                grip.rotation * state.UserPosition,
            grip.rotation * localRotation * state.UserRotation);

        ApplyMopGroundConstraint(target, state.MopGroundContactRenderer);
    }

    private static Renderer ResolveMopGroundContactRenderer(Transform target)
    {
        string targetPath = GetTransformPath(target);
        if (targetPath.IndexOf("/Mop/", StringComparison.OrdinalIgnoreCase) < 0)
        {
            return null;
        }

        Renderer contactRenderer = null;
        float nearestSquaredDistance = float.PositiveInfinity;
        foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null)
            {
                continue;
            }

            float squaredDistance =
                (renderer.bounds.center - target.position).sqrMagnitude;
            if (squaredDistance < nearestSquaredDistance)
            {
                contactRenderer = renderer;
                nearestSquaredDistance = squaredDistance;
            }
        }
        return contactRenderer;
    }

    private void ApplyMopGroundConstraint(
        Transform target,
        Renderer contactRenderer)
    {
        if (target == null || contactRenderer == null ||
            !contactRenderer.enabled ||
            !contactRenderer.gameObject.activeInHierarchy)
        {
            return;
        }

        PlayerInstance player = GameplayVrBinding.LocalPlayer;
        FirstPersonController controller = player == null
            ? null
            : player.FirstPersonController;
        if (controller == null)
        {
            return;
        }

        Bounds contactBounds = contactRenderer.bounds;
        // GroundLayers also contains the store ceiling (its tiles are named
        // Floor_4x4m). A ray begun above the mop head can hit that ceiling
        // first and lift the entire mop roughly three meters. Begin at the
        // player's eye height, which is above the walking surface and below
        // the ceiling on the same store level.
        Camera gameplayCamera = _timingMainCamera != null
            ? _timingMainCamera
            : Camera.main;
        if (gameplayCamera == null)
        {
            return;
        }
        Vector3 rayOrigin = new Vector3(
            contactBounds.center.x,
            gameplayCamera.transform.position.y,
            contactBounds.center.z);
        float rayDistance = Mathf.Max(2.5f,
            gameplayCamera.transform.position.y - player.transform.position.y + 1f);
        if (!Physics.Raycast(
            rayOrigin,
            Vector3.down,
            out RaycastHit hit,
            rayDistance,
            (int)controller.GroundLayers,
            QueryTriggerInteraction.Ignore))
        {
            return;
        }

        const float contactClearanceMeters = 0.005f;
        float correction =
            hit.point.y + contactClearanceMeters - contactBounds.min.y;
        if (correction <= 0f)
        {
            return;
        }

        target.position += Vector3.up * correction;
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
            return new Quaternion(0.587755f, 0.025609f, -0.011409f, 0.808554f);
        }
        if (path.IndexOf("/Tablet", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return Quaternion.Euler(31.93f, 315.61f, 209.20f);
        }
        return Quaternion.identity;
    }

    private static Vector3 GetBakedToolPosition(Transform target)
    {
        string path = GetTransformPath(target);
        if (path.IndexOf("BaseballBat", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return new Vector3(0.0002f, -0.0477f, -0.1655f);
        }
        if (path.IndexOf("/Mop/", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return new Vector3(-0.02f, -1.07f, 0.63f);
        }
        return Vector3.zero;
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
        _lastHeldObjectId = 0;
        _lastHeldObjectIsOrderPaperBag = false;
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
            gameplayScene && !VrSettingsMenu.IsOpen &&
            !GameplayVrBinding.IsOpenXrOnlineOrderButtonContext);

        bool anyTracked = false;
        for (int hand = 0; hand < 2; ++hand)
        {
            int offset = hand * ControllerHandStride;
            int gripLocationFlags = Mathf.RoundToInt(_controllerValues[offset + 7]);
            int activeFlags = Mathf.RoundToInt(_controllerValues[offset + 23]);
            anyTracked |= (gripLocationFlags & 3) == 3 && activeFlags != 0;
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
        if (!_dominantAimWorldValid || Screen.width <= 0 || Screen.height <= 0)
        {
            return false;
        }

        Vector3 rayOrigin = _dominantAimWorldPosition;
        Vector3 rayDirection = _dominantAimWorldRotation * Vector3.forward;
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
            if (distance <= 0f || distance > GameplayUiAimRayLength)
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

            float planeDistance = _uiDistanceMeters;
            float distance = (planeDistance - localOrigin.z) / localDirection.z;
            if (distance <= 0f || distance > GameplayUiAimRayLength)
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
                    normalizedX * _gameplayUiTextureWidth,
                    normalizedY * _gameplayUiTextureHeight)
                : new Vector2(
                    normalizedX * Screen.width,
                    normalizedY * Screen.height);
        }
        return true;
    }

    private void UpdateControllerUiPointerVisual(bool visible)
    {
        _controllerUiWorldBlocksUi = false;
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
        if (_dominantAimWorldValid && _checkoutInteraction != null &&
            _checkoutInteraction.Enable && _checkoutInteraction.Checkout != null &&
            (checkoutScanning || checkoutPaymentHandoff || checkoutPaymentChange) &&
            Physics.Raycast(
                _dominantAimWorldPosition,
                _dominantAimWorldRotation * Vector3.forward,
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
                    : -(_dominantAimWorldRotation * Vector3.forward),
                _controllerUiReticleViewerRotation * Vector3.up);
        }
        if (showHit)
        {
            float uiHitDistance = _controllerUiHitDistance;
            if (TryGetDominantAimWorldHit(
                    uiHitDistance,
                    out RaycastHit worldHit) &&
                worldHit.distance + 0.006f < uiHitDistance &&
                !_capturedOverlayCursorActive &&
                !WorldHitBelongsToControllerUiSurface(worldHit))
            {
                _controllerUiWorldBlocksUi = true;
                _controllerUiHitDistance = worldHit.distance;
                _controllerUiHitPosition = worldHit.point;
                _controllerUiHitRotation = Quaternion.LookRotation(
                    worldHit.normal.sqrMagnitude > 0.001f
                        ? worldHit.normal
                        : -(_dominantAimWorldRotation * Vector3.forward),
                    _controllerUiReticleViewerRotation * Vector3.up);
            }
        }
        // The captured-canvas cursor is necessarily one render behind a moving
        // controller/headset. Keep it disabled and use the world-space reticle
        // located at the actual laser-plane intersection for every UI surface.
        bool showOverlayCursor = showHit && !_controllerUiWorldBlocksUi &&
            _capturedOverlayCursorActive &&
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
        LineRenderer dominantAimLine = DominantAimLine;
        if (dominantAimLine != null && !_teleportAimActive)
        {
            float requestedLength = showHit
                ? Mathf.Max(0.02f, _controllerUiHitDistance - 0.006f)
                : ControllerAimRayLength;
            float length = ClampDominantAimLineToWorld(requestedLength);
            dominantAimLine.SetPosition(1, Vector3.forward * length);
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
                    : -(_dominantAimWorldRotation * Vector3.forward);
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

        List<GameObject> newPath = _controllerHoverScratchPath;
        newPath.Clear();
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
        Il2CppSystem.Collections.Generic.List<RaycastResult> results =
            _controllerUiRaycastResults;
        results.Clear();
        bool preparedCapturedOverlay = !_controllerUiWorldBlocksUi &&
            _controllerUiHitEquipmentRoot == null &&
            _gameplayUiPanelObject != null &&
            _gameplayUiPanelObject.activeSelf;
        if (preparedCapturedOverlay)
        {
            PrepareCapturedOverlayForPointerRaycast();
        }
        try
        {
            if (!_controllerUiWorldBlocksUi)
            {
                eventSystem.RaycastAll(_controllerPointerData, results);
            }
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
        if (currentRaycast != null)
        {
            _controllerPointerData.pointerCurrentRaycast = currentRaycast;
        }

        if (_controllerHoverTarget != hoverTarget)
        {
            SetControllerUiHover(hoverTarget);
            if (_controllerHoverTarget != null)
            {
            }
        }

        if (!ProcessComputerDropdownNavigation())
        {
            ProcessComputerThumbstickScroll();
        }

        float trigger = DominantTrigger;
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
        if (!IsComputerDesktopOpen() && !IsSettingsMenuOpen())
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
        if ((!IsComputerDesktopOpen() && !IsSettingsMenuOpen()) ||
            pressTarget == null ||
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
        bool settingsDropdown = IsDropdownUnderActiveSettingsMenu(dropdown);
        if (!supportedComputerApp && !settingsDropdown)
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
            return true;
        }

        return false;
    }

    private bool ProcessComputerDropdownNavigation()
    {
        if (!IsComputerDesktopOpen() && !IsSettingsMenuOpen())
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
        const float computerScrollSpeedMultiplier = 3f;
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
                vertical * normalizedUnitsPerSecond *
                computerScrollSpeedMultiplier * Time.unscaledDeltaTime);
            scrollRect.StopMovement();
            _nextControllerUiScrollAt = 0f;
        }
        else
        {
            // Some computer apps expose a custom scroll handler instead of a
            // ScrollRect. Apply the same computer-only speed multiplier while
            // preserving the handler's existing repeat cadence.
            if (_nextControllerUiScrollAt > 0f &&
                Time.unscaledTime < _nextControllerUiScrollAt)
            {
                return;
            }
            _nextControllerUiScrollAt = Time.unscaledTime + 0.12f;
            _controllerPointerData.scrollDelta = new Vector2(
                0f,
                Mathf.Sign(vertical) * Mathf.Lerp(0.05f, 0.15f, normalized) *
                computerScrollSpeedMultiplier);
            ExecuteEvents.Execute(
                scrollTarget,
                _controllerPointerData,
                ExecuteEvents.scrollHandler);
            _controllerPointerData.scrollDelta = Vector2.zero;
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
        if (!_dominantAimWorldValid || _checkoutInteraction == null ||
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

        Vector3 rayOrigin = _dominantAimWorldPosition;
        Vector3 rayDirection = _dominantAimWorldRotation * Vector3.forward;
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

    private bool UpdateTeleportMovement(
        Vector2 leftStick,
        bool available,
        Vector3 headWorldPosition)
    {
        const float engageThreshold = 0.65f;
        const float releaseThreshold = 0.35f;

        if (VrSettingsMenu.ConfiguredMovementMode !=
                VrSettingsMenu.VrMovementMode.Teleport ||
            !available || !_dominantAimWorldValid)
        {
            CancelTeleportAim();
            return false;
        }

        if (!_teleportAimActive)
        {
            if (leftStick.y < engageThreshold)
            {
                return false;
            }
            _teleportAimActive = true;
            Plugin.Logger.LogInfo(
                "[TeleportVR] aiming=started; activation=left-stick-forward; " +
                "commit=release; source=dominant-controller-ray.");
        }

        Ray aimRay = new(
            _dominantAimWorldPosition,
            _dominantAimWorldRotation * Vector3.forward);
        _teleportTargetValid = GameplayVrBinding.TryEvaluateTeleportTarget(
            aimRay,
            headWorldPosition,
            out RaycastHit hit,
            out _teleportRootDestination,
            out string rejection);
        bool hasSurface = hit.collider != null;
        float rayLength = hasSurface
            ? Mathf.Clamp(hit.distance, 0.02f, TeleportAimRayLength)
            : TeleportAimRayLength;
        LineRenderer dominantAimLine = DominantAimLine;
        if (dominantAimLine != null)
        {
            dominantAimLine.SetPosition(1, Vector3.forward * rayLength);
        }
        SetTeleportVisualColor(_teleportTargetValid);

        if (_teleportMarkerObject != null)
        {
            _teleportMarkerObject.SetActive(hasSurface);
            if (hasSurface)
            {
                _teleportMarkerObject.transform.SetPositionAndRotation(
                    hit.point + hit.normal.normalized * 0.012f,
                    Quaternion.FromToRotation(Vector3.up, hit.normal.normalized));
            }
        }

        UpdateControllerUiPointerVisual(false);
        ClearControllerUiPointer(true);
        if (leftStick.y > releaseThreshold)
        {
            return true;
        }

        bool teleported = _teleportTargetValid &&
            GameplayVrBinding.TryTeleportLocalPlayer(_teleportRootDestination);
        Plugin.Logger.LogInfo(
            $"[TeleportVR] aiming=finished; result=" +
            $"{(teleported ? "teleported" : "cancelled")}.");
        CancelTeleportAim();
        return true;
    }

    private void CancelTeleportAim()
    {
        if (!_teleportAimActive &&
            (_teleportMarkerObject == null || !_teleportMarkerObject.activeSelf))
        {
            return;
        }

        _teleportAimActive = false;
        _teleportTargetValid = false;
        _teleportRootDestination = default;
        if (_teleportMarkerObject != null)
        {
            _teleportMarkerObject.SetActive(false);
        }
        LineRenderer dominantAimLine = DominantAimLine;
        if (dominantAimLine != null)
        {
            dominantAimLine.SetPosition(1, Vector3.forward * ControllerAimRayLength);
            Color dominantColor = ControllerAimColor(DominantHandIndex);
            dominantAimLine.startColor = dominantColor;
            dominantAimLine.endColor = new Color(
                dominantColor.r, dominantColor.g, dominantColor.b, 0.15f);
        }
    }

    private void SetTeleportVisualColor(bool valid)
    {
        Color color = valid
            ? new Color(0.10f, 0.65f, 1.00f, 1.00f)
            : new Color(1.00f, 0.15f, 0.10f, 1.00f);
        if (_teleportMarkerMaterial != null)
        {
            if (_teleportMarkerMaterial.HasProperty("_BaseColor"))
            {
                _teleportMarkerMaterial.SetColor("_BaseColor", color);
            }
            if (_teleportMarkerMaterial.HasProperty("_Color"))
            {
                _teleportMarkerMaterial.SetColor("_Color", color);
            }
        }
        LineRenderer dominantAimLine = DominantAimLine;
        if (dominantAimLine != null && _teleportAimActive)
        {
            dominantAimLine.startColor = color;
            dominantAimLine.endColor = new Color(color.r, color.g, color.b, 0.18f);
        }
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

        Vector3[] positions = _eyePositions;
        Quaternion[] rotations = _eyeRotations;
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

        _latestTrackingCenterPosition = (positions[0] + positions[1]) * 0.5f;
        _latestTrackingCenterValid = true;
        if (!_trackingOriginCaptured)
        {
            _trackingOriginCaptured = true;
            _trackingOriginPosition = _latestTrackingCenterPosition;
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
        if (gameplayViewBaseAvailable)
        {
            viewBasePosition += Vector3.up *
                (_heightOffsetCentimeters / 100f);
        }
        Quaternion levelViewBaseRotation = GetLevelRotation(viewBaseRotation);
        UpdateControllerVisuals(
            inverseOriginRotation,
            viewBasePosition,
            levelViewBaseRotation,
            gameplayViewBaseAvailable);
        _scheduledViewSequence = sequence;
        _timingMainCamera = mainCamera;
        _scheduledSceneHandle = SceneManager.GetActiveScene().handle;
        if (_mainCameraDataSource != mainCamera || _mainCameraData == null)
        {
            _mainCameraDataSource = mainCamera;
            _mainCameraData =
                mainCamera.GetComponent<UniversalAdditionalCameraData>();
        }

        for (int eye = 0; eye < 2; ++eye)
        {
            int offset = eye * 11;
            Camera eyeCamera = _sourceCameras[eye];
            eyeCamera.CopyFrom(mainCamera);
            UniversalAdditionalCameraData mainCameraData = _mainCameraData;
            UniversalAdditionalCameraData eyeCameraData = _sourceCameraData[eye];
            if (mainCameraData != null && eyeCameraData != null)
            {
                eyeCameraData.SetRenderer(mainCameraData.m_RendererIndex);
                eyeCameraData.volumeLayerMask = mainCameraData.volumeLayerMask;
                eyeCameraData.renderPostProcessing =
                    _activeAntiAliasing == VrSettingsMenu.VrAntiAliasingMode.Fxaa ||
                    _activeAntiAliasing == VrSettingsMenu.VrAntiAliasingMode.Smaa ||
                    _activeAntiAliasing == VrSettingsMenu.VrAntiAliasingMode.Temporal;
                eyeCameraData.antialiasing = _activeAntiAliasing switch
                {
                    VrSettingsMenu.VrAntiAliasingMode.Fxaa =>
                        AntialiasingMode.FastApproximateAntialiasing,
                    VrSettingsMenu.VrAntiAliasingMode.Smaa =>
                        AntialiasingMode.SubpixelMorphologicalAntiAliasing,
                    VrSettingsMenu.VrAntiAliasingMode.Temporal =>
                        AntialiasingMode.TemporalAntiAliasing,
                    _ => AntialiasingMode.None
                };
                eyeCameraData.antialiasingQuality = AntialiasingQuality.High;
                if (_lastConfiguredEyeAntiAliasing[eye] != _activeAntiAliasing)
                {
                    if (_activeAntiAliasing == VrSettingsMenu.VrAntiAliasingMode.Temporal)
                    {
                        // Each persistent eye camera owns independent temporal
                        // history. Reset it when entering TAA so no history from
                        // another AA mode can contaminate the first frames.
                        eyeCameraData.resetHistory = true;
                    }
                    _lastConfiguredEyeAntiAliasing[eye] = _activeAntiAliasing;
                }
                if (_lastLoggedMainRendererIndex != mainCameraData.m_RendererIndex)
                {
                    _lastLoggedMainRendererIndex = mainCameraData.m_RendererIndex;
                    Plugin.Logger.LogInfo(
                        $"[Stereo] urpRendererIndex={mainCameraData.m_RendererIndex}; " +
                        "sourceEyeRendererMatched=true.");
                }
            }
            eyeCamera.allowMSAA = _msaaSamples > 1;
            if (eye == 0 && _lastLoggedEyeAntiAliasing != _activeAntiAliasing)
            {
                _lastLoggedEyeAntiAliasing = _activeAntiAliasing;
                Plugin.Logger.LogInfo(
                    $"[VRAA] eyeCameraMode={eyeCameraData?.antialiasing}; " +
                    $"postProcessing={eyeCameraData?.renderPostProcessing}; " +
                    $"allowMSAA={eyeCamera.allowMSAA}; " +
                    $"renderTextureSamples={_cameraRenderTextures[eye]?.antiAliasing ?? 0}.");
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
                inverseOriginRotation *
                (positions[eye] - _trackingOriginPosition) *
                _trackingSpaceScale;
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
        VrSettingsMenu.InputResult menuInput = VrSettingsMenu.Active == null
            ? new VrSettingsMenu.InputResult(false, false)
            : VrSettingsMenu.Active.ProcessControllerInput(
                new Vector2(_controllerValues[16], _controllerValues[17]),
                new Vector2(
                    _controllerValues[ControllerHandStride + 16],
                    _controllerValues[ControllerHandStride + 17]),
                _controllerValues[19],
                _controllerValues[ControllerHandStride + 19],
                _controllerValues[ControllerHandStride + 20] > 0.5f,
                _controllerValues[24] > 0.5f,
                _controllerValues[ControllerHandStride + 24] > 0.5f,
                headWorldPosition,
                headWorldRotation);
        bool menuGestureActive = menuInput.MenuOpen ||
            (_controllerValues[24] > 0.5f &&
             _controllerValues[ControllerHandStride + 24] > 0.5f);
        if (menuInput.MenuOpen && VrSettingsMenu.Active != null)
        {
            bool previousSuppressPipelineHooks = _suppressPipelineHooks;
            _suppressPipelineHooks = true;
            try
            {
                VrSettingsMenu.Active.CaptureIfDirty();
            }
            finally
            {
                _suppressPipelineHooks = previousSuppressPipelineHooks;
            }
        }
        UpdateCapturedOverlayCursorBeforeCapture(
            headWorldPosition, headWorldRotation);
        CaptureGameplayUiToPanel();
        UpdateWorldSpaceCanvasPanels(headWorldPosition);
        bool gameplayInputAvailable =
            SceneManager.GetActiveScene().buildIndex == 3 &&
            !IsGameplayMenuOpen() &&
            !menuGestureActive;
        Vector2 leftStick = new(_controllerValues[16], _controllerValues[17]);
        bool leftSecondaryPressed = _controllerValues[21] > 0.5f;
        bool vehicleOwnsLeftSecondary;
        bool vehicleControlsActive =
            GameplayVrBinding.SetOpenXrVehicleControls(
                _controllerValues[ControllerHandStride + 18],
                _controllerValues[18],
                leftStick,
                leftSecondaryPressed,
                _controllerValues[ControllerHandStride + 20] > 0.5f,
                _controllerValues[20] > 0.5f,
                _controllerValues[19] > 0.5f,
                _controllerValues[ControllerHandStride + 19] > 0.5f,
                _controllerValues[ControllerHandStride + 24] > 0.5f,
                gameplayInputAvailable,
                out vehicleOwnsLeftSecondary);
        bool onlineOrderButtonContext =
            GameplayVrBinding.IsOpenXrOnlineOrderButtonContext;
        GameplayVrBinding.SetOpenXrCheckoutOpenCloseButton(
            leftSecondaryPressed,
            gameplayInputAvailable && !onlineOrderButtonContext &&
            !vehicleOwnsLeftSecondary &&
            !GameplayVrBinding.IsOpenXrHeldMapActive);
        GameplayVrBinding.SetOpenXrToolWheel(
            leftSecondaryPressed && !onlineOrderButtonContext &&
                !vehicleOwnsLeftSecondary,
            new Vector2(
                _controllerValues[ControllerHandStride + 16],
                _controllerValues[ControllerHandStride + 17]),
            (gameplayInputAvailable ||
             GameplayVrBinding.IsOpenXrToolWheelActive) &&
            !onlineOrderButtonContext &&
            !vehicleOwnsLeftSecondary &&
            !GameplayVrBinding.IsOpenXrHeldMapActive);
        GameplayVrBinding.SetOpenXrRightStickButton(
            _controllerValues[ControllerHandStride + 24] > 0.5f,
            _controllerValues[24] > 0.5f,
            gameplayInputAvailable &&
            !vehicleControlsActive &&
            !GameplayVrBinding.IsOpenXrToolWheelActive);
        bool locomotionAvailable =
            gameplayInputAvailable &&
            !vehicleControlsActive &&
            !GameplayVrBinding.IsOpenXrToolWheelActive &&
            !GameplayVrBinding.IsOpenXrHeldMapActive;
        bool gameplayControlsAvailable = locomotionAvailable;
        bool onlineOrderOwnsButtons =
            GameplayVrBinding.SetOpenXrOnlineOrderButtons(
                _controllerValues[20] > 0.5f,
                leftSecondaryPressed,
                _controllerValues[ControllerHandStride + 21] > 0.5f,
                _controllerValues[19],
                _controllerValues[ControllerHandStride + 19],
                gameplayControlsAvailable);
        GameplayVrBinding.SetOpenXrSprint(
            _controllerValues[24] > 0.5f,
            gameplayControlsAvailable);
        GameplayVrBinding.SetOpenXrJumpButton(
            _controllerValues[ControllerHandStride + 20] > 0.5f,
            gameplayControlsAvailable);
        GameplayVrBinding.SetOpenXrDropButton(
            _controllerValues[20] > 0.5f,
            gameplayControlsAvailable && !onlineOrderOwnsButtons);
        bool takeBackMoney =
            _controllerValues[18] > 0.5f &&
            _controllerValues[ControllerHandStride + 18] > 0.5f;
        GameplayVrBinding.SetOpenXrTakeBackMoney(
            takeBackMoney,
            gameplayControlsAvailable);
        GameplayVrBinding.SetOpenXrFinishDayButton(
            menuInput.FinishDayRequested,
            gameplayControlsAvailable);
        GameplayVrBinding.SetOpenXrThrowGrip(
            _controllerValues[ControllerHandStride + 19],
            gameplayControlsAvailable && !onlineOrderOwnsButtons);
        GameplayVrBinding.SetOpenXrTakeGrip(
            _controllerValues[19],
            gameplayControlsAvailable && !onlineOrderOwnsButtons);
        bool onlineOrderOwnsTriggers =
            GameplayVrBinding.SetOpenXrOnlineOrderTriggers(
                _controllerValues[ControllerHandStride + 18],
                _controllerValues[18],
                gameplayControlsAvailable);
        GameplayVrBinding.SetOpenXrOpenCloseTrigger(
            NonDominantTrigger,
            gameplayControlsAvailable && !onlineOrderOwnsTriggers);
        GameplayVrBinding.SetOpenXrRotateMode(
            _controllerValues[19],
            _controllerValues[ControllerHandStride + 19],
            gameplayControlsAvailable && !onlineOrderOwnsButtons);
        bool teleportInputOwned = UpdateTeleportMovement(
            leftStick,
            gameplayControlsAvailable,
            headWorldPosition);
        bool smoothMovement = VrSettingsMenu.ConfiguredMovementMode ==
            VrSettingsMenu.VrMovementMode.Smooth;
        GameplayVrBinding.SetOpenXrLocomotion(
            smoothMovement ? leftStick : Vector2.zero,
            headWorldRotation,
            gameplayControlsAvailable && smoothMovement);
        bool computerDesktopOpen = IsComputerDesktopOpen();
        bool virtualKeyboardOwnsPointer = false;
        Vector3 virtualKeyboardHitPosition = default;
        Vector3 virtualKeyboardHitNormal = default;
        float virtualKeyboardHitDistance = 0f;
        try
        {
            if (VrVirtualKeyboard.Active != null)
            {
                // Highlight changes refresh the keyboard's capture texture by
                // rendering an auxiliary camera. Keep that nested camera render
                // from entering the stereo pipeline hook, just as the VR menu
                // and equipment capture paths already do. Without this guard,
                // the left eye can be rendered while the keyboard texture is
                // still being updated.
                bool previousSuppressPipelineHooks = _suppressPipelineHooks;
                _suppressPipelineHooks = true;
                try
                {
                    virtualKeyboardOwnsPointer =
                        VrVirtualKeyboard.Active.ProcessInput(
                            computerDesktopOpen && !menuInput.MenuOpen,
                            new Ray(
                                _dominantAimWorldPosition,
                                _dominantAimWorldRotation * Vector3.forward),
                            _dominantAimWorldValid,
                            DominantTrigger,
                            headWorldPosition,
                            headWorldRotation,
                            out virtualKeyboardHitPosition,
                            out virtualKeyboardHitNormal,
                            out virtualKeyboardHitDistance);
                }
                finally
                {
                    _suppressPipelineHooks = previousSuppressPipelineHooks;
                }
            }
        }
        catch (Exception exception)
        {
            if (!_virtualKeyboardFailureLogged)
            {
                _virtualKeyboardFailureLogged = true;
                Plugin.Logger.LogError(
                    $"[VRKeyboard] input disabled after failure: {exception}");
            }
        }
        GameplayVrBinding.SetOpenXrTurn(
            computerDesktopOpen
                ? Vector2.zero
                : new Vector2(
                    _controllerValues[ControllerHandStride + 16],
                    _controllerValues[ControllerHandStride + 17]),
            gameplayControlsAvailable &&
            !computerDesktopOpen &&
            !teleportInputOwned &&
            !GameplayVrBinding.IsOpenXrRotateModeActive,
            VrSettingsMenu.ConfiguredTurnMode,
            VrSettingsMenu.ConfiguredSnapAngleDegrees,
            VrSettingsMenu.ConfiguredSmoothTurnDegreesPerSecond);
        GameplayVrBinding.SetOpenXrInteractionTrigger(
            DominantTrigger > 0.5f &&
                !takeBackMoney &&
                !virtualKeyboardOwnsPointer,
            gameplayControlsAvailable && !teleportInputOwned &&
            (!onlineOrderOwnsTriggers ||
             GameplayVrBinding.IsOpenXrOnlineOrderPickupTarget));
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
                DominantTrigger <= 0.25f)
            {
                _controllerUiSuppressedByToolWheel = false;
            }
        }
        else if (menuInput.MenuOpen || teleportInputOwned || vehicleControlsActive)
        {
            UpdateControllerUiPointerVisual(false);
            ClearControllerUiPointer(true);
        }
        else if (virtualKeyboardOwnsPointer)
        {
            _controllerUiHitValid = false;
            if (_controllerUiOverlayCursorObject != null)
            {
                _controllerUiOverlayCursorObject.SetActive(false);
            }
            if (_controllerUiReticleObject != null)
            {
                _controllerUiReticleObject.SetActive(false);
            }
            if (_controllerUiReticleOutlineObject != null)
            {
                _controllerUiReticleOutlineObject.SetActive(false);
            }
            LineRenderer keyboardAimLine = DominantAimLine;
            if (keyboardAimLine != null)
            {
                float requestedLength = Mathf.Max(
                    0.02f,
                    virtualKeyboardHitDistance - 0.006f);
                keyboardAimLine.SetPosition(
                    1,
                    Vector3.forward *
                        ClampDominantAimLineToWorld(requestedLength));
            }
            ClearControllerUiPointer(true);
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
            float ipd = Vector3.Distance(
                _sourceCameras[0].transform.position,
                _sourceCameras[1].transform.position);
            Plugin.Logger.LogInfo(
                $"[Stereo] firstRender=success; source='{mainCamera.name}'; " +
                $"sequence={_lastViewSequence}; ipdMeters={ipd:F4}; " +
                $"worldScale={_worldScalePercent}%; " +
                $"texture={_eyeTextureWidth}x{_eyeTextureHeight}x2; " +
                $"renderScale={EyeRenderScale:F2}; " +
                "verticalFlip=projection-with-inverted-culling; " +
                "uiPass=inline-overlay-non-gameplay; " +
                "eyeScheduling=legacy-menu-sync-plus-urp-gameplay.");
        }
    }

    private void UpdateCapturedOverlayCursorBeforeCapture(
        Vector3 headPosition,
        Quaternion headRotation)
    {
        SettingPriceCanvas priceCanvas = GetSettingPriceCanvas();
        Scene scene = SceneManager.GetActiveScene();
        bool mainMenu = scene.buildIndex == 1;
        bool endOfDay = scene.buildIndex == 3 &&
            IsDailyStatisticsScreenOpen();
        bool settingsMenu = scene.buildIndex == 3 && IsSettingsMenuOpen();
        bool pauseMenu = scene.buildIndex == 3 && IsGameplayMenuOpen();
        bool capturedScreenNeedsCursor = mainMenu || endOfDay || settingsMenu || pauseMenu ||
            (priceCanvas != null && priceCanvas.Show);
        Vector2 pointerPosition = default;
        bool shouldShow = capturedScreenNeedsCursor &&
            _gameplayUiPanelObject != null &&
            _gameplayUiPanelObject.activeSelf &&
            TryGetControllerUiScreenPosition(
                headPosition, headRotation, out pointerPosition);
        if (shouldShow != _capturedOverlayCursorActive)
        {
            _capturedOverlayCursorActive = shouldShow;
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

    private bool IsTemporalAntiAliasingActive =>
        _activeAntiAliasing == VrSettingsMenu.VrAntiAliasingMode.Temporal;

    private bool ShouldCompositeUiAfterWorldPostProcessing =>
        IsTemporalAntiAliasingActive;

    private int DisablePostTaaUiRenderers()
    {
        if (!ShouldCompositeUiAfterWorldPostProcessing ||
            !_postTaaUiCompositeEnabled)
        {
            return 0;
        }

        _postTaaUiRenderers[0] = _gameplayUiPanelRenderer;
        _postTaaUiRenderers[1] = VrSettingsMenu.Active?.PanelRenderer;
        int activeCount = 0;
        for (int index = 0; index < _postTaaUiRenderers.Length; ++index)
        {
            MeshRenderer renderer = _postTaaUiRenderers[index];
            bool wasEnabled = renderer != null &&
                renderer.enabled &&
                renderer.gameObject.activeInHierarchy;
            _postTaaUiRendererWasEnabled[index] = wasEnabled;
            if (wasEnabled)
            {
                renderer.enabled = false;
                activeCount++;
            }
        }
        return activeCount;
    }

    private void RestorePostTaaUiRenderers()
    {
        for (int index = 0; index < _postTaaUiRenderers.Length; ++index)
        {
            MeshRenderer renderer = _postTaaUiRenderers[index];
            if (renderer != null && _postTaaUiRendererWasEnabled[index])
            {
                renderer.enabled = true;
            }
        }
    }

    private void CompositePostTaaUi(
        Camera eyeCamera,
        int activeRendererCount,
        ScriptableRenderContext renderContext,
        bool useRenderContext)
    {
        if (activeRendererCount == 0 ||
            eyeCamera == null ||
            eyeCamera.targetTexture == null ||
            _postTaaUiCommandBuffer == null)
        {
            return;
        }

        try
        {
            _postTaaUiCommandBuffer.Clear();
            _postTaaUiCommandBuffer.SetRenderTarget(
                new RenderTargetIdentifier(eyeCamera.targetTexture));
            _postTaaUiCommandBuffer.SetViewport(
                new Rect(
                    0f,
                    0f,
                    eyeCamera.targetTexture.width,
                    eyeCamera.targetTexture.height));
            _postTaaUiCommandBuffer.SetViewProjectionMatrices(
                eyeCamera.worldToCameraMatrix,
                eyeCamera.projectionMatrix);
            _postTaaUiCommandBuffer.SetGlobalInt(
                "unity_GUIZTestMode", (int)CompareFunction.Always);

            for (int index = 0; index < _postTaaUiRenderers.Length; ++index)
            {
                MeshRenderer renderer = _postTaaUiRenderers[index];
                Material material = renderer?.sharedMaterial;
                if (_postTaaUiRendererWasEnabled[index] &&
                    renderer != null &&
                    material != null)
                {
                    _postTaaUiCommandBuffer.DrawRenderer(renderer, material);
                }
            }

            if (useRenderContext)
            {
                renderContext.ExecuteCommandBuffer(_postTaaUiCommandBuffer);
            }
            else
            {
                Graphics.ExecuteCommandBuffer(_postTaaUiCommandBuffer);
            }

            if (!_postTaaUiCompositeLogged)
            {
                _postTaaUiCompositeLogged = true;
                Plugin.Logger.LogInfo(
                    "[VRPostProcess] uiExclusion=post-world-panel-composite; " +
                    "worldTaaAndExposurePreserved=true.");
            }
        }
        catch (Exception exception)
        {
            // Return to the previously visible (but TAA-filtered) path on the
            // next frame if this runtime rejects direct post-camera commands.
            _postTaaUiCompositeEnabled = false;
            Plugin.Logger.LogError(
                $"[VRPostProcess] Post-world UI composite failed; reverting UI to the " +
                $"eye-camera path: {exception}");
        }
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
                int postTaaUiRendererCount = DisablePostTaaUiRenderers();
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
                    RestorePostTaaUiRenderers();
                    CompositePostTaaUi(
                        _sourceCameras[eye],
                        postTaaUiRendererCount,
                        context,
                        true);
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
                    RestorePostTaaUiRenderers();
                    // Unity's normal monitor and auxiliary camera renders expect
                    // standard winding. Restore that known state deterministically.
                    GL.invertCulling = false;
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
            // Equipment canvases already render natively on the monitor. Their
            // textured panels exist only to bridge those canvases into the two
            // manually rendered OpenXR eye cameras, so hide them again before
            // Unity continues with its normal desktop-camera render.
            DeactivateWorldSpaceCanvasPanels();
            _renderingScheduledEyes = false;
        }
    }

    private void CaptureGameplayUiToPanel()
    {
        Scene scene = SceneManager.GetActiveScene();
        bool isMainMenu = scene.buildIndex == 1;
        bool isGameplay = scene.buildIndex == 3;
        if ((!isMainMenu && !isGameplay) ||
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
        uiCamera.aspect = (float)_gameplayUiTextureWidth / _gameplayUiTextureHeight;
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
            Vector3 panelOffset = new(
                _uiHorizontalPositionCentimeters / 100f,
                _uiVerticalPositionCentimeters / 100f,
                _uiDistanceMeters);
            _gameplayUiPanelObject.transform.SetPositionAndRotation(
                center + rotation * panelOffset, rotation);
            float panelWidth = ApplyGameplayUiPanelScale(isMainMenu);
            _gameplayUiPanelObject.SetActive(true);

            if (_lastUiPassLoggedSceneHandle != scene.handle)
            {
                _lastUiPassLoggedSceneHandle = scene.handle;
                Plugin.Logger.LogInfo(
                    $"[StereoUI] gameplayWorldPanel=success; " +
                    $"overlayCanvases={_overlayCanvases.Length}; " +
                    $"uiRootCanvases={_overlayCanvases.Length}; " +
                    $"texture={_gameplayUiTextureWidth}x{_gameplayUiTextureHeight}; " +
                    $"distance={_uiDistanceMeters:F2}m; " +
                    $"panelWidth={panelWidth:F2}m; " +
                    $"uiSize={_uiSizePercent}%; " +
                    $"horizontalOffset={_uiHorizontalPositionCentimeters}cm; " +
                    $"verticalOffset={_uiVerticalPositionCentimeters}cm; " +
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

    private float ApplyGameplayUiPanelScale(bool isMainMenu)
    {
        float basePanelWidth = isMainMenu ? 1.45f : 1.8f;
        float panelWidth = basePanelWidth * (_uiSizePercent / 100f);
        if (_gameplayUiPanelObject != null)
        {
            _gameplayUiPanelObject.transform.localScale = new Vector3(
                panelWidth,
                panelWidth * _gameplayUiTextureHeight / _gameplayUiTextureWidth,
                1f);
        }
        return panelWidth;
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
                UniversalAdditionalCameraData eyeCameraData =
                    _sourceCameraData[eye];
                bool bypassTaaForInlineUi =
                    ShouldCompositeUiAfterWorldPostProcessing &&
                    menuUiPrepared &&
                    eyeCameraData != null;
                AntialiasingMode previousAntialiasing = AntialiasingMode.None;
                bool previousPostProcessing = false;
                if (bypassTaaForInlineUi)
                {
                    previousAntialiasing = eyeCameraData.antialiasing;
                    previousPostProcessing = eyeCameraData.renderPostProcessing;
                    eyeCameraData.antialiasing = AntialiasingMode.None;
                    eyeCameraData.renderPostProcessing = false;
                    if (!_inlineUiTaaBypassLogged)
                    {
                        _inlineUiTaaBypassLogged = true;
                        Plugin.Logger.LogInfo(
                            "[VRPostProcess] inlineUiExclusion=" +
                            "world-post-processing-bypassed-for-menu-frame; " +
                            "historyResetOnResume=true.");
                    }
                }
                int postTaaUiRendererCount = menuUiPrepared
                    ? 0
                    : DisablePostTaaUiRenderers();
                try
                {
                    GL.invertCulling = true;
                    _sourceCameras[eye].Render();
                    RestorePostTaaUiRenderers();
                    if (!bypassTaaForInlineUi)
                    {
                        CompositePostTaaUi(
                            _sourceCameras[eye],
                            postTaaUiRendererCount,
                            default,
                            false);
                    }
                }
                finally
                {
                    RestorePostTaaUiRenderers();
                    if (bypassTaaForInlineUi)
                    {
                        eyeCameraData.antialiasing = previousAntialiasing;
                        eyeCameraData.renderPostProcessing = previousPostProcessing;
                        eyeCameraData.resetHistory = true;
                    }
                    GL.invertCulling = false;
                    if (menuUiPrepared)
                    {
                        RestoreOverlayCanvases();
                        Canvas.ForceUpdateCanvases();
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
        if ((scene.buildIndex == 1 || scene.buildIndex == 3) &&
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

    internal void CompleteScheduledEyes()
    {
        if (!_pipelineEyesReady)
        {
            return;
        }

        _pipelineEyesReady = false;
        if (_msaaSamples > 1)
        {
            try
            {
                for (int eye = 0; eye < 2; ++eye)
                {
                    if (_cameraRenderTextures[eye] == null ||
                        _submissionRenderTextures[eye] == null)
                    {
                        return;
                    }
                    _cameraRenderTextures[eye].ResolveAntiAliasedSurface(
                        _submissionRenderTextures[eye]);
                }
                _lastResolvedFrame = Time.frameCount;
            }
            catch (Exception exception)
            {
                if (!_msaaResolveFailureLogged)
                {
                    _msaaResolveFailureLogged = true;
                    Plugin.Logger.LogError(
                        $"[VRAA] MSAA resolve failed; fresh-frame notification suppressed: {exception}");
                }
                return;
            }
        }
        _notifyUnityFrame?.Invoke(_scheduledViewSequence);
    }

    internal void QueueOpenXRFrame()
    {
        if (_started &&
            _renderEventFunc != IntPtr.Zero &&
            _lastQueuedOpenXRFrame != Time.frameCount)
        {
            // The render-thread callback also polls OpenXR session events and
            // publishes the first stereo views. Do not gate it on an MSAA
            // resolve: no resolve can occur until those first views exist.
            // CompleteScheduledEyes separately notifies native code only after
            // both multisampled eyes have resolved successfully.
            _lastQueuedOpenXRFrame = Time.frameCount;
            GL.IssuePluginEvent(_renderEventFunc, 1);
        }
    }

    public void OnDestroy()
    {
        _startupDisabled = true;
        if (Active == this)
        {
            Active = null;
        }
        Shutdown();
    }

    private void Shutdown()
    {
        _started = false;
        GameplayVrBinding.SetOpenXrLocomotion(
            Vector2.zero,
            Quaternion.identity,
            false);
        RestoreOverlayCanvases();
        ClearWorldSpaceCanvasPanels();
        _scaleInteraction = null;
        _checkoutInteraction = null;
        _onlineOrderInteraction = null;
          _mopInteraction = null;
        _sponge = null;
        _tabletDevice = null;
        _scannerDevice = null;
        _crateInteraction = null;
        _equipmentResolveSceneHandle = -1;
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
        if (_postTaaUiCommandBuffer != null)
        {
            _postTaaUiCommandBuffer.Release();
            _postTaaUiCommandBuffer = null;
        }

        _getLatestViews = null;
        _getLatestControllerState = null;
        _getStatus = null;
        _notifyUnityFrame = null;
        _setBrightnessScale = null;
        _setStereoSeparationScale = null;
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

        // Unity may still have a plugin event queued with a function pointer
        // into this module. Keep it loaded for the process lifetime; the native
        // stop function makes those late callbacks no-ops.

        if (_gameplayUiPanelObject != null)
        {
            Destroy(_gameplayUiPanelObject);
            _gameplayUiPanelObject = null;
        }
        _gameplayUiPanelRenderer = null;
        if (_controllerUiOverlayCursorObject != null)
        {
            Destroy(_controllerUiOverlayCursorObject);
            _controllerUiOverlayCursorObject = null;
            _controllerUiOverlayCursorRect = null;
        }
        _settingPriceCanvas = null;
        _nextSettingPriceCanvasResolveAt = 0f;
        _dailyStatisticsScreen = null;
        _nextDailyStatisticsScreenResolveAt = 0f;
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
                _sourceCameraData[eye] = null;
            }

            if (_cameraRenderTextures[eye] != null)
            {
                _cameraRenderTextures[eye].Release();
                Destroy(_cameraRenderTextures[eye]);
                _cameraRenderTextures[eye] = null;
            }
            if (_submissionRenderTextures[eye] != null)
            {
                _submissionRenderTextures[eye].Release();
                Destroy(_submissionRenderTextures[eye]);
                _submissionRenderTextures[eye] = null;
            }
            _lastConfiguredEyeAntiAliasing[eye] = null;
            _postTaaUiRenderers[eye] = null;
            _postTaaUiRendererWasEnabled[eye] = false;
        }

        _scheduledViewSequence = 0;
        _timingMainCamera = null;
        _mainCameraDataSource = null;
        _mainCameraData = null;
        _scheduledSceneHandle = -1;
        _renderingScheduledEyes = false;
        _suppressPipelineHooks = false;
        _pipelineEyesReady = false;
        _lastEyeRenderFrame = -1;
        _lastQueuedOpenXRFrame = -1;
        _lastResolvedFrame = -1;
        _lastViewSequence = 0;
        _lastControllerSequence = 0;
        _trackingOriginCaptured = false;
        _latestTrackingCenterValid = false;
        _firstStereoRenderLogged = false;
        _controllerTrackingLogged = false;
        _controllerVisualsLogged = false;
        _lastBindingVersion = -1;
        _lastStatus = string.Empty;
        _lastControllerCompatibility = string.Empty;
        _lastLoggedFailureStatus = string.Empty;
        _overlaySceneHandle = -1;
        _nextOverlayRefreshAt = 0f;
        _overlayCanvases = Array.Empty<Canvas>();
        _overlayOriginalRootLayers = Array.Empty<int>();
        _overlayOriginalModes = Array.Empty<RenderMode>();
        _overlayOriginalCameras = Array.Empty<Camera>();
        _overlayOriginalPlaneDistances = Array.Empty<float>();
        _overlayCanvasScratch.Clear();
        _overlayModeScratch.Clear();
        _overlayCameraScratch.Clear();
        _overlayPlaneDistanceScratch.Clear();
        _worldSpaceCanvasInfoScratch.Clear();
        _worldSpaceCanvasInfos = Array.Empty<WorldSpaceCanvasInfo>();
        _lastUiPassLoggedSceneHandle = -1;
        _controllerPointerData = null;
        _controllerPointerEventSystem = null;
        _controllerUiFaulted = false;
        _gameplayUiCaptureFailureLogged = false;
        _msaaResolveFailureLogged = false;
        _lastLoggedEyeAntiAliasing = null;
    }

    private void ApplyVrUiLayer()
    {
        // Layer-0 overlay roots are culled by the dedicated layer-5 capture
        // camera. Unity documents screen-space canvas children as exempt from
        // culling; leave their game-assigned layers intact for this candidate.
        for (int index = 0; index < _overlayCanvases.Length; ++index)
        {
            Canvas canvas = _overlayCanvases[index];
            if (canvas != null)
            {
                GameObject root = canvas.gameObject;
                int originalLayer = root.layer;
                _overlayOriginalRootLayers[index] = originalLayer;
                if (originalLayer != VrUiLayer)
                {
                    root.layer = VrUiLayer;
                }
            }
        }
    }

    private void RestoreOverlayLayers()
    {
        for (int index = 0; index < _overlayCanvases.Length; ++index)
        {
            Canvas canvas = _overlayCanvases[index];
            if (canvas != null)
            {
                GameObject root = canvas.gameObject;
                int originalLayer = _overlayOriginalRootLayers[index];
                if (root.layer != originalLayer)
                {
                    root.layer = originalLayer;
                }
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
        int previousCanvasCount = _overlayCanvases.Length;
        Canvas[] canvases = FindObjectsOfType<Canvas>();
        List<Canvas> overlays = _overlayCanvasScratch;
        List<RenderMode> originalModes = _overlayModeScratch;
        List<Camera> originalCameras = _overlayCameraScratch;
        List<float> originalPlaneDistances = _overlayPlaneDistanceScratch;
        List<WorldSpaceCanvasInfo> worldSpaceCanvasInfos =
            _worldSpaceCanvasInfoScratch;
        overlays.Clear();
        originalModes.Clear();
        originalCameras.Clear();
        originalPlaneDistances.Clear();
        worldSpaceCanvasInfos.Clear();
        foreach (Canvas canvas in canvases)
        {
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
                worldSpaceCanvasInfos.Add(CreateWorldSpaceCanvasInfo(canvas));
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
            }
        }
        int overlayCount = overlays.Count;
        if (_overlayCanvases.Length != overlayCount)
        {
            _overlayCanvases = new Canvas[overlayCount];
            _overlayOriginalRootLayers = new int[overlayCount];
            _overlayOriginalModes = new RenderMode[overlayCount];
            _overlayOriginalCameras = new Camera[overlayCount];
            _overlayOriginalPlaneDistances = new float[overlayCount];
        }
        overlays.CopyTo(_overlayCanvases);
        originalModes.CopyTo(_overlayOriginalModes);
        originalCameras.CopyTo(_overlayOriginalCameras);
        originalPlaneDistances.CopyTo(_overlayOriginalPlaneDistances);
        int worldSpaceCanvasCount = worldSpaceCanvasInfos.Count;
        if (_worldSpaceCanvasInfos.Length != worldSpaceCanvasCount)
        {
            _worldSpaceCanvasInfos =
                new WorldSpaceCanvasInfo[worldSpaceCanvasCount];
        }
        worldSpaceCanvasInfos.CopyTo(_worldSpaceCanvasInfos);
        if (sceneChanged || previousCanvasCount != _overlayCanvases.Length)
        {
            Plugin.Logger.LogInfo(
                $"[StereoUI] scene='{scene.name}'; " +
                $"overlayCanvases={_overlayCanvases.Length}; " +
                $"uiRootCanvases={_overlayCanvases.Length}; originalRootLayersPreserved=true; " +
                "renderPath=inline-stereo-eye-camera; " +
                "desktopResolutionIndependent=true.");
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
        bool tabletActive =
            _tabletDevice != null && _tabletDevice.m_IsOpen &&
            _tabletDevice.m_Tablet != null;
        bool scannerActive =
            tabletActive && _scannerDevice != null &&
            _scannerDevice.m_Scanner != null && _scannerDevice.isOpened;
        bool notebookActive = false;
        bool landmarkCanvasActive = false;
        foreach (WorldSpaceCanvasInfo info in _worldSpaceCanvasInfos)
        {
            Canvas canvas = info.Source;
            if (canvas != null && canvas.isActiveAndEnabled &&
                canvas.gameObject.activeInHierarchy)
            {
                notebookActive |= IsSelectedOnlineOrderNotebookCanvas(info);
                landmarkCanvasActive |= info.Landmark;
            }
        }
        if (!computerActive && !scaleActive && !checkoutActive &&
            !tabletActive && !scannerActive && !notebookActive &&
            !landmarkCanvasActive)
        {
            DeactivateWorldSpaceCanvasPanels();
            return;
        }

        List<WorldSpaceCanvasInfo> candidates =
            _worldSpaceCanvasPanelCandidates;
        candidates.Clear();
        foreach (WorldSpaceCanvasInfo info in _worldSpaceCanvasInfos)
        {
            Canvas canvas = info.Source;
            if (canvas == null || !canvas.isActiveAndEnabled ||
                !canvas.gameObject.activeInHierarchy ||
                !info.Equipment ||
                !ShouldCaptureEquipmentCanvas(
                    info, computerActive, scaleActive, checkoutActive,
                    tabletActive, scannerActive))
            {
                continue;
            }
            float captureRange = info.Landmark ? 16f : 4f;
            if (Vector3.Distance(headWorldPosition, canvas.transform.position) <=
                captureRange)
            {
                candidates.Add(info);
            }
        }
        _worldSpaceCanvasSortHeadPosition = headWorldPosition;
        candidates.Sort(_worldSpaceCanvasPanelComparison);

        HashSet<int> seenIds = _worldSpaceCanvasPanelSeenIds;
        seenIds.Clear();
        int desktopIndex = -1;
        for (int index = 0; index < candidates.Count; ++index)
        {
            WorldSpaceCanvasInfo candidate = candidates[index];
            if (candidate != null && candidate.Desktop)
            {
                desktopIndex = index;
                break;
            }
        }
        if (desktopIndex >= 0)
        {
            WorldSpaceCanvasInfo desktop = candidates[desktopIndex];
            candidates.Clear();
            candidates.Add(desktop);
        }
        int captureCount = Mathf.Min(3, candidates.Count);
        for (int index = 0; index < captureCount; ++index)
        {
            WorldSpaceCanvasInfo info = candidates[index];
            Canvas canvas = info.Source;
            int canvasId = canvas.GetInstanceID();
            seenIds.Add(canvasId);
            if (!_worldSpaceCanvasPanels.TryGetValue(
                    canvasId, out WorldSpaceCanvasPanel panel))
            {
                panel = CreateWorldSpaceCanvasPanel(info);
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

    private int CompareWorldSpaceCanvasCandidates(
        WorldSpaceCanvasInfo left,
        WorldSpaceCanvasInfo right)
    {
        int leftPriority = left.Desktop ? 0 : left.Landmark ? 2 : 1;
        int rightPriority = right.Desktop ? 0 : right.Landmark ? 2 : 1;
        int priorityComparison = leftPriority.CompareTo(rightPriority);
        return priorityComparison != 0
            ? priorityComparison
            : Vector3.Distance(
                    _worldSpaceCanvasSortHeadPosition,
                    left.Source.transform.position)
                .CompareTo(Vector3.Distance(
                    _worldSpaceCanvasSortHeadPosition,
                    right.Source.transform.position));
    }

    private void RefreshEquipmentInteractions()
    {
        int sceneHandle = SceneManager.GetActiveScene().handle;
        if (_equipmentResolveSceneHandle != sceneHandle)
        {
            _equipmentResolveSceneHandle = sceneHandle;
            _scaleInteraction = null;
            _checkoutInteraction = null;
            _onlineOrderInteraction = null;
            _mopInteraction = null;
            _sponge = null;
            _tabletDevice = null;
            _scannerDevice = null;
            _crateInteraction = null;
            _trashbagInteraction = null;
            _trashBagRenderLayerMask = 0;
            _nextEquipmentInteractionResolveAt = 0f;
        }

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

    private bool IsDailyStatisticsScreenOpen()
    {
        try
        {
            if (_dailyStatisticsScreen == null ||
                Time.unscaledTime >= _nextDailyStatisticsScreenResolveAt)
            {
                _nextDailyStatisticsScreenResolveAt = Time.unscaledTime + 1f;
                _dailyStatisticsScreen =
                    FindObjectOfType<DailyStatisticsScreen>(true);
            }
            return _dailyStatisticsScreen != null &&
                _dailyStatisticsScreen.EnableStatisticsScreen;
        }
        catch
        {
            return false;
        }
    }

    private static bool ShouldCaptureEquipmentCanvas(
        WorldSpaceCanvasInfo info,
        bool computerActive,
        bool scaleActive,
        bool checkoutActive,
        bool tabletActive,
        bool scannerActive)
    {
        if (info.Landmark)
        {
            return true;
        }
        if (info.Notebook)
        {
            return IsSelectedOnlineOrderNotebookCanvas(info);
        }
        if (info.Desktop)
        {
            return computerActive;
        }
        if (info.Tablet)
        {
            return tabletActive;
        }
        if (info.Scanner)
        {
            return scannerActive;
        }
        if (info.ScaleInteraction)
        {
            return scaleActive;
        }
        if (info.CheckoutInteraction)
        {
            return checkoutActive;
        }

        return false;
    }

    private static WorldSpaceCanvasInfo CreateWorldSpaceCanvasInfo(
        Canvas canvas)
    {
        string path = GetTransformPath(canvas.transform);
        bool landmark = (canvas.name == "Sort Area Canvas" &&
                path.IndexOf("/SortableBoxManager/Sort Area Canvas",
                    StringComparison.OrdinalIgnoreCase) >= 0) ||
               (canvas.name == "Table Canvas (2)" &&
                path.IndexOf(
                    "/Storage &&/Walls/Showcase_Store_08/Table Canvas (2)",
                    StringComparison.OrdinalIgnoreCase) >= 0);
        OrderNotebook notebook = canvas.GetComponentInParent<OrderNotebook>();
        OrderNotebookContainer notebookContainer = notebook == null
            ? null
            : notebook.GetComponentInParent<OrderNotebookContainer>();
        bool desktop = canvas.name == "Desktop Canvas";
        bool tablet = IsTabletCanvasPath(path);
        bool scanner = IsScannerCanvasPath(path);
        bool computerSubscreen = path.IndexOf(
            "/Computer &&/Screen/",
            StringComparison.OrdinalIgnoreCase) >= 0;
        bool scaleInteraction = path.IndexOf(
            "Scale Manager",
            StringComparison.OrdinalIgnoreCase) >= 0;
        bool checkoutInteraction =
            path.IndexOf("Checkout Manager", StringComparison.OrdinalIgnoreCase) >= 0 ||
            path.IndexOf("Cash Register", StringComparison.OrdinalIgnoreCase) >= 0 ||
            path.IndexOf("Payment Screen", StringComparison.OrdinalIgnoreCase) >= 0 ||
            path.IndexOf("POS Terminal", StringComparison.OrdinalIgnoreCase) >= 0;
        bool equipment = landmark || notebook != null || desktop ||
            tablet || scanner ||
            (!computerSubscreen &&
             (path.IndexOf("Scale", StringComparison.OrdinalIgnoreCase) >= 0 ||
              path.IndexOf("Cash Register", StringComparison.OrdinalIgnoreCase) >= 0 ||
              path.IndexOf("Payment Screen", StringComparison.OrdinalIgnoreCase) >= 0 ||
              path.IndexOf("POS Terminal", StringComparison.OrdinalIgnoreCase) >= 0));
        return new WorldSpaceCanvasInfo
        {
            Source = canvas,
            Path = path,
            Desktop = desktop,
            Landmark = landmark,
            Notebook = notebook != null,
            Tablet = tablet,
            Scanner = scanner,
            Equipment = equipment,
            ScaleInteraction = scaleInteraction,
            CheckoutInteraction = checkoutInteraction,
            NotebookInstance = notebook,
            NotebookContainer = notebookContainer
        };
    }

    private static bool IsSelectedOnlineOrderNotebookCanvas(
        WorldSpaceCanvasInfo info)
    {
        OrderNotebook notebook = info?.NotebookInstance;
        OrderNotebookContainer container = info?.NotebookContainer;
        OrderNotebook current = container == null
            ? null
            : container.CurrentInstance;
        return current != null &&
            current.GetInstanceID() == notebook.GetInstanceID();
    }

    private static bool IsTabletCanvasPath(string path)
    {
        return path.IndexOf(
            "/ToolCamera/Tablet/Canvas",
            StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static bool IsScannerCanvasPath(string path)
    {
        return path.IndexOf(
            "/ToolCamera/Scanner/Canvas",
            StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private WorldSpaceCanvasPanel CreateWorldSpaceCanvasPanel(
        WorldSpaceCanvasInfo info)
    {
        Canvas canvas = info.Source;
        string path = info.Path;
        bool scannerPanel = info.Scanner;
        bool tabletPanel = info.Tablet;
        bool notebookPanel = info.Notebook;
        bool depthTested = info.Landmark ||
            tabletPanel || scannerPanel;
        Shader shader = Shader.Find(depthTested
            ? "Universal Render Pipeline/Unlit"
            : "UI/Default");
        if (shader == null && depthTested)
        {
            Plugin.Logger.LogWarning(
                $"[StereoUI][EquipmentPanel] URP Unlit shader unavailable " +
                $"for path='{path}'; preserving visible UI fallback.");
            shader = Shader.Find("UI/Default");
            depthTested = false;
        }
        if (shader == null)
        {
            return null;
        }
        bool computerPanel = canvas.name == "Desktop Canvas";
        int textureSize = computerPanel ? 2048 : 1024;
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
        Material material = new(shader)
        {
            name = $"SSVR Equipment UI Panel Material {canvas.name}",
            mainTexture = texture,
            renderQueue = 4990
        };
        if (depthTested)
        {
            try
            {
                // URP's material inspector normally configures these
                // transparent blend properties for authored materials.
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                if (material.HasProperty("_Surface"))
                {
                    material.SetFloat("_Surface", 1f);
                }
                if (material.HasProperty("_Blend"))
                {
                    material.SetFloat("_Blend", 0f);
                }
                if (material.HasProperty("_SrcBlend"))
                {
                    material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                }
                if (material.HasProperty("_DstBlend"))
                {
                    material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                }
                if (material.HasProperty("_SrcBlendAlpha"))
                {
                    material.SetInt("_SrcBlendAlpha", (int)BlendMode.One);
                }
                if (material.HasProperty("_DstBlendAlpha"))
                {
                    material.SetInt("_DstBlendAlpha", (int)BlendMode.OneMinusSrcAlpha);
                }
                if (material.HasProperty("_BaseMap"))
                {
                    material.SetTexture("_BaseMap", texture);
                }
                if (material.HasProperty("_BaseColor"))
                {
                    material.SetColor("_BaseColor", Color.white);
                }
                if (material.HasProperty("_ZTest"))
                {
                    material.SetInt("_ZTest", (int)CompareFunction.LessEqual);
                }
            }
            catch (Exception exception)
            {
                Plugin.Logger.LogError(
                    $"[StereoUI][EquipmentPanel] depth material failed " +
                    $"for path='{path}'; restoring visible UI: {exception}");
                Destroy(material);
                shader = Shader.Find("UI/Default");
                if (shader == null)
                {
                    Destroy(panelObject);
                    texture.Release();
                    Destroy(texture);
                    return null;
                }
                material = new Material(shader)
                {
                    name = $"SSVR Equipment UI Panel Material {canvas.name}",
                    mainTexture = texture,
                    renderQueue = 4990
                };
                depthTested = false;
            }
        }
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
            $"[StereoUI][EquipmentPanel] created path='{path}'; " +
            $"depthTested={depthTested}; shader='{shader.name}'; " +
            $"baseMap={material.HasProperty("_BaseMap")}; " +
            $"surface={material.HasProperty("_Surface")}; " +
            $"srcBlend={material.HasProperty("_SrcBlend")}; " +
            $"zTest={material.HasProperty("_ZTest")}.");
        return new WorldSpaceCanvasPanel
        {
            Source = canvas,
            Texture = texture,
            GameObject = panelObject,
            Material = material,
            ScannerPanel = scannerPanel,
            TabletPanel = tabletPanel,
            NotebookPanel = notebookPanel,
            PhysicalScreen = scannerPanel
                ? canvas.transform.Find("Scanner Screen")
                    ?.GetComponent<RectTransform>()
                : tabletPanel
                    ? canvas.transform.Find("Tablet Screen")
                        ?.GetComponent<RectTransform>()
                    : null,
            NextPhysicalScreenResolveAt = Time.unscaledTime + 1f,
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

        bool scannerPanel = panel.ScannerPanel;
        bool tabletPanel = panel.TabletPanel;
        bool notebookPanel = panel.NotebookPanel;
        RectTransform physicalScreen = panel.PhysicalScreen;
        if (physicalScreen == null && (scannerPanel || tabletPanel) &&
            Time.unscaledTime >= panel.NextPhysicalScreenResolveAt)
        {
            panel.NextPhysicalScreenResolveAt = Time.unscaledTime + 1f;
            panel.PhysicalScreen = canvas.transform.Find(
                    scannerPanel ? "Scanner Screen" : "Tablet Screen")
                ?.GetComponent<RectTransform>();
            physicalScreen = panel.PhysicalScreen;
        }
        Vector3 worldCenter;
        float worldWidth;
        float worldHeight;
        Vector3 normal;
        Vector3 surfaceUp;
        if (physicalScreen != null)
        {
            Rect screenRect = physicalScreen.rect;
            if (screenRect.width <= 0f || screenRect.height <= 0f)
            {
                panel.GameObject.SetActive(false);
                return;
            }
            Vector3 screenCenter = new(
                screenRect.center.x,
                screenRect.center.y,
                0f);
            worldCenter = physicalScreen.TransformPoint(screenCenter);
            worldWidth = Vector3.Distance(
                physicalScreen.TransformPoint(
                    screenCenter - Vector3.right * screenRect.width * 0.5f),
                physicalScreen.TransformPoint(
                    screenCenter + Vector3.right * screenRect.width * 0.5f));
            worldHeight = Vector3.Distance(
                physicalScreen.TransformPoint(
                    screenCenter - Vector3.up * screenRect.height * 0.5f),
                physicalScreen.TransformPoint(
                    screenCenter + Vector3.up * screenRect.height * 0.5f));
            normal = physicalScreen.forward;
            surfaceUp = physicalScreen.up;
        }
        else
        {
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
            worldCenter = canvas.transform.TransformPoint(localCenter);
            worldWidth = Vector3.Distance(
                canvas.transform.TransformPoint(
                    localCenter - Vector3.right * localWidth * 0.5f),
                canvas.transform.TransformPoint(
                    localCenter + Vector3.right * localWidth * 0.5f));
            worldHeight = Vector3.Distance(
                canvas.transform.TransformPoint(
                    localCenter - Vector3.up * localHeight * 0.5f),
                canvas.transform.TransformPoint(
                    localCenter + Vector3.up * localHeight * 0.5f));
            normal = canvas.transform.forward;
            surfaceUp = canvas.transform.up;
        }
        if (worldWidth <= 0.01f || worldHeight <= 0.01f)
        {
            panel.GameObject.SetActive(false);
            return;
        }

        if (Vector3.Dot(headWorldPosition - worldCenter, normal) < 0f)
        {
            normal = -normal;
        }
        Quaternion panelRotation = Quaternion.LookRotation(
            -normal,
            surfaceUp);
        float surfaceOffset = scannerPanel || notebookPanel ||
            (tabletPanel && physicalScreen != null)
            ? 0.0005f
            : 0.006f + Mathf.Clamp(canvas.sortingOrder, 0, 20) * 0.0005f;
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
        Canvas[] captureCanvases = captureRoot.GetComponentsInChildren<Canvas>(true);
        if (panel.CaptureOriginalLayers.Length < descendants.Length)
        {
            panel.CaptureOriginalLayers = new int[descendants.Length];
        }
        if (panel.CaptureOriginalCameras.Length < captureCanvases.Length)
        {
            panel.CaptureOriginalCameras = new Camera[captureCanvases.Length];
            panel.CaptureOriginalPlaneDistances =
                new float[captureCanvases.Length];
        }
        int[] originalLayers = panel.CaptureOriginalLayers;
        Camera[] originalCameras = panel.CaptureOriginalCameras;
        float[] originalPlaneDistances =
            panel.CaptureOriginalPlaneDistances;
        Camera captureCamera = _gameplayUiCaptureCamera;
        RenderTexture previousActiveTexture = RenderTexture.active;
        bool previousSuppressPipelineHooks = _suppressPipelineHooks;
        int preparedLayerCount = 0;
        int preparedCanvasCount = 0;
        try
        {
            for (int index = 0; index < descendants.Length; ++index)
            {
                originalLayers[index] = descendants[index].gameObject.layer;
                preparedLayerCount = index + 1;
                descendants[index].gameObject.layer = VrUiLayer;
            }
            for (int index = 0; index < captureCanvases.Length; ++index)
            {
                originalCameras[index] = captureCanvases[index].worldCamera;
                originalPlaneDistances[index] = captureCanvases[index].planeDistance;
                preparedCanvasCount = index + 1;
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
            for (int index = 0; index < preparedCanvasCount; ++index)
            {
                if (captureCanvases[index] != null)
                {
                    captureCanvases[index].worldCamera = originalCameras[index];
                    captureCanvases[index].planeDistance = originalPlaneDistances[index];
                }
            }
            for (int index = 0; index < preparedLayerCount; ++index)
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

    private static bool IsSettingsMenuOpen()
    {
        return GetActiveSettingsMenu() != null;
    }

    private static bool IsDropdownUnderActiveSettingsMenu(
        TMP_Dropdown dropdown)
    {
        SettingsMenuManager settingsMenu = GetActiveSettingsMenu();
        return dropdown != null && settingsMenu?.m_Menu != null &&
            dropdown.transform.IsChildOf(settingsMenu.m_Menu.transform);
    }

    private static SettingsMenuManager GetActiveSettingsMenu()
    {
        try
        {
            if (!EscapeMenuManager.HasInstance)
            {
                return null;
            }

            EscapeMenuManager escapeMenu = EscapeMenuManager.Instance;
            SettingsMenuManager settingsMenu = escapeMenu?.settingsMenu;
            if (settingsMenu != null && settingsMenu.Enable &&
                settingsMenu.m_Menu != null &&
                settingsMenu.m_Menu.activeInHierarchy)
            {
                return settingsMenu;
            }

            settingsMenu = escapeMenu?.xboxSettingsMenu;
            if (settingsMenu != null && settingsMenu.Enable &&
                settingsMenu.m_Menu != null &&
                settingsMenu.m_Menu.activeInHierarchy)
            {
                return settingsMenu;
            }
        }
        catch
        {
            // Settings UI is optional outside gameplay scenes.
        }

        return null;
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

    private static string LogNativeReport(
        string prefix,
        Func<IntPtr, uint, int> nativeCall)
    {
        IntPtr buffer = Marshal.AllocHGlobal(ReportBufferCapacity);
        try
        {
            int requiredCapacity = nativeCall(buffer, (uint)ReportBufferCapacity);
            if (requiredCapacity <= 1 || requiredCapacity > ReportBufferCapacity)
            {
                throw new InvalidOperationException(
                    $"{prefix} Native call returned invalid report size {requiredCapacity}.");
            }

            string report = Marshal.PtrToStringUTF8(buffer) ?? "<empty report>";
            LogReportLines(prefix, report);
            if (report.IndexOf("status=started", StringComparison.Ordinal) < 0)
            {
                Plugin.Logger.LogError(
                    $"{prefix} OpenXR startup did not complete; see the status and compatibility lines above.");
            }
            return report;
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
    private static bool IsReflectionOnlyPass(
        Il2CppSystem.Collections.Generic.List<Camera> cameras)
    {
        if (cameras == null || cameras.Count == 0)
        {
            return false;
        }

        try
        {
            for (int index = 0; index < cameras.Count; ++index)
            {
                Camera camera = cameras[index];
                if (camera == null || camera.cameraType != CameraType.Reflection)
                {
                    return false;
                }
            }

            return true;
        }
        catch (Exception)
        {
            // If Unity invalidates an auxiliary camera wrapper while building the
            // list, retain the established render path rather than suppressing a
            // pass whose type cannot be proven.
            return false;
        }
    }

    private static void Prefix(
        ScriptableRenderContext renderContext,
        Il2CppSystem.Collections.Generic.List<Camera> cameras,
        out bool __state)
    {
        D3D11OpenXRBridgeProbe bridge = D3D11OpenXRBridgeProbe.Active;
        if (bridge != null && bridge.SuppressPipelineHooks)
        {
            __state = false;
            return;
        }

        // Realtime reflection probes enter URP before the normal game camera.
        // Rendering the OpenXR eyes from that reflection-only context consumes
        // the frame's one eye render with the probe pass's lighting state. Wait
        // for the following game-camera pass while still allowing Unity to render
        // and update the reflection probe normally.
        if (bridge != null && IsReflectionOnlyPass(cameras))
        {
            __state = false;
            return;
        }

        __state = true;
        bridge?.RenderScheduledEyes(renderContext);
    }

    private static void Postfix(bool __state)
    {
        if (!__state)
        {
            return;
        }

        D3D11OpenXRBridgeProbe bridge = D3D11OpenXRBridgeProbe.Active;
        bridge?.CompleteScheduledEyes();
        bridge?.QueueOpenXRFrame();
    }
}
