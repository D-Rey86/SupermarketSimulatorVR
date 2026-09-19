using System;
using System.Diagnostics;
using Unity.Profiling;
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
        BridgeLateUpdate,
        BridgePoseAndCamera,
        EquipmentPanelUpdate,
        BridgeGameplayInput,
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
    private static bool _profilerInitialized;
    private static readonly string[] ProfilerMarkerNames =
    {
        "Main Thread",
        "PlayerLoop",
        "BehaviourUpdate",
        "FixedBehaviourUpdate",
        "PreLateUpdate.ScriptRunBehaviourLateUpdate",
        "Camera.Render",
        "Canvas.BuildBatch",
        "Gfx.WaitForPresentOnGfxThread",
        "WaitForTargetFPS"
    };
    private static readonly ProfilerRecorder[] ProfilerRecorders =
        new ProfilerRecorder[ProfilerMarkerNames.Length];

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
        if (!_profilerInitialized &&
            SceneManager.GetActiveScene().buildIndex == 3)
        {
            StartProfilerRecorders();
        }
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
        ReportProfilerRecorders(scene);
    }

    internal static void DisposeProfilerRecorders()
    {
        for (int index = 0; index < ProfilerRecorders.Length; ++index)
        {
            if (ProfilerRecorders[index].Valid)
            {
                ProfilerRecorders[index].Dispose();
                ProfilerRecorders[index] = default;
            }
        }
        _profilerInitialized = false;
        _nextReportAt = 0f;
        Array.Clear(Samples, 0, Samples.Length);
    }

    private static void StartProfilerRecorders()
    {
        if (_profilerInitialized)
        {
            return;
        }
        _profilerInitialized = true;
        for (int index = 0; index < ProfilerMarkerNames.Length; ++index)
        {
            string name = ProfilerMarkerNames[index];
            try
            {
                ProfilerRecorder recorder = ProfilerRecorder.StartNew(
                    ProfilerCategory.Any, name, 1024,
                    ProfilerRecorderOptions.Default);
                if (!recorder.Valid ||
                    recorder.UnitType != ProfilerMarkerDataUnit.TimeNanoseconds)
                {
                    if (recorder.Valid)
                    {
                        recorder.Dispose();
                    }
                    Plugin.Logger.LogInfo(
                        $"[PerformanceAuditProfiler] marker='{name}' available=false.");
                    continue;
                }
                ProfilerRecorders[index] = recorder;
                Plugin.Logger.LogInfo(
                    $"[PerformanceAuditProfiler] marker='{name}' available=true.");
            }
            catch (Exception exception)
            {
                Plugin.Logger.LogWarning(
                    $"[PerformanceAuditProfiler] marker='{name}' " +
                    $"startFailed={exception.GetType().Name}.");
            }
        }
    }

    private static void ReportProfilerRecorders(string scene)
    {
        for (int index = 0; index < ProfilerRecorders.Length; ++index)
        {
            ProfilerRecorder recorder = ProfilerRecorders[index];
            if (!recorder.Valid)
            {
                continue;
            }
            try
            {
                int count = recorder.Count;
                long totalNanoseconds = 0;
                long maximumNanoseconds = 0;
                for (int sampleIndex = 0; sampleIndex < count; ++sampleIndex)
                {
                    long value = recorder.GetSample(sampleIndex).Value;
                    totalNanoseconds += value;
                    if (value > maximumNanoseconds)
                    {
                        maximumNanoseconds = value;
                    }
                }
                if (count > 0)
                {
                    Plugin.Logger.LogInfo(
                        $"[PerformanceAuditProfiler] scene='{scene}' " +
                        $"marker='{ProfilerMarkerNames[index]}' " +
                        $"samples={count} " +
                        $"averageMs={totalNanoseconds / (count * 1000000.0):F3} " +
                        $"maximumMs={maximumNanoseconds / 1000000.0:F3}.");
                }
                recorder.Reset();
                recorder.Start();
                ProfilerRecorders[index] = recorder;
            }
            catch (Exception exception)
            {
                Plugin.Logger.LogWarning(
                    $"[PerformanceAuditProfiler] marker='{ProfilerMarkerNames[index]}' " +
                    $"readFailed={exception.GetType().Name}.");
                recorder.Dispose();
                ProfilerRecorders[index] = default;
            }
        }
    }
}
