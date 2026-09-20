using System;
using System.Collections.Generic;
using System.Diagnostics;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace SupermarketSimulatorVR;

// Temporary CPU wall-time diagnostic. These two optional Harmony hooks only
// observe the camera render boundaries that URP already calls.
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
    private static Harmony _harmony;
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
            _harmony = new Harmony(Plugin.PluginGuid + ".camera-render-audit");
            var begin = AccessTools.Method(
                typeof(RenderPipelineManager),
                nameof(RenderPipelineManager.BeginCameraRendering),
                new[] { typeof(ScriptableRenderContext), typeof(Camera) });
            var end = AccessTools.Method(
                typeof(RenderPipelineManager),
                nameof(RenderPipelineManager.EndCameraRendering),
                new[] { typeof(ScriptableRenderContext), typeof(Camera) });
            if (begin == null || end == null)
            {
                throw new MissingMethodException(
                    "RenderPipelineManager camera boundaries unavailable");
            }

            _harmony.Patch(begin, postfix: new HarmonyMethod(
                typeof(CameraRenderAudit), nameof(AfterBegin)));
            _harmony.Patch(end, prefix: new HarmonyMethod(
                typeof(CameraRenderAudit), nameof(BeforeEnd)));
            _attached = true;
            Plugin.Logger.LogInfo("[CameraRenderAudit] hooks=attached.");
        }
        catch (Exception exception)
        {
            try
            {
                _harmony?.UnpatchSelf();
            }
            catch
            {
                // Preserve the original attach failure in the log.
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
            _harmony?.UnpatchSelf();
        }
        catch (Exception exception)
        {
            Plugin.Logger.LogWarning(
                $"[CameraRenderAudit] detach failed: {exception}");
        }
        _attached = false;
        Samples.Clear();
    }

    private static void AfterBegin(Camera camera)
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

    private static void BeforeEnd(Camera camera)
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
