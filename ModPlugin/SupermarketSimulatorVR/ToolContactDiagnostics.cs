using System;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace SupermarketSimulatorVR;

// Read-only measurements of the currently rendered tools and the physics
// colliders around them. This intentionally does not move or use any tool.
internal static class ToolContactDiagnostics
{
    private sealed class ToolState
    {
        internal bool? Active;
        internal float NextLogAt;
        internal float NextSampleAt;
        internal bool HadWorldOverlap;
    }

    private static readonly ToolState Bat = new();
    private static readonly ToolState Mop = new();
    private static readonly ToolState Sponge = new();
    private static readonly Il2CppReferenceArray<Collider> Hits = new(256);
    private static int _lastFrame = -1;
    private static bool _errorLogged;

    internal static void Process(PlayerInstance player, Transform bat,
        Transform mop, Transform sponge)
    {
        if (player == null || _lastFrame == Time.frameCount)
        {
            return;
        }
        _lastFrame = Time.frameCount;
        try
        {
            Probe("Bat", bat, bat == null ? null :
                bat.GetComponentInChildren<MeshRenderer>(true), Bat, player);
            Probe("Sponge", sponge, sponge == null ? null :
                sponge.GetComponent<MeshRenderer>(), Sponge, player);
            Transform mopHead = mop == null ? null : mop.Find("SM_Mop_1");
            Probe("Mop", mop, mopHead == null ? null :
                mopHead.GetComponent<MeshRenderer>(), Mop, player);
        }
        catch (Exception exception)
        {
            if (!_errorLogged)
            {
                _errorLogged = true;
                Plugin.Logger.LogError($"[ToolContactProbe] failed: {exception}");
            }
        }
    }

    private static void Probe(string name, Transform tool, Renderer renderer,
        ToolState state, PlayerInstance player)
    {
        bool active = tool != null && tool.gameObject.activeInHierarchy;
        bool changed = state.Active != active;
        state.Active = active;
        if (!active && !changed)
        {
            return;
        }
        if (!changed && Time.unscaledTime < state.NextSampleAt)
        {
            return;
        }
        state.NextSampleAt = Time.unscaledTime + 0.05f;
        if (!active || renderer == null)
        {
            state.HadWorldOverlap = false;
            Plugin.Logger.LogInfo($"[ToolContactProbe] {name} active={active}; " +
                $"rendererFound={renderer != null}.");
            return;
        }

        Bounds bounds = renderer.bounds;
        Vector3 extents = bounds.extents;
        extents.x = Mathf.Max(extents.x, 0.005f);
        extents.y = Mathf.Max(extents.y, 0.005f);
        extents.z = Mathf.Max(extents.z, 0.005f);
        int count = Physics.OverlapBoxNonAlloc(bounds.center, extents,
            Hits, Quaternion.identity, ~0, QueryTriggerInteraction.Collide);
        Collider closest = null;
        float closestDistance = float.PositiveInfinity;
        int worldOverlaps = 0;
        for (int i = 0; i < count; ++i)
        {
            Collider hit = Hits[i];
            if (hit == null || hit.transform.IsChildOf(player.transform))
            {
                continue;
            }
            ++worldOverlaps;
            float distance = Vector3.Distance(bounds.center,
                hit.ClosestPoint(bounds.center));
            if (distance < closestDistance)
            {
                closestDistance = distance;
                closest = hit;
            }
        }
        bool hasWorldOverlap = worldOverlaps > 0;
        bool log = changed || Time.unscaledTime >= state.NextLogAt ||
            (hasWorldOverlap && !state.HadWorldOverlap);
        state.HadWorldOverlap = hasWorldOverlap;
        if (!log)
        {
            return;
        }
        state.NextLogAt = Time.unscaledTime + (name == "Mop" ? 2f : 1f);
        Collider nearby = null;
        float nearbyDistance = float.PositiveInfinity;
        int nearbyCount = Physics.OverlapSphereNonAlloc(bounds.center, 1f,
            Hits, ~0, QueryTriggerInteraction.Collide);
        string rawNearby = "";
        for (int i = 0; i < nearbyCount; ++i)
        {
            Collider hit = Hits[i];
            if (hit == null)
            {
                continue;
            }
            bool isPlayerChild = hit.transform.IsChildOf(player.transform);
            if (i < 8)
            {
                rawNearby += (rawNearby.Length == 0 ? "" : ",") +
                    hit.name + "@" + hit.gameObject.layer +
                    (isPlayerChild ? ":player" : ":world") +
                    ":root=" + hit.transform.root.name;
            }
            if (isPlayerChild)
            {
                continue;
            }
            float distance = Vector3.Distance(bounds.center,
                hit.ClosestPoint(bounds.center));
            if (distance < nearbyDistance)
            {
                nearbyDistance = distance;
                nearby = hit;
            }
        }
        Camera camera = Camera.main;
        float cameraDistance = camera == null ? -1f :
            Vector3.Distance(camera.transform.position, bounds.center);
        Plugin.Logger.LogInfo($"[ToolContactProbe] {name} active=true; " +
            $"rendererEnabled={renderer.enabled}; rendererLayer={renderer.gameObject.layer}; " +
            $"toolPosition={tool.position}; boundsCenter={bounds.center}; " +
            $"boundsSize={bounds.size}; cameraDistance={cameraDistance:F2}; " +
            $"worldOverlaps={worldOverlaps}; rawHits={count}; " +
            $"closest='{(closest == null ? "none" : closest.name)}'; " +
            $"closestLayer={(closest == null ? -1 : closest.gameObject.layer)}; " +
            $"closestTrigger={(closest != null && closest.isTrigger)}; " +
            $"closestDistance={(closest == null ? -1f : closestDistance):F3}; " +
            $"nearby='{(nearby == null ? "none" : nearby.name)}'; " +
            $"nearbyLayer={(nearby == null ? -1 : nearby.gameObject.layer)}; " +
            $"nearbyDistance={(nearby == null ? -1f : nearbyDistance):F3}; " +
            $"nearbyRawHits={nearbyCount}; rawNearby=[{rawNearby}].");
    }
}
