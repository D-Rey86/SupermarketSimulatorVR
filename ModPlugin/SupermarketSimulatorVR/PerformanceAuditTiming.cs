using System;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SupermarketSimulatorVR;

// Temporary, low-volume CPU timing for the performance-audit branch. These
// wall times include CPU waits; they are not GPU execution timings.
internal static class PerformanceAuditTiming
{
    internal enum Phase
    {
        OverlayCapture,
        OverlayCanvasUpdate,
        OverlayRefresh,
        OverlayLayerChange,
        OverlayCameraRender,
        OverlayRestore,
        PointerRaycast,
        PointerPrepare,
        PointerEventRaycast,
        PointerRestore,
        EquipmentCapture,
        EquipmentHierarchy,
        EquipmentCameraRender,
        StereoEyePair,
        StereoInstancedRender,
        StereoCameraRender,
        StereoUiComposite,
        ToolGestures,
        Count
    }

    private struct Sample
    {
        internal long Ticks;
        internal long MaximumTicks;
        internal int Count;
    }

    private static readonly Sample[] Samples = new Sample[(int)Phase.Count];
    private static float _nextReportAt;
    private static bool _lightCensusErrorReported;
    private static StoreLightManager _storeLightManager;

    internal static long Start() => Stopwatch.GetTimestamp();

    internal static void Record(Phase phase, long start)
    {
        long ticks = Stopwatch.GetTimestamp() - start;
        ref Sample sample = ref Samples[(int)phase];
        sample.Ticks += ticks;
        if (ticks > sample.MaximumTicks)
        {
            sample.MaximumTicks = ticks;
        }
        ++sample.Count;
    }

    internal static void ReportIfDue()
    {
        float now = Time.unscaledTime;
        if (_nextReportAt == 0f)
        {
            _nextReportAt = now + 10f;
            return;
        }
        if (now < _nextReportAt)
        {
            return;
        }

        _nextReportAt = now + 10f;
        string scene = SceneManager.GetActiveScene().name;
        for (int index = 0; index < Samples.Length; ++index)
        {
            Sample sample = Samples[index];
            Samples[index] = default;
            if (sample.Count == 0)
            {
                continue;
            }
            double millisecondsPerTick = 1000.0 / Stopwatch.Frequency;
            Plugin.Logger.LogInfo(
                $"[PerformanceAudit] scene='{scene}' phase={(Phase)index} " +
                $"samples={sample.Count} " +
                $"averageMs={sample.Ticks * millisecondsPerTick / sample.Count:F3} " +
                $"maximumMs={sample.MaximumTicks * millisecondsPerTick:F3}.");
        }

        if (scene == "Main Scene")
        {
            ReportStoreLightCensus();
        }
    }

    private static void ReportStoreLightCensus()
    {
        try
        {
            if (_storeLightManager == null)
            {
                _storeLightManager = UnityEngine.Object.FindObjectOfType<StoreLightManager>();
            }

            StoreLightManager manager = _storeLightManager;
            if (manager == null)
            {
                return;
            }

            var interiorLights = manager.m_InteriorLights;
            int registered = interiorLights?.Count ?? 0;
            int activeObjects = 0;
            int enabledLights = 0;
            int shadowedLights = 0;
            for (int index = 0; index < registered; ++index)
            {
                InteriorSpotLight interior = interiorLights[index];
                if (interior == null || interior.m_Light == null)
                {
                    continue;
                }

                GameObject lightObject = interior.m_Light;
                if (lightObject.activeInHierarchy)
                {
                    ++activeObjects;
                }

                Light light = lightObject.GetComponent<Light>();
                if (light != null && light.isActiveAndEnabled)
                {
                    ++enabledLights;
                    if (light.shadows != LightShadows.None)
                    {
                        ++shadowedLights;
                    }
                }
            }

            Plugin.Logger.LogInfo(
                $"[PerformanceAuditLights] storeOn={manager.m_IsOn}; " +
                $"registeredInterior={registered}; activeObjects={activeObjects}; " +
                $"enabledLights={enabledLights}; shadowedLights={shadowedLights}.");
        }
        catch (Exception exception)
        {
            if (_lightCensusErrorReported)
            {
                return;
            }

            _lightCensusErrorReported = true;
            Plugin.Logger.LogWarning(
                $"[PerformanceAuditLights] census failed: {exception}");
        }
    }
}
