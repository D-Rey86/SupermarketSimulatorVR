using HarmonyLib;

namespace SupermarketSimulatorVR;

internal static class VrPlayerAimSuppression
{
    internal static void Hide(PlayerAimCanvas canvas)
    {
        if (canvas == null || canvas.m_AimIndicator == null)
        {
            return;
        }

        canvas.m_AimIndicator.SetActive(false);
    }
}

[HarmonyPatch(typeof(PlayerAimCanvas), "Start")]
internal static class PlayerAimCanvasStartPatch
{
    private static void Postfix(PlayerAimCanvas __instance)
    {
        VrPlayerAimSuppression.Hide(__instance);
    }
}

[HarmonyPatch(typeof(PlayerAimCanvas), "set_EnableAimIndicator")]
internal static class PlayerAimCanvasEnableIndicatorPatch
{
    private static void Prefix(ref bool value)
    {
        value = false;
    }

    private static void Postfix(PlayerAimCanvas __instance)
    {
        VrPlayerAimSuppression.Hide(__instance);
    }
}

[HarmonyPatch(typeof(PlayerAimCanvas), "OnControllerEnabled")]
internal static class PlayerAimCanvasControllerEnabledPatch
{
    private static void Postfix(PlayerAimCanvas __instance)
    {
        VrPlayerAimSuppression.Hide(__instance);
    }
}

[HarmonyPatch(typeof(PlayerAimCanvas), "OnLocalPlayerUpdated")]
internal static class PlayerAimCanvasLocalPlayerUpdatedPatch
{
    private static void Postfix(PlayerAimCanvas __instance)
    {
        VrPlayerAimSuppression.Hide(__instance);
    }
}
