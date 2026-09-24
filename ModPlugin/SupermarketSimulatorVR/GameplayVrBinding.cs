using System;
using System.Reflection;
using HarmonyLib;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SupermarketSimulatorVR;

/// <summary>
/// Resolves only PlayerManager.LocalPlayer and exposes its camera target as the
/// gameplay tracking base. Remote PlayerInstance objects are never considered.
/// </summary>
public sealed class GameplayVrBinding : MonoBehaviour
{
    private const int GameplaySceneBuildIndex = 3;
    private const float ResolveIntervalSeconds = 1f;

    private static FirstPersonController _localController;
    private static PlayerInteraction _localInteraction;
    private static SkateboardInteraction _skateboardInteraction;
    private static Transform _viewBase;
    private static int _bindingVersion;
    private static bool _suppressionObserved;
    private static Vector2 _openXrMove;
    private static Quaternion _openXrHeadRotation = Quaternion.identity;
    private static bool _openXrLocomotionAvailable;
    private static bool _openXrLocomotionLogged;
    private static bool _openXrSprint;
    private static bool _openXrSprintLogged;
    private static bool _openXrJumpPressed;
    private static bool _openXrJumpLogged;
    private static bool _openXrJumpFailureLogged;
    private static bool _openXrCheckoutApproveLogged;
    private static bool _openXrCheckoutApproveFailureLogged;
    private static bool _openXrCheckoutOpenClosePressed;
    private static bool _openXrCheckoutOpenCloseOwnsButton;
    private static float _openXrCheckoutOpenClosePressedAt;
    private static CheckoutInteraction _openXrCheckoutOpenCloseInteraction;
    private static Checkout _openXrCheckoutOpenCloseTarget;
    private static bool _openXrCheckoutOpenCloseFailureLogged;
    private static bool _openXrDropPressed;
    private static bool _openXrDropLogged;
    private static bool _openXrDropFailureLogged;
    private static bool _openXrTabletAddPressed;
    private static bool _openXrTabletRemovePressed;
    private static bool _openXrTabletPurchasePressed;
    private static bool _openXrTabletAddLogged;
    private static bool _openXrTabletRemoveLogged;
    private static bool _openXrTabletPurchaseLogged;
    private static bool _openXrTabletFailureLogged;
    private static bool _openXrScannerMultiplePressed;
    private static bool _openXrScannerMultipleOwnsGrip;
    private static bool _openXrScannerMultipleLogged;
    private static bool _openXrScannerMultipleQuantityLogged;
    private static bool _openXrScannerMultipleRemoveLogged;
    private static bool _openXrScannerMultipleFailureLogged;
    private static bool _openXrScannerAimLogged;
    private static bool _openXrPlacementRayLogged;
    private static bool _openXrThrowPressed;
    private static bool _openXrThrowLogged;
    private static bool _openXrThrowFailureLogged;
    private static bool _openXrTakePressed;
    private static bool _openXrTakeLogged;
    private static bool _openXrTakeFailureLogged;
    private static bool _openXrRotatePressed;
    private static bool _openXrRotateMode;
    private static bool _openXrRotateStickArmed = true;
    private static float _openXrNextRotateAt;
    private static bool _openXrRotateLogged;
    private static bool _openXrRotateFailureLogged;
    private static bool _openXrOpenClosePressed;
    private static bool _openXrOpenCloseUseHeld;
    private static bool _openXrOpenCloseLogged;
    private static bool _openXrOpenCloseFailureLogged;
    private static bool _onlineOrderRightTriggerPressed;
    private static bool _onlineOrderLeftTriggerPressed;
    private static OnlineOrderInteraction _onlineOrderRightTakeTarget;
    private static OnlineOrderInteraction _onlineOrderRightPlaceTarget;
    private static bool _onlineOrderRightUseSuppressUntilRelease;
    private static OnlineOrderInteraction _onlineOrderLeftUseTarget;
    private static bool _openXrOnlineOrderAimLogged;
    private static bool _onlineOrderPickupTarget;
    private static bool _onlineOrderButtonOwnership;
    private static bool _onlineOrderXPressed;
    private static bool _onlineOrderYPressed;
    private static bool _onlineOrderBPressed;
    private static bool _onlineOrderLeftGripPressed;
    private static bool _onlineOrderRightGripPressed;
    private static float _onlineOrderYPressedAt;
    private static float _onlineOrderBPressedAt;
    private static OnlineOrderInteraction _onlineOrderThrowTarget;
    private static OnlineOrderInteraction _onlineOrderCancelTarget;
    private static bool _openXrPausePressed;
    private static bool _openXrPauseLogged;
    private static bool _openXrPauseFailureLogged;
    private static bool _openXrBackLogged;
    private static bool _openXrBackFailureLogged;
    private static bool _openXrFinishDayPressed;
    private static bool _openXrFinishDayLogged;
    private static bool _openXrFinishDayFailureLogged;
    private static bool _openXrTakeBackMoneyPressed;
    private static bool _openXrTakeBackMoneyLogged;
    private static bool _openXrTakeBackMoneyFailureLogged;
    private static MethodInfo _pauseMethod;
    private static bool _openXrTurnLogged;
    private static VrSettingsMenu.VrTurnMode _openXrTurnMode =
        VrSettingsMenu.VrTurnMode.Smooth;
    private static bool _openXrSnapTurnArmed = true;
    private static bool _openXrInteractionPressed;
    private static bool _openXrInteractionLogged;
    private static bool _openXrInteractionReleaseLogged;
    private const float EquipmentHoldThresholdSeconds = 0.35f;
    private static float _openXrInteractionPressedAt;
    private static IInteractable _openXrEquipmentHoldTarget;
    private static bool _openXrEquipmentHoldInvoked;
    private static bool _openXrPricingLogged;
    private static bool _openXrPricingFailureLogged;
    private static bool _openXrBoxUseReleaseLogged;
    private static bool _openXrTrashUseReleaseLogged;
    private static bool _openXrTrashBackLogged;
    private static Dirt _openXrMopTarget;
    private static bool _openXrCrateAimLogged;
    private static bool _openXrWholesaleRightStickPressed;
    private static bool _openXrWholesaleSoloCandidate;
    private static float _openXrRightStickPressedAt;
    private static bool _openXrMapHoldConsumed;
    private static bool _openXrMapHeldOpen;
    private static MiniMap _openXrHeldMap;
    internal static bool IsOpenXrHeldMapActive => _openXrMapHeldOpen;
    private static bool _openXrWholesaleFailureLogged;
    private static IntPtr _openXrVehicleInteractionPointer;
    private static bool _openXrVehicleYPressed;
    private static bool _openXrVehicleAPressed;
    private static bool _openXrVehicleXPressed;
    private static bool _openXrVehicleLeftGripPressed;
    private static bool _openXrVehicleRightGripPressed;
    private static bool _openXrVehicleRightStickPressed;
    private static bool _openXrVehicleHandBrakeApplied;
    private static bool _openXrVehicleRefuelApplied;
    private static float _openXrVehicleGas = float.NaN;
    private static float _openXrVehicleBrake = float.NaN;
    private static float _openXrVehicleSteering = float.NaN;
    private static bool _openXrVehicleFailureLogged;
    private static IntPtr _physicalSteeringVehiclePointer;
    private static Transform _physicalSteeringVehicleRoot;
    private static Transform _physicalSteeringHandlebar;
    private static Transform _sedanSteeringWheel;
    private static Quaternion _sedanSteeringWheelBaseRotation = Quaternion.identity;
    private static bool _physicalSteeringGrabActive;
    private static Vector3 _physicalSteeringInitialSpan;
    private static Vector3 _physicalSteeringAxis;
    private static float _physicalSteeringInitialValue;
    private static float _physicalSteeringNegativeRangeDegrees;
    private static float _physicalSteeringPositiveRangeDegrees;
    private const float CarPhysicalSteeringRangeDegrees = 90f;
    private const float ScooterPhysicalSteeringRangeDegrees = 30.33f;
    private const float BicyclePhysicalSteeringNegativeRangeDegrees = 30.33f;
    private const float BicyclePhysicalSteeringPositiveRangeDegrees = 35f;
    private const float MinimumPhysicalSteeringHandSpan = 0.15f;
    private static Vector2 _openXrSkateboardMove;
    private static bool _openXrSkateboardControlsAvailable;
    private static bool _openXrSkateboardFailureLogged;
    private static SkateboardController _openXrSkateboardController;
    private static IntPtr _skateboardGestureControllerPointer;
    private static Transform _skateboardGestureRoot;
    private static int _skateboardPushHand = -1;
    private static Vector3 _skateboardPreviousPushPosition;
    private static float _skateboardBackwardStrokeDistance;
    private static float _skateboardForwardRecoveryDistance;
    private static bool _skateboardStrokeTriggered;
    private static float _skateboardPhysicalDriveUntil;
    private const float SkateboardMinimumBackwardStrokeMeters = 0.06f;
    private const float SkateboardMinimumBackwardStrokeSpeed = 0.35f;
    private const float SkateboardForwardRearmMeters = 0.05f;
    private const float SkateboardMaximumTrackedFrameMotion = 0.35f;
    private const float SkateboardSteeringDeadZoneDegrees = 5f;
    private const float SkateboardFullSteeringYawDegrees = 45f;
    // The shipped seat markers place the camera 1.092 m above the driver's
    // root. Keep the camera over that seat instead of copying the incorrect
    // longitudinal offsets from the sedan and SUV camera markers.
    private static readonly Vector3 VehicleDriverSeatEyeOffset =
        new(-0.026f, 1.092f, 0f);
    private const float SuvDriverVehicleLocalZ = 0.778f;
    private enum VehicleCameraKind
    {
        None,
        Sedan,
        Truck,
        Scooter
    }
    private static IntPtr _vehicleCameraKindPointer;
    private static VehicleCameraKind _vehicleCameraKind;
    private static bool _skateboardViewPoseValid;
    private static Vector3 _skateboardSmoothedViewPosition;
    private static Quaternion _skateboardSmoothedViewRotation = Quaternion.identity;
    private const float SkateboardPositionSmoothingSeconds = 0.04f;
    private const float SkateboardYawSmoothingSeconds = 0.08f;
    private static bool _openXrBoxAimLogged;
    private static bool _openXrCheckoutAimLogged;
    private static bool _openXrCheckoutScanLogged;
    private static bool _openXrCheckoutScanFailureLogged;
    private const float CheckoutScanHoldDelaySeconds = 0.35f;
    private const float CheckoutScanRepeatIntervalSeconds = 0.20f;
    private static float _openXrNextCheckoutScanAt;
    private static IntPtr _openXrLastCheckoutScanProductPointer;
    private static bool _openXrCheckoutPaymentLogged;
    private static bool _openXrCheckoutPaymentFailureLogged;
    private static bool _openXrCheckoutChangeLogged;
    private static __Project__.Scripts.UI.WeaponWheelController _toolWheelController;
    private static ShellanderGames.WeaponWheel.SgWeaponWheelInput _toolWheelInput;
    private static bool _toolWheelInputWasEnabled;
    private static bool _openXrToolWheelPressed;
    private static float _openXrToolWheelPressedAt;
    private static bool _openXrToolWheelOwnsVisibility;
    private static bool _openXrToolWheelHasSelection;
    private static bool _openXrToolWheelLogged;
    private static bool _openXrToolWheelFailureLogged;

    private float _nextResolveAt;

    internal static int BindingVersion => _bindingVersion;
    internal static PlayerInstance LocalPlayer =>
        _localInteraction == null ? null : _localInteraction.PlayerInstance;
    internal static bool IsOpenXrToolWheelActive =>
        _openXrToolWheelOwnsVisibility && _toolWheelController != null &&
        _toolWheelController.m_WeaponWheel != null &&
        _toolWheelController.m_WeaponWheel.IsVisible;
    internal static bool IsOpenXrRotateModeActive => _openXrRotateMode;

    public void Awake()
    {
        DontDestroyOnLoad(gameObject);
    }

