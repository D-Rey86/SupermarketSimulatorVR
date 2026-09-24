using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace SupermarketSimulatorVR;

/// <summary>
/// Owns the controller-driven VR settings menu. Settings intentionally remain
/// presentation-only until each one has been independently implemented and
/// physically validated.
/// </summary>
public sealed class VrSettingsMenu : MonoBehaviour
{
    internal enum VrAntiAliasingMode
    {
        Off = 0,
        Fxaa = 1,
        Smaa = 2,
        Temporal = 3,
        // Retained internally so an older build/config cannot change the
        // numeric meaning of the validated modes. These are not exposed by
        // the menu while the multisample resolve path remains unvalidated.
        Msaa2x = 4,
        Msaa4x = 5
    }

    internal enum VrTurnMode
    {
        Smooth = 0,
        Snap = 1
    }

    internal enum VrMovementMode
    {
        Smooth = 0,
        Teleport = 1
    }

    internal enum VrDominantHand
    {
        Left = 0,
        Right = 1
    }

    internal enum VrVehicleCameraMode
    {
        FirstPerson = 0,
        ThirdPerson = 1
    }

    internal readonly struct InputResult
    {
        internal InputResult(bool menuOpen, bool finishDayRequested)
        {
            MenuOpen = menuOpen;
            FinishDayRequested = finishDayRequested;
        }

        internal bool MenuOpen { get; }
        internal bool FinishDayRequested { get; }
    }

    private enum OptionKind
    {
        ReadOnly,
        Slider,
        Choice,
        Presets,
        Checkbox,
        Action
    }

    private sealed class MenuOption
    {
        internal string Label;
        internal OptionKind Kind;
        internal string[] Choices = Array.Empty<string>();
        internal int ChoiceIndex;
        internal int ActiveChoiceIndex = -1;
        internal float Value;
        internal float DefaultValue;
        internal float Minimum;
        internal float Maximum;
        internal float Step;
        internal string Suffix = string.Empty;
        internal bool Checked;
        internal bool ShowAllChoices;
        internal GameObject Row;
        internal Image Background;
        internal TMP_Text LabelText;
        internal TMP_Text ValueText;
        internal Image SliderFill;
        internal Image[] PresetBackgrounds = Array.Empty<Image>();
        internal TMP_Text[] PresetTexts = Array.Empty<TMP_Text>();
    }

    private sealed class MenuCategory
    {
        internal string Name;
        internal readonly List<MenuOption> Options = new();
        internal Image TabBackground;
        internal TMP_Text TabText;
    }

    private static readonly Color Navy = new(0.025f, 0.12f, 0.23f, 0.98f);
    private static readonly Color Blue = new(0.02f, 0.38f, 0.72f, 1f);
    private static readonly Color LightBlue = new(0.16f, 0.62f, 0.94f, 1f);
    private static readonly Color RowBlue = new(0.045f, 0.20f, 0.34f, 0.96f);
    private static readonly Color SelectedBlue = new(0.08f, 0.48f, 0.86f, 1f);
    private static readonly Color White = new(0.97f, 0.99f, 1f, 1f);
    private static readonly Color MutedWhite = new(0.72f, 0.84f, 0.93f, 1f);

    private const int SourceLayer = 28;
    private const int PanelLayer = 30;
    private const int CaptureWidth = 2880;
    private const int CaptureHeight = 1600;
    private const float MenuHoldSeconds = 0.70f;
    private const float StickThreshold = 0.65f;
    private const float GripThreshold = 0.70f;
    private const float CanvasWidth = 1800f;
    private const float CanvasHeight = 1000f;
    private const int BaseEyeWidth = 2212;
    private const int BaseEyeHeight = 2352;
    // The headset-verified baseline is 70% of SteamVR's 3160x3360 recommendation.
    // Preserve that pixel workload while adapting to each runtime's view size.
    internal const int RuntimeRecommendedBaselinePercent = 70;
    private static int _runtimeEyeWidth = BaseEyeWidth;
    private static int _runtimeEyeHeight = BaseEyeHeight;
    private static int _runtimeEyeMaxWidth = int.MaxValue;
    private static int _runtimeEyeMaxHeight = int.MaxValue;
    private const int BaseUiWidth = 1920;
    private const int BaseUiHeight = 1080;
    private static readonly int[] ResolutionPresetScales = { 65, 80, 100, 150, 200 };
    private static readonly int[] SnapAngles = { 15, 30, 45, 90 };

    private readonly List<MenuCategory> _categories = new();
    private GameObject _root;
    private GameObject _captureCameraObject;
    private Camera _captureCamera;
    private RenderTexture _captureTexture;
    private GameObject _panelObject;
    private MeshRenderer _panelRenderer;
    private Mesh _panelMesh;
    private Material _panelMaterial;
    private RectTransform _contentRoot;
    private ConfigEntry<int> _resolutionScaleConfig;
    private ConfigEntry<int> _uiResolutionScaleConfig;
    private ConfigEntry<int> _uiSizeConfig;
    private ConfigEntry<int> _uiHorizontalPositionConfig;
    private ConfigEntry<int> _uiVerticalPositionConfig;
    private ConfigEntry<float> _uiDistanceConfig;
    private ConfigEntry<int> _worldScaleConfig;
    private ConfigEntry<int> _brightnessConfig;
    private ConfigEntry<int> _stereoSeparationConfig;
    private ConfigEntry<string> _antiAliasingConfig;
    private ConfigEntry<string> _turningConfig;
    private ConfigEntry<int> _smoothTurnSpeedConfig;
    private ConfigEntry<int> _snapAngleConfig;
    private ConfigEntry<int> _heightOffsetConfig;
    private ConfigEntry<string> _movementConfig;
    private ConfigEntry<string> _dominantHandConfig;
    private ConfigEntry<string> _sedanCameraModeConfig;
    private ConfigEntry<int> _sedanCameraXConfig;
    private ConfigEntry<int> _sedanCameraYConfig;
    private ConfigEntry<int> _sedanCameraZConfig;
    private ConfigEntry<string> _truckCameraModeConfig;
    private ConfigEntry<int> _truckCameraXConfig;
    private ConfigEntry<int> _truckCameraYConfig;
    private ConfigEntry<int> _truckCameraZConfig;
    private ConfigEntry<int> _scooterCameraXConfig;
    private ConfigEntry<int> _scooterCameraYConfig;
    private ConfigEntry<int> _scooterCameraZConfig;
    private ConfigEntry<bool> _physicalSkateboardConfig;
    private MenuOption _currentResolutionOption;
    private MenuOption _resolutionScaleOption;
    private MenuOption _resolutionPresetOption;
    private MenuOption _antiAliasingOption;
    private MenuOption _worldScaleOption;
    private MenuOption _brightnessOption;
    private MenuOption _stereoSeparationOption;
    private MenuOption _uiResolutionScaleOption;
    private MenuOption _uiSizeOption;
    private MenuOption _uiHorizontalPositionOption;
    private MenuOption _uiVerticalPositionOption;
    private MenuOption _uiDistanceOption;
    private MenuOption _turningOption;
    private MenuOption _smoothTurnSpeedOption;
    private MenuOption _snapAngleOption;
    private MenuOption _heightOffsetOption;
    private MenuOption _movementOption;
    private MenuOption _dominantHandOption;
    private MenuOption _sedanCameraModeOption;
    private MenuOption _sedanCameraXOption;
    private MenuOption _sedanCameraYOption;
    private MenuOption _sedanCameraZOption;
    private MenuOption _truckCameraModeOption;
    private MenuOption _truckCameraXOption;
    private MenuOption _truckCameraYOption;
    private MenuOption _truckCameraZOption;
    private MenuOption _scooterCameraXOption;
    private MenuOption _scooterCameraYOption;
    private MenuOption _scooterCameraZOption;
    private MenuOption _physicalSkateboardOption;
    private MenuOption _pictureResetOption;
    private MenuOption _controlsResetOption;
    private MenuOption _uiResetOption;
    private MenuOption _vehicleResetOption;
    private int _activeEyeWidth = BaseEyeWidth;
    private int _activeEyeHeight = BaseEyeHeight;
    private int _activeUiWidth = BaseUiWidth;
    private int _activeUiHeight = BaseUiHeight;
    private int _activeUiSizePercent = 100;
    private int _activeUiHorizontalPositionCentimeters;
    private int _activeUiVerticalPositionCentimeters;
    private float _activeUiDistanceMeters = 2f;
    private VrAntiAliasingMode _activeAntiAliasing = VrAntiAliasingMode.Off;
    private int _activeWorldScalePercent = 100;
    private int _activeBrightnessPercent = 100;
    private int _activeStereoSeparationPercent = 100;
    private int _categoryIndex;
    private int _optionIndex;
    private bool _isOpen;
    private bool _chordHeld;
    private bool _chordConsumed;
    private float _chordStartedAt;
    private bool _leftGripPressed;
    private bool _rightGripPressed;
    private bool _verticalStickArmed = true;
    private bool _horizontalStickArmed = true;
    private bool _aPressed;
    private bool _captureDirty;

