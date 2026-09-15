using System;
using UnityEngine;

namespace SupermarketSimulatorVR;

/// <summary>
/// Captures the live Unity graphics backend that the native OpenXR session
/// must bind to. This runs on Unity's main thread during component creation.
/// </summary>
public sealed class GraphicsDeviceProbe : MonoBehaviour
{
    public void Awake()
    {
        DontDestroyOnLoad(gameObject);

        try
        {
            Plugin.Logger.LogInfo("[Graphics] ===== Unity graphics device begin =====");
            Plugin.Logger.LogInfo($"[Graphics] unityVersion={Application.unityVersion}");
            Plugin.Logger.LogInfo($"[Graphics] deviceType={SystemInfo.graphicsDeviceType}");
            Plugin.Logger.LogInfo($"[Graphics] deviceName={SystemInfo.graphicsDeviceName}");
            Plugin.Logger.LogInfo($"[Graphics] deviceVendor={SystemInfo.graphicsDeviceVendor}");
            Plugin.Logger.LogInfo($"[Graphics] deviceVendorId=0x{SystemInfo.graphicsDeviceVendorID:X8}");
            Plugin.Logger.LogInfo($"[Graphics] deviceId=0x{SystemInfo.graphicsDeviceID:X8}");
            Plugin.Logger.LogInfo($"[Graphics] deviceVersion={SystemInfo.graphicsDeviceVersion}");
            Plugin.Logger.LogInfo($"[Graphics] graphicsMemoryMb={SystemInfo.graphicsMemorySize}");
            Plugin.Logger.LogInfo($"[Graphics] graphicsMultiThreaded={SystemInfo.graphicsMultiThreaded}");
            Plugin.Logger.LogInfo($"[Graphics] shaderLevel={SystemInfo.graphicsShaderLevel}");
            Plugin.Logger.LogInfo($"[Graphics] maxTextureSize={SystemInfo.maxTextureSize}");
            Plugin.Logger.LogInfo($"[Graphics] supports2DArrayTextures={SystemInfo.supports2DArrayTextures}");
            Plugin.Logger.LogInfo($"[Graphics] supportsInstancing={SystemInfo.supportsInstancing}");
            Plugin.Logger.LogInfo($"[Graphics] supportsRenderTextures={SystemInfo.supportsRenderTextures}");
            Plugin.Logger.LogInfo("[Graphics] status=ready");
            Plugin.Logger.LogInfo("[Graphics] ===== Unity graphics device end =====");
        }
        catch (Exception exception)
        {
            Plugin.Logger.LogError($"[Graphics] Device probe failed: {exception}");
        }
    }
}