    public void Update()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.buildIndex != GameplaySceneBuildIndex)
        {
            ClearBinding();
            return;
        }

        if (_localController != null &&
            _viewBase != null &&
            _localController.gameObject.activeInHierarchy)
        {
            return;
        }

        if (Time.unscaledTime < _nextResolveAt)
        {
            return;
        }

        _nextResolveAt = Time.unscaledTime + ResolveIntervalSeconds;
        ResolveLocalPlayer();
    }

    internal static bool TryGetViewBase(
        Camera fallbackCamera,
        out Vector3 position,
        out Quaternion rotation)
    {
        if (_localInteraction != null && _localInteraction.InSkateboard &&
            _openXrSkateboardController != null &&
            _openXrSkateboardController.CinemachineCameraTarget != null)
        {
            Transform skateboardView =
                _openXrSkateboardController.CinemachineCameraTarget.transform;
            Vector3 targetPosition = skateboardView.position;
            Quaternion targetRotation = GetYawOnlyRotation(skateboardView.rotation);
            if (!_skateboardViewPoseValid)
            {
                _skateboardViewPoseValid = true;
                _skateboardSmoothedViewPosition = targetPosition;
                _skateboardSmoothedViewRotation = targetRotation;
            }
            else
            {
                float deltaTime = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.1f);
                float positionAlpha = 1f - Mathf.Exp(
                    -deltaTime / SkateboardPositionSmoothingSeconds);
                float rotationAlpha = 1f - Mathf.Exp(
                    -deltaTime / SkateboardYawSmoothingSeconds);
                _skateboardSmoothedViewPosition = Vector3.Lerp(
                    _skateboardSmoothedViewPosition,
                    targetPosition,
                    positionAlpha);
                _skateboardSmoothedViewRotation = Quaternion.Slerp(
                    _skateboardSmoothedViewRotation,
                    targetRotation,
                    rotationAlpha);
            }
            position = _skateboardSmoothedViewPosition;
            rotation = _skateboardSmoothedViewRotation;
            return true;
        }

        _skateboardViewPoseValid = false;

        PG.CarController activeVehicle = GetActiveVehicleController();
        if (TryGetVehicleViewPose(
                activeVehicle, out position, out rotation))
        {
            return true;
        }

        if (_viewBase != null)
        {
            position = _viewBase.position;
            rotation = _viewBase.rotation;
            return true;
        }

        position = fallbackCamera.transform.position;
        rotation = fallbackCamera.transform.rotation;
        return false;
    }

    private static bool TryGetVehicleViewPose(
        PG.CarController vehicle,
        out Vector3 position,
        out Quaternion rotation)
    {
        position = default;
        rotation = default;
        if (vehicle == null)
        {
            return false;
        }

        if (UsesThirdPersonVehicleCamera(vehicle) &&
            TryGetStableThirdPersonVehiclePose(
                vehicle, out position, out rotation))
        {
            return true;
        }

        Transform root = vehicle.transform;
        Transform anchor = vehicle.FirstPersonCameraPos;
        if (anchor == null)
        {
            return false;
        }

        Vector3 anchorVehicleLocal = root.InverseTransformPoint(anchor.position);
        bool rootPlaceholder = anchor.name == "FPS" &&
            anchorVehicleLocal.sqrMagnitude < 0.0025f;
        if (!rootPlaceholder)
        {
            // The SM_Suv pickup's shipped camera marker is 0.808 m behind its
            // serialized Driver seat. Retain its correct height and lateral
            // placement, but align it longitudinally with that seat.
            if (ResolveVehicleCameraKind(vehicle) == VehicleCameraKind.Truck)
            {
                anchorVehicleLocal.z = SuvDriverVehicleLocalZ;
                position = root.TransformPoint(anchorVehicleLocal);
                rotation = root.rotation;
            }
            else
            {
                position = anchor.position;
                rotation = anchor.rotation;
            }
            position += root.rotation * GetVehicleViewOffset(vehicle);
            return true;
        }

        Transform driverSeat = FindVehicleDescendant(root, "Driver");
        if (driverSeat == null)
        {
            position = anchor.position;
            rotation = anchor.rotation;
            return true;
        }

        Vector3 driverVehicleLocal =
            root.InverseTransformPoint(driverSeat.position);
        position = root.TransformPoint(
            driverVehicleLocal + VehicleDriverSeatEyeOffset);
        rotation = root.rotation;
        position += root.rotation * GetVehicleViewOffset(vehicle);
        return true;
    }

    private static bool TryGetStableThirdPersonVehiclePose(
        PG.CarController vehicle,
        out Vector3 position,
        out Quaternion rotation)
    {
        position = default;
        rotation = default;
        PG.CameraController cameraController = vehicle?.CameraController;
        if (cameraController == null)
        {
            return false;
        }

        Transform root = vehicle.transform;
        // The stock camera hierarchy is parented to PlayerController and trails
        // a moving vehicle by several rendered frames. CameraController's target
        // point and preset-local position remain exact in vehicle-local space,
        // so reconstruct the third-person pose from those stable values.
        Vector3 localOffset =
            cameraController.LocalCameraPos + GetVehicleViewOffset(vehicle);
        position = cameraController.TargetPoint + root.rotation * localOffset;
        rotation = root.rotation;
        return true;
    }

    private static bool UsesThirdPersonVehicleCamera(PG.CarController vehicle)
    {
        if (vehicle == null)
        {
            return false;
        }
        VehicleCameraKind kind = ResolveVehicleCameraKind(vehicle);
        if (kind == VehicleCameraKind.Sedan)
        {
            return VrSettingsMenu.ConfiguredSedanCameraMode ==
                VrSettingsMenu.VrVehicleCameraMode.ThirdPerson;
        }
        if (kind == VehicleCameraKind.Truck)
        {
            return VrSettingsMenu.ConfiguredTruckCameraMode ==
                VrSettingsMenu.VrVehicleCameraMode.ThirdPerson;
        }
        return false;
    }

    private static Vector3 GetVehicleViewOffset(
        PG.CarController vehicle)
    {
        if (vehicle == null)
        {
            return Vector3.zero;
        }
        switch (ResolveVehicleCameraKind(vehicle))
        {
            case VehicleCameraKind.Sedan:
                return VrSettingsMenu.ConfiguredSedanCameraOffsetMeters;
            case VehicleCameraKind.Truck:
                return VrSettingsMenu.ConfiguredTruckCameraOffsetMeters;
            case VehicleCameraKind.Scooter:
                return VrSettingsMenu.ConfiguredScooterCameraOffsetMeters;
            default:
                return Vector3.zero;
        }
    }

    private static VehicleCameraKind ResolveVehicleCameraKind(
        PG.CarController vehicle)
    {
        IntPtr pointer = vehicle?.Pointer ?? IntPtr.Zero;
        if (_vehicleCameraKindPointer == pointer)
        {
            return _vehicleCameraKind;
        }

        _vehicleCameraKindPointer = pointer;
        _vehicleCameraKind = VehicleCameraKind.None;
        if (vehicle == null)
        {
            return _vehicleCameraKind;
        }

        string name = vehicle.name;
        if (name.StartsWith("SM_Sedan"))
        {
            _vehicleCameraKind = VehicleCameraKind.Sedan;
        }
        else if (name.StartsWith("SM_Suv"))
        {
            _vehicleCameraKind = VehicleCameraKind.Truck;
        }
        else if (name.StartsWith("SM_Scooter"))
        {
            _vehicleCameraKind = VehicleCameraKind.Scooter;
        }
        return _vehicleCameraKind;
    }

    private static Quaternion GetYawOnlyRotation(Quaternion rotation)
    {
        Vector3 forward = rotation * Vector3.forward;
        forward.y = 0f;
        return forward.sqrMagnitude > 0.0001f
            ? Quaternion.LookRotation(forward.normalized, Vector3.up)
            : Quaternion.Euler(0f, rotation.eulerAngles.y, 0f);
    }

    private static Transform FindVehicleDescendant(
        Transform root,
        string name)
    {
        if (root == null)
        {
            return null;
        }

        Transform[] descendants = root.GetComponentsInChildren<Transform>(true);
        foreach (Transform descendant in descendants)
        {
            if (descendant != null && descendant.name == name)
            {
                return descendant;
            }
        }
        return null;
    }

    internal static bool ShouldSuppressCameraRotation(FirstPersonController controller)
    {
        return _localController != null &&
               controller != null &&
               controller.Pointer == _localController.Pointer;
    }

    internal static void MarkCameraRotationSuppressed()
    {
        if (_suppressionObserved)
        {
            return;
        }

        _suppressionObserved = true;
        Plugin.Logger.LogInfo("[GameplayVR] CameraRotation prefix intercepted local controller.");
    }

    internal static void SetOpenXrLocomotion(
        Vector2 move,
        Quaternion headWorldRotation,
        bool available)
    {
        const float deadzone = 0.20f;
        float magnitude = Mathf.Clamp01(move.magnitude);
        if (!available || magnitude <= deadzone)
        {
            _openXrMove = Vector2.zero;
            _openXrLocomotionAvailable = false;
            return;
        }

        float scaledMagnitude = (magnitude - deadzone) / (1f - deadzone);
        _openXrMove = move.normalized * scaledMagnitude;
        _openXrHeadRotation = headWorldRotation;
        _openXrLocomotionAvailable = true;
    }

    internal static void SetOpenXrSprint(bool pressed, bool available)
    {
        _openXrSprint = available && pressed;
    }

    internal static void SetOpenXrJumpButton(bool pressed, bool available)
    {
        CheckoutInteraction checkout =
            _localInteraction == null || _localInteraction.PlayerInstance == null
                ? null
                : _localInteraction.PlayerInstance.CheckoutInteraction;
        bool checkoutApprovalAvailable = checkout != null && checkout.Enable &&
            checkout.Checkout != null &&
            (checkout.State == Checkout.State.PAYMENT_CASH ||
             checkout.State == Checkout.State.PAYMENT_CREDIT_CARD ||
             checkout.State == Checkout.State.CASHIER);
        if (!available && !checkoutApprovalAvailable)
        {
            _openXrJumpPressed = false;
            return;
        }

        bool risingEdge = pressed && !_openXrJumpPressed;
        _openXrJumpPressed = pressed;
        if (!risingEdge)
        {
            return;
        }

        try
        {
            Plugin.Logger.LogInfo(
                $"[CheckoutVR] right-primary rising edge; " +
                $"checkoutState={(checkout == null ? "<none>" : checkout.State.ToString())}; " +
                $"checkoutEnabled={(checkout != null && checkout.Enable)}; " +
                $"movementController={(_localController != null)}.");
            if (TryInvokeControllerCheckoutApproval())
            {
                return;
            }

            if (_localController == null)
            {
                return;
            }

            if (!available)
            {
                return;
            }

            if (!_localController.MovementInteraction)
            {
                return;
            }

            InputActions input = _localController.m_InputActions;
            if (input == null || input.onJump == null)
            {
                return;
            }

            input.onJump.Invoke();
            if (!_openXrJumpLogged)
            {
                _openXrJumpLogged = true;
                Plugin.Logger.LogInfo(
                    "[JumpVR] first right-primary-button press routed through " +
                    "InputActions.onJump.");
            }
        }
        catch (Exception exception)
        {
            if (!_openXrJumpFailureLogged)
            {
                _openXrJumpFailureLogged = true;
                Plugin.Logger.LogError(
                    $"[JumpVR] Controller jump invocation failed: {exception}");
            }
        }
    }

    internal static void SetOpenXrDropButton(bool pressed, bool available)
    {
        if (TrySetOpenXrTabletPurchase(pressed, available))
        {
            if (_openXrDropPressed && _localInteraction != null)
            {
                _localInteraction.onDrop?.Invoke(false);
            }
            _openXrDropPressed = false;
            return;
        }

        bool effectivePressed = available && pressed;
        if (effectivePressed == _openXrDropPressed)
        {
            return;
        }

        _openXrDropPressed = effectivePressed;
        if (_localInteraction == null)
        {
            return;
        }

        try
        {
            Il2CppSystem.Action<bool> onDrop = _localInteraction.onDrop;
            if (onDrop == null)
            {
                return;
            }

            onDrop.Invoke(effectivePressed);
            if (effectivePressed && !_openXrDropLogged)
            {
                _openXrDropLogged = true;
                Plugin.Logger.LogInfo(
                    "[DropVR] first left-primary-button transition routed " +
                    "through PlayerInteraction.onDrop.");
            }
        }
        catch (Exception exception)
        {
            if (!_openXrDropFailureLogged)
            {
                _openXrDropFailureLogged = true;
                Plugin.Logger.LogError(
                    $"[DropVR] Controller drop invocation failed: {exception}");
            }
        }
    }

    internal static void SetOpenXrThrowGrip(float squeeze, bool available)
    {
        bool effectivePressed = available &&
            (_openXrThrowPressed ? squeeze > 0.25f : squeeze >= 0.75f);
        if (IsPlacementActive(available))
        {
            // In placement mode the grips are dedicated to item rotation. Keep
            // the edge state synchronized, but do not invoke the game's throw
            // callback for the same physical button.
            _openXrThrowPressed = effectivePressed;
            return;
        }
        if (effectivePressed == _openXrThrowPressed)
        {
            return;
        }

        _openXrThrowPressed = effectivePressed;
        if (_localInteraction == null)
        {
            return;
        }

        try
        {
            Il2CppSystem.Action<bool> onThrow = _localInteraction.onThrow;
            if (onThrow == null)
            {
                return;
            }

            onThrow.Invoke(effectivePressed);
            if (effectivePressed && !_openXrThrowLogged)
            {
                _openXrThrowLogged = true;
                Plugin.Logger.LogInfo(
                    "[ThrowVR] first right-grip transition routed through " +
                    "PlayerInteraction.onThrow.");
            }
        }
        catch (Exception exception)
        {
            if (!_openXrThrowFailureLogged)
            {
                _openXrThrowFailureLogged = true;
                Plugin.Logger.LogError(
                    $"[ThrowVR] Controller throw invocation failed: {exception}");
            }
        }
    }

    internal static void SetOpenXrTakeGrip(float squeeze, bool available)
    {
        if (TrySetOpenXrScannerMultiple(squeeze, available))
        {
            if (_openXrTakePressed)
            {
                _openXrTakePressed = false;
                try
                {
                    _localInteraction?.onTake?.Invoke(false);
                }
                catch (Exception exception)
                {
                    if (!_openXrTakeFailureLogged)
                    {
                        _openXrTakeFailureLogged = true;
                        Plugin.Logger.LogError(
                            $"[TakeVR] Controller take release failed while " +
                            $"scanner took grip ownership: {exception}");
                    }
                }
            }
            return;
        }

        bool effectivePressed = available &&
            (_openXrTakePressed ? squeeze > 0.25f : squeeze >= 0.75f);
        if (IsPlacementActive(available))
        {
            _openXrTakePressed = effectivePressed;
            return;
        }
        if (effectivePressed == _openXrTakePressed)
        {
            return;
        }

        _openXrTakePressed = effectivePressed;
        if (_localInteraction == null)
        {
            return;
        }

        try
        {
            Il2CppSystem.Action<bool> onTake = _localInteraction.onTake;
            if (onTake == null)
            {
                return;
            }

            onTake.Invoke(effectivePressed);
            if (effectivePressed && !_openXrTakeLogged)
            {
                _openXrTakeLogged = true;
                Plugin.Logger.LogInfo(
                    "[TakeVR] first left-grip transition routed through " +
                    "PlayerInteraction.onTake.");
            }
        }
        catch (Exception exception)
        {
            if (!_openXrTakeFailureLogged)
            {
                _openXrTakeFailureLogged = true;
                Plugin.Logger.LogError(
                    $"[TakeVR] Controller take invocation failed: {exception}");
            }
        }
    }

    internal static void SetOpenXrRotateMode(
        float leftGrip,
        float rightGrip,
        bool available)
    {
        bool placementActive = IsPlacementActive(available);

        if (!placementActive)
        {
            _openXrRotateMode = false;
            _openXrRotateStickArmed = true;
            _openXrNextRotateAt = 0f;
            return;
        }

        bool leftActive = leftGrip >= 0.75f;
        bool rightActive = rightGrip >= 0.75f;
        bool effectivePressed = leftActive || rightActive;
        _openXrRotateMode = effectivePressed;
        _openXrRotatePressed = effectivePressed;
        if (!effectivePressed)
        {
            _openXrRotateStickArmed = true;
            _openXrNextRotateAt = 0f;
            return;
        }

        if (_localInteraction == null ||
            (!_openXrRotateStickArmed && Time.unscaledTime < _openXrNextRotateAt))
        {
            return;
        }

        try
        {
            Il2CppSystem.Action<bool> onRotate = _localInteraction.onRotate;
            if (onRotate == null)
            {
                return;
            }

            bool initialStep = _openXrRotateStickArmed;
            // Right grip rotates clockwise; left grip rotates counter-clockwise.
            // If both are held, the right grip wins and produces a stable result.
            onRotate.Invoke(rightActive);
            _openXrRotateStickArmed = false;
            _openXrNextRotateAt = Time.unscaledTime +
                (initialStep ? 0.35f : 0.12f);
            if (!_openXrRotateLogged)
            {
                _openXrRotateLogged = true;
                Plugin.Logger.LogInfo(
                    "[RotateVR] first grip rotation step routed through " +
                    "PlayerInteraction.onRotate; right=clockwise; left=counter-clockwise.");
            }
        }
        catch (Exception exception)
        {
            if (!_openXrRotateFailureLogged)
            {
                _openXrRotateFailureLogged = true;
                Plugin.Logger.LogError(
                    $"[RotateVR] Controller rotate invocation failed: {exception}");
            }
        }
    }

    private static bool IsPlacementActive(bool available)
    {
        if (!available || _localInteraction == null)
        {
            return false;
        }

        PlayerInstance player = _localInteraction.PlayerInstance;
        PlayerObjectHolder holder =
            player == null ? null : player.PlayerObjectHolder;
        BoxInteraction boxInteraction =
            player == null ? null : player.BoxInteraction;
        FurniturePlacer furniturePlacer =
            player == null ? null : player.FurniturePlacer;
        return (holder != null && holder.PlacingMode) ||
            (boxInteraction != null && boxInteraction.m_PlacingMode) ||
             (furniturePlacer != null && furniturePlacer.PlacingMode);
    }

    private static bool TryResolveLocalTablet(
        out ScannerInteraction interaction,
        out ScannerDevice scanner,
        out TabletDevice tablet,
        out bool active)
    {
        interaction = null;
        scanner = null;
        tablet = null;
        active = false;

        PlayerInstance player =
            _localInteraction == null ? null : _localInteraction.PlayerInstance;
        interaction = player == null ? null : player.ScannerInteraction;
        if (interaction == null || interaction.m_PlayerInstance == null ||
            interaction.m_PlayerInstance.Pointer != player.Pointer)
        {
            return false;
        }

        tablet = interaction.m_TabletDevice;
        scanner = interaction.m_ScannerDevice ?? tablet?.ScannerDevice;
        active = interaction.Enable && tablet != null && tablet.m_IsOpen &&
            scanner != null;
        return tablet != null && scanner != null;
    }

    private static bool TrySetOpenXrTabletAdd(bool pressed, bool available)
    {
        bool resolved = TryResolveLocalTablet(
            out _, out ScannerDevice scanner, out _, out bool active);
        bool ownsInput = active || _openXrTabletAddPressed;
        if (!ownsInput)
        {
            return false;
        }

        bool effectivePressed = resolved && active && available && pressed;
        if (effectivePressed == _openXrTabletAddPressed)
        {
            return true;
        }
        _openXrTabletAddPressed = effectivePressed;

        try
        {
            scanner?.AddCart(effectivePressed);
            if (effectivePressed && !_openXrTabletAddLogged)
            {
                _openXrTabletAddLogged = true;
                Plugin.Logger.LogInfo(
                    "[TabletVR] right trigger routed through ScannerDevice.AddCart.");
            }
        }
        catch (Exception exception)
        {
            LogTabletFailure("add item", exception);
        }
        return true;
    }

    private static bool TrySetOpenXrScannerMultiple(
        float squeeze,
        bool available)
    {
        bool resolved = TryResolveLocalTablet(
            out _, out ScannerDevice scanner, out _, out bool tabletActive);
        bool scannerActive = resolved && tabletActive &&
            scanner != null && scanner.isOpened;
        bool physicalPressed = _openXrScannerMultiplePressed
            ? squeeze > 0.25f
            : squeeze >= 0.75f;
        if (scannerActive)
        {
            _openXrScannerMultipleOwnsGrip = true;
        }

        bool ownsInput = _openXrScannerMultipleOwnsGrip;
        if (!ownsInput)
        {
            return false;
        }

        bool effectivePressed = scannerActive && available && physicalPressed;
        if (effectivePressed != _openXrScannerMultiplePressed)
        {
            _openXrScannerMultiplePressed = effectivePressed;
            try
            {
                scanner?.OnGamepadMultiple(effectivePressed);
                if (effectivePressed && !_openXrScannerMultipleLogged)
                {
                    _openXrScannerMultipleLogged = true;
                    Plugin.Logger.LogInfo(
                        "[TabletVR] left grip routed through the scanner's " +
                        "native x5 multiple-item state.");
                }
            }
            catch (Exception exception)
            {
                if (!_openXrScannerMultipleFailureLogged)
                {
                    _openXrScannerMultipleFailureLogged = true;
                    Plugin.Logger.LogError(
                        $"[TabletVR] Scanner x5 grip invocation failed: {exception}");
                }
            }
        }

        if (!scannerActive && !physicalPressed)
        {
            _openXrScannerMultipleOwnsGrip = false;
        }
        return true;
    }

    internal static void ApplyOpenXrScannerMultiple(ItemQuantity quantity)
    {
        if (!_openXrScannerMultiplePressed || quantity == null ||
            !quantity.HasProduct || quantity.Products == null)
        {
            return;
        }

        int itemId = quantity.FirstItemID;
        int baseCount = quantity.FirstItemCount;
        int multiple = Mathf.Max(1, ScannerDevice.m_MultipleSize);
        if (itemId < 0 || baseCount <= 0 || multiple <= 1)
        {
            return;
        }

        int finalCount = Mathf.Max(baseCount, multiple);
        quantity.Products[itemId] = finalCount;
        if (!_openXrScannerMultipleQuantityLogged)
        {
            _openXrScannerMultipleQuantityLogged = true;
            Plugin.Logger.LogInfo(
                $"[TabletVR] scanner cart payload multiplied; " +
                $"itemId={itemId}; baseCount={baseCount}; " +
                $"multiple={multiple}; finalCount={finalCount}.");
        }
    }

    private static bool TrySetOpenXrTabletRemove(float trigger, bool available)
    {
        bool resolved = TryResolveLocalTablet(
            out _, out ScannerDevice scanner, out _, out bool active);
        bool ownsInput = active || _openXrTabletRemovePressed;
        if (!ownsInput)
        {
            return false;
        }

        bool effectivePressed = resolved && active && available &&
            (_openXrTabletRemovePressed ? trigger > 0.25f : trigger >= 0.75f);
        if (effectivePressed == _openXrTabletRemovePressed)
        {
            return true;
        }
        _openXrTabletRemovePressed = effectivePressed;

        try
        {
            if (effectivePressed && _openXrScannerMultiplePressed)
            {
                int removeCount = Mathf.Max(1, ScannerDevice.m_MultipleSize);
                for (int index = 0; index < removeCount; ++index)
                {
                    scanner?.RemoveCart(true);
                }
                if (!_openXrScannerMultipleRemoveLogged)
                {
                    _openXrScannerMultipleRemoveLogged = true;
                    Plugin.Logger.LogInfo(
                        $"[TabletVR] left trigger repeated the scanner's " +
                        $"native single-item removal {removeCount} times.");
                }
            }
            else
            {
                scanner?.RemoveCart(effectivePressed);
            }
            if (effectivePressed && !_openXrTabletRemoveLogged)
            {
                _openXrTabletRemoveLogged = true;
                Plugin.Logger.LogInfo(
                    "[TabletVR] left trigger routed through ScannerDevice.RemoveCart.");
            }
        }
        catch (Exception exception)
        {
            LogTabletFailure("remove item", exception);
        }
        return true;
    }

    private static bool TrySetOpenXrTabletPurchase(bool pressed, bool available)
    {
        bool resolved = TryResolveLocalTablet(
            out _, out _, out TabletDevice tablet, out bool active);
        bool ownsInput = active || _openXrTabletPurchasePressed;
        if (!ownsInput)
        {
            return false;
        }

        bool effectivePressed = resolved && active && available && pressed;
        bool risingEdge = effectivePressed && !_openXrTabletPurchasePressed;
        _openXrTabletPurchasePressed = effectivePressed;
        if (!risingEdge)
        {
            return true;
        }

        try
        {
            tablet.OnTabletPurchase();
            if (!_openXrTabletPurchaseLogged)
            {
                _openXrTabletPurchaseLogged = true;
                Plugin.Logger.LogInfo(
                    "[TabletVR] left X invoked TabletDevice.OnTabletPurchase.");
            }
        }
        catch (Exception exception)
        {
            LogTabletFailure("purchase order", exception);
        }
        return true;
    }

    private static void LogTabletFailure(string action, Exception exception)
    {
        if (_openXrTabletFailureLogged)
        {
            return;
        }
        _openXrTabletFailureLogged = true;
        Plugin.Logger.LogError(
            $"[TabletVR] Failed to {action}: {exception}");
    }

    internal static void SetOpenXrOpenCloseTrigger(float trigger, bool available)
    {
        if (TrySetOpenXrTabletRemove(trigger, available))
        {
            if (_openXrOpenCloseUseHeld && _localInteraction != null)
            {
                _localInteraction.onUse?.Invoke(false);
            }
            _openXrOpenClosePressed = false;
            _openXrOpenCloseUseHeld = false;
            return;
        }

        bool effectivePressed = available &&
            (_openXrOpenClosePressed ? trigger > 0.25f : trigger >= 0.75f);
        bool risingEdge = effectivePressed && !_openXrOpenClosePressed;
        bool fallingEdge = !effectivePressed && _openXrOpenClosePressed;
        _openXrOpenClosePressed = effectivePressed;
        if (_localInteraction == null)
        {
            _openXrOpenCloseUseHeld = false;
            return;
        }

        try
        {
            if (fallingEdge && _openXrOpenCloseUseHeld)
            {
                _localInteraction.onUse?.Invoke(false);
                _openXrOpenCloseUseHeld = false;
            }

            if (!risingEdge)
            {
                return;
            }

            PlayerInstance player = _localInteraction.PlayerInstance;
            BoxInteraction boxInteraction =
                player == null ? null : player.BoxInteraction;
            if (boxInteraction == null || boxInteraction.m_Box == null)
            {
                return;
            }

            bool isOpen = boxInteraction.m_IsBoxOpen ||
                boxInteraction.m_Box.IsOpen;
            if (isOpen)
            {
                _localInteraction.onClose?.Invoke();
            }
            else
            {
                Il2CppSystem.Action<bool> onUse = _localInteraction.onUse;
                if (onUse == null)
                {
                    return;
                }
                onUse.Invoke(true);
                _openXrOpenCloseUseHeld = true;
            }

            if (!_openXrOpenCloseLogged)
            {
                _openXrOpenCloseLogged = true;
                Plugin.Logger.LogInfo(
                    "[OpenCloseVR] first left-trigger box toggle routed " +
                    $"through {(isOpen ? "PlayerInteraction.onClose" : "PlayerInteraction.onUse")}.");
            }
        }
        catch (Exception exception)
        {
            if (!_openXrOpenCloseFailureLogged)
            {
                _openXrOpenCloseFailureLogged = true;
                Plugin.Logger.LogError(
                    $"[OpenCloseVR] Controller open/close invocation failed: " +
                    exception);
            }
        }
    }

    internal static void SetOpenXrPauseButton(bool pressed, bool available)
    {
        if (!available)
        {
            // Preserve the physical edge while another context owns B. If the
            // bag disappears before release, this held press must not pause.
            _openXrPausePressed = pressed;
            return;
        }

        bool risingEdge = pressed && !_openXrPausePressed;
        _openXrPausePressed = pressed;
        if (!risingEdge)
        {
            return;
        }

        try
        {
            if (TryInvokeOpenXrBack())
            {
                return;
            }

            if (!EscapeMenuManager.HasInstance)
            {
                return;
            }

            EscapeMenuManager manager = EscapeMenuManager.Instance;
            if (manager == null)
            {
                return;
            }

            if (manager.IsPauseMenuOpened)
            {
                manager.Continue();
            }
            else
            {
                _pauseMethod ??= AccessTools.Method(
                    typeof(EscapeMenuManager), "Pause");
                if (_pauseMethod == null)
                {
                    throw new MissingMethodException(
                        typeof(EscapeMenuManager).FullName, "Pause");
                }
                _pauseMethod.Invoke(manager, null);
            }

            if (!_openXrPauseLogged)
            {
                _openXrPauseLogged = true;
                Plugin.Logger.LogInfo(
                    "[PauseVR] first right-secondary-button toggle routed " +
                    "through EscapeMenuManager.Pause/Continue.");
            }
        }
        catch (Exception exception)
        {
            if (!_openXrPauseFailureLogged)
            {
                _openXrPauseFailureLogged = true;
                Plugin.Logger.LogError(
                    $"[PauseVR] Controller pause invocation failed: {exception}");
            }
        }
    }

    internal static bool SetOpenXrCheckoutOpenCloseButton(
        bool pressed,
        bool available)
    {
        PlayerInstance player =
            _localInteraction == null ? null : _localInteraction.PlayerInstance;
        CheckoutInteraction checkout =
            player == null ? null : player.CheckoutInteraction;
        Interaction current = player == null ? null : player.CurrentInteraction;
        bool activeCheckoutContext = checkout != null && checkout.Enable &&
            current != null && current.Pointer == checkout.Pointer;
        Checkout aimedCheckout = null;
        if (available && checkout != null &&
            D3D11OpenXRBridgeProbe.TryGetDominantAimRay(out Ray checkoutRay))
        {
            RaycastHit[] hits = Physics.RaycastAll(
                checkoutRay,
                4f,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Collide);
            float nearestDistance = float.MaxValue;
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider == null || hit.distance >= nearestDistance)
                {
                    continue;
                }

                Checkout candidate = hit.collider.GetComponentInParent<Checkout>();
                if (candidate != null)
                {
                    aimedCheckout = candidate;
                    nearestDistance = hit.distance;
                }
            }
        }
        bool checkoutContext = available && checkout != null &&
            (activeCheckoutContext || aimedCheckout != null);

        if (!pressed)
        {
            bool invokeTap = _openXrCheckoutOpenClosePressed &&
                _openXrCheckoutOpenCloseOwnsButton &&
                available &&
                Time.unscaledTime - _openXrCheckoutOpenClosePressedAt <
                    EquipmentHoldThresholdSeconds;
            CheckoutInteraction tapInteraction =
                _openXrCheckoutOpenCloseInteraction;
            Checkout tapTarget = _openXrCheckoutOpenCloseTarget;
            _openXrCheckoutOpenClosePressed = false;
            _openXrCheckoutOpenCloseOwnsButton = false;
            _openXrCheckoutOpenClosePressedAt = 0f;
            _openXrCheckoutOpenCloseInteraction = null;
            _openXrCheckoutOpenCloseTarget = null;

            if (invokeTap && tapInteraction != null)
            {
                try
                {
                    if (tapTarget != null &&
                        (tapInteraction.Checkout == null ||
                         tapInteraction.Checkout.Pointer != tapTarget.Pointer))
                    {
                        tapInteraction.SetCheckout(tapTarget);
                    }
                    tapInteraction.OnOpenClose();
                }
                catch (Exception exception)
                {
                    if (!_openXrCheckoutOpenCloseFailureLogged)
                    {
                        _openXrCheckoutOpenCloseFailureLogged = true;
                        Plugin.Logger.LogError(
                            $"[CheckoutVR] Checkout open/close failed: {exception}");
                    }
                }
            }
            return checkoutContext;
        }

        bool risingEdge = !_openXrCheckoutOpenClosePressed;
        _openXrCheckoutOpenClosePressed = true;
        if (!risingEdge)
        {
            return checkoutContext || _openXrCheckoutOpenCloseOwnsButton;
        }

        if (!checkoutContext)
        {
            return false;
        }

        _openXrCheckoutOpenCloseOwnsButton = true;
        _openXrCheckoutOpenClosePressedAt = Time.unscaledTime;
        _openXrCheckoutOpenCloseInteraction = checkout;
        _openXrCheckoutOpenCloseTarget = aimedCheckout;

        return true;
    }

    internal static void SetOpenXrFinishDayButton(bool pressed, bool available)
    {
        if (!available)
        {
            _openXrFinishDayPressed = false;
            return;
        }

        bool risingEdge = pressed && !_openXrFinishDayPressed;
        _openXrFinishDayPressed = pressed;
        if (!risingEdge || _localInteraction == null ||
            _localInteraction.onFinishDay == null)
        {
            return;
        }

        try
        {
            _localInteraction.onFinishDay.Invoke();
            if (!_openXrFinishDayLogged)
            {
                _openXrFinishDayLogged = true;
                Plugin.Logger.LogInfo(
                    "[FinishDayVR] left controller menu/back button invoked " +
                    "PlayerInteraction.onFinishDay.");
            }
        }
        catch (Exception exception)
        {
            if (!_openXrFinishDayFailureLogged)
            {
                _openXrFinishDayFailureLogged = true;
                Plugin.Logger.LogError(
                    $"[FinishDayVR] End-day action failed: {exception}");
            }
        }
    }

    internal static void SetOpenXrRightStickButton(
        bool rightStickPressed,
        bool leftStickPressed,
        bool available)
    {
        bool risingEdge =
            rightStickPressed && !_openXrWholesaleRightStickPressed;
        bool fallingEdge =
            !rightStickPressed && _openXrWholesaleRightStickPressed;
        _openXrWholesaleRightStickPressed = rightStickPressed;

        if (risingEdge)
        {
            _openXrRightStickPressedAt = Time.unscaledTime;
            _openXrWholesaleSoloCandidate = available && !leftStickPressed;
            _openXrMapHoldConsumed = false;
        }

        if (leftStickPressed || !available)
        {
            // The L3+R3 menu chord and gameplay menus take priority even when
            // the map was opened earlier in this same physical press.
            _openXrWholesaleSoloCandidate = false;
            if (_openXrMapHeldOpen)
            {
                CloseOpenXrHeldMap();
            }
        }

        if (rightStickPressed && available && !leftStickPressed &&
            _openXrWholesaleSoloCandidate && !_openXrMapHoldConsumed &&
            Time.unscaledTime - _openXrRightStickPressedAt >= 0.70f)
        {
            _openXrMapHoldConsumed = true;
            try
            {
                if (_openXrHeldMap == null)
                {
                    _openXrHeldMap = FindObjectOfType<MiniMap>(true);
                }
                if (_openXrHeldMap != null &&
                    _openXrHeldMap.GlobalMapUI != null &&
                    !_openXrHeldMap.GlobalMapUI.activeSelf)
                {
                    _openXrHeldMap.OnMapButtonPressed();
                    _openXrMapHeldOpen =
                        _openXrHeldMap.GlobalMapUI.activeSelf;
                }
                Plugin.Logger.LogInfo(
                    $"[MapVR] R3 hold; mapFound={_openXrHeldMap != null}; " +
                    $"allowed={MiniMap.AllowMapButton}; " +
                    $"opened={_openXrMapHeldOpen}; " +
                    $"visible={_openXrHeldMap?.GlobalMapUI?.activeInHierarchy}.");
            }
            catch (Exception exception)
            {
                Plugin.Logger.LogError($"[MapVR] R3 map hold failed: {exception}");
            }
        }

        if (!fallingEdge)
        {
            return;
        }

        if (_openXrMapHeldOpen)
        {
            CloseOpenXrHeldMap();
        }
        bool invokeWholesale = available &&
            _openXrWholesaleSoloCandidate && !_openXrMapHoldConsumed;
        _openXrWholesaleSoloCandidate = false;
        _openXrMapHoldConsumed = false;
        if (!invokeWholesale || _localInteraction == null ||
            _localInteraction.onWholesaleOffer == null)
        {
            return;
        }

        try
        {
            // Mirror PlayerInteraction.OnWholesaleOffer (keyboard P / gamepad
            // right shoulder) through the action already wired by the game.
            _localInteraction.onWholesaleOffer.Invoke();
        }
        catch (Exception exception)
        {
            if (!_openXrWholesaleFailureLogged)
            {
                _openXrWholesaleFailureLogged = true;
                Plugin.Logger.LogError(
                    $"[WholesaleVR] Wholesale-offer action failed: {exception}");
            }
        }
    }

    internal static bool SetOpenXrVehicleControls(
        float rightTrigger,
        float leftTrigger,
        Vector2 leftStick,
        bool leftSecondaryPressed,
        bool rightPrimaryPressed,
        bool leftPrimaryPressed,
        bool leftGripPressed,
        bool rightGripPressed,
        bool rightStickPressed,
        bool available,
        out bool ownsLeftSecondary)
    {
        // The bridge persists across scene loads and can run before this
        // component's Update has cleared gameplay references. Do not call a
        // property on the destroyed PlayerInteraction wrapper after returning
        // to the main menu. Clear synchronously so the input routes that follow
        // this one in LateUpdate also see an unbound gameplay state.
        if (SceneManager.GetActiveScene().buildIndex != GameplaySceneBuildIndex)
        {
            ClearBinding();
            ownsLeftSecondary = false;
            return false;
        }

        bool yRising = leftSecondaryPressed && !_openXrVehicleYPressed;
        bool aRising = rightPrimaryPressed && !_openXrVehicleAPressed;
        bool rightStickRising =
            rightStickPressed && !_openXrVehicleRightStickPressed;
        _openXrVehicleYPressed = leftSecondaryPressed;
        _openXrVehicleAPressed = rightPrimaryPressed;
        _openXrVehicleXPressed = leftPrimaryPressed;
        _openXrVehicleLeftGripPressed = leftGripPressed;
        _openXrVehicleRightGripPressed = rightGripPressed;
        _openXrVehicleRightStickPressed = rightStickPressed;

        PlayerInstance player = _localInteraction?.PlayerInstance;
        VehicleInteraction vehicle = player?.VehicleInteraction;
        PG.CarController activeController = null;
        try
        {
            activeController = GetActiveVehicleController();
        }
        catch (Exception exception)
        {
            LogOpenXrVehicleFailure("read active vehicle", exception);
        }
        bool active = activeController != null;

        bool skateboardActive = _localInteraction != null &&
            _localInteraction.InSkateboard;
        bool aimingAtSkateboard = !active && !skateboardActive && available &&
            _skateboardInteraction != null &&
            _skateboardInteraction.m_CurrentSkate != null;

        _openXrSkateboardControlsAvailable = skateboardActive && available;
        if (aimingAtSkateboard)
        {
            _openXrSkateboardController =
                _skateboardInteraction.m_CurrentSkate;
        }
        else if (skateboardActive && _openXrSkateboardController == null &&
                 _skateboardInteraction != null)
        {
            _openXrSkateboardController =
                _skateboardInteraction.m_CurrentSkate;
        }
        UpdateOpenXrSkateboardGestures(
            leftStick, rightTrigger, leftTrigger);

        if (_openXrSkateboardControlsAvailable && aRising)
        {
            try
            {
                _openXrSkateboardController?.m_InputActions?.onJump?.Invoke();
            }
            catch (Exception exception)
            {
                LogOpenXrSkateboardFailure("invoke jump", exception);
            }
        }

        // VehicleManager is the authoritative seated-state owner. Keep the
        // per-player interaction synchronized when its enter subscription did
        // not populate CarControler, as observed on the purchased bike.
        if (active && vehicle != null)
        {
            try
            {
                if (vehicle.CarControler == null)
                {
                    vehicle.OnEnterVehicle(activeController);
                }
            }
            catch (Exception exception)
            {
                LogOpenXrVehicleFailure(
                    "synchronize player vehicle reference", exception);
            }
        }

        bool aimingAtVehicle = false;
        if (!active && available && _localInteraction != null)
        {
            try
            {
                aimingAtVehicle =
                    _localInteraction.CurrentInteractable?.TryCast<VehicleInteract>() != null;
            }
            catch (Exception exception)
            {
                LogOpenXrVehicleFailure("identify entry target", exception);
            }
        }
        ownsLeftSecondary = active || aimingAtVehicle || skateboardActive ||
            aimingAtSkateboard;

        if (!active || !available)
        {
            ReleaseOpenXrVehicleOutputs(vehicle);
            if ((skateboardActive || aimingAtSkateboard) && yRising &&
                _localInteraction?.onSell != null)
            {
                try
                {
                    // SkateboardInteraction and SkateboardController both
                    // subscribe to the game's Sell action. Together they
                    // perform the native mount/dismount transition.
                    _localInteraction.onSell.Invoke(false);
                    if (skateboardActive)
                    {
                        _openXrSkateboardController = null;
                        _openXrSkateboardControlsAvailable = false;
                        _openXrSkateboardMove = Vector2.zero;
                        ResetOpenXrSkateboardGestures();
                    }
                }
                catch (Exception exception)
                {
                    LogOpenXrVehicleFailure("mount or dismount skateboard", exception);
                }
            }
            else if (aimingAtVehicle && yRising)
            {
                try
                {
                    // Vehicles deliberately have no instant interaction. Route
                    // Y through PlayerInteraction's native custom-interaction
                    // branch, which calls VehicleInteract.CustomInteract and
                    // retains its multiplayer and availability validation.
                    _localInteraction.Interact(false, true);
                }
                catch (Exception exception)
                {
                    LogOpenXrVehicleFailure("enter vehicle", exception);
                }
            }
            return available && (active || skateboardActive);
        }

        if (_openXrVehicleInteractionPointer != vehicle.Pointer)
        {
            _openXrVehicleInteractionPointer = vehicle.Pointer;
            _openXrVehicleGas = float.NaN;
            _openXrVehicleBrake = float.NaN;
            _openXrVehicleSteering = float.NaN;
            _openXrVehicleHandBrakeApplied = false;
            _openXrVehicleRefuelApplied = false;
        }

        try
        {
            if (yRising)
            {
                ReleaseOpenXrVehicleOutputs(vehicle);
                vehicle.onExitVehicle?.Invoke();
                return true;
            }

            float gas = Mathf.Clamp01(rightTrigger);
            float brake = Mathf.Clamp01(leftTrigger);
            float stickSteering = Mathf.Clamp(leftStick.x, -1f, 1f);
            float steering = ResolveOpenXrVehicleSteering(
                activeController, stickSteering);
            if (float.IsNaN(_openXrVehicleGas) ||
                !Mathf.Approximately(gas, _openXrVehicleGas))
            {
                vehicle.onGas?.Invoke(gas);
                _openXrVehicleGas = gas;
            }
            if (float.IsNaN(_openXrVehicleBrake) ||
                !Mathf.Approximately(brake, _openXrVehicleBrake))
            {
                vehicle.onBrake?.Invoke(brake);
                _openXrVehicleBrake = brake;
            }
            if (float.IsNaN(_openXrVehicleSteering) ||
                !Mathf.Approximately(steering, _openXrVehicleSteering))
            {
                vehicle.onSteering?.Invoke(steering);
                _openXrVehicleSteering = steering;
                ApplySedanSteeringWheelVisual(steering);
            }

            bool handBrake = _openXrVehicleAPressed;
            if (handBrake != _openXrVehicleHandBrakeApplied)
            {
                vehicle.onHandBrake?.Invoke(handBrake);
                _openXrVehicleHandBrakeApplied = handBrake;
            }
            bool refuel = _openXrVehicleXPressed;
            if (refuel != _openXrVehicleRefuelApplied)
            {
                vehicle.onRefuel?.Invoke(refuel);
                _openXrVehicleRefuelApplied = refuel;
            }
            if (rightStickRising)
            {
                vehicle.onResetVehicle?.Invoke();
            }
        }
        catch (Exception exception)
        {
            LogOpenXrVehicleFailure("route controls", exception);
        }
        return true;
    }

    private static float ResolveOpenXrVehicleSteering(
        PG.CarController vehicle,
        float stickSteering)
    {
        ConfigurePhysicalSteeringVehicle(vehicle);

        if (!_openXrVehicleLeftGripPressed ||
            !_openXrVehicleRightGripPressed ||
            _physicalSteeringVehicleRoot == null)
        {
            _physicalSteeringGrabActive = false;
            return stickSteering;
        }

        if (!D3D11OpenXRBridgeProbe.TryGetControllerGripWorldPosition(
                0, out Vector3 leftHand) ||
            !D3D11OpenXRBridgeProbe.TryGetControllerGripWorldPosition(
                1, out Vector3 rightHand))
        {
            _physicalSteeringGrabActive = false;
            return stickSteering;
        }

        Vector3 handSpan = _physicalSteeringVehicleRoot.InverseTransformVector(
            rightHand - leftHand);
        handSpan = Vector3.ProjectOnPlane(handSpan, _physicalSteeringAxis);
        if (handSpan.sqrMagnitude <
            MinimumPhysicalSteeringHandSpan * MinimumPhysicalSteeringHandSpan)
        {
            _physicalSteeringGrabActive = false;
            return stickSteering;
        }

        handSpan.Normalize();
        if (!_physicalSteeringGrabActive)
        {
            _physicalSteeringGrabActive = true;
            _physicalSteeringInitialSpan = handSpan;
            _physicalSteeringInitialValue =
                float.IsNaN(_openXrVehicleSteering)
                    ? stickSteering
                    : _openXrVehicleSteering;
            return Mathf.Clamp(_physicalSteeringInitialValue, -1f, 1f);
        }

        float angle = Vector3.SignedAngle(
            _physicalSteeringInitialSpan,
            handSpan,
            _physicalSteeringAxis);
        float range = angle < 0f
            ? _physicalSteeringNegativeRangeDegrees
            : _physicalSteeringPositiveRangeDegrees;
        return Mathf.Clamp(
            _physicalSteeringInitialValue + angle / range,
            -1f,
            1f);
    }

    private static void UpdateOpenXrSkateboardGestures(
        Vector2 leftStick,
        float rightTrigger,
        float leftTrigger)
    {
        Vector2 fallback = new(
            Mathf.Clamp(leftStick.x, -1f, 1f),
            Mathf.Clamp(rightTrigger - leftTrigger, -1f, 1f));
        _openXrSkateboardMove = _openXrSkateboardControlsAvailable
            ? fallback
            : Vector2.zero;
        SkateboardController skateboard = _openXrSkateboardController;
        if (!_openXrSkateboardControlsAvailable || skateboard == null)
        {
            ResetOpenXrSkateboardGestures();
            return;
        }

        if (!VrSettingsMenu.ConfiguredPhysicalSkateboardEnabled)
        {
            ResetOpenXrSkateboardGestures();
            return;
        }

        if (_skateboardGestureControllerPointer != skateboard.Pointer)
        {
            ResetOpenXrSkateboardGestures();
            _skateboardGestureControllerPointer = skateboard.Pointer;
            _skateboardGestureRoot = skateboard.transform;
        }

        if (_skateboardGestureRoot == null)
        {
            ResetOpenXrSkateboardGestures();
            return;
        }
        Vector3 boardForward = _skateboardGestureRoot.forward;
        boardForward.y = 0f;
        if (boardForward.sqrMagnitude < 0.0001f)
        {
            ResetOpenXrSkateboardStroke();
            return;
        }
        boardForward.Normalize();

        if (D3D11OpenXRBridgeProbe.TryGetControllerAimWorldDirection(
                0, out Vector3 leftAimForward))
        {
            leftAimForward.y = 0f;
            if (leftAimForward.sqrMagnitude >= 0.0001f)
            {
                leftAimForward.Normalize();
                float steeringYaw = Vector3.SignedAngle(
                    boardForward,
                    leftAimForward,
                    Vector3.up);
                float magnitude = Mathf.Abs(steeringYaw);
                _openXrSkateboardMove.x = magnitude <=
                    SkateboardSteeringDeadZoneDegrees
                    ? 0f
                    : Mathf.Sign(steeringYaw) * Mathf.Clamp01(
                        (magnitude - SkateboardSteeringDeadZoneDegrees) /
                        (SkateboardFullSteeringYawDegrees -
                         SkateboardSteeringDeadZoneDegrees));
            }
        }

        int pushHand = _openXrVehicleLeftGripPressed ==
            _openXrVehicleRightGripPressed
            ? -1
            : (_openXrVehicleLeftGripPressed ? 0 : 1);
        if (pushHand < 0)
        {
            ResetOpenXrSkateboardStroke();
            return;
        }

        if (!D3D11OpenXRBridgeProbe.TryGetControllerGripWorldPosition(
                pushHand, out Vector3 pushPosition))
        {
            ResetOpenXrSkateboardStroke();
            return;
        }

        Vector3 pushLocalPosition =
            _skateboardGestureRoot.InverseTransformPoint(pushPosition);
        if (_skateboardPushHand != pushHand)
        {
            _skateboardPushHand = pushHand;
            _skateboardPreviousPushPosition = pushLocalPosition;
            _skateboardBackwardStrokeDistance = 0f;
            _skateboardForwardRecoveryDistance = 0f;
            _skateboardStrokeTriggered = false;
            return;
        }

        Vector3 handMotion =
            pushLocalPosition - _skateboardPreviousPushPosition;
        _skateboardPreviousPushPosition = pushLocalPosition;
        if (handMotion.sqrMagnitude >
            SkateboardMaximumTrackedFrameMotion *
            SkateboardMaximumTrackedFrameMotion)
        {
            _skateboardBackwardStrokeDistance = 0f;
            _skateboardForwardRecoveryDistance = 0f;
            _skateboardStrokeTriggered = false;
            return;
        }

        float forwardMotion = handMotion.z;
        float backwardMotion = -forwardMotion;
        if (_skateboardStrokeTriggered)
        {
            _skateboardForwardRecoveryDistance = Mathf.Max(
                0f,
                _skateboardForwardRecoveryDistance + forwardMotion);
            if (_skateboardForwardRecoveryDistance >=
                SkateboardForwardRearmMeters)
            {
                _skateboardStrokeTriggered = false;
                _skateboardBackwardStrokeDistance = 0f;
                _skateboardForwardRecoveryDistance = 0f;
            }
        }
        else
        {
            _skateboardBackwardStrokeDistance = Mathf.Max(
                0f,
                _skateboardBackwardStrokeDistance + backwardMotion);
        }
        float deltaTime = Mathf.Max(Time.unscaledDeltaTime, 0.0001f);
        float backwardSpeed = backwardMotion / deltaTime;
        if (!_skateboardStrokeTriggered &&
            _skateboardBackwardStrokeDistance >=
                SkateboardMinimumBackwardStrokeMeters &&
            backwardSpeed >= SkateboardMinimumBackwardStrokeSpeed)
        {
            _skateboardStrokeTriggered = true;
            _skateboardForwardRecoveryDistance = 0f;
            float nativePushInterval = Mathf.Max(
                0.1f, skateboard.pushInterval);
            _skateboardPhysicalDriveUntil = Mathf.Max(
                _skateboardPhysicalDriveUntil,
                Time.unscaledTime + nativePushInterval * 2.1f);
        }

    }

    private static void ResetOpenXrSkateboardStroke()
    {
        _skateboardPushHand = -1;
        _skateboardPreviousPushPosition = Vector3.zero;
        _skateboardBackwardStrokeDistance = 0f;
        _skateboardForwardRecoveryDistance = 0f;
        _skateboardStrokeTriggered = false;
    }

    private static void ResetOpenXrSkateboardGestures()
    {
        ResetOpenXrSkateboardStroke();
        _skateboardGestureControllerPointer = IntPtr.Zero;
        _skateboardGestureRoot = null;
        _skateboardPhysicalDriveUntil = 0f;
    }

    private static void ConfigurePhysicalSteeringVehicle(
        PG.CarController vehicle)
    {
        IntPtr pointer = vehicle?.Pointer ?? IntPtr.Zero;
        if (_physicalSteeringVehiclePointer == pointer)
        {
            return;
        }

        RestoreSedanSteeringWheelVisual();
        _physicalSteeringVehiclePointer = pointer;
        _physicalSteeringVehicleRoot = vehicle?.transform;
        _physicalSteeringHandlebar = null;
        _sedanSteeringWheel = null;
        _physicalSteeringGrabActive = false;
        _physicalSteeringInitialSpan = Vector3.zero;
        _physicalSteeringInitialValue = 0f;
        _physicalSteeringNegativeRangeDegrees =
            CarPhysicalSteeringRangeDegrees;
        _physicalSteeringPositiveRangeDegrees =
            CarPhysicalSteeringRangeDegrees;
        _physicalSteeringAxis = Vector3.back;
        if (vehicle == null || _physicalSteeringVehicleRoot == null)
        {
            return;
        }

        string vehicleName = vehicle.name;
        if (vehicleName.StartsWith("SM_Sedan"))
        {
            _sedanSteeringWheel =
                _physicalSteeringVehicleRoot.Find("View/SM_steer");
            if (_sedanSteeringWheel != null)
            {
                _sedanSteeringWheelBaseRotation =
                    _sedanSteeringWheel.localRotation;
                _physicalSteeringAxis =
                    _physicalSteeringVehicleRoot.InverseTransformDirection(
                        _sedanSteeringWheel.TransformDirection(Vector3.up));
                _physicalSteeringAxis.Normalize();
            }
            return;
        }

        bool scooter = vehicleName.StartsWith("SM_Scooter");
        bool bicycle = vehicleName.StartsWith("SM_Bicycle");
        if (!scooter && !bicycle)
        {
            return;
        }

        _physicalSteeringHandlebar =
            _physicalSteeringVehicleRoot.Find("View/Handlebar");
        if (_physicalSteeringHandlebar != null &&
            _physicalSteeringHandlebar.parent != null)
        {
            _physicalSteeringAxis =
                _physicalSteeringVehicleRoot.InverseTransformDirection(
                    _physicalSteeringHandlebar.parent.up);
            _physicalSteeringAxis.Normalize();
        }

        _physicalSteeringNegativeRangeDegrees = scooter
            ? ScooterPhysicalSteeringRangeDegrees
            : BicyclePhysicalSteeringNegativeRangeDegrees;
        _physicalSteeringPositiveRangeDegrees = scooter
            ? ScooterPhysicalSteeringRangeDegrees
            : BicyclePhysicalSteeringPositiveRangeDegrees;
    }

    private static void ApplySedanSteeringWheelVisual(float steering)
    {
        if (_sedanSteeringWheel == null)
        {
            return;
        }

        _sedanSteeringWheel.localRotation =
            _sedanSteeringWheelBaseRotation *
            Quaternion.AngleAxis(
                steering * CarPhysicalSteeringRangeDegrees,
                Vector3.up);
    }

    private static void RestoreSedanSteeringWheelVisual()
    {
        if (_sedanSteeringWheel != null)
        {
            _sedanSteeringWheel.localRotation =
                _sedanSteeringWheelBaseRotation;
        }
    }

    private static PG.CarController GetActiveVehicleController()
    {
        if (!VehicleManager.HasInstance)
        {
            return null;
        }

        VehicleManager manager = VehicleManager.Instance;
        if (manager == null || !manager.VehicleInUse)
        {
            return null;
        }
        return manager.CurrentCarController;
    }

    private static void ReleaseOpenXrVehicleOutputs(VehicleInteraction vehicle)
    {
        if (_openXrVehicleInteractionPointer == IntPtr.Zero &&
            float.IsNaN(_openXrVehicleGas) &&
            float.IsNaN(_openXrVehicleBrake) &&
            float.IsNaN(_openXrVehicleSteering) &&
            !_openXrVehicleHandBrakeApplied &&
            !_openXrVehicleRefuelApplied)
        {
            return;
        }

        try
        {
            if (vehicle != null)
            {
                if (!float.IsNaN(_openXrVehicleGas) &&
                    !Mathf.Approximately(_openXrVehicleGas, 0f))
                {
                    vehicle.onGas?.Invoke(0f);
                }
                if (!float.IsNaN(_openXrVehicleBrake) &&
                    !Mathf.Approximately(_openXrVehicleBrake, 0f))
                {
                    vehicle.onBrake?.Invoke(0f);
                }
                if (!float.IsNaN(_openXrVehicleSteering) &&
                    !Mathf.Approximately(_openXrVehicleSteering, 0f))
                {
                    vehicle.onSteering?.Invoke(0f);
                }
                ApplySedanSteeringWheelVisual(0f);
                if (_openXrVehicleHandBrakeApplied)
                {
                    vehicle.onHandBrake?.Invoke(false);
                }
                if (_openXrVehicleRefuelApplied)
                {
                    vehicle.onRefuel?.Invoke(false);
                }
            }
        }
        catch (Exception exception)
        {
            LogOpenXrVehicleFailure("release controls", exception);
        }
        finally
        {
            _openXrVehicleInteractionPointer = IntPtr.Zero;
            _openXrVehicleGas = float.NaN;
            _openXrVehicleBrake = float.NaN;
            _openXrVehicleSteering = float.NaN;
            _openXrVehicleHandBrakeApplied = false;
            _openXrVehicleRefuelApplied = false;
            _physicalSteeringGrabActive = false;
        }
    }

    private static void LogOpenXrVehicleFailure(
        string action,
        Exception exception)
    {
        if (_openXrVehicleFailureLogged)
        {
            return;
        }
        _openXrVehicleFailureLogged = true;
        Plugin.Logger.LogError(
            $"[VehicleVR] Failed to {action}: {exception}");
    }

    internal static void SetOpenXrTakeBackMoney(
        bool pressed,
        bool available)
    {
        if (!available)
        {
            _openXrTakeBackMoneyPressed = false;
            return;
        }

        bool risingEdge = pressed && !_openXrTakeBackMoneyPressed;
        _openXrTakeBackMoneyPressed = pressed;
        if (!risingEdge)
        {
            return;
        }

        PlayerInstance player =
            _localInteraction == null ? null : _localInteraction.PlayerInstance;
        CheckoutInteraction checkout =
            player == null ? null : player.CheckoutInteraction;
        if (checkout == null || !checkout.Enable || checkout.Checkout == null ||
            (checkout.State != Checkout.State.PAYMENT_CASH &&
             checkout.State != Checkout.State.CASHIER))
        {
            return;
        }

        try
        {
            if (D3D11OpenXRBridgeProbe.TryGetDominantAimRay(out Ray ray))
            {
                MoneyPack[] moneyPacks = FindObjectsOfType<MoneyPack>(true);
                MoneyPack nearest = null;
                float nearestDistance = 0.35f;
                foreach (MoneyPack candidate in moneyPacks)
                {
                    if (candidate == null || !candidate.gameObject.activeInHierarchy)
                    {
                        continue;
                    }

                    Vector3 toCandidate = candidate.transform.position - ray.origin;
                    float alongRay = Vector3.Dot(toCandidate, ray.direction);
                    if (alongRay < 0f || alongRay > 10f)
                    {
                        continue;
                    }

                    float perpendicular = Vector3.Distance(
                        candidate.transform.position,
                        ray.GetPoint(alongRay));
                    if (perpendicular <= nearestDistance)
                    {
                        nearestDistance = perpendicular;
                        nearest = candidate;
                    }
                }

                if (nearest != null)
                {
                    float before = checkout.Checkout.CollectedChange;
                    checkout.Checkout.AddOrRemoveChange(nearest, false);
                    float after = checkout.Checkout.CollectedChange;
                    if (!_openXrTakeBackMoneyLogged)
                    {
                        _openXrTakeBackMoneyLogged = true;
                        Plugin.Logger.LogInfo(
                            "[CheckoutVR] LT+RT invoked Checkout.AddOrRemoveChange" +
                            $"(add=false); collectedChange={before:F2}->{after:F2}.");
                    }
                }
            }
        }
        catch (Exception exception)
        {
            if (!_openXrTakeBackMoneyFailureLogged)
            {
                _openXrTakeBackMoneyFailureLogged = true;
                Plugin.Logger.LogError(
                    $"[CheckoutVR] LT+RT remove-money action failed: {exception}");
            }
        }
    }

    private static bool TryInvokeOpenXrBack()
    {
        if (_localInteraction == null || !_localInteraction.InInteraction)
        {
            return false;
        }

        try
        {
            PlayerInstance player = _localInteraction.PlayerInstance;
            Interaction current = player == null ? null : player.CurrentInteraction;
            ComputerInteraction computer =
                player == null ? null : player.ComputerInteraction;
            TrashbagInteraction trashbag =
                player == null ? null : player.TrashbagInteraction;

            string route;
            if (trashbag != null && trashbag.Enable)
            {
                trashbag.OnUse(false);
                trashbag.DisableTrashBag();
                _localInteraction.m_IsInteractionInputConsumed = false;
                route = "TrashbagInteraction.DisableTrashBag";
                if (!_openXrTrashBackLogged)
                {
                    _openXrTrashBackLogged = true;
                    Plugin.Logger.LogInfo(
                        "[TrashVR] right-secondary back disabled the active " +
                        "trash bag and restored general interaction.");
                }
            }
            else if (current != null && computer != null &&
                current.Pointer == computer.Pointer)
            {
                computer.OnCancel();
                route = "ComputerInteraction.OnCancel";
            }
            else if (_localInteraction.onBack != null)
            {
                _localInteraction.onBack.Invoke();
                route = "PlayerInteraction.onBack";
            }
            else if (_localInteraction.onCancel != null)
            {
                _localInteraction.onCancel.Invoke();
                route = "PlayerInteraction.onCancel";
            }
            else
            {
                // Do not open the pause menu while the game owns an active
                // station/interaction, even if it has no registered exit action.
                route = "no registered exit action";
            }

            if (!_openXrBackLogged)
            {
                _openXrBackLogged = true;
                Plugin.Logger.LogInfo(
                    "[BackVR] first context-sensitive right-secondary-button " +
                    $"press routed through {route}.");
            }

            return true;
        }
        catch (Exception exception)
        {
            if (!_openXrBackFailureLogged)
            {
                _openXrBackFailureLogged = true;
                Plugin.Logger.LogError(
                    $"[BackVR] Controller back invocation failed: {exception}");
            }

            // Preserve station focus after a failed exit instead of opening the
            // pause menu on top of it.
            return true;
        }
    }

    internal static void SetOpenXrTurn(
        Vector2 stick,
        bool available,
        VrSettingsMenu.VrTurnMode mode,
        float snapAngleDegrees,
        float smoothTurnDegreesPerSecond)
    {
        const float smoothDeadzone = 0.20f;
        const float snapEngageThreshold = 0.65f;
        const float snapReleaseThreshold = 0.35f;
        float degreesPerSecond = Mathf.Clamp(
            smoothTurnDegreesPerSecond, 30f, 240f);

        float horizontal = stick.x;
        float magnitude = Mathf.Abs(horizontal);
        if (_openXrTurnMode != mode)
        {
            _openXrTurnMode = mode;
            _openXrTurnLogged = false;
            // A mode change commonly occurs while the same right-stick input is
            // operating the VR menu. Require a neutral stick before snap turn can
            // fire so closing the menu cannot rotate the player unexpectedly.
            _openXrSnapTurnArmed = magnitude <= snapReleaseThreshold;
        }

        if (magnitude <= snapReleaseThreshold)
        {
            _openXrSnapTurnArmed = true;
        }
        else if (!available && mode == VrSettingsMenu.VrTurnMode.Snap)
        {
            _openXrSnapTurnArmed = false;
        }

        if (!available || _localController == null)
        {
            return;
        }

        if (mode == VrSettingsMenu.VrTurnMode.Snap)
        {
            if (!_openXrSnapTurnArmed || magnitude < snapEngageThreshold)
            {
                return;
            }

            float degrees = Mathf.Sign(horizontal) *
                Mathf.Clamp(snapAngleDegrees, 1f, 180f);
            _localController.transform.Rotate(Vector3.up, degrees, Space.World);
            _openXrSnapTurnArmed = false;
        }
        else
        {
            if (magnitude <= smoothDeadzone)
            {
                return;
            }

            float scaledMagnitude =
                (magnitude - smoothDeadzone) / (1f - smoothDeadzone);
            float degrees = Mathf.Sign(horizontal) * scaledMagnitude *
                degreesPerSecond * Time.unscaledDeltaTime;
            _localController.transform.Rotate(Vector3.up, degrees, Space.World);
        }

        if (!_openXrTurnLogged)
        {
            _openXrTurnLogged = true;
            if (mode == VrSettingsMenu.VrTurnMode.Snap)
            {
                Plugin.Logger.LogInfo(
                    $"[SnapTurn] firstTurn=applied; angle={snapAngleDegrees:F0} degrees; " +
                    "source=right-thumbstick; mode=one-snap-per-deflection.");
            }
            else
            {
                Plugin.Logger.LogInfo(
                    $"[SmoothTurn] firstTurn=applied; degreesPerSecond={degreesPerSecond:F0}; " +
                    "source=right-thumbstick; mode=analog-with-deadzone.");
            }
        }
    }

    internal static bool TryEvaluateTeleportTarget(
        Ray aimRay,
        Vector3 headWorldPosition,
        out RaycastHit hit,
        out Vector3 rootDestination,
        out string rejection)
    {
        const float maximumDistance = 12f;
        const float minimumUpNormal = 0.70f;

        hit = default;
        rootDestination = default;
        rejection = string.Empty;
        if (_localController == null || !_localController.MovementInteraction)
        {
            rejection = "movement-unavailable";
            return false;
        }

        CharacterController characterController = _localController._controller;
        if (characterController == null || !characterController.enabled)
        {
            rejection = "character-controller-unavailable";
            return false;
        }
        if (!_localController.Grounded)
        {
            rejection = "player-not-grounded";
            return false;
        }

        if (!Physics.Raycast(
                aimRay,
                out hit,
                maximumDistance,
                ~0,
                QueryTriggerInteraction.Ignore) ||
            hit.collider == null)
        {
            rejection = "no-surface";
            return false;
        }

        int groundMask = (int)_localController.GroundLayers;
        int hitLayerBit = 1 << hit.collider.gameObject.layer;
        if ((groundMask & hitLayerBit) == 0)
        {
            rejection = $"non-ground-layer-{hit.collider.gameObject.layer}";
            return false;
        }
        if (Vector3.Dot(hit.normal.normalized, Vector3.up) < minimumUpNormal)
        {
            rejection = "surface-too-steep";
            return false;
        }

        Transform root = _localController.transform;
        Vector3 scale = root.lossyScale;
        float radius = characterController.radius *
            Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        float height = Mathf.Max(
            characterController.height * Mathf.Abs(scale.y),
            radius * 2f);
        float skin = Mathf.Max(characterController.skinWidth, 0.02f);
        Vector3 scaledCenter = Vector3.Scale(
            characterController.center,
            new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
        Vector3 worldCenterOffset = root.rotation * scaledCenter;
        Vector3 physicalHeadOffset = headWorldPosition - root.position;
        rootDestination = new Vector3(
            hit.point.x - physicalHeadOffset.x,
            hit.point.y - (worldCenterOffset.y - height * 0.5f) + skin,
            hit.point.z - physicalHeadOffset.z);

        Vector3 destinationCenter = rootDestination + worldCenterOffset;
        float segmentHalf = Mathf.Max(0f, height * 0.5f - radius);
        Vector3 capsuleBottom =
            destinationCenter - Vector3.up * segmentHalf + Vector3.up * skin;
        Vector3 capsuleTop =
            destinationCenter + Vector3.up * segmentHalf - Vector3.up * skin;
        float clearanceRadius = Mathf.Max(0.01f, radius - skin);
        Collider[] overlaps = Physics.OverlapCapsule(
            capsuleBottom,
            capsuleTop,
            clearanceRadius,
            ~0,
            QueryTriggerInteraction.Ignore);
        foreach (Collider overlap in overlaps)
        {
            if (overlap == null || overlap == hit.collider ||
                overlap.transform == root || overlap.transform.IsChildOf(root))
            {
                continue;
            }

            rejection = $"blocked-by-{overlap.name}";
            return false;
        }

        rejection = "valid";
        return true;
    }

    internal static bool TryTeleportLocalPlayer(Vector3 rootDestination)
    {
        if (_localController == null || !_localController.MovementInteraction ||
            !_localController.Grounded)
        {
            return false;
        }

        CharacterController characterController = _localController._controller;
        if (characterController == null || !characterController.enabled)
        {
            return false;
        }

        Vector3 previousPosition = _localController.transform.position;
        try
        {
            characterController.enabled = false;
            _localController.transform.position = rootDestination;
            Physics.SyncTransforms();
            characterController.enabled = true;
            _localController._verticalVelocity = -2f;
            _localController.Grounded = true;
            Plugin.Logger.LogInfo(
                $"[TeleportVR] movedRoot={previousPosition}->{rootDestination}; " +
                "rotation=preserved; verticalVelocity=-2.0.");
            return true;
        }
        catch (Exception exception)
        {
            _localController.transform.position = previousPosition;
            Physics.SyncTransforms();
            if (!characterController.enabled)
            {
                characterController.enabled = true;
            }
            Plugin.Logger.LogError($"[TeleportVR] Player move failed and was restored: {exception}");
            return false;
        }
    }

    internal static bool IsOpenXrInteractionTriggerPressed =>
        _openXrInteractionPressed;

    internal static void SetOpenXrInteractionTrigger(bool pressed, bool available)
    {
        if (TrySetOpenXrTabletAdd(pressed, available))
        {
            if (_openXrInteractionPressed && _localInteraction != null)
            {
                ReleaseOpenXrInteractionUse();
            }
            _openXrInteractionPressed = false;
            _openXrEquipmentHoldTarget = null;
            _openXrEquipmentHoldInvoked = false;
            _openXrNextCheckoutScanAt = 0f;
            _openXrLastCheckoutScanProductPointer = IntPtr.Zero;
            return;
        }

        if (!available)
        {
            if (_openXrInteractionPressed && _localInteraction != null)
            {
                ReleaseOpenXrInteractionUse();
            }
            _openXrInteractionPressed = false;
            _openXrEquipmentHoldTarget = null;
            _openXrEquipmentHoldInvoked = false;
            return;
        }

        bool risingEdge = pressed && !_openXrInteractionPressed;
        bool fallingEdge = !pressed && _openXrInteractionPressed;
        _openXrInteractionPressed = pressed;
        if (risingEdge)
        {
            _openXrNextCheckoutScanAt =
                Time.unscaledTime + CheckoutScanHoldDelaySeconds;
            _openXrLastCheckoutScanProductPointer = IntPtr.Zero;
        }
        if (risingEdge && _localInteraction != null)
        {
            IInteractable current = _localInteraction.CurrentInteractable;
            if (IsMovableEquipment(current))
            {
                _openXrInteractionPressedAt = Time.unscaledTime;
                _openXrEquipmentHoldTarget = current;
                _openXrEquipmentHoldInvoked = false;
                return;
            }
        }
        if (fallingEdge && _localInteraction != null)
        {
            _openXrNextCheckoutScanAt = 0f;
            _openXrLastCheckoutScanProductPointer = IntPtr.Zero;
            if (_openXrEquipmentHoldTarget != null)
            {
                if (!_openXrEquipmentHoldInvoked)
                {
                    // A short press retains the object's ordinary instant-use
                    // behavior. The click is deferred until release solely so
                    // a hold can be distinguished without opening the station.
                    _localInteraction.ClickSimulate();
                }
                ReleaseOpenXrInteractionUse();
                _openXrEquipmentHoldTarget = null;
                _openXrEquipmentHoldInvoked = false;
            }
            else
            {
                ReleaseOpenXrInteractionUse();
            }
            if (!_openXrInteractionReleaseLogged)
            {
                _openXrInteractionReleaseLogged = true;
                Plugin.Logger.LogInfo(
                    "[InteractionVR] dominant-trigger release mirrored native " +
                    "input cleanup; consumed=false.");
            }
            return;
        }

        CheckoutInteraction heldCheckout =
            _localInteraction == null || _localInteraction.PlayerInstance == null
                ? null
                : _localInteraction.PlayerInstance.CheckoutInteraction;
        if (!risingEdge && pressed && heldCheckout != null &&
            heldCheckout.Enable && heldCheckout.Checkout != null &&
            heldCheckout.State == Checkout.State.SCANNING &&
            Time.unscaledTime >= _openXrNextCheckoutScanAt)
        {
            _openXrNextCheckoutScanAt =
                Time.unscaledTime + CheckoutScanRepeatIntervalSeconds;
            TryInvokeControllerCheckoutScan(true);
            return;
        }

        if (!risingEdge && _openXrEquipmentHoldTarget != null &&
            !_openXrEquipmentHoldInvoked &&
            Time.unscaledTime - _openXrInteractionPressedAt >=
                EquipmentHoldThresholdSeconds)
        {
            _localInteraction.HoldClickSimulate();
            _openXrEquipmentHoldInvoked = true;
            Plugin.Logger.LogInfo(
                "[FurnitureVR] native equipment hold invoked; " +
                $"type={_openXrEquipmentHoldTarget.Type}; " +
                $"target='{_openXrEquipmentHoldTarget}'.");
            return;
        }

        if (!risingEdge || _localInteraction == null)
        {
            return;
        }

        try
        {
            CheckoutInteraction checkoutForLog =
                _localInteraction == null || _localInteraction.PlayerInstance == null
                    ? null
                    : _localInteraction.PlayerInstance.CheckoutInteraction;
            if (checkoutForLog != null && checkoutForLog.Enable &&
                checkoutForLog.Checkout != null)
            {
                Plugin.Logger.LogInfo(
                    $"[CheckoutVR] dominant-trigger context state={checkoutForLog.State}; " +
                    $"currentMoney={(checkoutForLog.m_CurrentMoney != null)}; " +
                    $"currentProduct={(checkoutForLog.m_CurrentProduct != null)}.");
            }

            if (TryInvokeControllerTrashbagUse())
            {
                return;
            }

            if (TryInvokeControllerMopUse())
            {
                return;
            }

            if (TryInvokeControllerCheckoutScan())
            {
                return;
            }

            if (TryOpenControllerPricingMenu())
            {
                return;
            }

            // Paint buckets maintain their own interaction ray and cache the
            // current wall, rack, or trash bin. Refresh that cache from the
            // controller immediately before native use so script update order
            // cannot leave a desktop-camera target in place for this click.
            PlayerInstance interactionPlayer = _localInteraction.PlayerInstance;
            __Project__.Scripts.Interaction.BucketInteraction paintBucket =
                interactionPlayer == null
                    ? null
                    : interactionPlayer.BucketInteraction;
            if (paintBucket != null && paintBucket.Enable &&
                paintBucket.selectedBucket != null)
            {
                paintBucket.CheckForInteraction();
            }

            // When the bag is equipped, refresh its own garbage/bin target
            // immediately before the click. The native component normally does
            // this from its desktop-camera Update loop, which can leave the
            // previous target cached between controller trigger presses.
            TrashbagInteraction trashbag =
                _localInteraction.PlayerInstance == null
                    ? null
                    : _localInteraction.PlayerInstance.TrashbagInteraction;
            if (trashbag != null && trashbag.Enable)
            {
                if (TryBeginTrashbagRay(trashbag, out TrashbagRayOverride trashState))
                {
                    try
                    {
                        trashbag.CheckForInteraction();
                    }
                    finally
                    {
                        EndTrashbagRay(trashState);
                    }
                }
            }

            bool onlineOrderPickup = _onlineOrderPickupTarget;
            _localInteraction.ClickSimulate();
            if (onlineOrderPickup)
            {
                PlayerInstance player = _localInteraction.PlayerInstance;
                Plugin.Logger.LogInfo(
                    "[OnlineOrderVR] native Take click sent for placed bag; " +
                    $"currentObject={player?.PlayerObjectHolder?.CurrentObject?.name}; " +
                    $"orderEnabled={player?.OnlineOrderInteraction?.Enable}.");
            }
            if (!_openXrInteractionLogged)
            {
                _openXrInteractionLogged = true;
                Plugin.Logger.LogInfo(
                    "[InteractionVR] first dominant-trigger click routed through " +
                    "PlayerInteraction.ClickSimulate.");
            }
        }
        catch (Exception exception)
        {
            Plugin.Logger.LogError(
                $"[InteractionVR] Controller click failed: {exception}");
        }
    }

    internal static bool SetOpenXrOnlineOrderTriggers(
        float rightTrigger, float leftTrigger, bool available)
    {
        PlayerInstance player = _localInteraction?.PlayerInstance;
        GameObject held = player?.PlayerObjectHolder?.CurrentObject;
        OrderPaperBag bag = held?.GetComponent<OrderPaperBag>();
        bool ownsTriggers = bag != null;
        OnlineOrderInteraction activeOrder = ownsTriggers
            ? player.OnlineOrderInteraction : null;
        // After a native drop, CurrentObject can still refer to the bag even
        // though its online-order interaction has been disabled. The game's
        // ordinary Take prompt is represented by CurrentInteractable.
        IInteractable aimedInteractable = _localInteraction?.CurrentInteractable;
        bool pickupCandidate = ownsTriggers &&
            (activeOrder == null || !activeOrder.Enable) &&
            aimedInteractable?.TryCast<OrderPaperBag>() != null;
        OnlineOrderInteraction order = activeOrder;
        bool aimValid = D3D11OpenXRBridgeProbe.TryGetRightAimRay(out _);
        bool rightPressed = _onlineOrderRightTriggerPressed
            ? rightTrigger > 0.25f
            : rightTrigger >= 0.75f;
        bool leftPressed = _onlineOrderLeftTriggerPressed
            ? leftTrigger > 0.25f
            : leftTrigger >= 0.75f;
        bool rightRising = rightPressed && !_onlineOrderRightTriggerPressed;
        bool leftRising = leftPressed && !_onlineOrderLeftTriggerPressed;
        if (!rightPressed)
        {
            _onlineOrderRightUseSuppressUntilRelease = false;
        }
        // A placement press can leave the same bag under the ray. Requiring a
        // fresh press prevents that held trigger from taking it back at once.
        _onlineOrderPickupTarget = pickupCandidate && rightRising;
        _onlineOrderRightTriggerPressed = rightPressed;
        _onlineOrderLeftTriggerPressed = leftPressed;

        if (_onlineOrderRightTakeTarget != null &&
            (!rightPressed || !available || !aimValid ||
             order == null || !order.Enable ||
             _onlineOrderRightTakeTarget.Pointer != order.Pointer))
        {
            try { _onlineOrderRightTakeTarget.OnTake(false); }
            catch (Exception exception)
            {
                Plugin.Logger.LogError($"[OnlineOrderVR] grab release failed: {exception}");
            }
            _onlineOrderRightTakeTarget = null;
        }
        if (_onlineOrderLeftUseTarget != null &&
            (!leftPressed || !available || !aimValid ||
             order == null || !order.Enable ||
             _onlineOrderLeftUseTarget.Pointer != order.Pointer))
        {
            try { _onlineOrderLeftUseTarget.OnUse(false); }
            catch (Exception exception)
            {
                Plugin.Logger.LogError($"[OnlineOrderVR] remove release failed: {exception}");
            }
            _onlineOrderLeftUseTarget = null;
        }
        if (_onlineOrderRightPlaceTarget != null &&
            (!rightPressed || !available || !aimValid ||
             order == null || !order.Enable ||
             _onlineOrderRightPlaceTarget.Pointer != order.Pointer))
        {
            try { _onlineOrderRightPlaceTarget.OnUse(false); }
            catch (Exception exception)
            {
                Plugin.Logger.LogError($"[OnlineOrderVR] place release failed: {exception}");
            }
            _onlineOrderRightPlaceTarget = null;
        }

        if (!ownsTriggers || !available || order == null || !order.Enable ||
            !aimValid)
        {
            if (_onlineOrderPickupTarget && rightRising)
            {
                Plugin.Logger.LogInfo(
                    "[OnlineOrderVR] right trigger released to native Take; " +
                    "online interaction disabled, aimed target is OrderPaperBag.");
            }
            if (ownsTriggers && (rightRising || leftRising))
            {
                Plugin.Logger.LogInfo(
                    $"[OnlineOrderVR] trigger unavailable; " +
                    $"right={rightRising}; left={leftRising}; " +
                    $"gameplay={available}; interaction={order != null}; " +
                    $"enabled={order != null && order.Enable}; aim={aimValid}.");
            }
            // Native placement disables OnlineOrderInteraction while the
            // holder may still reference its bag. Give the ordinary world
            // interaction path the trigger again for checkout, computers,
            // switches, the scale, and aimed pickup of the placed bag.
            return (ownsTriggers && order != null && order.Enable) ||
                _onlineOrderRightUseSuppressUntilRelease;
        }

        try
        {
            if (rightRising && _onlineOrderLeftUseTarget == null)
            {
                order.CheckForInteraction();
                if (order.m_PlacingMode || order.m_CurrentTrashBin != null)
                {
                    bool trashBinTarget = order.m_CurrentTrashBin != null;
                    order.OnUse(true);
                    _onlineOrderRightPlaceTarget = order;
                    // Native use may disable online-order mode immediately.
                    // Keep this physical press owned until release so it cannot
                    // become an ordinary Take click in the same gesture.
                    _onlineOrderRightUseSuppressUntilRelease = true;
                    Plugin.Logger.LogInfo(trashBinTarget
                        ? "[OnlineOrderVR] right trigger trash-bin use."
                        : "[OnlineOrderVR] right trigger place.");
                }
                else
                {
                    order.OnTake(true);
                    _onlineOrderRightTakeTarget = order;
                    Plugin.Logger.LogInfo(
                        $"[OnlineOrderVR] right trigger grab; " +
                        $"product={order.m_CurrentProduct != null}; " +
                        $"slot={order.m_CurrentDisplaySlot != null}.");
                }
            }
            if (leftRising && !order.m_PlacingMode &&
                _onlineOrderRightTakeTarget == null &&
                _onlineOrderRightPlaceTarget == null)
            {
                order.CheckForInteraction();
                order.OnUse(true);
                _onlineOrderLeftUseTarget = order;
                Plugin.Logger.LogInfo(
                    $"[OnlineOrderVR] left trigger remove; " +
                    $"product={order.m_CurrentProduct != null}; " +
                    $"slot={order.m_CurrentDisplaySlot != null}.");
            }
        }
        catch (Exception exception)
        {
            Plugin.Logger.LogError($"[OnlineOrderVR] trigger action failed: {exception}");
        }
        return true;
    }

    internal static bool IsOpenXrOnlineOrderPickupTarget =>
        _onlineOrderPickupTarget;

    internal static bool IsOpenXrOnlineOrderButtonContext
    {
        get
        {
            PlayerInstance player = _localInteraction?.PlayerInstance;
            bool bagActive = player?.PlayerObjectHolder?.CurrentObject?
                .GetComponent<OrderPaperBag>() != null &&
                player.OnlineOrderInteraction != null &&
                player.OnlineOrderInteraction.Enable;
            bool heldButtonOwned = _onlineOrderButtonOwnership &&
                (_onlineOrderXPressed || _onlineOrderYPressed ||
                 _onlineOrderBPressed || _onlineOrderLeftGripPressed ||
                 _onlineOrderRightGripPressed);
            return bagActive || heldButtonOwned;
        }
    }

    private static void CloseOpenXrHeldMap()
    {
        _openXrMapHeldOpen = false;
        try
        {
            if (_openXrHeldMap != null)
            {
                _openXrHeldMap.ShowGlobalMap(false);
                Plugin.Logger.LogInfo("[MapVR] R3 release closed the map.");
            }
        }
        catch (Exception exception)
        {
            Plugin.Logger.LogError($"[MapVR] Closing held map failed: {exception}");
        }
    }

    internal static bool SetOpenXrOnlineOrderButtons(
        bool xPressed, bool yPressed, bool bPressed,
        float leftGrip, float rightGrip, bool available)
    {
        PlayerInstance player = _localInteraction?.PlayerInstance;
        bool bagReferenced = player?.PlayerObjectHolder?.CurrentObject?
            .GetComponent<OrderPaperBag>() != null;
        OnlineOrderInteraction order = bagReferenced
            ? player.OnlineOrderInteraction : null;
        bool bagActive = bagReferenced && order != null && order.Enable;
        bool canAct = available && bagActive;
        bool leftPressed = _onlineOrderLeftGripPressed
            ? leftGrip > 0.25f : leftGrip >= 0.75f;
        bool rightPressed = _onlineOrderRightGripPressed
            ? rightGrip > 0.25f : rightGrip >= 0.75f;
        bool xRising = xPressed && !_onlineOrderXPressed;
        bool yRising = yPressed && !_onlineOrderYPressed;
        bool leftRising = leftPressed && !_onlineOrderLeftGripPressed;
        bool rightRising = rightPressed && !_onlineOrderRightGripPressed;
        bool bRising = bPressed && !_onlineOrderBPressed;
        bool yFalling = !yPressed && _onlineOrderYPressed;
        bool bFalling = !bPressed && _onlineOrderBPressed;
        bool continuingOwnedPress = _onlineOrderButtonOwnership &&
            ((xPressed && _onlineOrderXPressed) ||
             (yPressed && _onlineOrderYPressed) ||
             (bPressed && _onlineOrderBPressed) ||
             (leftPressed && _onlineOrderLeftGripPressed) ||
             (rightPressed && _onlineOrderRightGripPressed));

        try
        {
            if (_onlineOrderThrowTarget != null &&
                (yFalling || !canAct ||
                 _onlineOrderThrowTarget.Pointer != order.Pointer))
            {
                OnlineOrderInteraction target = _onlineOrderThrowTarget;
                _onlineOrderThrowTarget = null;
                target.OnThrow(false);
                float heldSeconds = Time.unscaledTime - _onlineOrderYPressedAt;
                float holdThreshold = OnlineOrderInteraction.m_HoldingInteractionTime;
                float boundaryGuard = Mathf.Max(Time.unscaledDeltaTime, 0.05f);
                if (yFalling && canAct && target.Pointer == order.Pointer &&
                    holdThreshold > boundaryGuard &&
                    heldSeconds < holdThreshold - boundaryGuard)
                {
                    // A short Y press becomes Drop only after release. A held
                    // press can therefore never send Drop on its way to Throw All.
                    order.OnDrop(true);
                    order.OnDrop(false);
                    Plugin.Logger.LogInfo(
                        $"[OnlineOrderVR] Y short press drop; held={heldSeconds:F2}s; " +
                        $"threshold={holdThreshold:F2}s.");
                }
                else if (yFalling)
                {
                    Plugin.Logger.LogInfo(
                        $"[OnlineOrderVR] Y hold released; held={heldSeconds:F2}s; " +
                        $"threshold={holdThreshold:F2}s; dropSuppressed=true.");
                }
            }

            if (_onlineOrderCancelTarget != null &&
                (!bPressed || !canAct ||
                 _onlineOrderCancelTarget.Pointer != order.Pointer))
            {
                OnlineOrderInteraction target = _onlineOrderCancelTarget;
                _onlineOrderCancelTarget = null;
                bool sameActiveOrder = canAct &&
                    target.Pointer == order.Pointer;
                float heldSeconds =
                    Time.unscaledTime - _onlineOrderBPressedAt;
                float holdThreshold =
                    OnlineOrderInteraction.m_HoldingInteractionTime;
                float boundaryGuard =
                    Mathf.Max(Time.unscaledDeltaTime, 0.05f);
                target.OnSell(false);
                if (bFalling && sameActiveOrder &&
                    holdThreshold > boundaryGuard &&
                    heldSeconds < holdThreshold - boundaryGuard)
                {
                    TryInvokeOpenXrBack();
                }
            }

            if (canAct)
            {
                if (xRising)
                {
                    order.OnClose();
                    Plugin.Logger.LogInfo("[OnlineOrderVR] X close/tag.");
                }
                if (leftRising && !rightPressed)
                {
                    order.OnSwap(false);
                    Plugin.Logger.LogInfo("[OnlineOrderVR] left grip swap previous.");
                }
                if (rightRising && !leftPressed)
                {
                    order.OnSwap(true);
                    Plugin.Logger.LogInfo("[OnlineOrderVR] right grip swap next.");
                }
                if (bRising)
                {
                    _onlineOrderBPressedAt = Time.unscaledTime;
                    order.OnSell(true);
                    _onlineOrderCancelTarget = order;
                }
                if (yRising)
                {
                    _onlineOrderYPressedAt = Time.unscaledTime;
                    order.OnThrow(true);
                    _onlineOrderThrowTarget = order;
                    Plugin.Logger.LogInfo(
                        $"[OnlineOrderVR] Y throw-all hold started; " +
                        $"threshold={OnlineOrderInteraction.m_HoldingInteractionTime:F2}s.");
                }
            }
        }
        catch (Exception exception)
        {
            Plugin.Logger.LogError($"[OnlineOrderVR] button action failed: {exception}");
        }

        _onlineOrderXPressed = xPressed;
        _onlineOrderYPressed = yPressed;
        _onlineOrderBPressed = bPressed;
        _onlineOrderLeftGripPressed = leftPressed;
        _onlineOrderRightGripPressed = rightPressed;
        _onlineOrderButtonOwnership = bagActive || continuingOwnedPress;
        return _onlineOrderButtonOwnership;
    }

    internal static void LogNativeOnlineOrderAction(
        OnlineOrderInteraction order, string action, bool down)
    {
        PlayerInstance player = _localInteraction?.PlayerInstance;
        if (order == null || player == null ||
            order.m_PlayerInstance == null ||
            order.m_PlayerInstance.Pointer != player.Pointer ||
            player.PlayerObjectHolder?.CurrentObject?.GetComponent<OrderPaperBag>() == null)
        {
            return;
        }

        Plugin.Logger.LogInfo(
            $"[OnlineOrderInput] nativeAction={action}; down={down}; " +
            $"enabled={order.Enable}; product={order.m_CurrentProduct != null}; " +
            $"placing={order.m_PlacingMode}.");
    }

    private static bool IsMovableEquipment(IInteractable interactable)
    {
        if (interactable == null)
        {
            return false;
        }

        switch (interactable.Type)
        {
            case InteractactableType.CHECKOUT:
            case InteractactableType.FURNITURE:
            case InteractactableType.COMPUTER:
            case InteractactableType.DISPLAY:
            case InteractactableType.RACK:
            case InteractactableType.CATEGORY_SIGN:
            case InteractactableType.SECURITY_CAMERA:
            case InteractactableType.STORE_LIGHT:
            case InteractactableType.STORAGE_LIGHT:
            case InteractactableType.VENDING_MACHINE:
                return interactable.InteractionType == InteractionType.HOLD ||
                    interactable.InteractionType == InteractionType.BOTH ||
                    interactable.InteractionType == InteractionType.HOLD_SECONDARY ||
                    interactable.InteractionType == InteractionType.ALL;
            default:
                return false;
        }
    }

    private static bool TryInvokeControllerMopUse()
    {
        PlayerInstance player =
            _localInteraction == null ? null : _localInteraction.PlayerInstance;
        MopInteraction mop = FindObjectOfType<MopInteraction>(true);
        if (mop == null || player == null || mop.m_PlayerInstance == null ||
            mop.m_PlayerInstance.Pointer != player.Pointer || !mop.Enable ||
            !D3D11OpenXRBridgeProbe.TryGetDominantAimRay(out Ray ray))
        {
            return false;
        }

        try
        {
            RaycastHit[] hits = Physics.RaycastAll(
                ray,
                Mathf.Max(2f, mop.m_MaxRaycastDistance),
                mop.m_MopInteractionLayer,
                QueryTriggerInteraction.Collide);
            Array.Sort(hits, (left, right) =>
                left.distance.CompareTo(right.distance));

            Dirt dirt = null;
            RaycastHit targetHit = default;
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider == null)
                {
                    continue;
                }

                dirt = hit.collider.GetComponentInParent<Dirt>();
                if (dirt != null)
                {
                    targetHit = hit;
                    break;
                }
            }

            if (dirt != null)
            {
                _openXrMopTarget = dirt;
                mop.SetCurrentDirt(dirt);
                mop.m_IsFloorOrDirt = true;
                mop.OnUse(true);
                Plugin.Logger.LogInfo(
                    $"[MopVR] direct controller use target=dirt; " +
                    $"path='{GetHierarchyPath(dirt.transform)}'; " +
                    $"distance={targetHit.distance:F2}.");
            }
            else
            {
                Plugin.Logger.LogInfo(
                    $"[MopVR] direct controller use target=none; " +
                    $"hits={hits.Length}; mask={(int)mop.m_MopInteractionLayer}; " +
                    $"maxDistance={mop.m_MaxRaycastDistance:F2}.");
            }

            // The mop owns the trigger while equipped, including when the ray
            // is between dirt patches; do not fall through to generic clicks.
            return true;
        }
        catch (Exception exception)
        {
            Plugin.Logger.LogError($"[MopVR] direct controller use failed: {exception}");
            return true;
        }
    }

    private static bool TryInvokeControllerTrashbagUse()
    {
        PlayerInstance player =
            _localInteraction == null ? null : _localInteraction.PlayerInstance;
        TrashbagInteraction trashbag =
            player == null ? null : player.TrashbagInteraction;
        if (trashbag == null || !trashbag.Enable ||
            !D3D11OpenXRBridgeProbe.TryGetDominantAimRay(out Ray ray))
        {
            return false;
        }

        try
        {
            RaycastHit[] hits = Physics.RaycastAll(
                ray,
                Mathf.Max(2f, trashbag.m_MaxRaycastDistance),
                trashbag.m_TrashBagInteractionLayer,
                QueryTriggerInteraction.Collide);
            Array.Sort(hits, (left, right) =>
                left.distance.CompareTo(right.distance));

            Garbage garbage = null;
            TrashBin trashBin = null;
            RaycastHit targetHit = default;
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider == null)
                {
                    continue;
                }

                garbage = hit.collider.GetComponentInParent<Garbage>();
                trashBin = hit.collider.GetComponentInParent<TrashBin>();
                if (garbage != null || trashBin != null)
                {
                    targetHit = hit;
                    break;
                }
            }

            if (garbage != null)
            {
                trashbag.m_IsTrashCan = false;
                trashbag.SetCurrentGarbage(garbage);
                trashbag.OnUse(true);
                Plugin.Logger.LogInfo(
                    $"[TrashVR] direct controller use target=garbage; " +
                    $"path='{GetHierarchyPath(garbage.transform)}'; " +
                    $"distance={targetHit.distance:F2}.");
                return true;
            }

            if (trashBin != null)
            {
                trashbag.m_Garbage = null;
                trashbag.m_IsTrashCan = true;
                trashbag.OnUse(true);
                Plugin.Logger.LogInfo(
                    $"[TrashVR] direct controller use target=trash-bin; " +
                    $"path='{GetHierarchyPath(trashBin.transform)}'; " +
                    $"distance={targetHit.distance:F2}.");
                return true;
            }

            string firstHitPath = hits.Length > 0 && hits[0].collider != null
                ? GetHierarchyPath(hits[0].collider.transform)
                : "none";
            Plugin.Logger.LogInfo(
                $"[TrashVR] direct controller use target=none; hits={hits.Length}; " +
                $"firstHit='{firstHitPath}'; " +
                $"mask={(int)trashbag.m_TrashBagInteractionLayer}; " +
                $"maxDistance={trashbag.m_MaxRaycastDistance:F2}.");

            // The bag owns the trigger while equipped. Do not let the generic
            // interaction path act on an unrelated object through the same ray.
            return true;
        }
        catch (Exception exception)
        {
            Plugin.Logger.LogError(
                $"[TrashVR] direct controller use failed: {exception}");
            return true;
        }
    }

    private static bool TryInvokeControllerCheckoutScan(bool repeatedHold = false)
    {
        PlayerInstance player =
            _localInteraction == null ? null : _localInteraction.PlayerInstance;
        CheckoutInteraction checkout =
            player == null ? null : player.CheckoutInteraction;
        if (checkout == null || !checkout.Enable || checkout.Checkout == null ||
            (checkout.State != Checkout.State.SCANNING &&
             checkout.State != Checkout.State.CUSTOMER_HANDING_CASH &&
             checkout.State != Checkout.State.CUSTOMER_HANDING_CARD &&
             checkout.State != Checkout.State.PAYMENT_CASH &&
             checkout.State != Checkout.State.CASHIER))
        {
            return false;
        }

        try
        {
            if (checkout.State == Checkout.State.CUSTOMER_HANDING_CASH ||
                checkout.State == Checkout.State.CUSTOMER_HANDING_CARD)
            {
                if (D3D11OpenXRBridgeProbe.TryGetDominantAimRay(out Ray paymentRay))
                {
                    MoneyPack money = null;
                    RaycastHit[] paymentHits = Physics.RaycastAll(
                        paymentRay,
                        10f,
                        Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Collide);
                    foreach (RaycastHit paymentHit in paymentHits)
                    {
                        if (paymentHit.collider == null)
                        {
                            continue;
                        }

                        money = paymentHit.collider.GetComponentInParent<MoneyPack>();
                        if (money != null)
                        {
                            break;
                        }
                    }

                    if (money == null)
                    {
                        MoneyPack[] paymentPacks = FindObjectsOfType<MoneyPack>(true);
                        float nearestPerpendicular = 0.35f;
                        foreach (MoneyPack candidate in paymentPacks)
                        {
                            if (candidate == null ||
                                !candidate.gameObject.activeInHierarchy)
                            {
                                continue;
                            }

                            Vector3 toCandidate =
                                candidate.transform.position - paymentRay.origin;
                            float alongRay =
                                Vector3.Dot(toCandidate, paymentRay.direction);
                            if (alongRay < 0f || alongRay > 10f)
                            {
                                continue;
                            }

                            float perpendicular = Vector3.Distance(
                                candidate.transform.position,
                                paymentRay.GetPoint(alongRay));
                            if (perpendicular <= nearestPerpendicular)
                            {
                                nearestPerpendicular = perpendicular;
                                money = candidate;
                            }
                        }
                    }

                    if (money != null)
                    {
                        checkout.m_CurrentMoney = money;
                    }
                }
                checkout.InteractWithCustomerPayment();
                if (!_openXrCheckoutPaymentLogged)
                {
                    _openXrCheckoutPaymentLogged = true;
                    Plugin.Logger.LogInfo(
                        "[CheckoutVR] dominant trigger invoked the native " +
                        "customer-payment handoff action.");
                }
                return true;
            }

            if (checkout.State == Checkout.State.PAYMENT_CASH ||
                checkout.State == Checkout.State.CASHIER)
            {
                if (!D3D11OpenXRBridgeProbe.TryGetDominantAimRay(out Ray changeRay))
                {
                    return false;
                }

                RaycastHit[] changeHits = Physics.RaycastAll(
                    changeRay,
                    10f,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Collide);
                MoneyPack change = null;
                foreach (RaycastHit changeHit in changeHits)
                {
                    if (changeHit.collider == null)
                    {
                        continue;
                    }

                    change = changeHit.collider.GetComponentInParent<MoneyPack>();
                    if (change != null)
                    {
                        break;
                    }
                }
                MoneyPack[] moneyPacks = FindObjectsOfType<MoneyPack>(true);
                float nearestPerpendicular = float.MaxValue;
                float nearestAlongRay = 0f;
                MoneyPack nearestChange = null;
                foreach (MoneyPack candidate in moneyPacks)
                {
                    if (candidate == null || !candidate.gameObject.activeInHierarchy)
                    {
                        continue;
                    }

                    Vector3 toCandidate = candidate.transform.position - changeRay.origin;
                    float alongRay = Vector3.Dot(toCandidate, changeRay.direction);
                    if (alongRay < 0f || alongRay > 10f)
                    {
                        continue;
                    }

                    float perpendicular = Vector3.Distance(
                        candidate.transform.position,
                        changeRay.GetPoint(alongRay));
                    if (perpendicular < nearestPerpendicular)
                    {
                        nearestPerpendicular = perpendicular;
                        nearestAlongRay = alongRay;
                        nearestChange = candidate;
                    }
                }
                if (change == null && nearestChange != null &&
                    nearestPerpendicular <= 0.35f)
                {
                    change = nearestChange;
                }
                if (change == null)
                {
                    return false;
                }

                checkout.m_CurrentMoney = change;
                checkout.InteractWithMoney(true);
                if (!_openXrCheckoutChangeLogged)
                {
                    _openXrCheckoutChangeLogged = true;
                    Plugin.Logger.LogInfo(
                        "[CheckoutVR] dominant trigger invoked the native " +
                        "add-to-change action.");
                }
                return true;
            }

            if (!D3D11OpenXRBridgeProbe.TryGetDominantAimRay(out Ray ray) ||
                !Physics.Raycast(
                    ray,
                    out RaycastHit hit,
                    checkout.m_MaxRaycastDistance_ForScanning,
                    checkout.m_ProductLayer,
                    QueryTriggerInteraction.Collide))
            {
                return true;
            }

            Product product = hit.collider == null
                ? null
                : hit.collider.GetComponentInParent<Product>();
            if (product == null || product.m_Checkout == null ||
                product.m_Checkout.Pointer != checkout.Checkout.Pointer)
            {
                return true;
            }

            if (repeatedHold &&
                product.Pointer == _openXrLastCheckoutScanProductPointer)
            {
                return true;
            }

            checkout.m_CurrentProduct = product;
            product.Scan();
            _openXrLastCheckoutScanProductPointer = product.Pointer;
            if (!_openXrCheckoutScanLogged)
            {
                _openXrCheckoutScanLogged = true;
                Plugin.Logger.LogInfo(
                    "[CheckoutVR] dominant trigger scanned the controller-hit " +
                    "Product directly during Checkout.State.SCANNING.");
            }
            return true;
        }
        catch (Exception exception)
        {
            bool paymentState =
                checkout.State == Checkout.State.CUSTOMER_HANDING_CASH ||
                checkout.State == Checkout.State.CUSTOMER_HANDING_CARD ||
                checkout.State == Checkout.State.PAYMENT_CASH;
            if (paymentState && !_openXrCheckoutPaymentFailureLogged)
            {
                _openXrCheckoutPaymentFailureLogged = true;
                Plugin.Logger.LogError(
                    $"[CheckoutVR] Customer-payment handoff failed: {exception}");
            }
            else if (!paymentState && !_openXrCheckoutScanFailureLogged)
            {
                _openXrCheckoutScanFailureLogged = true;
                Plugin.Logger.LogError(
                    $"[CheckoutVR] Direct product scan failed: {exception}");
            }
            return true;
        }
    }

    private static bool TryInvokeControllerCheckoutApproval()
    {
        PlayerInstance player =
            _localInteraction == null ? null : _localInteraction.PlayerInstance;
        CheckoutInteraction checkout =
            player == null ? null : player.CheckoutInteraction;
        if (checkout == null || !checkout.Enable || checkout.Checkout == null ||
            (checkout.State != Checkout.State.PAYMENT_CASH &&
             checkout.State != Checkout.State.PAYMENT_CREDIT_CARD &&
             checkout.State != Checkout.State.CASHIER))
        {
            return false;
        }

        try
        {
            Plugin.Logger.LogInfo(
                $"[CheckoutVR] right-primary context state={checkout.State}; " +
                "attempting native approval.");
            if (checkout.State == Checkout.State.PAYMENT_CREDIT_CARD)
            {
                PosTerminal terminal = checkout.m_CurrentPosTerminal;
                if (terminal == null &&
                    D3D11OpenXRBridgeProbe.TryGetDominantAimRay(out Ray ray))
                {
                    RaycastHit[] hits = Physics.RaycastAll(
                        ray,
                        10f,
                        Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Collide);
                    foreach (RaycastHit hit in hits)
                    {
                        if (hit.collider == null)
                        {
                            continue;
                        }

                        terminal = hit.collider.GetComponentInParent<PosTerminal>();
                        if (terminal != null)
                        {
                            break;
                        }
                    }
                }

                if (terminal == null)
                {
                    return false;
                }

                terminal.Approve();
            }
            else
            {
                checkout.OnApproveCheckout();
            }
            if (!_openXrCheckoutApproveLogged)
            {
                _openXrCheckoutApproveLogged = true;
                Plugin.Logger.LogInfo(
                    "[CheckoutVR] right primary button invoked the native " +
                    (checkout.State == Checkout.State.PAYMENT_CREDIT_CARD
                        ? "card-terminal approval action."
                        : "checkout approval action."));
            }
        }
        catch (Exception exception)
        {
            if (!_openXrCheckoutApproveFailureLogged)
            {
                _openXrCheckoutApproveFailureLogged = true;
                Plugin.Logger.LogError(
                    $"[CheckoutVR] Checkout approval failed: {exception}");
            }
        }

        return true;
    }

    private static bool TryOpenControllerPricingMenu()
    {
        try
        {
            IInteractable current = _localInteraction.CurrentInteractable;
            PriceTag priceTag = current == null
                ? null
                : current.TryCast<PriceTag>();
            if (priceTag == null || !priceTag.Enabled)
            {
                return false;
            }

            SettingPriceCanvas canvas =
                FindObjectOfType<SettingPriceCanvas>(true);
            if (canvas == null)
            {
                return false;
            }

            canvas.OpenMenu(priceTag);
            if (!_openXrPricingLogged)
            {
                _openXrPricingLogged = true;
                Plugin.Logger.LogInfo(
                    "[PricingVR] dominant-trigger price-tag selection opened " +
                    "the native SettingPriceCanvas.");
            }
            return true;
        }
        catch (Exception exception)
        {
            if (!_openXrPricingFailureLogged)
            {
                _openXrPricingFailureLogged = true;
                Plugin.Logger.LogError(
                    $"[PricingVR] Price-tag selection failed: {exception}");
            }
            return false;
        }
    }

    private static void ReleaseOpenXrInteractionUse()
    {
        _localInteraction.m_IsInteractionInputConsumed = false;
        PlayerInstance player = _localInteraction.PlayerInstance;
        BoxInteraction boxInteraction =
            player == null ? null : player.BoxInteraction;
        if (boxInteraction != null && boxInteraction.m_holdingUse)
        {
            boxInteraction.m_holdingUse = false;
            if (!_openXrBoxUseReleaseLogged)
            {
                _openXrBoxUseReleaseLogged = true;
                Plugin.Logger.LogInfo(
                    "[StockingVR] dominant-trigger release cleared " +
                    "BoxInteraction.m_holdingUse.");
            }
        }
        TrashbagInteraction trashbagInteraction =
            player == null ? null : player.TrashbagInteraction;
        if (trashbagInteraction != null && trashbagInteraction.Enable)
        {
            trashbagInteraction.OnUse(false);
            if (!_openXrTrashUseReleaseLogged)
            {
                _openXrTrashUseReleaseLogged = true;
                Plugin.Logger.LogInfo(
                    "[TrashVR] dominant-trigger release routed through " +
                    "TrashbagInteraction.OnUse(false).");
            }
        }
        MopInteraction mopInteraction =
            player == null ? null : FindObjectOfType<MopInteraction>(true);
        if (mopInteraction != null && mopInteraction.Enable &&
            mopInteraction.m_PlayerInstance != null &&
            player != null &&
            mopInteraction.m_PlayerInstance.Pointer == player.Pointer)
        {
            if (_openXrMopTarget != null)
            {
                _openXrMopTarget = null;
            }
            mopInteraction.OnUse(false);
        }
    }

    internal static void ApplyOpenXrBoxInteractionRay(
        BoxInteraction interaction)
    {
        PlayerInstance player =
            _localInteraction == null ? null : _localInteraction.PlayerInstance;
        if (interaction == null || player == null ||
            player.BoxInteraction == null ||
            interaction.Pointer != player.BoxInteraction.Pointer ||
            player.PlayerObjectHolder == null ||
            player.PlayerObjectHolder.CurrentObject == null ||
            interaction.m_Box == null ||
            !(interaction.m_IsBoxOpen || interaction.m_Box.IsOpen) ||
            !D3D11OpenXRBridgeProbe.TryGetDominantAimRay(out Ray ray))
        {
            return;
        }

        interaction.m_Ray = ray;
        if (!_openXrBoxAimLogged)
        {
            _openXrBoxAimLogged = true;
            Plugin.Logger.LogInfo(
                "[StockingVR] BoxInteraction.CheckForInteraction ray " +
                "redirected through the dominant-controller aim pose.");
        }
    }

    internal static bool TryBeginBoxInteractionRay(
        BoxInteraction interaction,
        out ControllerRayOverride state)
    {
        state = default;
        PlayerInstance player =
            _localInteraction == null ? null : _localInteraction.PlayerInstance;
        if (interaction == null || player == null ||
            player.BoxInteraction == null ||
            interaction.Pointer != player.BoxInteraction.Pointer ||
            player.PlayerObjectHolder == null ||
            player.PlayerObjectHolder.CurrentObject == null ||
            interaction.m_Box == null ||
            !(interaction.m_IsBoxOpen || interaction.m_Box.IsOpen) ||
            interaction.m_MainCamera == null ||
            !D3D11OpenXRBridgeProbe.TryGetDominantAimRay(out Ray ray))
        {
            return false;
        }

        Camera camera = interaction.m_MainCamera;
        state = new ControllerRayOverride(
            camera,
            camera.transform.position,
            camera.transform.rotation,
            true);
        camera.transform.SetPositionAndRotation(
            ray.origin,
            Quaternion.LookRotation(ray.direction, Vector3.up));

        // BoxInteraction rebuilds m_Ray from m_MainCamera inside its native
        // check methods. Seed the field too, then keep the camera redirected
        // until the check has completed.
        interaction.m_Ray = ray;
        return true;
    }

    internal static bool TryBeginBoxUpdateRay(
        BoxInteraction interaction,
        out ControllerRayOverride state)
    {
        state = default;
        PlayerInstance player =
            _localInteraction == null ? null : _localInteraction.PlayerInstance;
        if (interaction == null || player == null ||
            player.BoxInteraction == null ||
            interaction.Pointer != player.BoxInteraction.Pointer ||
            player.PlayerObjectHolder == null ||
            player.PlayerObjectHolder.CurrentObject == null ||
            interaction.m_Box == null || interaction.m_MainCamera == null ||
            !D3D11OpenXRBridgeProbe.TryGetDominantAimRay(out Ray ray))
        {
            return false;
        }

        Camera camera = interaction.m_MainCamera;
        state = new ControllerRayOverride(
            camera,
            camera.transform.position,
            camera.transform.rotation,
            true);
        camera.transform.SetPositionAndRotation(
            ray.origin,
            Quaternion.LookRotation(ray.direction, Vector3.up));
        interaction.m_Ray = ray;
        return true;
    }

    internal static void SetOpenXrToolWheel(
        bool pressed,
        Vector2 selection,
        bool available)
    {
        bool effectivePressed = available && pressed;
        bool risingEdge = effectivePressed && !_openXrToolWheelPressed;
        bool fallingEdge = !effectivePressed && _openXrToolWheelPressed;
        _openXrToolWheelPressed = effectivePressed;
        if (risingEdge)
        {
            _openXrToolWheelPressedAt = Time.unscaledTime;
        }

        try
        {
            if (!available)
            {
                CloseOpenXrToolWheel(false);
                _openXrToolWheelPressedAt = 0f;
                return;
            }

            bool holdReached = effectivePressed &&
                Time.unscaledTime - _openXrToolWheelPressedAt >=
                    EquipmentHoldThresholdSeconds;
            if (holdReached && !_openXrToolWheelOwnsVisibility)
            {
                _toolWheelController ??=
                    FindObjectOfType<__Project__.Scripts.UI.WeaponWheelController>(true);
                if (_toolWheelController == null ||
                    _toolWheelController.m_WeaponWheel == null)
                {
                    return;
                }

                _toolWheelInput =
                    _toolWheelController.m_WeaponWheel.GetComponent<
                        ShellanderGames.WeaponWheel.SgWeaponWheelInput>() ??
                    _toolWheelController.m_WeaponWheel.GetComponentInParent<
                        ShellanderGames.WeaponWheel.SgWeaponWheelInput>(true) ??
                    FindObjectOfType<
                        ShellanderGames.WeaponWheel.SgWeaponWheelInput>(true);
                if (_toolWheelInput != null)
                {
                    _toolWheelInputWasEnabled = _toolWheelInput.enabled;
                    _toolWheelInput.enabled = false;
                }
                _openXrToolWheelHasSelection = false;
                _toolWheelController.m_WeaponWheel.IsVisible = true;
                _openXrToolWheelOwnsVisibility = true;
                if (!_openXrToolWheelLogged)
                {
                    _openXrToolWheelLogged = true;
                    Plugin.Logger.LogInfo(
                        "[ToolWheelVR] left-secondary hold opened the game's " +
                        "tool wheel; selection=right-thumbstick; release=select.");
                }
            }

            if (_openXrToolWheelOwnsVisibility &&
                _toolWheelController != null &&
                _toolWheelController.m_WeaponWheel != null)
            {
                if (!_toolWheelController.m_WeaponWheel.IsVisible)
                {
                    _toolWheelController.m_WeaponWheel.IsVisible = true;
                }
                const float selectionDeadzone = 0.20f;
                if (selection.magnitude > selectionDeadzone)
                {
                    float angle = Mathf.Atan2(selection.x, selection.y) *
                        Mathf.Rad2Deg;
                    if (angle < 0f)
                    {
                        angle += 360f;
                    }
                    _toolWheelController.m_WeaponWheel.HighlightClosest(angle);
                    _openXrToolWheelHasSelection = true;
                }

                if (fallingEdge)
                {
                    CloseOpenXrToolWheel(true);
                }
            }

            if (fallingEdge)
            {
                _openXrToolWheelPressedAt = 0f;
            }
        }
        catch (Exception exception)
        {
            _openXrToolWheelOwnsVisibility = false;
            RestoreToolWheelInput();
            if (!_openXrToolWheelFailureLogged)
            {
                _openXrToolWheelFailureLogged = true;
                Plugin.Logger.LogError(
                    $"[ToolWheelVR] Controller tool-wheel mapping failed: {exception}");
            }
        }
    }

    private static void CloseOpenXrToolWheel(bool selectHighlighted)
    {
        if (!_openXrToolWheelOwnsVisibility || _toolWheelController == null ||
            _toolWheelController.m_WeaponWheel == null)
        {
            _openXrToolWheelOwnsVisibility = false;
            return;
        }

        if (selectHighlighted && _openXrToolWheelHasSelection)
        {
            _toolWheelController.m_WeaponWheel.SelectHighlighted();
        }
        _toolWheelController.m_WeaponWheel.IsVisible = false;
        _openXrToolWheelOwnsVisibility = false;
        _openXrToolWheelHasSelection = false;
        RestoreToolWheelInput();
    }

    private static void RestoreToolWheelInput()
    {
        if (_toolWheelInput != null)
        {
            _toolWheelInput.enabled = _toolWheelInputWasEnabled;
        }
        _toolWheelInput = null;
        _toolWheelInputWasEnabled = false;
    }

    internal static bool TryBeginControllerRay(
        PlayerInteraction interaction,
        out ControllerRayOverride state)
    {
        state = default;
        if (_localInteraction == null || interaction == null ||
            interaction != _localInteraction ||
            !D3D11OpenXRBridgeProbe.TryGetDominantAimRay(out Ray ray) ||
            interaction.m_MainCamera == null)
        {
            return false;
        }

        Camera camera = interaction.m_MainCamera;
        state = new ControllerRayOverride(
            camera,
            camera.transform.position,
            camera.transform.rotation,
            true);
        camera.transform.SetPositionAndRotation(
            ray.origin,
            Quaternion.LookRotation(ray.direction, Vector3.up));
        // ClickSimulate consumes the cached interaction ray rather than
        // necessarily re-running PlayerInteraction.Raycast immediately.
        // Keep that native field synchronized with the controller pose so
        // targets remain selectable while the trash bag is active.
        interaction.m_Ray = ray;
        return true;
    }

    internal static bool TryBeginTrashbagRay(
        TrashbagInteraction interaction,
        out TrashbagRayOverride state)
    {
        state = default;
        PlayerInstance player =
            _localInteraction == null ? null : _localInteraction.PlayerInstance;
        TrashbagInteraction localTrashbag =
            player == null ? null : player.TrashbagInteraction;
        if (interaction == null || localTrashbag == null ||
            interaction.Pointer != localTrashbag.Pointer ||
            !D3D11OpenXRBridgeProbe.TryGetDominantAimRay(out Ray ray))
        {
            return false;
        }

        // The trash component has used more than one camera across game builds
        // (main/tool camera). Redirect every camera field so both garbage and
        // trash-can checks use the controller ray, then restore them immediately
        // after CheckForInteraction returns.
        FieldInfo[] fields = interaction.GetType().GetFields(
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        var cameras = new System.Collections.Generic.List<Camera>();
        var positions = new System.Collections.Generic.List<Vector3>();
        var rotations = new System.Collections.Generic.List<Quaternion>();
        Quaternion aimRotation = Quaternion.LookRotation(ray.direction, Vector3.up);
        foreach (FieldInfo field in fields)
        {
            if (!typeof(Camera).IsAssignableFrom(field.FieldType))
            {
                continue;
            }

            Camera camera = field.GetValue(interaction) as Camera;
            if (camera == null || cameras.Contains(camera))
            {
                continue;
            }

            cameras.Add(camera);
            positions.Add(camera.transform.position);
            rotations.Add(camera.transform.rotation);
            camera.transform.SetPositionAndRotation(ray.origin, aimRotation);
        }

        if (cameras.Count == 0)
        {
            return false;
        }

        state = new TrashbagRayOverride(
            cameras.ToArray(), positions.ToArray(), rotations.ToArray(), true);
        return true;
    }

    internal static bool TryBeginOnlineOrderRay(
        OnlineOrderInteraction interaction,
        out TrashbagRayOverride state)
    {
        state = default;
        PlayerInstance player = _localInteraction?.PlayerInstance;
        if (interaction == null || player == null ||
            player.OnlineOrderInteraction == null ||
            interaction.Pointer != player.OnlineOrderInteraction.Pointer ||
            player.PlayerObjectHolder?.CurrentObject?.GetComponent<OrderPaperBag>() == null ||
            !D3D11OpenXRBridgeProbe.TryGetRightAimRay(out Ray ray))
        {
            return false;
        }

        var cameras = new System.Collections.Generic.List<Camera>(2);
        var positions = new System.Collections.Generic.List<Vector3>(2);
        var rotations = new System.Collections.Generic.List<Quaternion>(2);
        Quaternion aimRotation = Quaternion.LookRotation(ray.direction, Vector3.up);
        Camera[] sources = { interaction.m_MainCamera, interaction.m_ToolCamera };
        foreach (Camera camera in sources)
        {
            if (camera == null || cameras.Contains(camera))
            {
                continue;
            }
            cameras.Add(camera);
            positions.Add(camera.transform.position);
            rotations.Add(camera.transform.rotation);
            camera.transform.SetPositionAndRotation(ray.origin, aimRotation);
        }
        interaction.m_Ray = ray;
        state = new TrashbagRayOverride(
            cameras.ToArray(), positions.ToArray(), rotations.ToArray(),
            cameras.Count > 0);
        if (!_openXrOnlineOrderAimLogged)
        {
            _openXrOnlineOrderAimLogged = true;
            Plugin.Logger.LogInfo(
                $"[OnlineOrderVR] native product ray redirected through " +
                $"right-controller aim; cameras={cameras.Count}.");
        }
        return true;
    }

    internal static bool TryBeginMopInteractionRay(
        MopInteraction interaction,
        out ControllerRayOverride state)
    {
        state = default;
        PlayerInstance player =
            _localInteraction == null ? null : _localInteraction.PlayerInstance;
        if (interaction == null || player == null ||
            interaction.m_PlayerInstance == null ||
            interaction.m_PlayerInstance.Pointer != player.Pointer ||
            !interaction.Enable || interaction.m_MainCamera == null ||
            !D3D11OpenXRBridgeProbe.TryGetDominantAimRay(out Ray ray))
        {
            return false;
        }

        Camera camera = interaction.m_MainCamera;
        state = new ControllerRayOverride(
            camera,
            camera.transform.position,
            camera.transform.rotation,
            true);
        camera.transform.SetPositionAndRotation(
            ray.origin,
            Quaternion.LookRotation(ray.direction, Vector3.up));
        return true;
    }

    internal static bool TryBeginCrateInteractionRay(
        CrateInteraction interaction,
        out ControllerRayOverride state)
    {
        state = default;
        PlayerInstance player =
            _localInteraction == null ? null : _localInteraction.PlayerInstance;
        if (interaction == null || player == null ||
            interaction.m_PlayerInstance == null ||
            interaction.m_PlayerInstance.Pointer != player.Pointer ||
            !interaction.Enable || interaction.m_Crate == null ||
            !interaction.m_Crate.IsEnabled ||
            interaction.m_MainCamera == null ||
            !D3D11OpenXRBridgeProbe.TryGetDominantAimRay(out Ray ray))
        {
            return false;
        }

        Camera camera = interaction.m_MainCamera;
        state = new ControllerRayOverride(
            camera,
            camera.transform.position,
            camera.transform.rotation,
            true);
        camera.transform.SetPositionAndRotation(
            ray.origin,
            Quaternion.LookRotation(ray.direction, Vector3.up));
        interaction.m_Ray = ray;

        if (!_openXrCrateAimLogged)
        {
            _openXrCrateAimLogged = true;
            Plugin.Logger.LogInfo(
                "[CrateVR] CrateInteraction.CheckForInteraction ray " +
                "redirected through the dominant-controller aim pose.");
        }
        return true;
    }

    internal static bool TryBeginScannerInteractionRay(
        ScannerInteraction interaction,
        out ControllerRayOverride state)
    {
        state = default;
        PlayerInstance player =
            _localInteraction == null ? null : _localInteraction.PlayerInstance;
        if (interaction == null || player == null ||
            player.ScannerInteraction == null ||
            interaction.Pointer != player.ScannerInteraction.Pointer ||
            !interaction.Enable || interaction.m_TabletDevice == null ||
            !interaction.m_TabletDevice.m_IsOpen ||
            interaction.m_MainCamera == null ||
            !D3D11OpenXRBridgeProbe.TryGetDominantAimRay(out Ray ray))
        {
            return false;
        }

        Camera camera = interaction.m_MainCamera;
        state = new ControllerRayOverride(
            camera,
            camera.transform.position,
            camera.transform.rotation,
            true);
        camera.transform.SetPositionAndRotation(
            ray.origin,
            Quaternion.LookRotation(ray.direction, Vector3.up));
        interaction.m_Ray = ray;

        if (!_openXrScannerAimLogged)
        {
            _openXrScannerAimLogged = true;
            Plugin.Logger.LogInfo(
                "[TabletVR] ScannerInteraction.CheckForInteraction ray " +
                "redirected through the dominant-controller aim pose.");
        }
        return true;
    }

    internal static bool TryBeginPaintBucketInteractionRay(
        __Project__.Scripts.Interaction.BucketInteraction interaction,
        out ControllerRayOverride state)
    {
        state = default;
        PlayerInstance player = _localInteraction?.PlayerInstance;
        if (interaction == null || player == null ||
            player.BucketInteraction == null ||
            interaction.Pointer != player.BucketInteraction.Pointer ||
            !interaction.Enable || interaction.selectedBucket == null ||
            interaction.m_MainCamera == null ||
            !D3D11OpenXRBridgeProbe.TryGetDominantAimRay(out Ray ray))
        {
            return false;
        }

        Camera camera = interaction.m_MainCamera;
        state = new ControllerRayOverride(
            camera,
            camera.transform.position,
            camera.transform.rotation,
            true);
        camera.transform.SetPositionAndRotation(
            ray.origin,
            Quaternion.LookRotation(ray.direction, Vector3.up));
        interaction.m_Ray = ray;

        return true;
    }

    internal static bool TryBeginSkateboardInteractionRay(
        SkateboardInteraction interaction,
        out ControllerRayOverride state)
    {
        state = default;
        if (interaction == null || _skateboardInteraction == null ||
            interaction.Pointer != _skateboardInteraction.Pointer ||
            interaction.m_MainCamera == null ||
            !D3D11OpenXRBridgeProbe.TryGetDominantAimRay(out Ray ray))
        {
            return false;
        }

        Camera camera = interaction.m_MainCamera;
        state = new ControllerRayOverride(
            camera,
            camera.transform.position,
            camera.transform.rotation,
            true);
        camera.transform.SetPositionAndRotation(
            ray.origin,
            Quaternion.LookRotation(ray.direction, Vector3.up));
        interaction.m_Ray = ray;

        return true;
    }

    internal static bool TryBeginSkateboardControls(
        SkateboardController skateboard,
        out SkateboardMoveOverride state)
    {
        state = default;
        if (!_openXrSkateboardControlsAvailable || skateboard == null ||
            _openXrSkateboardController == null ||
            skateboard.Pointer != _openXrSkateboardController.Pointer ||
            skateboard.m_InputActions == null)
        {
            return false;
        }

        InputActions input = skateboard.m_InputActions;
        state = new SkateboardMoveOverride(
            input,
            input.Move,
            input.m_AnalogMovement,
            true);
        Vector2 move = _openXrSkateboardMove;
        if (move.y >= 0f &&
            Time.unscaledTime < _skateboardPhysicalDriveUntil)
        {
            move.y = 1f;
        }
        input.MoveInput(move);
        input.m_AnalogMovement = true;

        return true;
    }

    internal static void EndSkateboardControls(SkateboardMoveOverride state)
    {
        if (!state.Applied || state.Input == null)
        {
            return;
        }

        state.Input.MoveInput(state.OriginalMove);
        state.Input.m_AnalogMovement = state.OriginalAnalogMovement;
    }

    private static void LogOpenXrSkateboardFailure(
        string action,
        Exception exception)
    {
        if (_openXrSkateboardFailureLogged)
        {
            return;
        }
        _openXrSkateboardFailureLogged = true;
        Plugin.Logger.LogError(
            $"[VehicleVR] Failed to {action} for skateboard: {exception}");
    }

    internal static void EndTrashbagRay(TrashbagRayOverride state)
    {
        if (!state.Applied || state.Cameras == null)
        {
            return;
        }

        for (int i = 0; i < state.Cameras.Length; i++)
        {
            Camera camera = state.Cameras[i];
            if (camera != null)
            {
                camera.transform.SetPositionAndRotation(
                    state.Positions[i], state.Rotations[i]);
            }
        }
    }

    internal static void EndControllerRay(ControllerRayOverride state)
    {
        if (!state.Applied || state.Camera == null)
        {
            return;
        }

        state.Camera.transform.SetPositionAndRotation(
            state.OriginalPosition,
            state.OriginalRotation);
    }

    internal static bool TryBeginPlacementRay(
        PlayerObjectHolder holder,
        out ControllerRayOverride state)
    {
        state = default;
        if (_localInteraction == null || holder == null ||
            holder.m_PlayerInstance == null ||
            _localInteraction.PlayerInstance == null ||
            holder.m_PlayerInstance.Pointer !=
                _localInteraction.PlayerInstance.Pointer ||
            !holder.PlacingMode || holder.m_Camera == null ||
            !D3D11OpenXRBridgeProbe.TryGetDominantAimRay(out Ray ray))
        {
            return false;
        }

        Camera camera = holder.m_Camera;
        state = new ControllerRayOverride(
            camera,
            camera.transform.position,
            camera.transform.rotation,
            true);
        camera.transform.SetPositionAndRotation(
            ray.origin,
            Quaternion.LookRotation(ray.direction, Vector3.up));

        if (!_openXrPlacementRayLogged)
        {
            _openXrPlacementRayLogged = true;
            Plugin.Logger.LogInfo(
                "[PlacementVR] PlayerObjectHolder placing ray redirected " +
                "through the dominant-controller aim pose.");
        }
        return true;
    }

    internal static bool TryBeginFurniturePlacementRay(
        FurniturePlacer placer,
        out ControllerRayOverride state)
    {
        state = default;
        PlayerInstance player =
            _localInteraction == null ? null : _localInteraction.PlayerInstance;
        if (placer == null || player == null ||
            placer.OwnPlayerInstance == null ||
            placer.OwnPlayerInstance.Pointer != player.Pointer ||
            !placer.PlacingMode || placer.m_Camera == null ||
            !D3D11OpenXRBridgeProbe.TryGetDominantAimRay(out Ray ray))
        {
            return false;
        }

        Camera camera = placer.m_Camera;
        state = new ControllerRayOverride(
            camera,
            camera.transform.position,
            camera.transform.rotation,
            true);
        camera.transform.SetPositionAndRotation(
            ray.origin,
            Quaternion.LookRotation(ray.direction, Vector3.up));
        placer.m_Ray = ray;

        if (!_openXrPlacementRayLogged)
        {
            _openXrPlacementRayLogged = true;
            Plugin.Logger.LogInfo(
                "[PlacementVR] FurniturePlacer placing ray redirected " +
                "through the dominant-controller aim pose.");
        }
        return true;
    }

    internal static bool TryBeginCheckoutRay(
        CheckoutInteraction interaction,
        out ControllerRayOverride state)
    {
        state = default;
        PlayerInstance player =
            _localInteraction == null ? null : _localInteraction.PlayerInstance;
        if (interaction == null || player == null ||
            player.CheckoutInteraction == null ||
            interaction.Pointer != player.CheckoutInteraction.Pointer ||
            !interaction.Enable || interaction.m_MainCamera == null ||
            !D3D11OpenXRBridgeProbe.TryGetDominantAimRay(out Ray ray))
        {
            return false;
        }

        Camera camera = interaction.m_MainCamera;
        state = new ControllerRayOverride(
            camera,
            camera.transform.position,
            camera.transform.rotation,
            true);
        camera.transform.SetPositionAndRotation(
            ray.origin,
            Quaternion.LookRotation(ray.direction, Vector3.up));
        interaction.m_Ray = ray;

        if (!_openXrCheckoutAimLogged)
        {
            _openXrCheckoutAimLogged = true;
            Plugin.Logger.LogInfo(
                "[CheckoutVR] checkout product ray redirected through " +
                "the dominant-controller aim pose.");
        }
        return true;
    }

    internal readonly struct ControllerRayOverride
    {
        public ControllerRayOverride(
            Camera camera,
            Vector3 originalPosition,
            Quaternion originalRotation,
            bool applied)
        {
            Camera = camera;
            OriginalPosition = originalPosition;
            OriginalRotation = originalRotation;
            Applied = applied;
        }

        public Camera Camera { get; }
        public Vector3 OriginalPosition { get; }
        public Quaternion OriginalRotation { get; }
        public bool Applied { get; }
    }

    internal readonly struct SkateboardMoveOverride
    {
        public SkateboardMoveOverride(
            InputActions input,
            Vector2 originalMove,
            bool originalAnalogMovement,
            bool applied)
        {
            Input = input;
            OriginalMove = originalMove;
            OriginalAnalogMovement = originalAnalogMovement;
            Applied = applied;
        }

        public InputActions Input { get; }
        public Vector2 OriginalMove { get; }
        public bool OriginalAnalogMovement { get; }
        public bool Applied { get; }
    }

    internal readonly struct TrashbagRayOverride
    {
        public TrashbagRayOverride(
            Camera[] cameras,
            Vector3[] positions,
            Quaternion[] rotations,
            bool applied)
        {
            Cameras = cameras;
            Positions = positions;
            Rotations = rotations;
            Applied = applied;
        }

        public Camera[] Cameras { get; }
        public Vector3[] Positions { get; }
        public Quaternion[] Rotations { get; }
        public bool Applied { get; }
    }

    internal static bool TryBeginOpenXrMove(
        FirstPersonController controller,
        out OpenXrMoveOverride state)
    {
        state = default;
        if (!_openXrLocomotionAvailable || _localController == null ||
            controller == null || controller.Pointer != _localController.Pointer ||
            !controller.MovementInteraction)
        {
            return false;
        }

        InputActions input = controller.m_InputActions;
        if (input == null)
        {
            return false;
        }

        Vector3 headForward = _openXrHeadRotation * Vector3.forward;
        headForward.y = 0f;
        if (headForward.sqrMagnitude < 0.0001f)
        {
            return false;
        }
        headForward.Normalize();
        Vector3 headRight = Vector3.Cross(Vector3.up, headForward).normalized;
        Vector3 desiredWorld =
            headRight * _openXrMove.x + headForward * _openXrMove.y;
        Vector3 desiredLocal =
            Quaternion.Inverse(controller.transform.rotation) * desiredWorld;
        Vector2 injectedMove = new Vector2(desiredLocal.x, desiredLocal.z);

        state = new OpenXrMoveOverride(
            controller,
            input,
            input.Move,
            input.m_AnalogMovement,
            input.m_Sprint,
            input.m_gamepadSprint,
            controller.MoveSpeed,
            _openXrSprint,
            true);
        input.MoveInput(injectedMove);
        input.m_AnalogMovement = true;
        input.m_Sprint = _openXrSprint || state.OriginalSprint;
        if (state.MoveSpeedOverridden)
        {
            controller.MoveSpeed = controller.SprintSpeed;
        }

        if (_openXrSprint && !_openXrSprintLogged)
        {
            _openXrSprintLogged = true;
            Plugin.Logger.LogInfo(
                "[SprintVR] source=left-thumbstick-click; " +
                $"route=MoveSpeed promotion ({state.OriginalMoveSpeed:F2}->" +
                $"{controller.SprintSpeed:F2}) plus InputActions.m_Sprint; " +
                "mode=hold; unity-last-input-device-independent=true.");
        }

        if (!_openXrLocomotionLogged)
        {
            _openXrLocomotionLogged = true;
            Plugin.Logger.LogInfo(
                $"[Locomotion] firstMove={injectedMove}; " +
                "source=left-thumbstick; space=hmd-yaw; " +
                "route=InputActions.MoveInput; originalInputRestored=true.");
        }
        return true;
    }

    internal static void EndOpenXrMove(OpenXrMoveOverride state)
    {
        if (!state.Applied || state.Input == null)
        {
            return;
        }
        state.Input.MoveInput(state.OriginalMove);
        state.Input.m_AnalogMovement = state.OriginalAnalogMovement;
        state.Input.m_Sprint = state.OriginalSprint;
        state.Input.m_gamepadSprint = state.OriginalGamepadSprint;
        if (state.MoveSpeedOverridden && state.Controller != null)
        {
            state.Controller.MoveSpeed = state.OriginalMoveSpeed;
        }
    }

    internal readonly struct OpenXrMoveOverride
    {
        public OpenXrMoveOverride(
            FirstPersonController controller,
            InputActions input,
            Vector2 originalMove,
            bool originalAnalogMovement,
            bool originalSprint,
            bool originalGamepadSprint,
            float originalMoveSpeed,
            bool moveSpeedOverridden,
            bool applied)
        {
            Controller = controller;
            Input = input;
            OriginalMove = originalMove;
            OriginalAnalogMovement = originalAnalogMovement;
            OriginalSprint = originalSprint;
            OriginalGamepadSprint = originalGamepadSprint;
            OriginalMoveSpeed = originalMoveSpeed;
            MoveSpeedOverridden = moveSpeedOverridden;
            Applied = applied;
        }

        public FirstPersonController Controller { get; }
        public InputActions Input { get; }
        public Vector2 OriginalMove { get; }
        public bool OriginalAnalogMovement { get; }
        public bool OriginalSprint { get; }
        public bool OriginalGamepadSprint { get; }
        public float OriginalMoveSpeed { get; }
        public bool MoveSpeedOverridden { get; }
        public bool Applied { get; }
    }

    private static void ResolveLocalPlayer()
    {
        try
        {
            PlayerManager manager = FindObjectOfType<PlayerManager>(true);
            PlayerInstance localPlayer = manager == null ? null : manager.LocalPlayer;
            FirstPersonController controller =
                localPlayer == null ? null : localPlayer.FirstPersonController;
            GameObject cameraTarget =
                controller == null ? null : controller.CinemachineCameraTarget;

            if (controller == null || cameraTarget == null)
            {
                Plugin.Logger.LogWarning(
                    "[GameplayVR] Waiting for PlayerManager.LocalPlayer camera target.");
                return;
            }

            _localController = controller;
            _localInteraction = localPlayer.PlayerInteraction;
            _skateboardInteraction =
                localPlayer.GetComponent<SkateboardInteraction>();
            _toolWheelController =
                FindObjectOfType<__Project__.Scripts.UI.WeaponWheelController>(true);
            _viewBase = cameraTarget.transform;
            ++_bindingVersion;

            Plugin.Logger.LogInfo(
                $"[GameplayVR] localPlayer='{GetHierarchyPath(localPlayer.transform)}'; " +
                $"controller='{GetHierarchyPath(controller.transform)}'; " +
                $"viewBase='{GetHierarchyPath(_viewBase)}'; bindingVersion={_bindingVersion}.");
            Plugin.Logger.LogInfo(
                $"[GameplayVR] cameraInteraction={controller.CameraInteraction}; " +
                $"movementInteraction={controller.MovementInteraction}.");
            Plugin.Logger.LogInfo("[GameplayVR] desktopCameraRotationSuppressed=true");
        }
        catch (Exception exception)
        {
            Plugin.Logger.LogError($"[GameplayVR] Local-player binding failed: {exception}");
        }
    }

    private static void ClearBinding()
    {
        // Unity's overloaded null comparison reports scene-destroyed objects as
        // null while their IL2CPP managed wrappers still remain referenced. Use
        // managed-reference checks here so leaving gameplay cannot return before
        // the stale PlayerInteraction wrapper and all input ownership are cleared.
        if (_localController is null &&
            _localInteraction is null &&
            _viewBase is null)
        {
            return;
        }

        try { _onlineOrderRightTakeTarget?.OnTake(false); }
        catch (Exception exception)
        {
            Plugin.Logger.LogWarning($"[OnlineOrderVR] grab release on unbind failed: {exception.Message}");
        }
        try { _onlineOrderRightPlaceTarget?.OnUse(false); }
        catch (Exception exception)
        {
            Plugin.Logger.LogWarning($"[OnlineOrderVR] place/bin release on unbind failed: {exception.Message}");
        }
        try { _onlineOrderLeftUseTarget?.OnUse(false); }
        catch (Exception exception)
        {
            Plugin.Logger.LogWarning($"[OnlineOrderVR] remove release on unbind failed: {exception.Message}");
        }
        // The gameplay scene has already unloaded here. Its IL2CPP component
        // wrappers can remain managed references while their native objects are
        // destroyed, so PlayerInteraction.PlayerInstance is no longer safe to
        // read. The vehicle and its callbacks were destroyed with the scene;
        // reset only the mod's cached output state.
        ReleaseOpenXrVehicleOutputs(null);
        _onlineOrderRightTakeTarget = null;
        _onlineOrderRightPlaceTarget = null;
        _onlineOrderLeftUseTarget = null;
        _onlineOrderRightUseSuppressUntilRelease = false;
        _onlineOrderRightTriggerPressed = false;
        _onlineOrderLeftTriggerPressed = false;
        _openXrOnlineOrderAimLogged = false;

        _localController = null;
        _localInteraction = null;
        _skateboardInteraction = null;
        _viewBase = null;
        _suppressionObserved = false;
        _openXrMove = Vector2.zero;
        _openXrLocomotionAvailable = false;
        _openXrLocomotionLogged = false;
        _openXrSprint = false;
        _openXrSprintLogged = false;
        _openXrJumpPressed = false;
        _openXrJumpLogged = false;
        _openXrJumpFailureLogged = false;
        _openXrCheckoutApproveLogged = false;
        _openXrCheckoutApproveFailureLogged = false;
        _openXrCheckoutOpenClosePressed = false;
        _openXrCheckoutOpenCloseOwnsButton = false;
        _openXrCheckoutOpenClosePressedAt = 0f;
        _openXrCheckoutOpenCloseInteraction = null;
        _openXrCheckoutOpenCloseTarget = null;
        _openXrCheckoutOpenCloseFailureLogged = false;
        _openXrDropPressed = false;
        _openXrDropLogged = false;
        _openXrDropFailureLogged = false;
        _openXrTabletAddPressed = false;
        _openXrTabletRemovePressed = false;
        _openXrTabletPurchasePressed = false;
        _openXrTabletAddLogged = false;
        _openXrTabletRemoveLogged = false;
        _openXrTabletPurchaseLogged = false;
        _openXrTabletFailureLogged = false;
        _openXrScannerMultiplePressed = false;
        _openXrScannerMultipleOwnsGrip = false;
        _openXrScannerMultipleLogged = false;
        _openXrScannerMultipleQuantityLogged = false;
        _openXrScannerMultipleRemoveLogged = false;
        _openXrScannerMultipleFailureLogged = false;
        _openXrScannerAimLogged = false;
        _openXrPlacementRayLogged = false;
        _openXrThrowPressed = false;
        _openXrThrowLogged = false;
        _openXrThrowFailureLogged = false;
        _openXrTakePressed = false;
        _openXrTakeLogged = false;
        _openXrTakeFailureLogged = false;
        _openXrRotatePressed = false;
        _openXrRotateMode = false;
        _openXrRotateStickArmed = true;
        _openXrNextRotateAt = 0f;
        _openXrRotateLogged = false;
        _openXrRotateFailureLogged = false;
        _openXrOpenClosePressed = false;
        _openXrOpenCloseUseHeld = false;
        _openXrOpenCloseLogged = false;
        _openXrOpenCloseFailureLogged = false;
        _openXrPausePressed = false;
        _openXrPauseLogged = false;
        _openXrPauseFailureLogged = false;
        _openXrBackLogged = false;
        _openXrBackFailureLogged = false;
        _openXrFinishDayPressed = false;
        _openXrFinishDayLogged = false;
        _openXrFinishDayFailureLogged = false;
        _openXrTakeBackMoneyPressed = false;
        _openXrTakeBackMoneyLogged = false;
        _openXrTakeBackMoneyFailureLogged = false;
        _openXrTurnLogged = false;
        _openXrTurnMode = VrSettingsMenu.VrTurnMode.Smooth;
        _openXrSnapTurnArmed = true;
        _openXrInteractionPressed = false;
        _openXrInteractionLogged = false;
        _openXrInteractionReleaseLogged = false;
        _openXrPricingLogged = false;
        _openXrPricingFailureLogged = false;
        _openXrBoxUseReleaseLogged = false;
        _openXrTrashUseReleaseLogged = false;
        _openXrTrashBackLogged = false;
        _openXrMopTarget = null;
        _openXrCrateAimLogged = false;
        _openXrWholesaleRightStickPressed = false;
        _openXrWholesaleSoloCandidate = false;
        _openXrWholesaleFailureLogged = false;
        _openXrVehicleYPressed = false;
        _openXrVehicleAPressed = false;
        _openXrVehicleXPressed = false;
        _openXrVehicleLeftGripPressed = false;
        _openXrVehicleRightGripPressed = false;
        _openXrVehicleRightStickPressed = false;
        _openXrVehicleFailureLogged = false;
        RestoreSedanSteeringWheelVisual();
        _physicalSteeringVehiclePointer = IntPtr.Zero;
        _physicalSteeringVehicleRoot = null;
        _physicalSteeringHandlebar = null;
        _sedanSteeringWheel = null;
        _physicalSteeringGrabActive = false;
        _physicalSteeringInitialSpan = Vector3.zero;
        _physicalSteeringAxis = Vector3.zero;
        _physicalSteeringInitialValue = 0f;
        _openXrSkateboardMove = Vector2.zero;
        _openXrSkateboardControlsAvailable = false;
        _openXrSkateboardFailureLogged = false;
        _openXrSkateboardController = null;
        ResetOpenXrSkateboardGestures();
        _skateboardViewPoseValid = false;
        _skateboardSmoothedViewPosition = Vector3.zero;
        _skateboardSmoothedViewRotation = Quaternion.identity;
        _vehicleCameraKindPointer = IntPtr.Zero;
        _vehicleCameraKind = VehicleCameraKind.None;
        _openXrBoxAimLogged = false;
        _openXrCheckoutAimLogged = false;
        _openXrCheckoutScanLogged = false;
        _openXrCheckoutScanFailureLogged = false;
        _openXrNextCheckoutScanAt = 0f;
        _openXrLastCheckoutScanProductPointer = IntPtr.Zero;
        _openXrCheckoutPaymentLogged = false;
        _openXrCheckoutPaymentFailureLogged = false;
        _openXrCheckoutChangeLogged = false;
        CloseOpenXrToolWheel(false);
        _toolWheelController = null;
        _toolWheelInput = null;
        _toolWheelInputWasEnabled = false;
        _openXrToolWheelPressed = false;
        _openXrToolWheelPressedAt = 0f;
        _openXrToolWheelHasSelection = false;
        _openXrToolWheelLogged = false;
        _openXrToolWheelFailureLogged = false;
        ++_bindingVersion;
        Plugin.Logger.LogInfo("[GameplayVR] Local-player binding cleared.");
    }

    private static string GetHierarchyPath(Transform transform)
    {
        if (transform == null)
        {
            return "<null>";
        }

        string path = transform.name;
        while (transform.parent != null)
        {
            transform = transform.parent;
            path = transform.name + "/" + path;
        }
        return path;
    }
}

