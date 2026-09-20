using System;
using System.Collections.Generic;
using System.Diagnostics;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace SupermarketSimulatorVR;

// Temporary CPU wall-time diagnostic. The callbacks observe Unity's camera
// render boundaries; they do not change camera, pipeline, or scene state.
internal static class CameraRenderAudit
{
    private sealed class CameraSample
    {
        internal string Name;
        internal long Started;
        internal long Total;
        internal long Maximum;
        internal int Count;
    }

    private static readonly Dictionary<int, CameraSample> Samples = new();
    private static Il2CppSystem.Action<ScriptableRenderContext, Camera> _begin;
    private static Il2CppSystem.Action<ScriptableRenderContext, Camera> _end;
    private static bool _attached;
    private static bool _disabled;
    private static bool _errorReported;

    internal static void Attach()
    {
        if (_attached || _disabled)
        {
            return;
        }

        try
        {
            _begin = DelegateSupport.ConvertDelegate<
                Il2CppSystem.Action<ScriptableRenderContext, Camera>>(OnBegin);
            _end = DelegateSupport.ConvertDelegate<
                Il2CppSystem.Action<ScriptableRenderContext, Camera>>(OnEnd);
            RenderPipelineManager.add_beginCameraRendering(_begin);
            RenderPipelineManager.add_endCameraRendering(_end);
            _attached = true;
            Plugin.Logger.LogInfo("[CameraRenderAudit] callbacks=attached.");
        }
        catch (Exception exception)
        {
            if (_begin != null)
            {
                try
                {
                    RenderPipelineManager.remove_beginCameraRendering(_begin);
                }
                catch
                {
                    // Keep the render path untouched if event cleanup fails.
                }
            }
            _disabled = true;
            Plugin.Logger.LogWarning(
                $"[CameraRenderAudit] attach failed: {exception}");
        }
    }

    internal static void Detach()
    {
        if (!_attached)
        {
            return;
        }

        try
        {
            RenderPipelineManager.remove_beginCameraRendering(_begin);
            RenderPipelineManager.remove_endCameraRendering(_end);
        }
        catch (Exception exception)
        {
            Plugin.Logger.LogWarning(
                $"[CameraRenderAudit] detach failed: {exception}");
        }
        finally
        {
            _attached = false;
            Samples.Clear();
        }
    }

    private static void OnBegin(
        ScriptableRenderContext context, Camera camera)
    {
        if (_disabled || camera == null)
        {
            return;
        }

        try
        {
            int id = camera.GetInstanceID();
            if (!Samples.TryGetValue(id, out CameraSample sample))
            {
                sample = new CameraSample { Name = camera.name };
                Samples.Add(id, sample);
            }
            sample.Started = Stopwatch.GetTimestamp();
        }
        catch (Exception exception)
        {
            DisableAfterError(exception);
        }
    }

    private static void OnEnd(
        ScriptableRenderContext context, Camera camera)
    {
        if (_disabled || camera == null)
        {
            return;
        }

        try
        {
            if (!Samples.TryGetValue(camera.GetInstanceID(), out CameraSample sample) ||
                sample.Started == 0)
            {
                return;
            }

            long ticks = Stopwatch.GetTimestamp() - sample.Started;
            sample.Started = 0;
            sample.Total += ticks;
            sample.Maximum = Math.Max(sample.Maximum, ticks);
            ++sample.Count;
        }
        catch (Exception exception)
        {
            DisableAfterError(exception);
        }
    }

    internal static void Report(string scene)
    {
        if (!_attached || _disabled || scene != "Main Scene")
        {
            return;
        }

        double millisecondsPerTick = 1000.0 / Stopwatch.Frequency;
        foreach (CameraSample sample in Samples.Values)
        {
            if (sample.Count == 0)
            {
                continue;
            }

            Plugin.Logger.LogInfo(
                $"[CameraRenderAudit] camera='{sample.Name}' " +
                $"samples={sample.Count} " +
                $"averageMs={sample.Total * millisecondsPerTick / sample.Count:F3} " +
                $"maximumMs={sample.Maximum * millisecondsPerTick:F3}.");
            sample.Total = 0;
            sample.Maximum = 0;
            sample.Count = 0;
        }
    }

    private static void DisableAfterError(Exception exception)
    {
        _disabled = true;
        if (_errorReported)
        {
            return;
        }

        _errorReported = true;
        Plugin.Logger.LogWarning(
            $"[CameraRenderAudit] callback failed: {exception}");
    }
}
