using System;
using System.Threading;
using HarmonyLib;
using UnityEngine;

namespace SupermarketSimulatorVR;

internal static class InteractionLifecycleDiagnostics
{
    // These traces were useful while controller interaction was being brought up,
    // but logging every interaction prefix/postfix causes synchronous file I/O and
    // avoidable string allocations during normal gameplay.
    private const bool Enabled = false;
    private static int _sequence;

    internal static bool IsLocal(PlayerInteraction interaction)
    {
        return interaction != null && interaction.PlayerInstance != null &&
            interaction.PlayerInstance.IsLocalPlayerInstance;
    }

    internal static bool IsLocal(BoxInteraction interaction)
    {
        return interaction != null && interaction.PlayerInstance != null &&
            interaction.PlayerInstance.IsLocalPlayerInstance;
    }

    internal static void LogPlayer(string action, string phase,
        PlayerInteraction interaction)
    {
        if (!Enabled || !IsLocal(interaction))
        {
            return;
        }

        int sequence = Interlocked.Increment(ref _sequence);
        string current = interaction.CurrentInteractable == null
            ? "<none>"
            : interaction.CurrentInteractable.ToString();
        Plugin.Logger.LogInfo(
            $"[InteractionLifecycle] seq={sequence}; action={action}; " +
            $"phase={phase}; frame={Time.frameCount}; use={interaction.m_Use}; " +
            $"holding={interaction.m_Holding}; holdingPct={interaction.m_HoldingPercentage:F3}; " +
            $"holdingTime={interaction.m_HoldingTime:F3}; consumed={interaction.m_IsInteractionInputConsumed}; " +
            $"inInteraction={interaction.InInteraction}; stopped={interaction.IsInteractionStoped}; " +
            $"current='{current}'.");
    }

    internal static void LogBox(string action, string phase,
        BoxInteraction interaction, bool? down = null)
    {
        if (!Enabled || !IsLocal(interaction))
        {
            return;
        }

        PlayerInstance player = interaction.PlayerInstance;
        PlayerObjectHolder holder = player.PlayerObjectHolder;
        string held = holder == null || holder.CurrentObject == null
            ? "<none>"
            : holder.CurrentObject.name;
        string box = interaction.m_Box == null
            ? "<none>"
            : interaction.m_Box.name;
        int sequence = Interlocked.Increment(ref _sequence);
        Plugin.Logger.LogInfo(
            $"[InteractionLifecycle] seq={sequence}; action={action}; " +
            $"phase={phase}; frame={Time.frameCount}; down=" +
            $"{(down.HasValue ? down.Value.ToString() : "<n/a>")}; " +
            $"enable={interaction.Enable}; placing={interaction.m_PlacingMode}; " +
            $"holdingUse={interaction.m_holdingUse}; boxOpen={interaction.m_IsBoxOpen}; " +
            $"box='{box}'; held='{held}'.");
    }
}

[HarmonyPatch(typeof(PlayerInteraction), "OnUse")]
internal static class PlayerInteractionOnUseDiagnosticPatch
{
    private static void Prefix(PlayerInteraction __instance)
    {
        InteractionLifecycleDiagnostics.LogPlayer("PlayerInteraction.OnUse", "prefix", __instance);
    }

    private static void Postfix(PlayerInteraction __instance)
    {
        InteractionLifecycleDiagnostics.LogPlayer("PlayerInteraction.OnUse", "postfix", __instance);
    }
}

[HarmonyPatch(typeof(PlayerInteraction), nameof(PlayerInteraction.ClickSimulate))]
internal static class PlayerInteractionClickDiagnosticPatch
{
    private static void Prefix(PlayerInteraction __instance)
    {
        InteractionLifecycleDiagnostics.LogPlayer("ClickSimulate", "prefix", __instance);
    }

    private static void Postfix(PlayerInteraction __instance)
    {
        InteractionLifecycleDiagnostics.LogPlayer("ClickSimulate", "postfix", __instance);
    }
}

[HarmonyPatch(typeof(PlayerInteraction), nameof(PlayerInteraction.SetFreeInInteraction))]
internal static class PlayerInteractionFreeDiagnosticPatch
{
    private static void Prefix(PlayerInteraction __instance)
    {
        InteractionLifecycleDiagnostics.LogPlayer("SetFreeInInteraction", "prefix", __instance);
    }

    private static void Postfix(PlayerInteraction __instance)
    {
        InteractionLifecycleDiagnostics.LogPlayer("SetFreeInInteraction", "postfix", __instance);
    }
}

[HarmonyPatch(typeof(BoxInteraction), "OnUse", new[] { typeof(bool) })]
internal static class BoxInteractionOnUseDiagnosticPatch
{
    private static void Prefix(BoxInteraction __instance, bool down)
    {
        InteractionLifecycleDiagnostics.LogBox("BoxInteraction.OnUse", "prefix", __instance, down);
    }

    private static void Postfix(BoxInteraction __instance, bool down)
    {
        InteractionLifecycleDiagnostics.LogBox("BoxInteraction.OnUse", "postfix", __instance, down);
    }
}

[HarmonyPatch(typeof(BoxInteraction), "OnDrop", new[] { typeof(bool) })]
internal static class BoxInteractionOnDropDiagnosticPatch
{
    private static void Prefix(BoxInteraction __instance, bool down)
    {
        InteractionLifecycleDiagnostics.LogBox("BoxInteraction.OnDrop", "prefix", __instance, down);
    }

    private static void Postfix(BoxInteraction __instance, bool down)
    {
        InteractionLifecycleDiagnostics.LogBox("BoxInteraction.OnDrop", "postfix", __instance, down);
    }
}