internal static class GridTutorialPopupGuard
{
    private static IntPtr _shownPointer;
    private static IntPtr _permittedPointer;
    private static bool _blockedCloseLogged;

    internal static void ObserveShow(
        __Project__.Scripts.UI.Popups.GridSystemInfoCanvas canvas,
        bool show)
    {
        if (canvas == null)
        {
            return;
        }

        IntPtr pointer = canvas.Pointer;
        if (show)
        {
            _shownPointer = pointer;
            _permittedPointer = IntPtr.Zero;
            _blockedCloseLogged = false;
        }
        else if (_permittedPointer == pointer)
        {
            _shownPointer = IntPtr.Zero;
            _permittedPointer = IntPtr.Zero;
        }
    }

    internal static __Project__.Scripts.UI.Popups.GridSystemInfoCanvas
        PermitControllerClick(GameObject target)
    {
        if (target == null)
        {
            return null;
        }

        __Project__.Scripts.UI.Popups.GridSystemInfoCanvas canvas =
            target.GetComponentInParent<
                __Project__.Scripts.UI.Popups.GridSystemInfoCanvas>(true);
        UnityEngine.UI.Button button =
            target.GetComponentInParent<UnityEngine.UI.Button>(true);
        if (canvas != null && button != null && canvas.m_OkayButton != null &&
            button.Pointer == canvas.m_OkayButton.Pointer)
        {
            _permittedPointer = canvas.Pointer;
            return canvas;
        }
        return null;
    }

