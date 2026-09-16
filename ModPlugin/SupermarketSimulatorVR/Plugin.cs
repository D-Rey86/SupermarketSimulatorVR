using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace SupermarketSimulatorVR;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
public sealed class Plugin : BasePlugin
{
    public const string PluginGuid = "com.dustinreyes.supermarketsimulatorvr";
    public const string PluginName = "Supermarket Simulator VR";
    public const string PluginVersion = "0.1.0";

    internal static ManualLogSource Logger { get; private set; }
    internal static ConfigFile Configuration { get; private set; }
    private Harmony _harmony;

    public override void Load()
    {
        Logger = Log;
        Configuration = Config;
        Log.LogInfo($"{PluginName} {PluginVersion} loaded successfully.");
        _harmony = new Harmony(PluginGuid);
        _harmony.PatchAll();
        AddComponent<GraphicsDeviceProbe>();
        AddComponent<VrSettingsMenu>();
        AddComponent<D3D11OpenXRBridgeProbe>();
        AddComponent<GameplayVrBinding>();
        AddComponent<DiagnosticProbe>();
        Log.LogInfo("[Graphics] Unity graphics device probe attached.");
        Log.LogInfo("[D3D11Bridge] Persistent OpenXR frame host attached.");
        Log.LogInfo("[GameplayVR] Local-player binding and look suppression attached.");
        Log.LogInfo("[VRMenu] Controller-driven VR settings menu attached.");
        Log.LogInfo("[VRProbe] Diagnostic scene/player/camera probe attached.");
    }
}
