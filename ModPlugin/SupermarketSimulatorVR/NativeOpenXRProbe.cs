using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace SupermarketSimulatorVR;

internal static class NativeOpenXRProbe
{
    private const string NativeLibraryName = "SupermarketSimulatorVR.OpenXR.dll";
    private const int ReportBufferCapacity = 64 * 1024;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int ProbeOpenXRDelegate(IntPtr output, uint capacity);

    public static void LogReport()
    {
        IntPtr library = IntPtr.Zero;

        try
        {
            string pluginDirectory = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)
                ?? AppContext.BaseDirectory;
            string nativePath = Path.Combine(pluginDirectory, NativeLibraryName);
            library = NativeLibrary.Load(nativePath);

            IntPtr export = NativeLibrary.GetExport(library, "SSVR_ProbeOpenXR");
            var probe = Marshal.GetDelegateForFunctionPointer<ProbeOpenXRDelegate>(export);
            IntPtr reportBuffer = Marshal.AllocHGlobal(ReportBufferCapacity);
            try
            {
                int requiredCapacity = probe(reportBuffer, (uint)ReportBufferCapacity);
                if (requiredCapacity <= 1 || requiredCapacity > ReportBufferCapacity)
                {
                    Plugin.Logger.LogError(
                        $"[OpenXR] Native probe returned invalid report size {requiredCapacity}.");
                    return;
                }

                string report = Marshal.PtrToStringUTF8(reportBuffer) ?? "<empty report>";
                foreach (string line in report.Split(
                             new[] { '\r', '\n' },
                             StringSplitOptions.RemoveEmptyEntries))
                {
                    Plugin.Logger.LogInfo($"[OpenXR] {line}");
                }
            }
            finally
            {
                Marshal.FreeHGlobal(reportBuffer);
            }
        }
        catch (Exception exception)
        {
            Plugin.Logger.LogError($"[OpenXR] Native runtime/HMD probe failed: {exception}");
        }
        finally
        {
            if (library != IntPtr.Zero)
            {
                NativeLibrary.Free(library);
            }
        }
    }
}