    internal static bool AllowClose(
        __Project__.Scripts.UI.Popups.GridSystemInfoCanvas canvas)
    {
        if (canvas == null)
        {
            return true;
        }

        IntPtr pointer = canvas.Pointer;
        bool guarded = pointer != IntPtr.Zero && pointer == _shownPointer;
        bool permitted = pointer != IntPtr.Zero && pointer == _permittedPointer;
        if (!guarded || permitted)
        {
            return true;
        }

        if (!_blockedCloseLogged)
        {
            _blockedCloseLogged = true;
            Plugin.Logger.LogInfo(
                "[TutorialVR] blocked automatic GridSystemInfoCanvas close; " +
                "waiting for an explicit controller OK click.");
        }
        return false;
    }
}

[HarmonyPatch(
    typeof(__Project__.Scripts.UI.Popups.GridSystemInfoCanvas),
    "set_Show")]
internal static class GridTutorialShowPatch
{
    private static bool Prefix(
        __Project__.Scripts.UI.Popups.GridSystemInfoCanvas __instance,
        bool value)
    {
        if (!value && !GridTutorialPopupGuard.AllowClose(__instance))
        {
            return false;
        }
        GridTutorialPopupGuard.ObserveShow(__instance, value);
        return true;
    }
}

[HarmonyPatch(typeof(PlayerInteraction), "Update")]
internal static class PlayerInteractionUpdatePatch
{
    private static void Prefix(
        PlayerInteraction __instance,
        out GameplayVrBinding.ControllerRayOverride __state)
    {
        GameplayVrBinding.TryBeginControllerRay(__instance, out __state);
    }