    internal static VrSettingsMenu Active { get; private set; }
    internal static bool IsOpen => Active != null && Active._isOpen;
    internal MeshRenderer PanelRenderer => _panelRenderer;
    internal static int ConfiguredResolutionScalePercent { get; private set; } = 100;
    internal static int ConfiguredEyeWidth => ScaleEyeDimension(
        _runtimeEyeWidth, _runtimeEyeMaxWidth, ConfiguredResolutionScalePercent);
    internal static int ConfiguredEyeHeight => ScaleEyeDimension(
        _runtimeEyeHeight, _runtimeEyeMaxHeight, ConfiguredResolutionScalePercent);
    internal static int ConfiguredUiResolutionScalePercent { get; private set; } = 100;
    internal static int ConfiguredUiSizePercent { get; private set; } = 100;
    internal static int ConfiguredUiHorizontalPositionCentimeters { get; private set; }
    internal static int ConfiguredUiVerticalPositionCentimeters { get; private set; }
    internal static float ConfiguredUiDistanceMeters { get; private set; } = 2f;
    internal static int ConfiguredUiWidth => ScaleDimension(
        BaseUiWidth, ConfiguredUiResolutionScalePercent);
    internal static int ConfiguredUiHeight => ScaleDimension(
        BaseUiHeight, ConfiguredUiResolutionScalePercent);
    internal static int ConfiguredWorldScalePercent { get; private set; } = 100;
    internal static int ConfiguredBrightnessPercent { get; private set; } = 100;
    internal static int ConfiguredStereoSeparationPercent { get; private set; } = 100;
    internal static VrTurnMode ConfiguredTurnMode { get; private set; } = VrTurnMode.Smooth;
    internal static int ConfiguredSmoothTurnDegreesPerSecond { get; private set; } = 90;
    internal static int ConfiguredSnapAngleDegrees { get; private set; } = 45;
    internal static int ConfiguredHeightOffsetCentimeters { get; private set; }
    internal static VrMovementMode ConfiguredMovementMode { get; private set; } =
        VrMovementMode.Smooth;
    internal static VrDominantHand ConfiguredDominantHand { get; private set; } =
        VrDominantHand.Right;
    internal static VrAntiAliasingMode ConfiguredAntiAliasing { get; private set; } =
        VrAntiAliasingMode.Off;
    internal static VrVehicleCameraMode ConfiguredSedanCameraMode { get; private set; } =
        VrVehicleCameraMode.FirstPerson;
    internal static int ConfiguredSedanCameraXCentimeters { get; private set; } = 6;
    internal static int ConfiguredSedanCameraYCentimeters { get; private set; } = 15;
    internal static int ConfiguredSedanCameraZCentimeters { get; private set; } = -36;
    internal static VrVehicleCameraMode ConfiguredTruckCameraMode { get; private set; } =
        VrVehicleCameraMode.FirstPerson;
    internal static int ConfiguredTruckCameraXCentimeters { get; private set; } = -3;
    internal static int ConfiguredTruckCameraYCentimeters { get; private set; } = 34;
    internal static int ConfiguredTruckCameraZCentimeters { get; private set; } = -10;
    internal static int ConfiguredScooterCameraXCentimeters { get; private set; }
    internal static int ConfiguredScooterCameraYCentimeters { get; private set; }
    internal static int ConfiguredScooterCameraZCentimeters { get; private set; }
    internal static bool ConfiguredPhysicalSkateboardEnabled { get; private set; } = true;
    internal static Vector3 ConfiguredSedanCameraOffsetMeters => new(
        ConfiguredSedanCameraXCentimeters / 100f,
        ConfiguredSedanCameraYCentimeters / 100f,
        ConfiguredSedanCameraZCentimeters / 100f);
    internal static Vector3 ConfiguredTruckCameraOffsetMeters => new(
        ConfiguredTruckCameraXCentimeters / 100f,
        ConfiguredTruckCameraYCentimeters / 100f,
        ConfiguredTruckCameraZCentimeters / 100f);
    internal static Vector3 ConfiguredScooterCameraOffsetMeters => new(
        ConfiguredScooterCameraXCentimeters / 100f,
        ConfiguredScooterCameraYCentimeters / 100f,
        ConfiguredScooterCameraZCentimeters / 100f);