    private static void Postfix(
        GameplayVrBinding.ControllerRayOverride __state)
    {
        GameplayVrBinding.EndControllerRay(__state);
    }
}

[HarmonyPatch(typeof(BoxInteraction), "Update")]
internal static class BoxInteractionUpdateRayPatch
{
    private static void Prefix(
        BoxInteraction __instance,
        out GameplayVrBinding.ControllerRayOverride __state)
    {
        GameplayVrBinding.TryBeginBoxUpdateRay(__instance, out __state);
    }

    private static void Postfix(
        GameplayVrBinding.ControllerRayOverride __state)
    {
        GameplayVrBinding.EndControllerRay(__state);
    }
}

[HarmonyPatch(typeof(EscapeMenuManager), nameof(EscapeMenuManager.Settings))]
internal static class EscapeMenuSettingsTransitionPatch
{
    private static bool _firstTransitionLogged;

    private static void Postfix(EscapeMenuManager __instance)
    {
        try
        {
            if (__instance == null || !__instance.IsPauseMenuOpened)
            {
                return;
            }

            bool settingsOpened =
                (__instance.settingsMenu != null &&
                    __instance.settingsMenu.Enable) ||
                (__instance.xboxSettingsMenu != null &&
                    __instance.xboxSettingsMenu.Enable);
            if (!settingsOpened)
            {
                return;
            }

            // This is the same native transition the player currently performs
            // manually to reveal the correctly sized captured Settings screen.
            __instance.Continue();
            if (!_firstTransitionLogged)
            {
                _firstTransitionLogged = true;
                Plugin.Logger.LogInfo(
                    "[SettingsVR] Settings opened; native Pause layer " +
                    "closed so the existing captured Settings screen is used.");
            }
        }
        catch (Exception exception)
        {
            Plugin.Logger.LogError(
                $"[SettingsVR] Pause-to-Settings transition failed: {exception}");
        }
    }
}

[HarmonyPatch(typeof(SettingPriceCanvas), nameof(SettingPriceCanvas.OpenMenu))]
internal static class SettingPriceCanvasOpenMenuPatch
{
    private static void Postfix(SettingPriceCanvas __instance)
    {
        try
        {
            if (__instance != null)
            {
                // Reuse the game's own connected keypad and price-input path.
                // It is normally hidden unless a conventional gamepad is active.
                __instance.SwitchNumpad(true);
            }
        }
        catch (Exception exception)
        {
            Plugin.Logger.LogError(
                $"[PricingVR] Native numpad activation failed: {exception}");
        }
    }
}

[HarmonyPatch(typeof(PlayerObjectHolder), "PlacingRaycast")]
internal static class PlayerObjectHolderPlacingRaycastPatch
{
    private static void Prefix(
        PlayerObjectHolder __instance,
        out GameplayVrBinding.ControllerRayOverride __state)
    {
        GameplayVrBinding.TryBeginPlacementRay(__instance, out __state);
    }

    private static void Postfix(
        GameplayVrBinding.ControllerRayOverride __state)
    {
        GameplayVrBinding.EndControllerRay(__state);
    }
}

[HarmonyPatch(typeof(FurniturePlacer), "PlacingRaycast")]
internal static class FurniturePlacerPlacingRaycastPatch
{
    private static void Prefix(
        FurniturePlacer __instance,
        out GameplayVrBinding.ControllerRayOverride __state)
    {
        GameplayVrBinding.TryBeginFurniturePlacementRay(
            __instance, out __state);
    }