    internal static void SetRuntimeEyeSizeLimits(
        int recommendedWidth, int recommendedHeight, int maxWidth, int maxHeight)
    {
        if (recommendedWidth <= 0 || recommendedHeight <= 0 ||
            maxWidth <= 0 || maxHeight <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(recommendedWidth));
        }
        _runtimeEyeWidth = ScaleEyeDimension(
            recommendedWidth, int.MaxValue, RuntimeRecommendedBaselinePercent);
        _runtimeEyeHeight = ScaleEyeDimension(
            recommendedHeight, int.MaxValue, RuntimeRecommendedBaselinePercent);
        _runtimeEyeMaxWidth = maxWidth;
        _runtimeEyeMaxHeight = maxHeight;
        Active?.UpdateRuntimeResolutionPresentation();
    }

    private void UpdateRuntimeResolutionPresentation()
    {
        if (_resolutionPresetOption != null)
        {
            string[] names = { "Low", "Medium", "High", "Ultra", "Max" };
            for (int index = 0; index < ResolutionPresetScales.Length; ++index)
            {
                int scale = ResolutionPresetScales[index];
                int width = ScaleEyeDimension(_runtimeEyeWidth, _runtimeEyeMaxWidth, scale);
                int height = ScaleEyeDimension(_runtimeEyeHeight, _runtimeEyeMaxHeight, scale);
                _resolutionPresetOption.Choices[index] =
                    $"{names[index]}\n{width} × {height} per eye";
                if (index < _resolutionPresetOption.PresetTexts.Length &&
                    _resolutionPresetOption.PresetTexts[index] != null)
                {
                    _resolutionPresetOption.PresetTexts[index].text =
                        _resolutionPresetOption.Choices[index];
                }
            }
        }
        UpdateResolutionPresentation();
        _captureDirty = true;
    }

    public void Awake()
    {
        Active = this;
        DontDestroyOnLoad(gameObject);
        _resolutionScaleConfig = Plugin.Configuration.Bind(
            "Picture",
            "ResolutionScalePercent",
            100,
            new ConfigDescription(
                "Per-eye VR render resolution scale. Applied on the next game launch.",
                new AcceptableValueRange<int>(50, 200)));
        ConfiguredResolutionScalePercent = Mathf.Clamp(
            _resolutionScaleConfig.Value, 50, 200);
        _uiResolutionScaleConfig = Plugin.Configuration.Bind(
            "UI",
            "ResolutionScalePercent",
            100,
            new ConfigDescription(
                "VR game-UI capture resolution scale. Applied on the next game launch.",
                new AcceptableValueRange<int>(50, 200)));
        ConfiguredUiResolutionScalePercent = Mathf.Clamp(
            _uiResolutionScaleConfig.Value, 50, 200);
        _uiSizeConfig = Plugin.Configuration.Bind(
            "UI",
            "SizePercent",
            100,
            new ConfigDescription(
                "Physical size of the captured game UI in VR. Applied live.",
                new AcceptableValueRange<int>(50, 150)));
        ConfiguredUiSizePercent = Mathf.Clamp(_uiSizeConfig.Value, 50, 150);
        _activeUiSizePercent = ConfiguredUiSizePercent;
        _uiHorizontalPositionConfig = Plugin.Configuration.Bind(
            "UI",
            "HorizontalPositionCentimeters",
            0,
            new ConfigDescription(
                "Horizontal offset of the captured game UI in VR. Applied live.",
                new AcceptableValueRange<int>(-100, 100)));
        ConfiguredUiHorizontalPositionCentimeters = Mathf.Clamp(
            _uiHorizontalPositionConfig.Value, -100, 100);
        _activeUiHorizontalPositionCentimeters =
            ConfiguredUiHorizontalPositionCentimeters;
        _uiVerticalPositionConfig = Plugin.Configuration.Bind(
            "UI",
            "VerticalPositionCentimeters",
            0,
            new ConfigDescription(
                "Vertical offset of the captured game UI in VR. Applied live.",
                new AcceptableValueRange<int>(-100, 100)));
        ConfiguredUiVerticalPositionCentimeters = Mathf.Clamp(
            _uiVerticalPositionConfig.Value, -100, 100);
        _activeUiVerticalPositionCentimeters =
            ConfiguredUiVerticalPositionCentimeters;
        _uiDistanceConfig = Plugin.Configuration.Bind(
            "UI",
            "DistanceMeters",
            2f,
            new ConfigDescription(
                "Distance of the captured game UI from the headset. Applied live.",
                new AcceptableValueRange<float>(0.75f, 4f)));
        ConfiguredUiDistanceMeters = Mathf.Clamp(
            _uiDistanceConfig.Value, 0.75f, 4f);
        _activeUiDistanceMeters = ConfiguredUiDistanceMeters;
        _worldScaleConfig = Plugin.Configuration.Bind(
            "Picture",
            "WorldScalePercent",
            100,
            new ConfigDescription(
                "Perceived VR world size. Applied live.",
                new AcceptableValueRange<int>(50, 150)));
        ConfiguredWorldScalePercent = Mathf.Clamp(
            _worldScaleConfig.Value, 50, 150);
        _activeWorldScalePercent = ConfiguredWorldScalePercent;
        _brightnessConfig = Plugin.Configuration.Bind(
            "Picture",
            "BrightnessPercent",
            100,
            new ConfigDescription(
                "VR world exposure. Applied live without changing game lighting.",
                new AcceptableValueRange<int>(50, 150)));
        ConfiguredBrightnessPercent = Mathf.Clamp(
            _brightnessConfig.Value, 50, 150);
        _activeBrightnessPercent = ConfiguredBrightnessPercent;
        _stereoSeparationConfig = Plugin.Configuration.Bind(
            "Picture",
            "StereoSeparationPercent",
            100,
            new ConfigDescription(
                "VR eye separation relative to the headset's physical IPD. Applied live.",
                new AcceptableValueRange<int>(0, 200)));
        ConfiguredStereoSeparationPercent = Mathf.Clamp(
            _stereoSeparationConfig.Value, 0, 200);
        _activeStereoSeparationPercent = ConfiguredStereoSeparationPercent;
        _antiAliasingConfig = Plugin.Configuration.Bind(
            "Picture",
            "AntiAliasing",
            "Off",
            "VR eye anti-aliasing mode. Menu selections apply live.");
        ConfiguredAntiAliasing = ParseAntiAliasing(_antiAliasingConfig.Value);
        _activeAntiAliasing = ConfiguredAntiAliasing;
        _turningConfig = Plugin.Configuration.Bind(
            "Controls",
            "Turning",
            "Smooth",
            "Right-stick turning mode. Applied live.");
        ConfiguredTurnMode = ParseTurnMode(_turningConfig.Value);
        _smoothTurnSpeedConfig = Plugin.Configuration.Bind(
            "Controls",
            "SmoothTurnDegreesPerSecond",
            90,
            new ConfigDescription(
                "Maximum smooth-turn speed. Applied live.",
                new AcceptableValueRange<int>(30, 240)));
        ConfiguredSmoothTurnDegreesPerSecond = Mathf.Clamp(
            _smoothTurnSpeedConfig.Value, 30, 240);
        _snapAngleConfig = Plugin.Configuration.Bind(
            "Controls",
            "SnapAngleDegrees",
            45,
            new ConfigDescription(
                "Angle applied by each snap-turn stick deflection. Applied live.",
                new AcceptableValueList<int>(SnapAngles)));
        ConfiguredSnapAngleDegrees = NormalizeSnapAngle(_snapAngleConfig.Value);
        _heightOffsetConfig = Plugin.Configuration.Bind(
            "Controls",
            "HeightOffsetCentimeters",
            0,
            new ConfigDescription(
                "Vertical offset applied to the VR viewpoint and tracked hands. Applied live.",
                new AcceptableValueRange<int>(-75, 75)));
        ConfiguredHeightOffsetCentimeters = Mathf.Clamp(
            _heightOffsetConfig.Value, -75, 75);
        _movementConfig = Plugin.Configuration.Bind(
            "Controls",
            "Movement",
            "Smooth",
            "Left-stick movement mode. Applied live.");
        ConfiguredMovementMode = ParseMovementMode(_movementConfig.Value);
        _dominantHandConfig = Plugin.Configuration.Bind(
            "Controls",
            "DominantHand",
            "Right",
            "Controller that owns the selectable laser and interaction trigger. Applied live.");
        ConfiguredDominantHand = ParseDominantHand(_dominantHandConfig.Value);
        _sedanCameraModeConfig = Plugin.Configuration.Bind(
            "Vehicles",
            "SedanCameraMode",
            "First Person",
            "VR camera mode used while driving the sedan. Applied live.");
        ConfiguredSedanCameraMode = ParseVehicleCameraMode(
            _sedanCameraModeConfig.Value);
        _sedanCameraXConfig = BindVehicleOffset(
            "SedanCameraXCentimeters", 6,
            "Sedan camera left/right offset in centimeters. Applied live.");
        ConfiguredSedanCameraXCentimeters = ClampVehicleOffset(
            _sedanCameraXConfig.Value);
        _sedanCameraYConfig = BindVehicleOffset(
            "SedanCameraYCentimeters", 15,
            "Sedan camera height offset in centimeters. Applied live.");
        ConfiguredSedanCameraYCentimeters = ClampVehicleOffset(
            _sedanCameraYConfig.Value);
        _sedanCameraZConfig = BindVehicleOffset(
            "SedanCameraZCentimeters", -36,
            "Sedan camera forward/back offset in centimeters. Applied live.");
        ConfiguredSedanCameraZCentimeters = ClampVehicleOffset(
            _sedanCameraZConfig.Value);
        _truckCameraModeConfig = Plugin.Configuration.Bind(
            "Vehicles",
            "TruckCameraMode",
            "First Person",
            "VR camera mode used while driving the pickup truck. Applied live.");
        ConfiguredTruckCameraMode = ParseVehicleCameraMode(
            _truckCameraModeConfig.Value);
        _truckCameraXConfig = BindVehicleOffset(
            "TruckCameraXCentimeters", -3,
            "Truck camera left/right offset in centimeters. Applied live.");
        ConfiguredTruckCameraXCentimeters = ClampVehicleOffset(
            _truckCameraXConfig.Value);
        _truckCameraYConfig = BindVehicleOffset(
            "TruckCameraYCentimeters", 34,
            "Truck camera height offset in centimeters. Applied live.");
        ConfiguredTruckCameraYCentimeters = ClampVehicleOffset(
            _truckCameraYConfig.Value);
        _truckCameraZConfig = BindVehicleOffset(
            "TruckCameraZCentimeters", -10,
            "Truck camera forward/back offset in centimeters. Applied live.");
        ConfiguredTruckCameraZCentimeters = ClampVehicleOffset(
            _truckCameraZConfig.Value);
        _scooterCameraXConfig = BindVehicleOffset(
            "ScooterCameraXCentimeters", 0,
            "Scooter camera left/right offset in centimeters. Applied live.");
        ConfiguredScooterCameraXCentimeters = ClampVehicleOffset(
            _scooterCameraXConfig.Value);
        _scooterCameraYConfig = BindVehicleOffset(
            "ScooterCameraYCentimeters", 0,
            "Scooter camera height offset in centimeters. Applied live.");
        ConfiguredScooterCameraYCentimeters = ClampVehicleOffset(
            _scooterCameraYConfig.Value);
        _scooterCameraZConfig = BindVehicleOffset(
            "ScooterCameraZCentimeters", 0,
            "Scooter camera forward/back offset in centimeters. Applied live.");
        ConfiguredScooterCameraZCentimeters = ClampVehicleOffset(
            _scooterCameraZConfig.Value);
        _physicalSkateboardConfig = Plugin.Configuration.Bind(
            "Vehicles",
            "PhysicalSkateboard",
            true,
            "Use controller pointing and grip-pump gestures while riding the skateboard. Applied live.");
        ConfiguredPhysicalSkateboardEnabled = _physicalSkateboardConfig.Value;
        _activeEyeWidth = ConfiguredEyeWidth;
        _activeEyeHeight = ConfiguredEyeHeight;
        BuildModel();
        BuildVisuals();
        SetOpen(false, Vector3.zero, Quaternion.identity);
    }

    private static ConfigEntry<int> BindVehicleOffset(
        string key,
        int defaultValue,
        string description)
    {
        return Plugin.Configuration.Bind(
            "Vehicles",
            key,
            defaultValue,
            new ConfigDescription(
                description,
                new AcceptableValueRange<int>(-100, 100)));
    }

    private static int ClampVehicleOffset(int centimeters)
    {
        return Mathf.Clamp(centimeters, -100, 100);
    }

    private void BuildModel()
    {
        MenuCategory picture = AddCategory("PICTURE");
        _currentResolutionOption = new MenuOption
        {
            Label = "Current Resolution",
            Kind = OptionKind.ReadOnly,
            Choices = new[] { D3D11OpenXRBridgeProbe.CurrentVrResolution }
        };
        picture.Options.Add(_currentResolutionOption);
        _resolutionScaleOption = Slider(
            "Resolution Scale",
            ConfiguredResolutionScalePercent,
            50f,
            200f,
            5f,
            "%");
        _resolutionScaleOption.DefaultValue = 100f;
        picture.Options.Add(_resolutionScaleOption);
        _resolutionPresetOption = new MenuOption
        {
            Label = "VR Resolution Presets",
            Kind = OptionKind.Presets,
            Choices = new[]
            {
                "Low\n1438 × 1529 per eye",
                "Medium\n1770 × 1882 per eye",
                "High\n2212 × 2352 per eye",
                "Ultra\n3318 × 3528 per eye",
                "Max\n4424 × 4704 per eye"
            },
            ChoiceIndex = 2
        };
        SyncPresetFromScale(ConfiguredResolutionScalePercent);
        picture.Options.Add(_resolutionPresetOption);
        _antiAliasingOption = new MenuOption
        {
            Label = "Anti-Aliasing",
            Kind = OptionKind.Choice,
            Choices = new[] { "Off", "FXAA", "SMAA", "TAA" },
            ChoiceIndex = (int)ConfiguredAntiAliasing
        };
        picture.Options.Add(_antiAliasingOption);
        _worldScaleOption = Slider(
            "World Scale",
            ConfiguredWorldScalePercent,
            50f,
            150f,
            5f,
            "%");
        _worldScaleOption.DefaultValue = 100f;
        picture.Options.Add(_worldScaleOption);
        _brightnessOption = Slider(
            "Brightness",
            ConfiguredBrightnessPercent,
            50f,
            150f,
            5f,
            "%");
        _brightnessOption.DefaultValue = 100f;
        picture.Options.Add(_brightnessOption);
        _stereoSeparationOption = Slider(
            "Stereo Separation",
            ConfiguredStereoSeparationPercent,
            0f,
            200f,
            5f,
            "%");
        _stereoSeparationOption.DefaultValue = 100f;
        picture.Options.Add(_stereoSeparationOption);
        _pictureResetOption = Action("Reset Picture Settings");
        picture.Options.Add(_pictureResetOption);

        MenuCategory controls = AddCategory("CONTROLS");
        _turningOption = Choice("Turning", (int)ConfiguredTurnMode, "Smooth", "Snap");
        controls.Options.Add(_turningOption);
        _smoothTurnSpeedOption = Slider(
            "Turn Sensitivity",
            ConfiguredSmoothTurnDegreesPerSecond,
            30f,
            240f,
            10f,
            "°/s");
        _smoothTurnSpeedOption.DefaultValue = 90f;
        controls.Options.Add(_smoothTurnSpeedOption);
        _snapAngleOption = Choice(
            "Snap Angle",
            SnapAngleIndex(ConfiguredSnapAngleDegrees),
            "15°",
            "30°",
            "45°",
            "90°");
        controls.Options.Add(_snapAngleOption);
        _movementOption = Choice(
            "Movement",
            (int)ConfiguredMovementMode,
            "Smooth",
            "Teleport");
        controls.Options.Add(_movementOption);
        _dominantHandOption = Choice(
            "Dominant Hand",
            (int)ConfiguredDominantHand,
            "Left",
            "Right");
        controls.Options.Add(_dominantHandOption);
        _heightOffsetOption = Slider(
            "Height Adjustment",
            ConfiguredHeightOffsetCentimeters,
            -75f,
            75f,
            5f,
            " cm");
        _heightOffsetOption.DefaultValue = 0f;
        controls.Options.Add(_heightOffsetOption);
        _controlsResetOption = Action("Reset Control Settings");
        controls.Options.Add(_controlsResetOption);

        MenuCategory ui = AddCategory("UI");
        _uiResolutionScaleOption = Slider(
            "UI Resolution Scale",
            ConfiguredUiResolutionScalePercent,
            50f,
            200f,
            10f,
            "%");
        _uiResolutionScaleOption.DefaultValue = 100f;
        ui.Options.Add(_uiResolutionScaleOption);
        _uiSizeOption = Slider(
            "UI Size",
            ConfiguredUiSizePercent,
            50f,
            150f,
            5f,
            "%");
        _uiSizeOption.DefaultValue = 100f;
        ui.Options.Add(_uiSizeOption);
        _uiHorizontalPositionOption = Slider(
            "UI Horizontal Position",
            ConfiguredUiHorizontalPositionCentimeters,
            -100f,
            100f,
            5f,
            " cm");
        _uiHorizontalPositionOption.DefaultValue = 0f;
        ui.Options.Add(_uiHorizontalPositionOption);
        _uiVerticalPositionOption = Slider(
            "UI Vertical Position",
            ConfiguredUiVerticalPositionCentimeters,
            -100f,
            100f,
            5f,
            " cm");
        _uiVerticalPositionOption.DefaultValue = 0f;
        ui.Options.Add(_uiVerticalPositionOption);
        _uiDistanceOption = Slider(
            "UI Distance",
            ConfiguredUiDistanceMeters,
            0.75f,
            4f,
            0.05f,
            " m");
        _uiDistanceOption.DefaultValue = 2f;
        ui.Options.Add(_uiDistanceOption);
        _uiResetOption = Action("Reset UI Settings");
        ui.Options.Add(_uiResetOption);

        MenuCategory vehicles = AddCategory("VEHICLES");
        _physicalSkateboardOption = Checkbox(
            "Physical Skateboard", ConfiguredPhysicalSkateboardEnabled);
        vehicles.Options.Add(_physicalSkateboardOption);
        _sedanCameraModeOption = Choice(
            "Sedan Camera",
            (int)ConfiguredSedanCameraMode,
            "First Person",
            "Third Person");
        vehicles.Options.Add(_sedanCameraModeOption);
        _sedanCameraXOption = VehicleOffsetSlider(
            "Sedan Left / Right", ConfiguredSedanCameraXCentimeters, 6f);
        vehicles.Options.Add(_sedanCameraXOption);
        _sedanCameraYOption = VehicleOffsetSlider(
            "Sedan Height", ConfiguredSedanCameraYCentimeters, 15f);
        vehicles.Options.Add(_sedanCameraYOption);
        _sedanCameraZOption = VehicleOffsetSlider(
            "Sedan Forward / Back", ConfiguredSedanCameraZCentimeters, -36f);
        vehicles.Options.Add(_sedanCameraZOption);
        _truckCameraModeOption = Choice(
            "Truck Camera",
            (int)ConfiguredTruckCameraMode,
            "First Person",
            "Third Person");
        vehicles.Options.Add(_truckCameraModeOption);
        _truckCameraXOption = VehicleOffsetSlider(
            "Truck Left / Right", ConfiguredTruckCameraXCentimeters, -3f);
        vehicles.Options.Add(_truckCameraXOption);
        _truckCameraYOption = VehicleOffsetSlider(
            "Truck Height", ConfiguredTruckCameraYCentimeters, 34f);
        vehicles.Options.Add(_truckCameraYOption);
        _truckCameraZOption = VehicleOffsetSlider(
            "Truck Forward / Back", ConfiguredTruckCameraZCentimeters, -10f);
        vehicles.Options.Add(_truckCameraZOption);
        _scooterCameraXOption = VehicleOffsetSlider(
            "Scooter Left / Right", ConfiguredScooterCameraXCentimeters, 0f);
        vehicles.Options.Add(_scooterCameraXOption);
        _scooterCameraYOption = VehicleOffsetSlider(
            "Scooter Height", ConfiguredScooterCameraYCentimeters, 0f);
        vehicles.Options.Add(_scooterCameraYOption);
        _scooterCameraZOption = VehicleOffsetSlider(
            "Scooter Forward / Back", ConfiguredScooterCameraZCentimeters, 0f);
        vehicles.Options.Add(_scooterCameraZOption);
        _vehicleResetOption = Action("Reset Vehicle Camera Settings");
        vehicles.Options.Add(_vehicleResetOption);
        UpdateResolutionPresentation();
        UpdateUiResolutionPresentation();
        UpdateAntiAliasingPresentation();
    }

    private MenuCategory AddCategory(string name)
    {
        var category = new MenuCategory { Name = name };
        _categories.Add(category);
        return category;
    }

    private static MenuOption Slider(
        string label, float value, float minimum, float maximum, float step, string suffix)
    {
        return new MenuOption
        {
            Label = label,
            Kind = OptionKind.Slider,
            Value = value,
            DefaultValue = value,
            Minimum = minimum,
            Maximum = maximum,
            Step = step,
            Suffix = suffix
        };
    }

    private static MenuOption Choice(string label, int selected, params string[] choices)
    {
        return new MenuOption
        {
            Label = label,
            Kind = OptionKind.Choice,
            Choices = choices,
            ChoiceIndex = selected,
            ShowAllChoices = true
        };
    }

    private static MenuOption VehicleOffsetSlider(
        string label,
        float value,
        float defaultValue)
    {
        MenuOption option = Slider(label, value, -100f, 100f, 1f, " cm");
        option.DefaultValue = defaultValue;
        return option;
    }

    private static MenuOption Action(string label)
    {
        return new MenuOption { Label = label, Kind = OptionKind.Action };
    }

    private static MenuOption Checkbox(string label, bool isChecked)
    {
        return new MenuOption
        {
            Label = label,
            Kind = OptionKind.Checkbox,
            Checked = isChecked
        };
    }

    private void BuildVisuals()
    {
        _root = new GameObject("SSVR Settings Menu");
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
        outline.effectColor = LightBlue;
        outline.effectDistance = new Vector2(5f, -5f);

        TMP_Text title = CreateText("Title", canvasRect, "SUPERMARKET SIMULATOR VR", 66, White);
        SetRect(title.rectTransform, 60f, 865f, 1680f, 100f);
        title.alignment = TextAlignmentOptions.Center;
        title.fontStyle = FontStyles.Bold;

        TMP_Text help = CreateText(
            "Help", canvasRect,
            "GRIPS  Categories     LEFT STICK  Navigate     RIGHT STICK  Adjust     A  Select",
            25, MutedWhite);
        SetRect(help.rectTransform, 80f, 28f, 1640f, 48f);
        help.alignment = TextAlignmentOptions.Center;

        const float tabY = 770f;
        const float tabWidth = 390f;
        const float tabGap = 28f;
        float tabsWidth = tabWidth * _categories.Count + tabGap * (_categories.Count - 1);
        float tabStartX = (CanvasWidth - tabsWidth) * 0.5f;
        for (int index = 0; index < _categories.Count; ++index)
        {
            MenuCategory category = _categories[index];
            category.TabBackground = CreateImage(
                $"Tab {category.Name}", canvasRect, Blue);
            SetRect(category.TabBackground.rectTransform,
                tabStartX + index * (tabWidth + tabGap), tabY, tabWidth, 70f);
            category.TabText = CreateText(
                "Label", category.TabBackground.rectTransform,
                category.Name, 31, White);
            Stretch(category.TabText.rectTransform, 10f, 10f, 6f, 6f);
            category.TabText.alignment = TextAlignmentOptions.Center;
            category.TabText.fontStyle = FontStyles.Bold;
        }

        GameObject content = new("Content");
        content.transform.SetParent(canvasRect, false);
        _contentRoot = content.AddComponent<RectTransform>();
        SetRect(_contentRoot, 70f, 100f, 1660f, 630f);
        SetLayerRecursively(content, SourceLayer);

        RebuildRows();
        RefreshVisuals();
    }

    private void CreateCaptureResources(Canvas canvas)
    {
        _captureTexture = new RenderTexture(
            CaptureWidth,
            CaptureHeight,
            24,
            RenderTextureFormat.ARGB32,
            RenderTextureReadWrite.sRGB)
        {
            name = "SSVR Settings Menu Capture",
            antiAliasing = 1,
            useMipMap = false,
            autoGenerateMips = false
        };
        if (!_captureTexture.Create())
        {
            throw new InvalidOperationException(
                "Unity failed to create the VR settings menu texture.");
        }

        _captureCameraObject = new GameObject("SSVR Settings Menu Capture Camera");
        DontDestroyOnLoad(_captureCameraObject);
        _captureCamera = _captureCameraObject.AddComponent<Camera>();
        UniversalAdditionalCameraData cameraData =
            _captureCameraObject.AddComponent<UniversalAdditionalCameraData>();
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

        _panelObject = new GameObject("SSVR Settings Menu Panel");
        DontDestroyOnLoad(_panelObject);
        _panelObject.layer = PanelLayer;
        MeshFilter meshFilter = _panelObject.AddComponent<MeshFilter>();
        _panelRenderer = _panelObject.AddComponent<MeshRenderer>();
        _panelMesh = new Mesh { name = "SSVR Settings Menu Quad" };
        _panelMesh.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f),
            new Vector3(0.5f, -0.5f, 0f),
            new Vector3(-0.5f, 0.5f, 0f),
            new Vector3(0.5f, 0.5f, 0f)
        };
        _panelMesh.uv = new[]
        {
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(0f, 1f),
            new Vector2(1f, 1f)
        };
        _panelMesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        _panelMesh.RecalculateBounds();
        meshFilter.sharedMesh = _panelMesh;

        Shader shader = Shader.Find("UI/Default");
        if (shader == null)
        {
            throw new InvalidOperationException(
                "The UI/Default shader required by the VR settings menu is unavailable.");
        }
        _panelMaterial = new Material(shader)
        {
            name = "SSVR Settings Menu Material",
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
        _panelRenderer.sharedMaterial = _panelMaterial;
        _panelRenderer.shadowCastingMode = ShadowCastingMode.Off;
        _panelRenderer.receiveShadows = false;
        _panelRenderer.sortingOrder = short.MaxValue;
        _panelObject.transform.localScale = new Vector3(1.8f, 1.0f, 1f);
        _panelObject.SetActive(false);
    }

    private void RebuildRows()
    {
        for (int index = _contentRoot.childCount - 1; index >= 0; --index)
        {
            GameObject staleRow = _contentRoot.GetChild(index).gameObject;
            staleRow.SetActive(false);
            Destroy(staleRow);
        }

        MenuCategory category = _categories[_categoryIndex];
        int count = category.Options.Count;
        const float gap = 13f;
        float rowHeight = (630f - gap * (count - 1)) / count;
        for (int index = 0; index < count; ++index)
        {
            MenuOption option = category.Options[index];
            option.Row = new GameObject($"Option {index + 1}: {option.Label}");
            option.Row.transform.SetParent(_contentRoot, false);
            SetLayerRecursively(option.Row, SourceLayer);
            RectTransform rowRect = option.Row.AddComponent<RectTransform>();
            float y = 630f - rowHeight - index * (rowHeight + gap);
            SetRect(rowRect, 0f, y, 1660f, rowHeight);
            option.Background = option.Row.AddComponent<Image>();
            option.Background.color = RowBlue;

            option.LabelText = CreateText("Label", rowRect, option.Label, 29, White);
            SetRect(option.LabelText.rectTransform, 34f, 0f, 610f, rowHeight);
            option.LabelText.alignment = TextAlignmentOptions.MidlineLeft;

            option.ValueText = CreateText("Value", rowRect, string.Empty, 29, White);
            SetRect(option.ValueText.rectTransform, 680f, 0f, 930f, rowHeight);
            option.ValueText.alignment = TextAlignmentOptions.MidlineRight;

            if (option.Kind == OptionKind.Slider)
            {
                Image track = CreateImage("Slider Track", rowRect, new Color(0.01f, 0.08f, 0.14f, 1f));
                SetRect(track.rectTransform, 820f, 17f, 610f, 13f);
                option.SliderFill = CreateImage("Fill", track.rectTransform, LightBlue);
                option.SliderFill.rectTransform.anchorMin = Vector2.zero;
                option.SliderFill.rectTransform.anchorMax = Vector2.one;
                option.SliderFill.rectTransform.offsetMin = Vector2.zero;
                option.SliderFill.rectTransform.offsetMax = Vector2.zero;
                option.ValueText.rectTransform.anchoredPosition = new Vector2(0f, 14f);
            }
            else if (option.Kind == OptionKind.Presets)
            {
                option.ValueText.gameObject.SetActive(false);
                option.PresetBackgrounds = new Image[option.Choices.Length];
                option.PresetTexts = new TMP_Text[option.Choices.Length];
                const float presetGap = 10f;
                const float presetAreaX = 665f;
                const float presetAreaWidth = 965f;
                float presetWidth =
                    (presetAreaWidth - presetGap * (option.Choices.Length - 1)) /
                    option.Choices.Length;
                for (int preset = 0; preset < option.Choices.Length; ++preset)
                {
                    Image button = CreateImage(
                        $"Preset {preset + 1}", rowRect, Blue);
                    SetRect(
                        button.rectTransform,
                        presetAreaX + preset * (presetWidth + presetGap),
                        7f,
                        presetWidth,
                        rowHeight - 14f);
                    TMP_Text buttonText = CreateText(
                        "Label", button.rectTransform,
                        option.Choices[preset], 18f, White);
                    Stretch(buttonText.rectTransform, 5f, 5f, 2f, 2f);
                    buttonText.enableWordWrapping = true;
                    buttonText.overflowMode = TextOverflowModes.Overflow;
                    buttonText.alignment = TextAlignmentOptions.Center;
                    option.PresetBackgrounds[preset] = button;
                    option.PresetTexts[preset] = buttonText;
                }
            }
        }
    }

    internal InputResult ProcessControllerInput(
        Vector2 leftStick,
        Vector2 rightStick,
        float leftGrip,
        float rightGrip,
        bool aPressed,
        bool leftStickClick,
        bool rightStickClick,
        Vector3 headPosition,
        Quaternion headRotation)
    {
        bool finishDayRequested = false;
        bool chord = leftStickClick && rightStickClick;
        if (chord && !_chordHeld)
        {
            _chordHeld = true;
            _chordConsumed = false;
            _chordStartedAt = Time.unscaledTime;
        }
        else if (chord && !_chordConsumed &&
                 Time.unscaledTime - _chordStartedAt >= MenuHoldSeconds)
        {
            _chordConsumed = true;
            SetOpen(!_isOpen, headPosition, headRotation);
        }
        else if (!chord && _chordHeld)
        {
            if (!_chordConsumed && !_isOpen)
            {
                finishDayRequested = true;
            }
            _chordHeld = false;
            _chordConsumed = false;
        }

        if (!_isOpen)
        {
            ResetMenuInputEdges(leftGrip, rightGrip, aPressed, leftStick, rightStick);
            return new InputResult(false, finishDayRequested);
        }

        bool leftGripNow = leftGrip >= GripThreshold;
        bool rightGripNow = rightGrip >= GripThreshold;
        if (leftGripNow && !_leftGripPressed)
        {
            ChangeCategory(-1);
        }
        else if (rightGripNow && !_rightGripPressed)
        {
            ChangeCategory(1);
        }
        _leftGripPressed = leftGripNow;
        _rightGripPressed = rightGripNow;

        if (Mathf.Abs(leftStick.y) < 0.30f)
        {
            _verticalStickArmed = true;
        }
        else if (_verticalStickArmed && Mathf.Abs(leftStick.y) >= StickThreshold)
        {
            _verticalStickArmed = false;
            MoveSelection(leftStick.y > 0f ? -1 : 1);
        }

        if (Mathf.Abs(rightStick.x) < 0.30f)
        {
            _horizontalStickArmed = true;
        }
        else if (_horizontalStickArmed && Mathf.Abs(rightStick.x) >= StickThreshold)
        {
            _horizontalStickArmed = false;
            ChangeCurrentValue(rightStick.x > 0f ? 1 : -1);
        }

        bool aRising = aPressed && !_aPressed;
        _aPressed = aPressed;
        if (aRising)
        {
            ActivateCurrentOption();
        }

        RefreshVisuals();
        return new InputResult(true, false);
    }

    private void ResetMenuInputEdges(
        float leftGrip, float rightGrip, bool aPressed,
        Vector2 leftStick, Vector2 rightStick)
    {
        _leftGripPressed = leftGrip >= GripThreshold;
        _rightGripPressed = rightGrip >= GripThreshold;
        _aPressed = aPressed;
        _verticalStickArmed = Mathf.Abs(leftStick.y) < 0.30f;
        _horizontalStickArmed = Mathf.Abs(rightStick.x) < 0.30f;
    }

    private void SetOpen(bool open, Vector3 headPosition, Quaternion headRotation)
    {
        _isOpen = open;
        if (_root == null || _panelObject == null)
        {
            return;
        }

        if (open)
        {
            Vector3 forward = headRotation * Vector3.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.001f)
            {
                forward = Vector3.forward;
            }
            Quaternion levelRotation = Quaternion.LookRotation(forward.normalized, Vector3.up);
            _panelObject.transform.SetPositionAndRotation(
                headPosition + levelRotation * Vector3.forward * 1.65f,
                levelRotation);
            _optionIndex = Mathf.Clamp(
                _optionIndex, 0, _categories[_categoryIndex].Options.Count - 1);
            RefreshVisuals();
            _captureDirty = true;
            Plugin.Logger.LogInfo("[VRMenu] opened by L3+R3 hold.");
        }
        else if (_root.activeSelf)
        {
            Plugin.Logger.LogInfo("[VRMenu] closed by L3+R3 hold.");
        }
        _root.SetActive(open);
        _panelObject.SetActive(open);
    }

    internal void CaptureIfDirty()
    {
        if (!_isOpen || !_captureDirty || _captureCamera == null ||
            _captureTexture == null)
        {
            return;
        }

        RenderTexture previousActive = RenderTexture.active;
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
            RenderTexture.active = previousActive;
        }
    }

    private void ChangeCategory(int direction)
    {
        _categoryIndex = Wrap(_categoryIndex + direction, _categories.Count);
        _optionIndex = 0;
        RebuildRows();
        RefreshVisuals();
        _captureDirty = true;
    }

    private void MoveSelection(int direction)
    {
        int count = _categories[_categoryIndex].Options.Count;
        _optionIndex = Wrap(_optionIndex + direction, count);
        _captureDirty = true;
    }

    private void ChangeCurrentValue(int direction)
    {
        MenuOption option = _categories[_categoryIndex].Options[_optionIndex];
        if (option.Kind == OptionKind.Slider)
        {
            option.Value = Mathf.Clamp(
                option.Value + direction * option.Step,
                option.Minimum,
                option.Maximum);
            if (option == _resolutionScaleOption)
            {
                SetConfiguredResolutionScale(Mathf.RoundToInt(option.Value));
            }
            else if (option == _uiResolutionScaleOption)
            {
                SetConfiguredUiResolutionScale(Mathf.RoundToInt(option.Value));
            }
            else if (option == _worldScaleOption)
            {
                SetConfiguredWorldScale(Mathf.RoundToInt(option.Value));
            }
            else if (option == _brightnessOption)
            {
                SetConfiguredBrightness(Mathf.RoundToInt(option.Value));
            }
            else if (option == _stereoSeparationOption)
            {
                SetConfiguredStereoSeparation(Mathf.RoundToInt(option.Value));
            }
            else if (option == _uiSizeOption)
            {
                SetConfiguredUiSize(Mathf.RoundToInt(option.Value));
            }
            else if (option == _uiHorizontalPositionOption)
            {
                SetConfiguredUiHorizontalPosition(Mathf.RoundToInt(option.Value));
            }
            else if (option == _uiVerticalPositionOption)
            {
                SetConfiguredUiVerticalPosition(Mathf.RoundToInt(option.Value));
            }
            else if (option == _uiDistanceOption)
            {
                SetConfiguredUiDistance(option.Value);
            }
            else if (option == _smoothTurnSpeedOption)
            {
                SetConfiguredSmoothTurnSpeed(Mathf.RoundToInt(option.Value));
            }
            else if (option == _heightOffsetOption)
            {
                SetConfiguredHeightOffset(Mathf.RoundToInt(option.Value));
            }
            else if (option == _sedanCameraXOption)
            {
                SetConfiguredSedanCameraX(Mathf.RoundToInt(option.Value));
            }
            else if (option == _sedanCameraYOption)
            {
                SetConfiguredSedanCameraY(Mathf.RoundToInt(option.Value));
            }
            else if (option == _sedanCameraZOption)
            {
                SetConfiguredSedanCameraZ(Mathf.RoundToInt(option.Value));
            }
            else if (option == _truckCameraXOption)
            {
                SetConfiguredTruckCameraX(Mathf.RoundToInt(option.Value));
            }
            else if (option == _truckCameraYOption)
            {
                SetConfiguredTruckCameraY(Mathf.RoundToInt(option.Value));
            }
            else if (option == _truckCameraZOption)
            {
                SetConfiguredTruckCameraZ(Mathf.RoundToInt(option.Value));
            }
            else if (option == _scooterCameraXOption)
            {
                SetConfiguredScooterCameraX(Mathf.RoundToInt(option.Value));
            }
            else if (option == _scooterCameraYOption)
            {
                SetConfiguredScooterCameraY(Mathf.RoundToInt(option.Value));
            }
            else if (option == _scooterCameraZOption)
            {
                SetConfiguredScooterCameraZ(Mathf.RoundToInt(option.Value));
            }
        }
        else if (option.Kind == OptionKind.Choice || option.Kind == OptionKind.Presets)
        {
            option.ChoiceIndex = Wrap(option.ChoiceIndex + direction, option.Choices.Length);
            if (option == _resolutionPresetOption)
            {
                option.ActiveChoiceIndex = option.ChoiceIndex;
                SetConfiguredResolutionScale(
                    ResolutionPresetScales[option.ChoiceIndex]);
            }
            else if (option == _antiAliasingOption)
            {
                SetConfiguredAntiAliasing(
                    (VrAntiAliasingMode)option.ChoiceIndex);
            }
            else if (option == _turningOption)
            {
                SetConfiguredTurning((VrTurnMode)option.ChoiceIndex);
            }
            else if (option == _snapAngleOption)
            {
                SetConfiguredSnapAngle(SnapAngles[option.ChoiceIndex]);
            }
            else if (option == _movementOption)
            {
                SetConfiguredMovement((VrMovementMode)option.ChoiceIndex);
            }
            else if (option == _dominantHandOption)
            {
                SetConfiguredDominantHand((VrDominantHand)option.ChoiceIndex);
            }
            else if (option == _sedanCameraModeOption)
            {
                SetConfiguredSedanCameraMode(
                    (VrVehicleCameraMode)option.ChoiceIndex);
            }
            else if (option == _truckCameraModeOption)
            {
                SetConfiguredTruckCameraMode(
                    (VrVehicleCameraMode)option.ChoiceIndex);
            }
        }
        _captureDirty = true;
    }

    private void ActivateCurrentOption()
    {
        MenuCategory category = _categories[_categoryIndex];
        MenuOption option = category.Options[_optionIndex];
        if (option.Kind == OptionKind.Checkbox)
        {
            if (option == _physicalSkateboardOption)
            {
                SetConfiguredPhysicalSkateboard(!option.Checked);
            }
            else
            {
                option.Checked = !option.Checked;
            }
        }
        else if (option.Kind == OptionKind.Action)
        {
            if (option == _pictureResetOption)
            {
                ResetPictureSettings();
            }
            else if (option == _controlsResetOption)
            {
                ResetControlSettings();
            }
            else if (option == _uiResetOption)
            {
                ResetUiSettings();
            }
            else if (option == _vehicleResetOption)
            {
                ResetVehicleSettings();
            }
        }
        _captureDirty = true;
    }

    private void ResetPictureSettings()
    {
        SetConfiguredResolutionScale(100);
        SetConfiguredAntiAliasing(VrAntiAliasingMode.Off);
        SetConfiguredWorldScale(100);
        SetConfiguredBrightness(100);
        SetConfiguredStereoSeparation(100);
        Plugin.Logger.LogInfo(
            "[VRMenu] Picture settings reset to defaults; " +
            "resolution changes still require restart.");
    }

    private void ResetControlSettings()
    {
        SetConfiguredTurning(VrTurnMode.Smooth);
        SetConfiguredSmoothTurnSpeed(90);
        SetConfiguredSnapAngle(45);
        SetConfiguredHeightOffset(0);
        SetConfiguredMovement(VrMovementMode.Smooth);
        SetConfiguredDominantHand(VrDominantHand.Right);
        Plugin.Logger.LogInfo("[VRMenu] Control settings reset to defaults.");
    }

    private void ResetUiSettings()
    {
        SetConfiguredUiResolutionScale(100);
        SetConfiguredUiSize(100);
        SetConfiguredUiHorizontalPosition(0);
        SetConfiguredUiVerticalPosition(0);
        SetConfiguredUiDistance(2f);
        Plugin.Logger.LogInfo(
            "[VRMenu] UI settings reset to defaults; " +
            "UI resolution changes still require restart.");
    }

    private void ResetVehicleSettings()
    {
        SetConfiguredSedanCameraMode(VrVehicleCameraMode.FirstPerson);
        SetConfiguredSedanCameraX(6);
        SetConfiguredSedanCameraY(15);
        SetConfiguredSedanCameraZ(-36);
        SetConfiguredTruckCameraMode(VrVehicleCameraMode.FirstPerson);
        SetConfiguredTruckCameraX(-3);
        SetConfiguredTruckCameraY(34);
        SetConfiguredTruckCameraZ(-10);
        SetConfiguredScooterCameraX(0);
        SetConfiguredScooterCameraY(0);
        SetConfiguredScooterCameraZ(0);
    }

    private void RefreshVisuals()
    {
        for (int index = 0; index < _categories.Count; ++index)
        {
            bool selected = index == _categoryIndex;
            _categories[index].TabBackground.color = selected ? White : Blue;
            _categories[index].TabText.color = selected ? Blue : White;
        }

        MenuCategory category = _categories[_categoryIndex];
        for (int index = 0; index < category.Options.Count; ++index)
        {
            MenuOption option = category.Options[index];
            bool selected = index == _optionIndex;
            option.Background.color = selected ? SelectedBlue : RowBlue;
            option.LabelText.color = selected ? White : MutedWhite;
            option.ValueText.color = White;
            option.ValueText.text = FormatValue(option);

            for (int preset = 0; preset < option.PresetBackgrounds.Length; ++preset)
            {
                bool activePreset = preset == option.ActiveChoiceIndex;
                option.PresetBackgrounds[preset].color = activePreset ? White : Blue;
                option.PresetTexts[preset].color = activePreset ? Blue : White;
                option.PresetTexts[preset].fontStyle =
                    activePreset ? FontStyles.Bold : FontStyles.Normal;
            }

            if (option.SliderFill != null)
            {
                float normalized = Mathf.InverseLerp(option.Minimum, option.Maximum, option.Value);
                option.SliderFill.rectTransform.anchorMax = new Vector2(normalized, 1f);
            }
        }
    }

    private static string FormatValue(MenuOption option)
    {
        switch (option.Kind)
        {
            case OptionKind.ReadOnly:
                return option.Choices[0];
            case OptionKind.Slider:
                string number = option.Step < 1f ? option.Value.ToString("0.00") : option.Value.ToString("0");
                return $"<   {number}{option.Suffix}   >";
            case OptionKind.Choice:
                if (!option.ShowAllChoices)
                {
                    return $"<   {option.Choices[option.ChoiceIndex]}   >{option.Suffix}";
                }
                string choices = string.Empty;
                for (int index = 0; index < option.Choices.Length; ++index)
                {
                    if (choices.Length > 0)
                    {
                        choices += "     ";
                    }
                    choices += index == option.ChoiceIndex ? "● " : "○ ";
                    choices += option.Choices[index];
                }
                return $"<   {choices}   >";
            case OptionKind.Presets:
                return string.Empty;
            case OptionKind.Checkbox:
                return option.Checked ? "ON" : "OFF";
            case OptionKind.Action:
                return "PRESS A";
            default:
                return string.Empty;
        }
    }

    private static int Wrap(int value, int count)
    {
        return (value % count + count) % count;
    }

    internal void SetActiveResolution(int width, int height)
    {
        _activeEyeWidth = width;
        _activeEyeHeight = height;
        UpdateResolutionPresentation();
        _captureDirty = true;
        Plugin.Logger.LogInfo(
            $"[VRResolution] active={width}x{height} per eye; " +
            $"scale={ConfiguredResolutionScalePercent}%.");
    }

    internal void SetActiveAntiAliasing(VrAntiAliasingMode mode)
    {
        _activeAntiAliasing = mode;
        UpdateAntiAliasingPresentation();
        _captureDirty = true;
        Plugin.Logger.LogInfo($"[VRAA] active={FormatAntiAliasing(mode)}.");
    }

    internal void SetActiveUiResolution(int width, int height)
    {
        _activeUiWidth = width;
        _activeUiHeight = height;
        UpdateUiResolutionPresentation();
        _captureDirty = true;
        Plugin.Logger.LogInfo(
            $"[VRUIResolution] active={width}x{height}; " +
            $"scale={ConfiguredUiResolutionScalePercent}%.");
    }

    internal void SetActiveUiSize(int sizePercent)
    {
        _activeUiSizePercent = Mathf.Clamp(sizePercent, 50, 150);
        if (_uiSizeOption != null)
        {
            _uiSizeOption.Value = ConfiguredUiSizePercent;
            _uiSizeOption.Suffix =
                _activeUiSizePercent == ConfiguredUiSizePercent
                    ? "%"
                    : "%   • RESTART REQUIRED";
        }
        _captureDirty = true;
    }

    internal void SetActiveUiPosition(
        int horizontalCentimeters,
        int verticalCentimeters)
    {
        _activeUiHorizontalPositionCentimeters = Mathf.Clamp(
            horizontalCentimeters, -100, 100);
        _activeUiVerticalPositionCentimeters = Mathf.Clamp(
            verticalCentimeters, -100, 100);
        if (_uiHorizontalPositionOption != null)
        {
            _uiHorizontalPositionOption.Value =
                ConfiguredUiHorizontalPositionCentimeters;
            _uiHorizontalPositionOption.Suffix =
                _activeUiHorizontalPositionCentimeters ==
                ConfiguredUiHorizontalPositionCentimeters
                    ? " cm"
                    : " cm   • RESTART REQUIRED";
        }
        if (_uiVerticalPositionOption != null)
        {
            _uiVerticalPositionOption.Value =
                ConfiguredUiVerticalPositionCentimeters;
            _uiVerticalPositionOption.Suffix =
                _activeUiVerticalPositionCentimeters ==
                ConfiguredUiVerticalPositionCentimeters
                    ? " cm"
                    : " cm   • RESTART REQUIRED";
        }
        _captureDirty = true;
    }

    internal void SetActiveUiDistance(float distanceMeters)
    {
        _activeUiDistanceMeters = Mathf.Clamp(distanceMeters, 0.75f, 4f);
        if (_uiDistanceOption != null)
        {
            _uiDistanceOption.Value = ConfiguredUiDistanceMeters;
            _uiDistanceOption.Suffix =
                Mathf.Approximately(
                    _activeUiDistanceMeters, ConfiguredUiDistanceMeters)
                    ? " m"
                    : " m   • RESTART REQUIRED";
        }
        _captureDirty = true;
    }

    internal void SetActiveWorldScale(int scalePercent)
    {
        _activeWorldScalePercent = Mathf.Clamp(scalePercent, 50, 150);
        if (_worldScaleOption != null)
        {
            _worldScaleOption.Value = ConfiguredWorldScalePercent;
            _worldScaleOption.Suffix =
                _activeWorldScalePercent == ConfiguredWorldScalePercent
                    ? "%"
                    : "%   • RESTART REQUIRED";
        }
        _captureDirty = true;
    }

    internal void SetActiveBrightness(int brightnessPercent)
    {
        _activeBrightnessPercent = Mathf.Clamp(brightnessPercent, 50, 150);
        if (_brightnessOption != null)
        {
            _brightnessOption.Value = ConfiguredBrightnessPercent;
            _brightnessOption.Suffix =
                _activeBrightnessPercent == ConfiguredBrightnessPercent
                    ? "%"
                    : "%   • RESTART REQUIRED";
        }
        _captureDirty = true;
    }

    internal void SetActiveStereoSeparation(int separationPercent)
    {
        _activeStereoSeparationPercent = Mathf.Clamp(separationPercent, 0, 200);
        if (_stereoSeparationOption != null)
        {
            _stereoSeparationOption.Value = ConfiguredStereoSeparationPercent;
            _stereoSeparationOption.Suffix =
                _activeStereoSeparationPercent == ConfiguredStereoSeparationPercent
                    ? "%"
                    : "%   • RESTART REQUIRED";
        }
        _captureDirty = true;
    }

    private void SetConfiguredResolutionScale(int scalePercent)
    {
        scalePercent = Mathf.Clamp(scalePercent, 50, 200);
        ConfiguredResolutionScalePercent = scalePercent;
        _resolutionScaleOption.Value = scalePercent;
        SyncPresetFromScale(scalePercent);
        if (_resolutionScaleConfig.Value != scalePercent)
        {
            _resolutionScaleConfig.Value = scalePercent;
            Plugin.Configuration.Save();
        }
        UpdateResolutionPresentation();
        Plugin.Logger.LogInfo(
            $"[VRResolution] selectedScale={scalePercent}%; " +
            $"target={ConfiguredEyeWidth}x{ConfiguredEyeHeight} per eye; " +
            "apply=next-launch.");
    }

    private void SetConfiguredAntiAliasing(VrAntiAliasingMode mode)
    {
        ConfiguredAntiAliasing = mode;
        _antiAliasingOption.ChoiceIndex = (int)mode;
        string persisted = FormatAntiAliasing(mode);
        if (!string.Equals(
                _antiAliasingConfig.Value, persisted,
                StringComparison.OrdinalIgnoreCase))
        {
            _antiAliasingConfig.Value = persisted;
            Plugin.Configuration.Save();
        }
        bool appliedLive = D3D11OpenXRBridgeProbe.Active != null &&
            D3D11OpenXRBridgeProbe.Active.TryApplyPostProcessAntiAliasing(mode);
        UpdateAntiAliasingPresentation();
        Plugin.Logger.LogInfo(
            $"[VRAA] selected={persisted}; " +
            $"apply={(appliedLive ? "live" : "next-launch")}.");
    }

    private void SetConfiguredUiResolutionScale(int scalePercent)
    {
        scalePercent = Mathf.Clamp(scalePercent, 50, 200);
        ConfiguredUiResolutionScalePercent = scalePercent;
        _uiResolutionScaleOption.Value = scalePercent;
        if (_uiResolutionScaleConfig.Value != scalePercent)
        {
            _uiResolutionScaleConfig.Value = scalePercent;
            Plugin.Configuration.Save();
        }
        UpdateUiResolutionPresentation();
        Plugin.Logger.LogInfo(
            $"[VRUIResolution] selectedScale={scalePercent}%; " +
            $"target={ConfiguredUiWidth}x{ConfiguredUiHeight}; " +
            "apply=next-launch.");
    }

    private void SetConfiguredUiSize(int sizePercent)
    {
        sizePercent = Mathf.Clamp(sizePercent, 50, 150);
        ConfiguredUiSizePercent = sizePercent;
        _uiSizeOption.Value = sizePercent;
        if (_uiSizeConfig.Value != sizePercent)
        {
            _uiSizeConfig.Value = sizePercent;
            Plugin.Configuration.Save();
        }
        bool appliedLive = D3D11OpenXRBridgeProbe.Active != null &&
            D3D11OpenXRBridgeProbe.Active.TryApplyUiSize(sizePercent);
        if (!appliedLive)
        {
            _uiSizeOption.Suffix = "%   • RESTART REQUIRED";
        }
        Plugin.Logger.LogInfo(
            $"[VRUISize] selected={sizePercent}%; " +
            $"apply={(appliedLive ? "live" : "next-launch")}.");
    }

    private void SetConfiguredUiHorizontalPosition(int centimeters)
    {
        centimeters = Mathf.Clamp(centimeters, -100, 100);
        ConfiguredUiHorizontalPositionCentimeters = centimeters;
        _uiHorizontalPositionOption.Value = centimeters;
        if (_uiHorizontalPositionConfig.Value != centimeters)
        {
            _uiHorizontalPositionConfig.Value = centimeters;
            Plugin.Configuration.Save();
        }
        ApplyConfiguredUiPosition();
    }

    private void SetConfiguredUiVerticalPosition(int centimeters)
    {
        centimeters = Mathf.Clamp(centimeters, -100, 100);
        ConfiguredUiVerticalPositionCentimeters = centimeters;
        _uiVerticalPositionOption.Value = centimeters;
        if (_uiVerticalPositionConfig.Value != centimeters)
        {
            _uiVerticalPositionConfig.Value = centimeters;
            Plugin.Configuration.Save();
        }
        ApplyConfiguredUiPosition();
    }

    private void ApplyConfiguredUiPosition()
    {
        bool appliedLive = D3D11OpenXRBridgeProbe.Active != null &&
            D3D11OpenXRBridgeProbe.Active.TryApplyUiPosition(
                ConfiguredUiHorizontalPositionCentimeters,
                ConfiguredUiVerticalPositionCentimeters);
        if (!appliedLive)
        {
            _uiHorizontalPositionOption.Suffix = " cm   • RESTART REQUIRED";
            _uiVerticalPositionOption.Suffix = " cm   • RESTART REQUIRED";
        }
        Plugin.Logger.LogInfo(
            $"[VRUIPosition] selectedHorizontal=" +
            $"{ConfiguredUiHorizontalPositionCentimeters}cm; " +
            $"selectedVertical={ConfiguredUiVerticalPositionCentimeters}cm; " +
            $"apply={(appliedLive ? "live" : "next-launch")}.");
    }

    private void SetConfiguredUiDistance(float distanceMeters)
    {
        distanceMeters = Mathf.Clamp(distanceMeters, 0.75f, 4f);
        ConfiguredUiDistanceMeters = distanceMeters;
        _uiDistanceOption.Value = distanceMeters;
        if (!Mathf.Approximately(_uiDistanceConfig.Value, distanceMeters))
        {
            _uiDistanceConfig.Value = distanceMeters;
            Plugin.Configuration.Save();
        }
        bool appliedLive = D3D11OpenXRBridgeProbe.Active != null &&
            D3D11OpenXRBridgeProbe.Active.TryApplyUiDistance(distanceMeters);
        if (!appliedLive)
        {
            _uiDistanceOption.Suffix = " m   • RESTART REQUIRED";
        }
        Plugin.Logger.LogInfo(
            $"[VRUIDistance] selected={distanceMeters:F2}m; " +
            $"apply={(appliedLive ? "live" : "next-launch")}.");
    }

    private void SetConfiguredWorldScale(int scalePercent)
    {
        scalePercent = Mathf.Clamp(scalePercent, 50, 150);
        ConfiguredWorldScalePercent = scalePercent;
        _worldScaleOption.Value = scalePercent;
        if (_worldScaleConfig.Value != scalePercent)
        {
            _worldScaleConfig.Value = scalePercent;
            Plugin.Configuration.Save();
        }
        bool appliedLive = D3D11OpenXRBridgeProbe.Active != null &&
            D3D11OpenXRBridgeProbe.Active.TryApplyWorldScale(scalePercent);
        if (!appliedLive)
        {
            _worldScaleOption.Suffix = "%   • RESTART REQUIRED";
        }
        Plugin.Logger.LogInfo(
            $"[VRWorldScale] selected={scalePercent}%; " +
            $"apply={(appliedLive ? "live" : "next-launch")}.");
    }

    private void SetConfiguredBrightness(int brightnessPercent)
    {
        brightnessPercent = Mathf.Clamp(brightnessPercent, 50, 150);
        ConfiguredBrightnessPercent = brightnessPercent;
        _brightnessOption.Value = brightnessPercent;
        if (_brightnessConfig.Value != brightnessPercent)
        {
            _brightnessConfig.Value = brightnessPercent;
            Plugin.Configuration.Save();
        }
        bool appliedLive = D3D11OpenXRBridgeProbe.Active != null &&
            D3D11OpenXRBridgeProbe.Active.TryApplyBrightness(brightnessPercent);
        if (!appliedLive)
        {
            _brightnessOption.Suffix = "%   • RESTART REQUIRED";
        }
        Plugin.Logger.LogInfo(
            $"[VRBrightness] selected={brightnessPercent}%; " +
            $"apply={(appliedLive ? "live" : "next-launch")}.");
    }

    private void SetConfiguredStereoSeparation(int separationPercent)
    {
        separationPercent = Mathf.Clamp(separationPercent, 0, 200);
        ConfiguredStereoSeparationPercent = separationPercent;
        _stereoSeparationOption.Value = separationPercent;
        if (_stereoSeparationConfig.Value != separationPercent)
        {
            _stereoSeparationConfig.Value = separationPercent;
            Plugin.Configuration.Save();
        }
        bool appliedLive = D3D11OpenXRBridgeProbe.Active != null &&
            D3D11OpenXRBridgeProbe.Active.TryApplyStereoSeparation(separationPercent);
        if (!appliedLive)
        {
            _stereoSeparationOption.Suffix = "%   • RESTART REQUIRED";
        }
        Plugin.Logger.LogInfo(
            $"[VRStereoSeparation] selected={separationPercent}%; " +
            $"apply={(appliedLive ? "live" : "next-launch")}.");
    }

    private void SetConfiguredTurning(VrTurnMode mode)
    {
        mode = mode == VrTurnMode.Snap ? VrTurnMode.Snap : VrTurnMode.Smooth;
        ConfiguredTurnMode = mode;
        _turningOption.ChoiceIndex = (int)mode;
        string persisted = mode == VrTurnMode.Snap ? "Snap" : "Smooth";
        if (!string.Equals(_turningConfig.Value, persisted, StringComparison.Ordinal))
        {
            _turningConfig.Value = persisted;
            Plugin.Configuration.Save();
        }
        Plugin.Logger.LogInfo($"[VRTurning] mode={persisted}; apply=live.");
    }

    private void SetConfiguredSmoothTurnSpeed(int degreesPerSecond)
    {
        degreesPerSecond = Mathf.Clamp(degreesPerSecond, 30, 240);
        ConfiguredSmoothTurnDegreesPerSecond = degreesPerSecond;
        _smoothTurnSpeedOption.Value = degreesPerSecond;
        if (_smoothTurnSpeedConfig.Value != degreesPerSecond)
        {
            _smoothTurnSpeedConfig.Value = degreesPerSecond;
            Plugin.Configuration.Save();
        }
        Plugin.Logger.LogInfo(
            $"[VRSmoothTurn] speed={degreesPerSecond} degrees/second; apply=live.");
    }

    private void SetConfiguredSnapAngle(int angleDegrees)
    {
        angleDegrees = NormalizeSnapAngle(angleDegrees);
        ConfiguredSnapAngleDegrees = angleDegrees;
        _snapAngleOption.ChoiceIndex = SnapAngleIndex(angleDegrees);
        if (_snapAngleConfig.Value != angleDegrees)
        {
            _snapAngleConfig.Value = angleDegrees;
            Plugin.Configuration.Save();
        }
        Plugin.Logger.LogInfo(
            $"[VRSnapAngle] angle={angleDegrees} degrees; apply=live.");
    }

    private void SetConfiguredHeightOffset(int centimeters)
    {
        centimeters = Mathf.Clamp(centimeters, -75, 75);
        ConfiguredHeightOffsetCentimeters = centimeters;
        _heightOffsetOption.Value = centimeters;
        if (_heightOffsetConfig.Value != centimeters)
        {
            _heightOffsetConfig.Value = centimeters;
            Plugin.Configuration.Save();
        }
        bool appliedLive = D3D11OpenXRBridgeProbe.Active != null &&
            D3D11OpenXRBridgeProbe.Active.TryApplyHeightOffset(centimeters);
        if (!appliedLive)
        {
            _heightOffsetOption.Suffix = " cm   • RESTART REQUIRED";
        }
        Plugin.Logger.LogInfo(
            $"[VRHeight] offset={centimeters}cm; " +
            $"apply={(appliedLive ? "live" : "next-launch")}.");
    }

    private void SetConfiguredMovement(VrMovementMode mode)
    {
        mode = mode == VrMovementMode.Teleport
            ? VrMovementMode.Teleport
            : VrMovementMode.Smooth;
        ConfiguredMovementMode = mode;
        _movementOption.ChoiceIndex = (int)mode;
        string persisted = mode == VrMovementMode.Teleport ? "Teleport" : "Smooth";
        if (!string.Equals(_movementConfig.Value, persisted, StringComparison.Ordinal))
        {
            _movementConfig.Value = persisted;
            Plugin.Configuration.Save();
        }
        Plugin.Logger.LogInfo($"[VRMovement] mode={persisted}; apply=live.");
    }

    private void SetConfiguredDominantHand(VrDominantHand hand)
    {
        hand = hand == VrDominantHand.Left
            ? VrDominantHand.Left
            : VrDominantHand.Right;
        ConfiguredDominantHand = hand;
        _dominantHandOption.ChoiceIndex = (int)hand;
        string persisted = hand == VrDominantHand.Left ? "Left" : "Right";
        if (!string.Equals(_dominantHandConfig.Value, persisted, StringComparison.Ordinal))
        {
            _dominantHandConfig.Value = persisted;
            Plugin.Configuration.Save();
        }
        Plugin.Logger.LogInfo(
            $"[VRDominantHand] hand={persisted}; laser=live; interactionTrigger=live.");
    }

    private void SetConfiguredSedanCameraMode(VrVehicleCameraMode mode)
    {
        mode = NormalizeVehicleCameraMode(mode);
        ConfiguredSedanCameraMode = mode;
        _sedanCameraModeOption.ChoiceIndex = (int)mode;
        PersistVehicleCameraMode(_sedanCameraModeConfig, mode);
    }

    private void SetConfiguredTruckCameraMode(VrVehicleCameraMode mode)
    {
        mode = NormalizeVehicleCameraMode(mode);
        ConfiguredTruckCameraMode = mode;
        _truckCameraModeOption.ChoiceIndex = (int)mode;
        PersistVehicleCameraMode(_truckCameraModeConfig, mode);
    }

    private void SetConfiguredSedanCameraX(int centimeters)
    {
        ConfiguredSedanCameraXCentimeters = SetVehicleOffset(
            _sedanCameraXConfig, _sedanCameraXOption, centimeters);
    }

    private void SetConfiguredSedanCameraY(int centimeters)
    {
        ConfiguredSedanCameraYCentimeters = SetVehicleOffset(
            _sedanCameraYConfig, _sedanCameraYOption, centimeters);
    }

    private void SetConfiguredSedanCameraZ(int centimeters)
    {
        ConfiguredSedanCameraZCentimeters = SetVehicleOffset(
            _sedanCameraZConfig, _sedanCameraZOption, centimeters);
    }

    private void SetConfiguredTruckCameraX(int centimeters)
    {
        ConfiguredTruckCameraXCentimeters = SetVehicleOffset(
            _truckCameraXConfig, _truckCameraXOption, centimeters);
    }

    private void SetConfiguredTruckCameraY(int centimeters)
    {
        ConfiguredTruckCameraYCentimeters = SetVehicleOffset(
            _truckCameraYConfig, _truckCameraYOption, centimeters);
    }

    private void SetConfiguredTruckCameraZ(int centimeters)
    {
        ConfiguredTruckCameraZCentimeters = SetVehicleOffset(
            _truckCameraZConfig, _truckCameraZOption, centimeters);
    }

    private void SetConfiguredScooterCameraX(int centimeters)
    {
        ConfiguredScooterCameraXCentimeters = SetVehicleOffset(
            _scooterCameraXConfig, _scooterCameraXOption, centimeters);
    }

    private void SetConfiguredScooterCameraY(int centimeters)
    {
        ConfiguredScooterCameraYCentimeters = SetVehicleOffset(
            _scooterCameraYConfig, _scooterCameraYOption, centimeters);
    }

    private void SetConfiguredScooterCameraZ(int centimeters)
    {
        ConfiguredScooterCameraZCentimeters = SetVehicleOffset(
            _scooterCameraZConfig, _scooterCameraZOption, centimeters);
    }

    private void SetConfiguredPhysicalSkateboard(bool enabled)
    {
        ConfiguredPhysicalSkateboardEnabled = enabled;
        _physicalSkateboardOption.Checked = enabled;
        if (_physicalSkateboardConfig.Value != enabled)
        {
            _physicalSkateboardConfig.Value = enabled;
            Plugin.Configuration.Save();
        }
    }

    private static int SetVehicleOffset(
        ConfigEntry<int> config,
        MenuOption option,
        int centimeters)
    {
        centimeters = ClampVehicleOffset(centimeters);
        option.Value = centimeters;
        if (config.Value != centimeters)
        {
            config.Value = centimeters;
            Plugin.Configuration.Save();
        }
        return centimeters;
    }

    private static void PersistVehicleCameraMode(
        ConfigEntry<string> config,
        VrVehicleCameraMode mode)
    {
        string persisted = mode == VrVehicleCameraMode.ThirdPerson
            ? "Third Person"
            : "First Person";
        if (!string.Equals(config.Value, persisted, StringComparison.Ordinal))
        {
            config.Value = persisted;
            Plugin.Configuration.Save();
        }
    }

    private void SyncPresetFromScale(int scalePercent)
    {
        int nearestIndex = 0;
        int nearestDistance = int.MaxValue;
        int exactIndex = -1;
        for (int index = 0; index < ResolutionPresetScales.Length; ++index)
        {
            int distance = Mathf.Abs(scalePercent - ResolutionPresetScales[index]);
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearestIndex = index;
            }
            if (distance == 0)
            {
                exactIndex = index;
            }
        }
        _resolutionPresetOption.ChoiceIndex = nearestIndex;
        _resolutionPresetOption.ActiveChoiceIndex = exactIndex;
    }

    private void UpdateResolutionPresentation()
    {
        if (_currentResolutionOption == null || _resolutionScaleOption == null)
        {
            return;
        }
        _currentResolutionOption.Choices[0] =
            $"{_activeEyeWidth} × {_activeEyeHeight} per eye";
        bool restartRequired =
            _activeEyeWidth != ConfiguredEyeWidth ||
            _activeEyeHeight != ConfiguredEyeHeight;
        bool runtimeLimited =
            (double)_runtimeEyeWidth * ConfiguredResolutionScalePercent / 100d >
                _runtimeEyeMaxWidth ||
            (double)_runtimeEyeHeight * ConfiguredResolutionScalePercent / 100d >
                _runtimeEyeMaxHeight;
        _resolutionScaleOption.Suffix = restartRequired
            ? "%   • RESTART REQUIRED"
            : runtimeLimited ? "%   • SIZE LIMIT" : "%";
    }

    private void UpdateAntiAliasingPresentation()
    {
        if (_antiAliasingOption == null)
        {
            return;
        }
        _antiAliasingOption.Suffix =
            _activeAntiAliasing == ConfiguredAntiAliasing
                ? string.Empty
                : "   • RESTART REQUIRED";
    }

    private void UpdateUiResolutionPresentation()
    {
        if (_uiResolutionScaleOption == null)
        {
            return;
        }
        bool restartRequired =
            _activeUiWidth != ConfiguredUiWidth ||
            _activeUiHeight != ConfiguredUiHeight;
        _uiResolutionScaleOption.Suffix = restartRequired
            ? "%   • RESTART REQUIRED"
            : "%";
    }

    private static VrAntiAliasingMode ParseAntiAliasing(string value)
    {
        if (string.Equals(value, "FXAA", StringComparison.OrdinalIgnoreCase))
        {
            return VrAntiAliasingMode.Fxaa;
        }
        if (string.Equals(value, "SMAA", StringComparison.OrdinalIgnoreCase))
        {
            return VrAntiAliasingMode.Smaa;
        }
        if (string.Equals(value, "TAA", StringComparison.OrdinalIgnoreCase))
        {
            return VrAntiAliasingMode.Temporal;
        }
        if (string.Equals(value, "MSAA 2x", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(value, "MSAA 2×", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(value, "MSAA 4x", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(value, "MSAA 4×", StringComparison.OrdinalIgnoreCase))
        {
            // MSAA candidates produced invalid resolved images. Recover old
            // persisted selections to the last physically validated mode.
            return VrAntiAliasingMode.Fxaa;
        }
        return VrAntiAliasingMode.Off;
    }

    private static VrTurnMode ParseTurnMode(string value)
    {
        return string.Equals(value, "Snap", StringComparison.OrdinalIgnoreCase)
            ? VrTurnMode.Snap
            : VrTurnMode.Smooth;
    }

    private static VrMovementMode ParseMovementMode(string value)
    {
        return string.Equals(value, "Teleport", StringComparison.OrdinalIgnoreCase)
            ? VrMovementMode.Teleport
            : VrMovementMode.Smooth;
    }

    private static VrDominantHand ParseDominantHand(string value)
    {
        return string.Equals(value, "Left", StringComparison.OrdinalIgnoreCase)
            ? VrDominantHand.Left
            : VrDominantHand.Right;
    }

    private static VrVehicleCameraMode ParseVehicleCameraMode(string value)
    {
        return string.Equals(
                value, "Third Person", StringComparison.OrdinalIgnoreCase)
            ? VrVehicleCameraMode.ThirdPerson
            : VrVehicleCameraMode.FirstPerson;
    }

    private static VrVehicleCameraMode NormalizeVehicleCameraMode(
        VrVehicleCameraMode mode)
    {
        return mode == VrVehicleCameraMode.ThirdPerson
            ? VrVehicleCameraMode.ThirdPerson
            : VrVehicleCameraMode.FirstPerson;
    }

    private static int NormalizeSnapAngle(int angleDegrees)
    {
        int nearest = SnapAngles[0];
        int nearestDistance = Mathf.Abs(angleDegrees - nearest);
        for (int index = 1; index < SnapAngles.Length; ++index)
        {
            int distance = Mathf.Abs(angleDegrees - SnapAngles[index]);
            if (distance < nearestDistance)
            {
                nearest = SnapAngles[index];
                nearestDistance = distance;
            }
        }
        return nearest;
    }

    private static int SnapAngleIndex(int angleDegrees)
    {
        int normalized = NormalizeSnapAngle(angleDegrees);
        for (int index = 0; index < SnapAngles.Length; ++index)
        {
            if (SnapAngles[index] == normalized)
            {
                return index;
            }
        }
        return 2;
    }

    private static string FormatAntiAliasing(VrAntiAliasingMode mode)
    {
        return mode switch
        {
            VrAntiAliasingMode.Fxaa => "FXAA",
            VrAntiAliasingMode.Smaa => "SMAA",
            VrAntiAliasingMode.Temporal => "TAA",
            VrAntiAliasingMode.Msaa2x => "MSAA 2x",
            VrAntiAliasingMode.Msaa4x => "MSAA 4x",
            _ => "Off"
        };
    }

    private static int ScaleDimension(int baseDimension, int scalePercent)
    {
        return Mathf.Max(1, Mathf.RoundToInt(baseDimension * scalePercent / 100f));
    }

    private static int ScaleEyeDimension(int baseDimension, int maxDimension, int scalePercent)
    {
        double scaled = Math.Round((double)baseDimension * scalePercent / 100d);
        return (int)Math.Max(1d, Math.Min(maxDimension, scaled));
    }

    private static Image CreateImage(string name, Transform parent, Color color)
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
        string name, Transform parent, string text, float fontSize, Color color)
    {
        GameObject gameObject = new(name);
        gameObject.transform.SetParent(parent, false);
        gameObject.layer = SourceLayer;
        TextMeshProUGUI label = gameObject.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = fontSize;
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

    private static void SetLayerRecursively(GameObject gameObject, int layer)
    {
        gameObject.layer = layer;
        for (int index = 0; index < gameObject.transform.childCount; ++index)
        {
            SetLayerRecursively(gameObject.transform.GetChild(index).gameObject, layer);
        }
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
        if (_panelMaterial != null)
        {
            Destroy(_panelMaterial);
        }
        if (_panelMesh != null)
        {
            Destroy(_panelMesh);
        }
        if (_panelObject != null)
        {
            Destroy(_panelObject);
        }
        if (_captureTexture != null)
        {
            _captureTexture.Release();
            Destroy(_captureTexture);
        }
        if (_captureCameraObject != null)
        {
            Destroy(_captureCameraObject);
        }
    }
}