    private static void Postfix(
        GameplayVrBinding.ControllerRayOverride __state)
    {
        GameplayVrBinding.EndControllerRay(__state);
    }
}

[HarmonyPatch(typeof(BoxInteraction), "CheckForInteraction")]
internal static class BoxInteractionRayPatch
{
    private static void Prefix(
        BoxInteraction __instance,
        out GameplayVrBinding.ControllerRayOverride __state)
    {
        GameplayVrBinding.TryBeginBoxInteractionRay(__instance, out __state);
    }

    private static void Postfix(
        GameplayVrBinding.ControllerRayOverride __state)
    {
        GameplayVrBinding.EndControllerRay(__state);
    }
}

[HarmonyPatch(typeof(OnlineOrderInteraction), nameof(OnlineOrderInteraction.OnUse))]
internal static class OnlineOrderUseRayPatch
{
    private static void Prefix(
        OnlineOrderInteraction __instance, bool __0,
        out GameplayVrBinding.TrashbagRayOverride __state)
    {
        GameplayVrBinding.TryBeginOnlineOrderRay(__instance, out __state);
        GameplayVrBinding.LogNativeOnlineOrderAction(__instance, "use", __0);
    }

    private static void Postfix(GameplayVrBinding.TrashbagRayOverride __state)
    {
        GameplayVrBinding.EndTrashbagRay(__state);
    }
}

[HarmonyPatch(typeof(OnlineOrderInteraction), nameof(OnlineOrderInteraction.OnTake))]
internal static class OnlineOrderTakeRayPatch
{
    private static void Prefix(
        OnlineOrderInteraction __instance, bool __0,
        out GameplayVrBinding.TrashbagRayOverride __state)
    {
        GameplayVrBinding.TryBeginOnlineOrderRay(__instance, out __state);
        GameplayVrBinding.LogNativeOnlineOrderAction(__instance, "take", __0);
    }

    private static void Postfix(GameplayVrBinding.TrashbagRayOverride __state)
    {
        GameplayVrBinding.EndTrashbagRay(__state);
    }
}

[HarmonyPatch(typeof(OnlineOrderInteraction), nameof(OnlineOrderInteraction.CheckForInteraction))]
internal static class OnlineOrderCheckRayPatch
{
    private static void Prefix(
        OnlineOrderInteraction __instance,
        out GameplayVrBinding.TrashbagRayOverride __state)
    {
        GameplayVrBinding.TryBeginOnlineOrderRay(__instance, out __state);
    }

    private static void Postfix(GameplayVrBinding.TrashbagRayOverride __state)
    {
        GameplayVrBinding.EndTrashbagRay(__state);
    }
}

[HarmonyPatch(typeof(OnlineOrderInteraction), nameof(OnlineOrderInteraction.CheckForPlacingItem))]
internal static class OnlineOrderPlaceRayPatch
{
    private static void Prefix(
        OnlineOrderInteraction __instance,
        out GameplayVrBinding.TrashbagRayOverride __state)
    {
        GameplayVrBinding.TryBeginOnlineOrderRay(__instance, out __state);
    }

    private static void Postfix(GameplayVrBinding.TrashbagRayOverride __state)
    {
        GameplayVrBinding.EndTrashbagRay(__state);
    }
}

[HarmonyPatch(typeof(OnlineOrderInteraction), nameof(OnlineOrderInteraction.CheckForTakingItem))]
internal static class OnlineOrderTakeItemRayPatch
{
    private static void Prefix(
        OnlineOrderInteraction __instance,
        out GameplayVrBinding.TrashbagRayOverride __state)
    {
        GameplayVrBinding.TryBeginOnlineOrderRay(__instance, out __state);
    }

    private static void Postfix(GameplayVrBinding.TrashbagRayOverride __state)
    {
        GameplayVrBinding.EndTrashbagRay(__state);
    }
}

[HarmonyPatch(typeof(TrashbagInteraction), "CheckForInteraction")]
internal static class TrashbagInteractionRayPatch
{
    private static void Prefix(
        TrashbagInteraction __instance,
        out GameplayVrBinding.TrashbagRayOverride __state)
    {
        GameplayVrBinding.TryBeginTrashbagRay(__instance, out __state);
    }

    private static void Postfix(
        GameplayVrBinding.TrashbagRayOverride __state)
    {
        GameplayVrBinding.EndTrashbagRay(__state);
    }
}

[HarmonyPatch(typeof(MopInteraction), "CheckForInteraction")]
internal static class MopInteractionRayPatch
{
    private static void Prefix(
        MopInteraction __instance,
        out GameplayVrBinding.ControllerRayOverride __state)
    {
        GameplayVrBinding.TryBeginMopInteractionRay(__instance, out __state);
    }

    private static void Postfix(
        GameplayVrBinding.ControllerRayOverride __state)
    {
        GameplayVrBinding.EndControllerRay(__state);
    }
}

[HarmonyPatch(
    typeof(__Project__.Scripts.Interaction.BucketInteraction),
    nameof(__Project__.Scripts.Interaction.BucketInteraction.CheckForInteraction))]
internal static class PaintBucketInteractionRayPatch
{
    private static void Prefix(
        __Project__.Scripts.Interaction.BucketInteraction __instance,
        out GameplayVrBinding.ControllerRayOverride __state)
    {
        GameplayVrBinding.TryBeginPaintBucketInteractionRay(
            __instance, out __state);
    }

    private static void Postfix(
        GameplayVrBinding.ControllerRayOverride __state)
    {
        GameplayVrBinding.EndControllerRay(__state);
    }
}

[HarmonyPatch(typeof(CrateInteraction), "CheckForInteraction")]
internal static class CrateInteractionRayPatch
{
    private static void Prefix(
        CrateInteraction __instance,
        out GameplayVrBinding.ControllerRayOverride __state)
    {
        GameplayVrBinding.TryBeginCrateInteractionRay(__instance, out __state);
    }

    private static void Postfix(
        GameplayVrBinding.ControllerRayOverride __state)
    {
        GameplayVrBinding.EndControllerRay(__state);
    }
}

[HarmonyPatch(typeof(ScannerInteraction), "CheckForInteraction")]
internal static class ScannerInteractionRayPatch
{
    private static void Prefix(
        ScannerInteraction __instance,
        out GameplayVrBinding.ControllerRayOverride __state)
    {
        GameplayVrBinding.TryBeginScannerInteractionRay(__instance, out __state);
    }

    private static void Postfix(
        GameplayVrBinding.ControllerRayOverride __state)
    {
        GameplayVrBinding.EndControllerRay(__state);
    }
}

[HarmonyPatch(typeof(SkateboardInteraction), "CheckForInteraction")]
internal static class SkateboardInteractionRayPatch
{
    private static void Prefix(
        SkateboardInteraction __instance,
        out GameplayVrBinding.ControllerRayOverride __state)
    {
        GameplayVrBinding.TryBeginSkateboardInteractionRay(
            __instance, out __state);
    }

    private static void Postfix(
        GameplayVrBinding.ControllerRayOverride __state)
    {
        GameplayVrBinding.EndControllerRay(__state);
    }
}

[HarmonyPatch(typeof(SkateboardController), "FixedUpdate")]
internal static class SkateboardControllerInputPatch
{
    private static void Prefix(
        SkateboardController __instance,
        out GameplayVrBinding.SkateboardMoveOverride __state)
    {
        GameplayVrBinding.TryBeginSkateboardControls(
            __instance, out __state);
    }

    private static void Postfix(
        GameplayVrBinding.SkateboardMoveOverride __state)
    {
        GameplayVrBinding.EndSkateboardControls(__state);
    }
}

[HarmonyPatch(
    typeof(TabletDevice),
    nameof(TabletDevice.OnAddItem),
    new[] { typeof(ItemQuantity), typeof(SalesType) })]
internal static class TabletDeviceAddItemMultiplePatch
{
    private static void Prefix(ItemQuantity __0)
    {
        GameplayVrBinding.ApplyOpenXrScannerMultiple(__0);
    }
}

[HarmonyPatch(typeof(BoxInteraction), "CheckForPlacingItem")]
internal static class BoxInteractionPlaceRayPatch
{
    private static void Prefix(
        BoxInteraction __instance,
        out GameplayVrBinding.ControllerRayOverride __state)
    {
        GameplayVrBinding.TryBeginBoxInteractionRay(__instance, out __state);
    }

    private static void Postfix(
        GameplayVrBinding.ControllerRayOverride __state)
    {
        GameplayVrBinding.EndControllerRay(__state);
    }
}

[HarmonyPatch(typeof(BoxInteraction), "CheckForTakingItem")]
internal static class BoxInteractionTakeRayPatch
{
    private static void Prefix(
        BoxInteraction __instance,
        out GameplayVrBinding.ControllerRayOverride __state)
    {
        GameplayVrBinding.TryBeginBoxInteractionRay(__instance, out __state);
    }

    private static void Postfix(
        GameplayVrBinding.ControllerRayOverride __state)
    {
        GameplayVrBinding.EndControllerRay(__state);
    }
}

[HarmonyPatch(typeof(CheckoutInteraction), "InteractWithProduct")]
internal static class CheckoutInteractionProductRayPatch
{
    private static void Prefix(
        CheckoutInteraction __instance,
        out GameplayVrBinding.ControllerRayOverride __state)
    {
        GameplayVrBinding.TryBeginCheckoutRay(__instance, out __state);
    }

    private static void Postfix(
        GameplayVrBinding.ControllerRayOverride __state)
    {
        GameplayVrBinding.EndControllerRay(__state);
    }
}

[HarmonyPatch(typeof(CheckoutInteraction), "InteractWithCustomerPayment")]
internal static class CheckoutInteractionCustomerPaymentRayPatch
{
    private static void Prefix(
        CheckoutInteraction __instance,
        out GameplayVrBinding.ControllerRayOverride __state)
    {
        GameplayVrBinding.TryBeginCheckoutRay(__instance, out __state);
    }

    private static void Postfix(
        GameplayVrBinding.ControllerRayOverride __state)
    {
        GameplayVrBinding.EndControllerRay(__state);
    }
}

[HarmonyPatch(typeof(CheckoutInteraction), "InteractWithMoney")]
internal static class CheckoutInteractionMoneyRayPatch
{
    private static void Prefix(
        CheckoutInteraction __instance,
        out GameplayVrBinding.ControllerRayOverride __state)
    {
        GameplayVrBinding.TryBeginCheckoutRay(__instance, out __state);
    }

    private static void Postfix(
        GameplayVrBinding.ControllerRayOverride __state)
    {
        GameplayVrBinding.EndControllerRay(__state);
    }
}

[HarmonyPatch(typeof(CheckoutInteraction), "InteractWithPosTerminal")]
internal static class CheckoutInteractionPosTerminalRayPatch
{
    private static void Prefix(
        CheckoutInteraction __instance,
        out GameplayVrBinding.ControllerRayOverride __state)
    {
        GameplayVrBinding.TryBeginCheckoutRay(__instance, out __state);
    }

    private static void Postfix(
        GameplayVrBinding.ControllerRayOverride __state)
    {
        GameplayVrBinding.EndControllerRay(__state);
    }
}

[HarmonyPatch(typeof(FirstPersonController), nameof(FirstPersonController.CameraRotation))]
internal static class FirstPersonControllerCameraRotationPatch
{
    private static bool Prefix(FirstPersonController __instance)
    {
        if (!GameplayVrBinding.ShouldSuppressCameraRotation(__instance))
        {
            return true;
        }

        GameplayVrBinding.MarkCameraRotationSuppressed();
        return false;
    }
}

[HarmonyPatch(typeof(FirstPersonController), nameof(FirstPersonController.Move))]
internal static class FirstPersonControllerMovePatch
{
    private static void Prefix(
        FirstPersonController __instance,
        out GameplayVrBinding.OpenXrMoveOverride __state)
    {
        GameplayVrBinding.TryBeginOpenXrMove(__instance, out __state);
    }

    private static void Postfix(GameplayVrBinding.OpenXrMoveOverride __state)
    {
        GameplayVrBinding.EndOpenXrMove(__state);
    }
}
