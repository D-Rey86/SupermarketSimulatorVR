#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <d3d11.h>
#include <d3d11_4.h>
#include <d3dcompiler.h>
#include <dxgi1_2.h>

#include <algorithm>
#include <cmath>
#include <cstdint>
#include <atomic>
#include <chrono>
#include <cstdio>
#include <cstring>
#include <iterator>
#include <mutex>
#include <string>
#include <thread>
#include <utility>
#include <vector>

namespace
{
using XrVersion = std::uint64_t;
using XrSystemId = std::uint64_t;
using XrInstance = void*;
using XrResult = std::int32_t;
using XrStructureType = std::int32_t;
using XrFormFactor = std::int32_t;
using XrViewConfigurationType = std::int32_t;
using XrInstanceCreateFlags = std::uint64_t;
using XrBool32 = std::uint32_t;
using XrTime = std::int64_t;
using XrDuration = std::int64_t;
using XrSession = void*;
using XrSwapchain = void*;
using XrSwapchainUsageFlags = std::uint64_t;
using XrSpace = void*;
using XrActionSet = void*;
using XrAction = void*;
using XrPath = std::uint64_t;
using XrSpaceLocationFlags = std::uint64_t;
using XrViewStateFlags = std::uint64_t;
using XrCompositionLayerFlags = std::uint64_t;

constexpr XrResult XR_SUCCESS = 0;
constexpr XrStructureType XR_TYPE_INSTANCE_CREATE_INFO = 3;
constexpr XrStructureType XR_TYPE_EXTENSION_PROPERTIES = 2;
constexpr XrStructureType XR_TYPE_SYSTEM_GET_INFO = 4;
constexpr XrStructureType XR_TYPE_SYSTEM_PROPERTIES = 5;
constexpr XrStructureType XR_TYPE_INSTANCE_PROPERTIES = 32;
constexpr XrStructureType XR_TYPE_VIEW_CONFIGURATION_VIEW = 41;
constexpr XrStructureType XR_TYPE_VIEW_CONFIGURATION_PROPERTIES = 45;
constexpr XrStructureType XR_TYPE_SESSION_CREATE_INFO = 8;
constexpr XrStructureType XR_TYPE_GRAPHICS_BINDING_D3D11_KHR = 1000027000;
constexpr XrStructureType XR_TYPE_GRAPHICS_REQUIREMENTS_D3D11_KHR = 1000027002;
constexpr XrStructureType XR_TYPE_SWAPCHAIN_CREATE_INFO = 9;
constexpr XrStructureType XR_TYPE_SESSION_BEGIN_INFO = 10;
constexpr XrStructureType XR_TYPE_FRAME_END_INFO = 12;
constexpr XrStructureType XR_TYPE_EVENT_DATA_BUFFER = 16;
constexpr XrStructureType XR_TYPE_EVENT_DATA_SESSION_STATE_CHANGED = 18;
constexpr XrStructureType XR_TYPE_FRAME_WAIT_INFO = 33;
constexpr XrStructureType XR_TYPE_FRAME_STATE = 44;
constexpr XrStructureType XR_TYPE_FRAME_BEGIN_INFO = 46;
constexpr XrStructureType XR_TYPE_REFERENCE_SPACE_CREATE_INFO = 37;
constexpr XrStructureType XR_TYPE_VIEW_LOCATE_INFO = 6;
constexpr XrStructureType XR_TYPE_VIEW = 7;
constexpr XrStructureType XR_TYPE_VIEW_STATE = 11;
constexpr XrStructureType XR_TYPE_COMPOSITION_LAYER_PROJECTION = 35;
constexpr XrStructureType XR_TYPE_COMPOSITION_LAYER_PROJECTION_VIEW = 48;
constexpr XrStructureType XR_TYPE_SWAPCHAIN_IMAGE_ACQUIRE_INFO = 55;
constexpr XrStructureType XR_TYPE_SWAPCHAIN_IMAGE_WAIT_INFO = 56;
constexpr XrStructureType XR_TYPE_SWAPCHAIN_IMAGE_RELEASE_INFO = 57;
constexpr XrStructureType XR_TYPE_SWAPCHAIN_IMAGE_D3D11_KHR = 1000027001;
constexpr XrStructureType XR_TYPE_ACTION_STATE_BOOLEAN = 23;
constexpr XrStructureType XR_TYPE_ACTION_STATE_FLOAT = 24;
constexpr XrStructureType XR_TYPE_ACTION_STATE_VECTOR2F = 25;
constexpr XrStructureType XR_TYPE_ACTION_SET_CREATE_INFO = 28;
constexpr XrStructureType XR_TYPE_ACTION_CREATE_INFO = 29;
constexpr XrStructureType XR_TYPE_ACTION_SPACE_CREATE_INFO = 38;
constexpr XrStructureType XR_TYPE_SPACE_LOCATION = 42;
constexpr XrStructureType XR_TYPE_INTERACTION_PROFILE_SUGGESTED_BINDING = 51;
constexpr XrStructureType XR_TYPE_INTERACTION_PROFILE_STATE = 53;
constexpr XrStructureType XR_TYPE_ACTION_STATE_GET_INFO = 58;
constexpr XrStructureType XR_TYPE_SESSION_ACTION_SETS_ATTACH_INFO = 60;
constexpr XrStructureType XR_TYPE_ACTIONS_SYNC_INFO = 61;
constexpr XrFormFactor XR_FORM_FACTOR_HEAD_MOUNTED_DISPLAY = 1;
constexpr XrViewConfigurationType XR_VIEW_CONFIGURATION_TYPE_PRIMARY_STEREO = 2;
constexpr std::int32_t XR_ENVIRONMENT_BLEND_MODE_OPAQUE = 1;
constexpr std::int32_t XR_SESSION_STATE_READY = 2;
constexpr std::int32_t XR_SESSION_STATE_STOPPING = 6;
constexpr std::int32_t XR_SESSION_STATE_LOSS_PENDING = 7;
constexpr std::int32_t XR_SESSION_STATE_EXITING = 8;
constexpr XrSwapchainUsageFlags XR_SWAPCHAIN_USAGE_COLOR_ATTACHMENT_BIT = 0x00000001;
constexpr XrSwapchainUsageFlags XR_SWAPCHAIN_USAGE_SAMPLED_BIT = 0x00000020;
constexpr std::int32_t XR_REFERENCE_SPACE_TYPE_LOCAL = 2;
constexpr XrViewStateFlags XR_VIEW_STATE_ORIENTATION_VALID_BIT = 0x00000001;
constexpr XrViewStateFlags XR_VIEW_STATE_POSITION_VALID_BIT = 0x00000002;
constexpr XrSpaceLocationFlags XR_SPACE_LOCATION_ORIENTATION_VALID_BIT = 0x00000001;
constexpr XrSpaceLocationFlags XR_SPACE_LOCATION_POSITION_VALID_BIT = 0x00000002;
constexpr XrSpaceLocationFlags XR_SPACE_LOCATION_ORIENTATION_TRACKED_BIT = 0x00000004;
constexpr XrSpaceLocationFlags XR_SPACE_LOCATION_POSITION_TRACKED_BIT = 0x00000008;
constexpr std::int32_t XR_ACTION_TYPE_BOOLEAN_INPUT = 1;
constexpr std::int32_t XR_ACTION_TYPE_FLOAT_INPUT = 2;
constexpr std::int32_t XR_ACTION_TYPE_VECTOR2F_INPUT = 3;
constexpr std::int32_t XR_ACTION_TYPE_POSE_INPUT = 4;
constexpr XrDuration XR_INFINITE_DURATION = 0x7fffffffffffffffLL;
constexpr std::size_t XR_MAX_APPLICATION_NAME_SIZE = 128;
constexpr std::size_t XR_MAX_ENGINE_NAME_SIZE = 128;
constexpr std::size_t XR_MAX_RUNTIME_NAME_SIZE = 128;
constexpr std::size_t XR_MAX_EXTENSION_NAME_SIZE = 128;
constexpr std::size_t XR_MAX_SYSTEM_NAME_SIZE = 256;
constexpr std::size_t XR_MAX_ACTION_SET_NAME_SIZE = 64;
constexpr std::size_t XR_MAX_LOCALIZED_ACTION_SET_NAME_SIZE = 128;
constexpr std::size_t XR_MAX_ACTION_NAME_SIZE = 64;
constexpr std::size_t XR_MAX_LOCALIZED_ACTION_NAME_SIZE = 128;

constexpr XrVersion MakeVersion(std::uint16_t major, std::uint16_t minor, std::uint32_t patch)
{
    return (static_cast<XrVersion>(major) << 48) |
           (static_cast<XrVersion>(minor) << 32) |
           patch;
}

struct XrApplicationInfo
{
    char applicationName[XR_MAX_APPLICATION_NAME_SIZE];
    std::uint32_t applicationVersion;
    char engineName[XR_MAX_ENGINE_NAME_SIZE];
    std::uint32_t engineVersion;
    XrVersion apiVersion;
};

struct XrInstanceCreateInfo
{
    XrStructureType type;
    const void* next;
    XrInstanceCreateFlags createFlags;
    XrApplicationInfo applicationInfo;
    std::uint32_t enabledApiLayerCount;
    const char* const* enabledApiLayerNames;
    std::uint32_t enabledExtensionCount;
    const char* const* enabledExtensionNames;
};

struct XrInstanceProperties
{
    XrStructureType type;
    void* next;
    XrVersion runtimeVersion;
    char runtimeName[XR_MAX_RUNTIME_NAME_SIZE];
};

struct XrExtensionProperties
{
    XrStructureType type;
    void* next;
    char extensionName[XR_MAX_EXTENSION_NAME_SIZE];
    std::uint32_t extensionVersion;
};

struct XrSystemGetInfo
{
    XrStructureType type;
    const void* next;
    XrFormFactor formFactor;
};

struct XrSystemGraphicsProperties
{
    std::uint32_t maxSwapchainImageHeight;
    std::uint32_t maxSwapchainImageWidth;
    std::uint32_t maxLayerCount;
};

struct XrSystemTrackingProperties
{
    XrBool32 orientationTracking;
    XrBool32 positionTracking;
};

struct XrSystemProperties
{
    XrStructureType type;
    void* next;
    XrSystemId systemId;
    std::uint32_t vendorId;
    char systemName[XR_MAX_SYSTEM_NAME_SIZE];
    XrSystemGraphicsProperties graphicsProperties;
    XrSystemTrackingProperties trackingProperties;
};

struct XrViewConfigurationProperties
{
    XrStructureType type;
    void* next;
    XrViewConfigurationType viewConfigurationType;
    XrBool32 fovMutable;
};

struct XrViewConfigurationView
{
    XrStructureType type;
    void* next;
    std::uint32_t recommendedImageRectWidth;
    std::uint32_t maxImageRectWidth;
    std::uint32_t recommendedImageRectHeight;
    std::uint32_t maxImageRectHeight;
    std::uint32_t recommendedSwapchainSampleCount;
    std::uint32_t maxSwapchainSampleCount;
};

struct XrSessionCreateInfo
{
    XrStructureType type;
    const void* next;
    std::uint64_t createFlags;
    XrSystemId systemId;
};

struct XrGraphicsBindingD3D11KHR
{
    XrStructureType type;
    const void* next;
    ID3D11Device* device;
};

struct XrGraphicsRequirementsD3D11KHR
{
    XrStructureType type;
    void* next;
    LUID adapterLuid;
    D3D_FEATURE_LEVEL minFeatureLevel;
};

struct XrSwapchainCreateInfo
{
    XrStructureType type;
    const void* next;
    std::uint64_t createFlags;
    XrSwapchainUsageFlags usageFlags;
    std::int64_t format;
    std::uint32_t sampleCount;
    std::uint32_t width;
    std::uint32_t height;
    std::uint32_t faceCount;
    std::uint32_t arraySize;
    std::uint32_t mipCount;
};

struct XrEventDataBuffer
{
    XrStructureType type;
    const void* next;
    std::uint8_t varying[4000];
};

struct XrEventDataSessionStateChanged
{
    XrStructureType type;
    const void* next;
    XrSession session;
    std::int32_t state;
    XrTime time;
};

struct XrSessionBeginInfo
{
    XrStructureType type;
    const void* next;
    XrViewConfigurationType primaryViewConfigurationType;
};

struct XrFrameWaitInfo
{
    XrStructureType type;
    const void* next;
};

struct XrFrameState
{
    XrStructureType type;
    void* next;
    XrTime predictedDisplayTime;
    XrDuration predictedDisplayPeriod;
    XrBool32 shouldRender;
};

struct XrFrameBeginInfo
{
    XrStructureType type;
    const void* next;
};

struct XrFrameEndInfo
{
    XrStructureType type;
    const void* next;
    XrTime displayTime;
    std::int32_t environmentBlendMode;
    std::uint32_t layerCount;
    const void* const* layers;
};

struct XrQuaternionf
{
    float x;
    float y;
    float z;
    float w;
};

struct XrVector3f
{
    float x;
    float y;
    float z;
};

struct XrVector2f
{
    float x;
    float y;
};

struct XrPosef
{
    XrQuaternionf orientation;
    XrVector3f position;
};

struct XrActionSetCreateInfo
{
    XrStructureType type;
    const void* next;
    char actionSetName[XR_MAX_ACTION_SET_NAME_SIZE];
    char localizedActionSetName[XR_MAX_LOCALIZED_ACTION_SET_NAME_SIZE];
    std::uint32_t priority;
};

struct XrActionCreateInfo
{
    XrStructureType type;
    const void* next;
    char actionName[XR_MAX_ACTION_NAME_SIZE];
    std::int32_t actionType;
    std::uint32_t countSubactionPaths;
    const XrPath* subactionPaths;
    char localizedActionName[XR_MAX_LOCALIZED_ACTION_NAME_SIZE];
};

struct XrActionSuggestedBinding
{
    XrAction action;
    XrPath binding;
};

struct XrInteractionProfileSuggestedBinding
{
    XrStructureType type;
    const void* next;
    XrPath interactionProfile;
    std::uint32_t countSuggestedBindings;
    const XrActionSuggestedBinding* suggestedBindings;
};

struct XrInteractionProfileState
{
    XrStructureType type;
    void* next;
    XrPath interactionProfile;
};

struct XrSessionActionSetsAttachInfo
{
    XrStructureType type;
    const void* next;
    std::uint32_t countActionSets;
    const XrActionSet* actionSets;
};

struct XrActionSpaceCreateInfo
{
    XrStructureType type;
    const void* next;
    XrAction action;
    XrPath subactionPath;
    XrPosef poseInActionSpace;
};

struct XrActiveActionSet
{
    XrActionSet actionSet;
    XrPath subactionPath;
};

struct XrActionsSyncInfo
{
    XrStructureType type;
    const void* next;
    std::uint32_t countActiveActionSets;
    const XrActiveActionSet* activeActionSets;
};

struct XrActionStateGetInfo
{
    XrStructureType type;
    const void* next;
    XrAction action;
    XrPath subactionPath;
};

struct XrActionStateBoolean
{
    XrStructureType type;
    void* next;
    XrBool32 currentState;
    XrBool32 changedSinceLastSync;
    XrTime lastChangeTime;
    XrBool32 isActive;
};

struct XrActionStateFloat
{
    XrStructureType type;
    void* next;
    float currentState;
    XrBool32 changedSinceLastSync;
    XrTime lastChangeTime;
    XrBool32 isActive;
};

struct XrActionStateVector2f
{
    XrStructureType type;
    void* next;
    XrVector2f currentState;
    XrBool32 changedSinceLastSync;
    XrTime lastChangeTime;
    XrBool32 isActive;
};

struct XrSpaceLocation
{
    XrStructureType type;
    void* next;
    XrSpaceLocationFlags locationFlags;
    XrPosef pose;
};

struct XrFovf
{
    float angleLeft;
    float angleRight;
    float angleUp;
    float angleDown;
};

struct XrReferenceSpaceCreateInfo
{
    XrStructureType type;
    const void* next;
    std::int32_t referenceSpaceType;
    XrPosef poseInReferenceSpace;
};

struct XrViewLocateInfo
{
    XrStructureType type;
    const void* next;
    XrViewConfigurationType viewConfigurationType;
    XrTime displayTime;
    XrSpace space;
};

struct XrViewState
{
    XrStructureType type;
    void* next;
    XrViewStateFlags viewStateFlags;
};

struct XrView
{
    XrStructureType type;
    void* next;
    XrPosef pose;
    XrFovf fov;
};

struct XrOffset2Di
{
    std::int32_t x;
    std::int32_t y;
};

struct XrExtent2Di
{
    std::int32_t width;
    std::int32_t height;
};

struct XrRect2Di
{
    XrOffset2Di offset;
    XrExtent2Di extent;
};

struct XrSwapchainSubImage
{
    XrSwapchain swapchain;
    XrRect2Di imageRect;
    std::uint32_t imageArrayIndex;
};

struct XrCompositionLayerProjectionView
{
    XrStructureType type;
    const void* next;
    XrPosef pose;
    XrFovf fov;
    XrSwapchainSubImage subImage;
};

struct XrCompositionLayerProjection
{
    XrStructureType type;
    const void* next;
    XrCompositionLayerFlags layerFlags;
    XrSpace space;
    std::uint32_t viewCount;
    const XrCompositionLayerProjectionView* views;
};

struct XrSwapchainImageBaseHeader
{
    XrStructureType type;
    void* next;
};

struct XrSwapchainImageD3D11KHR
{
    XrStructureType type;
    void* next;
    ID3D11Texture2D* texture;
};

struct XrSwapchainImageAcquireInfo
{
    XrStructureType type;
    const void* next;
};

struct XrSwapchainImageWaitInfo
{
    XrStructureType type;
    const void* next;
    XrDuration timeout;
};

struct XrSwapchainImageReleaseInfo
{
    XrStructureType type;
    const void* next;
};

using PFN_xrVoidFunction = void(__stdcall*)();
using PFN_xrCreateInstance = XrResult(__stdcall*)(const XrInstanceCreateInfo*, XrInstance*);
using PFN_xrDestroyInstance = XrResult(__stdcall*)(XrInstance);
using PFN_xrGetInstanceProcAddr =
    XrResult(__stdcall*)(XrInstance, const char*, PFN_xrVoidFunction*);
using PFN_xrGetInstanceProperties = XrResult(__stdcall*)(XrInstance, XrInstanceProperties*);
using PFN_xrEnumerateInstanceExtensionProperties =
    XrResult(__stdcall*)(const char*, std::uint32_t, std::uint32_t*, XrExtensionProperties*);
using PFN_xrGetSystem = XrResult(__stdcall*)(XrInstance, const XrSystemGetInfo*, XrSystemId*);
using PFN_xrGetSystemProperties = XrResult(__stdcall*)(XrInstance, XrSystemId, XrSystemProperties*);
using PFN_xrCreateSession =
    XrResult(__stdcall*)(XrInstance, const XrSessionCreateInfo*, XrSession*);
using PFN_xrDestroySession = XrResult(__stdcall*)(XrSession);
using PFN_xrEnumerateSwapchainFormats =
    XrResult(__stdcall*)(XrSession, std::uint32_t, std::uint32_t*, std::int64_t*);
using PFN_xrCreateSwapchain =
    XrResult(__stdcall*)(XrSession, const XrSwapchainCreateInfo*, XrSwapchain*);
using PFN_xrDestroySwapchain = XrResult(__stdcall*)(XrSwapchain);
using PFN_xrEnumerateSwapchainImages =
    XrResult(__stdcall*)(XrSwapchain, std::uint32_t, std::uint32_t*, XrSwapchainImageBaseHeader*);
using PFN_xrAcquireSwapchainImage =
    XrResult(__stdcall*)(XrSwapchain, const XrSwapchainImageAcquireInfo*, std::uint32_t*);
using PFN_xrWaitSwapchainImage =
    XrResult(__stdcall*)(XrSwapchain, const XrSwapchainImageWaitInfo*);
using PFN_xrReleaseSwapchainImage =
    XrResult(__stdcall*)(XrSwapchain, const XrSwapchainImageReleaseInfo*);
using PFN_xrCreateReferenceSpace =
    XrResult(__stdcall*)(XrSession, const XrReferenceSpaceCreateInfo*, XrSpace*);
using PFN_xrDestroySpace = XrResult(__stdcall*)(XrSpace);
using PFN_xrLocateViews =
    XrResult(__stdcall*)(XrSession, const XrViewLocateInfo*, XrViewState*,
                         std::uint32_t, std::uint32_t*, XrView*);
using PFN_xrPollEvent = XrResult(__stdcall*)(XrInstance, XrEventDataBuffer*);
using PFN_xrBeginSession = XrResult(__stdcall*)(XrSession, const XrSessionBeginInfo*);
using PFN_xrEndSession = XrResult(__stdcall*)(XrSession);
using PFN_xrWaitFrame = XrResult(__stdcall*)(XrSession, const XrFrameWaitInfo*, XrFrameState*);
using PFN_xrBeginFrame = XrResult(__stdcall*)(XrSession, const XrFrameBeginInfo*);
using PFN_xrEndFrame = XrResult(__stdcall*)(XrSession, const XrFrameEndInfo*);
using PFN_xrGetD3D11GraphicsRequirementsKHR =
    XrResult(__stdcall*)(XrInstance, XrSystemId, XrGraphicsRequirementsD3D11KHR*);
using PFN_xrGetViewConfigurationProperties =
    XrResult(__stdcall*)(XrInstance, XrSystemId, XrViewConfigurationType, XrViewConfigurationProperties*);
using PFN_xrEnumerateViewConfigurationViews =
    XrResult(__stdcall*)(XrInstance, XrSystemId, XrViewConfigurationType, std::uint32_t,
                         std::uint32_t*, XrViewConfigurationView*);
using PFN_xrStringToPath = XrResult(__stdcall*)(XrInstance, const char*, XrPath*);
using PFN_xrPathToString =
    XrResult(__stdcall*)(XrInstance, XrPath, std::uint32_t, std::uint32_t*, char*);
using PFN_xrGetCurrentInteractionProfile =
    XrResult(__stdcall*)(XrSession, XrPath, XrInteractionProfileState*);
using PFN_xrCreateActionSet =
    XrResult(__stdcall*)(XrInstance, const XrActionSetCreateInfo*, XrActionSet*);
using PFN_xrDestroyActionSet = XrResult(__stdcall*)(XrActionSet);
using PFN_xrCreateAction =
    XrResult(__stdcall*)(XrActionSet, const XrActionCreateInfo*, XrAction*);
using PFN_xrDestroyAction = XrResult(__stdcall*)(XrAction);
using PFN_xrSuggestInteractionProfileBindings =
    XrResult(__stdcall*)(XrInstance, const XrInteractionProfileSuggestedBinding*);
using PFN_xrAttachSessionActionSets =
    XrResult(__stdcall*)(XrSession, const XrSessionActionSetsAttachInfo*);
using PFN_xrCreateActionSpace =
    XrResult(__stdcall*)(XrSession, const XrActionSpaceCreateInfo*, XrSpace*);
using PFN_xrSyncActions = XrResult(__stdcall*)(XrSession, const XrActionsSyncInfo*);
using PFN_xrGetActionStateBoolean =
    XrResult(__stdcall*)(XrSession, const XrActionStateGetInfo*, XrActionStateBoolean*);
using PFN_xrGetActionStateFloat =
    XrResult(__stdcall*)(XrSession, const XrActionStateGetInfo*, XrActionStateFloat*);
using PFN_xrGetActionStateVector2f =
    XrResult(__stdcall*)(XrSession, const XrActionStateGetInfo*, XrActionStateVector2f*);
using PFN_xrLocateSpace =
    XrResult(__stdcall*)(XrSpace, XrSpace, XrTime, XrSpaceLocation*);

std::string WideToUtf8(const std::wstring& value)
{
    if (value.empty())
    {
        return {};
    }

    const int size = WideCharToMultiByte(
        CP_UTF8, 0, value.c_str(), static_cast<int>(value.size()), nullptr, 0, nullptr, nullptr);
    std::string result(static_cast<std::size_t>(size), '\0');
    WideCharToMultiByte(
        CP_UTF8, 0, value.c_str(), static_cast<int>(value.size()), result.data(), size, nullptr, nullptr);
    return result;
}

std::wstring ReadActiveRuntime()
{
    HKEY key = nullptr;
    if (RegOpenKeyExW(HKEY_LOCAL_MACHINE, L"SOFTWARE\\Khronos\\OpenXR\\1", 0, KEY_READ, &key) != ERROR_SUCCESS)
    {
        return {};
    }

    wchar_t buffer[32768]{};
    DWORD type = 0;
    DWORD size = sizeof(buffer);
    const LONG status = RegQueryValueExW(
        key, L"ActiveRuntime", nullptr, &type, reinterpret_cast<BYTE*>(buffer), &size);
    RegCloseKey(key);

    if (status != ERROR_SUCCESS || (type != REG_SZ && type != REG_EXPAND_SZ))
    {
        return {};
    }

    if (type == REG_EXPAND_SZ)
    {
        wchar_t expanded[32768]{};
        if (ExpandEnvironmentStringsW(buffer, expanded, static_cast<DWORD>(std::size(expanded))) != 0)
        {
            return expanded;
        }
    }

    return buffer;
}

bool FileExists(const std::wstring& path)
{
    const DWORD attributes = GetFileAttributesW(path.c_str());
    return attributes != INVALID_FILE_ATTRIBUTES && (attributes & FILE_ATTRIBUTE_DIRECTORY) == 0;
}

std::wstring ReadEnvironmentVariable(const wchar_t* name)
{
    const DWORD required = GetEnvironmentVariableW(name, nullptr, 0);
    if (required == 0)
    {
        return {};
    }

    std::vector<wchar_t> buffer(required);
    const DWORD length = GetEnvironmentVariableW(name, buffer.data(), required);
    if (length == 0 || length >= required)
    {
        return {};
    }
    return std::wstring(buffer.data(), length);
}

std::wstring ParentDirectory(const std::wstring& path)
{
    const std::size_t separator = path.find_last_of(L"\\/");
    return separator == std::wstring::npos ? std::wstring{} : path.substr(0, separator);
}

std::wstring CurrentModuleDirectory()
{
    static int moduleAnchor = 0;
    HMODULE module = nullptr;
    if (!GetModuleHandleExW(
            GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS |
                GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT,
            reinterpret_cast<LPCWSTR>(&moduleAnchor),
            &module))
    {
        return {};
    }

    std::vector<wchar_t> path(32768);
    const DWORD length = GetModuleFileNameW(
        module, path.data(), static_cast<DWORD>(path.size()));
    if (length == 0 || length >= static_cast<DWORD>(path.size()))
    {
        return {};
    }
    return ParentDirectory(std::wstring(path.data(), length));
}

HMODULE LoadOpenXrLoader(std::wstring& loaderPath, DWORD& loadError)
{
    loadError = ERROR_SUCCESS;
    const std::wstring moduleDirectory = CurrentModuleDirectory();
    if (moduleDirectory.empty())
    {
        loadError = ERROR_PATH_NOT_FOUND;
        return nullptr;
    }

    loaderPath = moduleDirectory + L"\\openxr_loader.dll";
    if (!FileExists(loaderPath))
    {
        loadError = ERROR_FILE_NOT_FOUND;
        return nullptr;
    }

    HMODULE loader = LoadLibraryExW(
        loaderPath.c_str(),
        nullptr,
        LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR | LOAD_LIBRARY_SEARCH_SYSTEM32);
    if (loader == nullptr)
    {
        loadError = GetLastError();
    }
    return loader;
}

std::string VersionString(XrVersion version)
{
    char buffer[64]{};
    std::snprintf(
        buffer,
        sizeof(buffer),
        "%u.%u.%u",
        static_cast<unsigned>((version >> 48) & 0xffff),
        static_cast<unsigned>((version >> 32) & 0xffff),
        static_cast<unsigned>(version & 0xffffffff));
    return buffer;
}

std::string LuidString(const LUID& luid)
{
    char buffer[32]{};
    std::snprintf(
        buffer,
        sizeof(buffer),
        "%08X:%08X",
        static_cast<unsigned>(luid.HighPart),
        static_cast<unsigned>(luid.LowPart));
    return buffer;
}

std::string FeatureLevelString(D3D_FEATURE_LEVEL featureLevel)
{
    switch (featureLevel)
    {
        case D3D_FEATURE_LEVEL_9_1: return "9.1";
        case D3D_FEATURE_LEVEL_9_2: return "9.2";
        case D3D_FEATURE_LEVEL_9_3: return "9.3";
        case D3D_FEATURE_LEVEL_10_0: return "10.0";
        case D3D_FEATURE_LEVEL_10_1: return "10.1";
        case D3D_FEATURE_LEVEL_11_0: return "11.0";
        case D3D_FEATURE_LEVEL_11_1: return "11.1";
        case D3D_FEATURE_LEVEL_12_0: return "12.0";
        case D3D_FEATURE_LEVEL_12_1: return "12.1";
#ifdef D3D_FEATURE_LEVEL_12_2
        case D3D_FEATURE_LEVEL_12_2: return "12.2";
#endif
        default: return "unknown(" + std::to_string(static_cast<unsigned>(featureLevel)) + ")";
    }
}

template <typename T>
T LoadFunction(HMODULE loader, const char* name)
{
    return reinterpret_cast<T>(GetProcAddress(loader, name));
}

void AppendLine(std::string& report, const std::string& line)
{
    report += line;
    report += '\n';
}

std::string DisplayPath(const std::wstring& path, const char* unavailable)
{
    return path.empty() ? std::string(unavailable) : WideToUtf8(path);
}

bool LogRequiredExtensionAvailability(HMODULE loader, std::string& report)
{
    const auto enumerateExtensions =
        LoadFunction<PFN_xrEnumerateInstanceExtensionProperties>(
            loader, "xrEnumerateInstanceExtensionProperties");
    if (enumerateExtensions == nullptr)
    {
        AppendLine(report, "xrEnumerateInstanceExtensionProperties=<missing export>");
        AppendLine(report, "requiredExtension[XR_KHR_D3D11_enable]=unknown");
        return false;
    }

    std::uint32_t extensionCount = 0;
    XrResult result = enumerateExtensions(nullptr, 0, &extensionCount, nullptr);
    AppendLine(
        report,
        "xrEnumerateInstanceExtensionProperties(count)=" + std::to_string(result));
    if (result < XR_SUCCESS)
    {
        AppendLine(report, "requiredExtension[XR_KHR_D3D11_enable]=unknown");
        return false;
    }

    std::vector<XrExtensionProperties> extensions(extensionCount);
    for (auto& extension : extensions)
    {
        extension.type = XR_TYPE_EXTENSION_PROPERTIES;
    }
    result = enumerateExtensions(
        nullptr, extensionCount, &extensionCount, extensions.data());
    AppendLine(report, "xrEnumerateInstanceExtensionProperties=" + std::to_string(result));
    if (result < XR_SUCCESS)
    {
        AppendLine(report, "requiredExtension[XR_KHR_D3D11_enable]=unknown");
        return false;
    }

    const bool d3d11Available = std::any_of(
        extensions.begin(),
        extensions.end(),
        [](const XrExtensionProperties& extension)
        {
            return std::strcmp(extension.extensionName, "XR_KHR_D3D11_enable") == 0;
        });
    AppendLine(report, "extensionCount=" + std::to_string(extensionCount));
    AppendLine(
        report,
        "requiredExtension[XR_KHR_D3D11_enable]=" +
            std::string(d3d11Available ? "available" : "missing"));
    return d3d11Available;
}

int CopyReport(const std::string& report, char* output, std::uint32_t capacity)
{
    if (output == nullptr || capacity == 0)
    {
        return static_cast<int>(report.size() + 1);
    }

    const std::size_t copyLength = min(report.size(), static_cast<std::size_t>(capacity - 1));
    std::memcpy(output, report.data(), copyLength);
    output[copyLength] = '\0';
    return static_cast<int>(report.size() + 1);
}

const char* DxgiFormatName(DXGI_FORMAT format)
{
    switch (format)
    {
        case DXGI_FORMAT_R8G8B8A8_TYPELESS: return "R8G8B8A8_TYPELESS";
        case DXGI_FORMAT_R8G8B8A8_UNORM: return "R8G8B8A8_UNORM";
        case DXGI_FORMAT_R8G8B8A8_UNORM_SRGB: return "R8G8B8A8_UNORM_SRGB";
        case DXGI_FORMAT_B8G8R8A8_TYPELESS: return "B8G8R8A8_TYPELESS";
        case DXGI_FORMAT_B8G8R8A8_UNORM: return "B8G8R8A8_UNORM";
        case DXGI_FORMAT_B8G8R8A8_UNORM_SRGB: return "B8G8R8A8_UNORM_SRGB";
        case DXGI_FORMAT_R16G16B16A16_FLOAT: return "R16G16B16A16_FLOAT";
        case DXGI_FORMAT_R10G10B10A2_UNORM: return "R10G10B10A2_UNORM";
        default: return "other";
    }
}

struct StereoViewSizeLimits
{
    std::uint32_t recommendedWidth;
    std::uint32_t recommendedHeight;
    std::uint32_t maxWidth;
    std::uint32_t maxHeight;
};

std::string Probe(StereoViewSizeLimits* sizeLimits = nullptr)
{
    if (sizeLimits != nullptr)
    {
        *sizeLimits = {};
    }
    std::string report;
    const std::wstring activeRuntime = ReadActiveRuntime();
    const std::wstring runtimeOverride = ReadEnvironmentVariable(L"XR_RUNTIME_JSON");
    AppendLine(report, "systemActiveRuntime=" + DisplayPath(activeRuntime, "<not registered>"));
    AppendLine(report, "runtimeOverride=" + DisplayPath(runtimeOverride, "<not set>"));
    AppendLine(
        report,
        "requestedRuntime=" + DisplayPath(
            runtimeOverride.empty() ? activeRuntime : runtimeOverride,
            "<not available>"));

    std::wstring loaderPath;
    DWORD loaderError = ERROR_SUCCESS;
    HMODULE loader = LoadOpenXrLoader(loaderPath, loaderError);
    if (loader == nullptr)
    {
        AppendLine(report, "loader=" + DisplayPath(loaderPath, "<path unavailable>"));
        AppendLine(report, "loaderLoadError=" + std::to_string(loaderError));
        AppendLine(report, "status=loader-unavailable");
        return report;
    }

    AppendLine(report, "loader=" + WideToUtf8(loaderPath));
    if (!LogRequiredExtensionAvailability(loader, report))
    {
        AppendLine(report, "status=required-extension-unavailable");
        FreeLibrary(loader);
        return report;
    }

    const auto createInstance = LoadFunction<PFN_xrCreateInstance>(loader, "xrCreateInstance");
    const auto destroyInstance = LoadFunction<PFN_xrDestroyInstance>(loader, "xrDestroyInstance");
    const auto getInstanceProperties =
        LoadFunction<PFN_xrGetInstanceProperties>(loader, "xrGetInstanceProperties");
    const auto getSystem = LoadFunction<PFN_xrGetSystem>(loader, "xrGetSystem");
    const auto getSystemProperties =
        LoadFunction<PFN_xrGetSystemProperties>(loader, "xrGetSystemProperties");
    const auto getViewConfigurationProperties =
        LoadFunction<PFN_xrGetViewConfigurationProperties>(loader, "xrGetViewConfigurationProperties");
    const auto enumerateViewConfigurationViews =
        LoadFunction<PFN_xrEnumerateViewConfigurationViews>(loader, "xrEnumerateViewConfigurationViews");

    if (createInstance == nullptr || destroyInstance == nullptr || getInstanceProperties == nullptr ||
        getSystem == nullptr || getSystemProperties == nullptr ||
        getViewConfigurationProperties == nullptr || enumerateViewConfigurationViews == nullptr)
    {
        AppendLine(report, "status=loader-exports-missing");
        FreeLibrary(loader);
        return report;
    }

    XrInstanceCreateInfo createInfo{};
    createInfo.type = XR_TYPE_INSTANCE_CREATE_INFO;
    strcpy_s(createInfo.applicationInfo.applicationName, "SupermarketSimulatorVR Probe");
    createInfo.applicationInfo.applicationVersion = 1;
    strcpy_s(createInfo.applicationInfo.engineName, "BepInEx IL2CPP");
    createInfo.applicationInfo.engineVersion = 1;
    createInfo.applicationInfo.apiVersion = MakeVersion(1, 0, 0);

    XrInstance instance = nullptr;
    XrResult result = createInstance(&createInfo, &instance);
    AppendLine(report, "xrCreateInstance=" + std::to_string(result));
    if (result < XR_SUCCESS)
    {
        AppendLine(report, "status=instance-unavailable");
        FreeLibrary(loader);
        return report;
    }

    XrInstanceProperties instanceProperties{};
    instanceProperties.type = XR_TYPE_INSTANCE_PROPERTIES;
    result = getInstanceProperties(instance, &instanceProperties);
    if (result >= XR_SUCCESS)
    {
        AppendLine(report, "runtimeName=" + std::string(instanceProperties.runtimeName));
        AppendLine(report, "runtimeVersion=" + VersionString(instanceProperties.runtimeVersion));
    }
    else
    {
        AppendLine(report, "xrGetInstanceProperties=" + std::to_string(result));
    }

    XrSystemGetInfo systemGetInfo{};
    systemGetInfo.type = XR_TYPE_SYSTEM_GET_INFO;
    systemGetInfo.formFactor = XR_FORM_FACTOR_HEAD_MOUNTED_DISPLAY;
    XrSystemId systemId = 0;
    result = getSystem(instance, &systemGetInfo, &systemId);
    AppendLine(report, "xrGetSystem(HMD)=" + std::to_string(result));
    if (result < XR_SUCCESS)
    {
        AppendLine(report, "hmdAvailable=false");
        AppendLine(report, "status=hmd-unavailable");
        destroyInstance(instance);
        FreeLibrary(loader);
        return report;
    }

    std::uint32_t systemMaxWidth = 0;
    std::uint32_t systemMaxHeight = 0;
    XrSystemProperties systemProperties{};
    systemProperties.type = XR_TYPE_SYSTEM_PROPERTIES;
    result = getSystemProperties(instance, systemId, &systemProperties);
    if (result >= XR_SUCCESS)
    {
        systemMaxWidth = systemProperties.graphicsProperties.maxSwapchainImageWidth;
        systemMaxHeight = systemProperties.graphicsProperties.maxSwapchainImageHeight;
        AppendLine(report, "hmdAvailable=true");
        AppendLine(report, "systemName=" + std::string(systemProperties.systemName));
        AppendLine(report, "vendorId=" + std::to_string(systemProperties.vendorId));
        AppendLine(report, "orientationTracking=" +
            std::string(systemProperties.trackingProperties.orientationTracking ? "true" : "false"));
        AppendLine(report, "positionTracking=" +
            std::string(systemProperties.trackingProperties.positionTracking ? "true" : "false"));
        AppendLine(report, "maxSwapchain=" +
            std::to_string(systemProperties.graphicsProperties.maxSwapchainImageWidth) + "x" +
            std::to_string(systemProperties.graphicsProperties.maxSwapchainImageHeight));
        AppendLine(report, "maxLayerCount=" +
            std::to_string(systemProperties.graphicsProperties.maxLayerCount));
    }
    else
    {
        AppendLine(report, "xrGetSystemProperties=" + std::to_string(result));
    }

    XrViewConfigurationProperties viewProperties{};
    viewProperties.type = XR_TYPE_VIEW_CONFIGURATION_PROPERTIES;
    result = getViewConfigurationProperties(
        instance, systemId, XR_VIEW_CONFIGURATION_TYPE_PRIMARY_STEREO, &viewProperties);
    AppendLine(report, "xrGetViewConfigurationProperties(stereo)=" + std::to_string(result));
    if (result >= XR_SUCCESS)
    {
        AppendLine(report, "stereoFovMutable=" + std::string(viewProperties.fovMutable ? "true" : "false"));
    }

    std::uint32_t viewCount = 0;
    result = enumerateViewConfigurationViews(
        instance, systemId, XR_VIEW_CONFIGURATION_TYPE_PRIMARY_STEREO, 0, &viewCount, nullptr);
    if (result >= XR_SUCCESS && viewCount > 0)
    {
        std::vector<XrViewConfigurationView> views(viewCount);
        for (auto& view : views)
        {
            view.type = XR_TYPE_VIEW_CONFIGURATION_VIEW;
        }

        result = enumerateViewConfigurationViews(
            instance, systemId, XR_VIEW_CONFIGURATION_TYPE_PRIMARY_STEREO,
            viewCount, &viewCount, views.data());
        AppendLine(report, "xrEnumerateViewConfigurationViews=" + std::to_string(result));
        if (result >= XR_SUCCESS)
        {
            AppendLine(report, "stereoViewCount=" + std::to_string(viewCount));
            for (std::uint32_t index = 0; index < viewCount; ++index)
            {
                const auto& view = views[index];
                AppendLine(
                    report,
                    "view[" + std::to_string(index) + "]=" +
                    std::to_string(view.recommendedImageRectWidth) + "x" +
                    std::to_string(view.recommendedImageRectHeight) + ", samples=" +
                    std::to_string(view.recommendedSwapchainSampleCount));
            }
            if (sizeLimits != nullptr && viewCount == 2 &&
                systemMaxWidth != 0 && systemMaxHeight != 0)
            {
                const auto& left = views[0];
                const auto& right = views[1];
                const std::uint32_t recommendedWidth =
                    left.recommendedImageRectWidth > right.recommendedImageRectWidth
                        ? left.recommendedImageRectWidth : right.recommendedImageRectWidth;
                const std::uint32_t recommendedHeight =
                    left.recommendedImageRectHeight > right.recommendedImageRectHeight
                        ? left.recommendedImageRectHeight : right.recommendedImageRectHeight;
                std::uint32_t maxWidth =
                    left.maxImageRectWidth < right.maxImageRectWidth
                        ? left.maxImageRectWidth : right.maxImageRectWidth;
                std::uint32_t maxHeight =
                    left.maxImageRectHeight < right.maxImageRectHeight
                        ? left.maxImageRectHeight : right.maxImageRectHeight;
                if (systemMaxWidth != 0 && systemMaxWidth < maxWidth)
                {
                    maxWidth = systemMaxWidth;
                }
                if (systemMaxHeight != 0 && systemMaxHeight < maxHeight)
                {
                    maxHeight = systemMaxHeight;
                }
                if (recommendedWidth != 0 && recommendedHeight != 0 &&
                    maxWidth != 0 && maxHeight != 0)
                {
                    *sizeLimits = {
                        recommendedWidth, recommendedHeight, maxWidth, maxHeight
                    };
                    AppendLine(
                        report,
                        "sharedEyeSizeRecommendation=" +
                            std::to_string(recommendedWidth) + "x" +
                            std::to_string(recommendedHeight));
                    AppendLine(
                        report,
                        "sharedEyeSizeMaximum=" +
                            std::to_string(maxWidth) + "x" +
                            std::to_string(maxHeight));
                }
            }
        }
    }
    else
    {
        AppendLine(report, "xrEnumerateViewConfigurationViews(count)=" + std::to_string(result));
    }

    AppendLine(
        report,
        sizeLimits != nullptr && sizeLimits->maxWidth == 0
            ? "status=stereo-view-limits-unavailable" : "status=ready");
    destroyInstance(instance);
    FreeLibrary(loader);
    return report;
}

std::string ProbeD3D11Session(void* nativeTexture)
{
    std::string report;
    if (nativeTexture == nullptr)
    {
        AppendLine(report, "status=texture-unavailable");
        return report;
    }

    auto* texture = static_cast<ID3D11Texture2D*>(nativeTexture);
    ID3D11Device* device = nullptr;
    texture->GetDevice(&device);
    if (device == nullptr)
    {
        AppendLine(report, "status=d3d11-device-unavailable");
        return report;
    }

    AppendLine(report, "unityD3DFeatureLevel=" + FeatureLevelString(device->GetFeatureLevel()));

    IDXGIDevice* dxgiDevice = nullptr;
    IDXGIAdapter* adapter = nullptr;
    DXGI_ADAPTER_DESC adapterDescription{};
    LUID unityAdapterLuid{};
    HRESULT hr = device->QueryInterface(__uuidof(IDXGIDevice), reinterpret_cast<void**>(&dxgiDevice));
    if (SUCCEEDED(hr))
    {
        hr = dxgiDevice->GetAdapter(&adapter);
    }
    if (SUCCEEDED(hr))
    {
        hr = adapter->GetDesc(&adapterDescription);
    }
    if (SUCCEEDED(hr))
    {
        unityAdapterLuid = adapterDescription.AdapterLuid;
        AppendLine(report, "unityAdapter=" + WideToUtf8(adapterDescription.Description));
        AppendLine(report, "unityAdapterLuid=" + LuidString(unityAdapterLuid));
    }
    else
    {
        AppendLine(report, "dxgiAdapterQueryHresult=" + std::to_string(static_cast<long>(hr)));
    }

    if (adapter != nullptr)
    {
        adapter->Release();
    }
    if (dxgiDevice != nullptr)
    {
        dxgiDevice->Release();
    }

    const std::wstring activeRuntime = ReadActiveRuntime();
    const std::wstring runtimeOverride = ReadEnvironmentVariable(L"XR_RUNTIME_JSON");
    AppendLine(report, "systemActiveRuntime=" + DisplayPath(activeRuntime, "<not registered>"));
    AppendLine(report, "runtimeOverride=" + DisplayPath(runtimeOverride, "<not set>"));
    AppendLine(
        report,
        "requestedRuntime=" + DisplayPath(
            runtimeOverride.empty() ? activeRuntime : runtimeOverride,
            "<not available>"));
    std::wstring loaderPath;
    DWORD loaderError = ERROR_SUCCESS;
    HMODULE loader = LoadOpenXrLoader(loaderPath, loaderError);
    if (loader == nullptr)
    {
        AppendLine(report, "loaderPath=" + DisplayPath(loaderPath, "<path unavailable>"));
        AppendLine(report, "loaderLoadError=" + std::to_string(loaderError));
        AppendLine(report, "status=loader-unavailable");
        device->Release();
        return report;
    }
    AppendLine(report, "loaderPath=" + WideToUtf8(loaderPath));
    if (!LogRequiredExtensionAvailability(loader, report))
    {
        AppendLine(report, "status=required-extension-unavailable");
        FreeLibrary(loader);
        device->Release();
        return report;
    }

    const auto createInstance = LoadFunction<PFN_xrCreateInstance>(loader, "xrCreateInstance");
    const auto destroyInstance = LoadFunction<PFN_xrDestroyInstance>(loader, "xrDestroyInstance");
    const auto getInstanceProcAddr =
        LoadFunction<PFN_xrGetInstanceProcAddr>(loader, "xrGetInstanceProcAddr");
    const auto getSystem = LoadFunction<PFN_xrGetSystem>(loader, "xrGetSystem");
    const auto createSession = LoadFunction<PFN_xrCreateSession>(loader, "xrCreateSession");
    const auto destroySession = LoadFunction<PFN_xrDestroySession>(loader, "xrDestroySession");

    if (createInstance == nullptr || destroyInstance == nullptr || getInstanceProcAddr == nullptr ||
        getSystem == nullptr || createSession == nullptr || destroySession == nullptr)
    {
        AppendLine(report, "status=loader-exports-missing");
        FreeLibrary(loader);
        device->Release();
        return report;
    }

    const char* extensions[] = { "XR_KHR_D3D11_enable" };
    XrInstanceCreateInfo createInfo{};
    createInfo.type = XR_TYPE_INSTANCE_CREATE_INFO;
    strcpy_s(createInfo.applicationInfo.applicationName, "SupermarketSimulatorVR D3D11");
    createInfo.applicationInfo.applicationVersion = 1;
    strcpy_s(createInfo.applicationInfo.engineName, "Unity");
    createInfo.applicationInfo.engineVersion = 1;
    createInfo.applicationInfo.apiVersion = MakeVersion(1, 0, 0);
    createInfo.enabledExtensionCount = 1;
    createInfo.enabledExtensionNames = extensions;

    XrInstance instance = nullptr;
    XrResult result = createInstance(&createInfo, &instance);
    AppendLine(report, "xrCreateInstance(D3D11)=" + std::to_string(result));
    if (result < XR_SUCCESS)
    {
        AppendLine(report, "status=instance-unavailable");
        FreeLibrary(loader);
        device->Release();
        return report;
    }

    XrSystemGetInfo systemGetInfo{};
    systemGetInfo.type = XR_TYPE_SYSTEM_GET_INFO;
    systemGetInfo.formFactor = XR_FORM_FACTOR_HEAD_MOUNTED_DISPLAY;
    XrSystemId systemId = 0;
    result = getSystem(instance, &systemGetInfo, &systemId);
    AppendLine(report, "xrGetSystem(HMD)=" + std::to_string(result));
    if (result < XR_SUCCESS)
    {
        AppendLine(report, "status=hmd-unavailable");
        destroyInstance(instance);
        FreeLibrary(loader);
        device->Release();
        return report;
    }

    PFN_xrVoidFunction function = nullptr;
    result = getInstanceProcAddr(instance, "xrGetD3D11GraphicsRequirementsKHR", &function);
    AppendLine(report, "xrGetInstanceProcAddr(D3D11Requirements)=" + std::to_string(result));
    if (result < XR_SUCCESS || function == nullptr)
    {
        AppendLine(report, "status=d3d11-requirements-function-unavailable");
        destroyInstance(instance);
        FreeLibrary(loader);
        device->Release();
        return report;
    }

    const auto getD3D11GraphicsRequirements =
        reinterpret_cast<PFN_xrGetD3D11GraphicsRequirementsKHR>(function);
    XrGraphicsRequirementsD3D11KHR requirements{};
    requirements.type = XR_TYPE_GRAPHICS_REQUIREMENTS_D3D11_KHR;
    result = getD3D11GraphicsRequirements(instance, systemId, &requirements);
    AppendLine(report, "xrGetD3D11GraphicsRequirementsKHR=" + std::to_string(result));
    if (result < XR_SUCCESS)
    {
        AppendLine(report, "status=d3d11-requirements-unavailable");
        destroyInstance(instance);
        FreeLibrary(loader);
        device->Release();
        return report;
    }

    AppendLine(report, "runtimeAdapterLuid=" + LuidString(requirements.adapterLuid));
    AppendLine(report, "runtimeMinFeatureLevel=" + FeatureLevelString(requirements.minFeatureLevel));
    const bool adapterMatches =
        unityAdapterLuid.HighPart == requirements.adapterLuid.HighPart &&
        unityAdapterLuid.LowPart == requirements.adapterLuid.LowPart;
    const bool featureLevelSufficient = device->GetFeatureLevel() >= requirements.minFeatureLevel;
    AppendLine(report, "adapterLuidMatches=" + std::string(adapterMatches ? "true" : "false"));
    AppendLine(report, "featureLevelSufficient=" +
        std::string(featureLevelSufficient ? "true" : "false"));

    if (!adapterMatches || !featureLevelSufficient)
    {
        AppendLine(report, "status=graphics-device-incompatible");
        destroyInstance(instance);
        FreeLibrary(loader);
        device->Release();
        return report;
    }

    XrGraphicsBindingD3D11KHR graphicsBinding{};
    graphicsBinding.type = XR_TYPE_GRAPHICS_BINDING_D3D11_KHR;
    graphicsBinding.device = device;
    XrSessionCreateInfo sessionCreateInfo{};
    sessionCreateInfo.type = XR_TYPE_SESSION_CREATE_INFO;
    sessionCreateInfo.next = &graphicsBinding;
    sessionCreateInfo.systemId = systemId;

    XrSession session = nullptr;
    result = createSession(instance, &sessionCreateInfo, &session);
    AppendLine(report, "xrCreateSession(D3D11)=" + std::to_string(result));
    if (result >= XR_SUCCESS)
    {
        AppendLine(report, "sessionCreated=true");
        destroySession(session);
        AppendLine(report, "status=ready");
    }
    else
    {
        AppendLine(report, "sessionCreated=false");
        AppendLine(report, "status=session-unavailable");
    }

    destroyInstance(instance);
    FreeLibrary(loader);
    device->Release();
    return report;
}

std::mutex g_sessionMutex;
std::thread g_frameThread;
std::mutex g_renderCallbackMutex;
std::atomic<bool> g_stopRequested{false};
std::atomic<bool> g_firstFrameCompleted{false};
std::atomic<bool> g_firstProjectionSubmitted{false};
std::atomic<bool> g_firstUnityCameraCopyIssued{false};
std::atomic<std::uint64_t> g_latestUnityRenderSequence{0};
std::atomic<std::uint64_t> g_unityRenderCount{0};
std::atomic<std::uint64_t> g_openXRFrameCount{0};
std::atomic<std::uint64_t> g_repeatedUnityFrameCount{0};
std::atomic<std::uint64_t> g_lastSubmittedUnitySequence{0};
std::atomic<std::int64_t> g_predictedDisplayPeriodNs{0};
bool g_renderThreadSessionRunning = false;
bool g_renderThreadFirstFrameCompleted = false;
std::string g_sessionStatus = "status=stopped\n";
HMODULE g_loader = nullptr;
ID3D11Device* g_device = nullptr;
ID3D11DeviceContext* g_deviceContext = nullptr;
ID3D11Texture2D* g_unitySourceTextures[2]{};
ID3D11ShaderResourceView* g_unitySourceViews[2]{};
ID3D11VertexShader* g_brightnessVertexShader = nullptr;
ID3D11PixelShader* g_brightnessPixelShader = nullptr;
ID3D11SamplerState* g_brightnessSampler = nullptr;
ID3D11Buffer* g_brightnessConstantBuffer = nullptr;
std::atomic<float> g_brightnessScale{1.0f};
std::atomic<bool> g_brightnessPipelineReady{false};
std::atomic<float> g_stereoSeparationScale{1.0f};
XrInstance g_instance = nullptr;
XrSession g_session = nullptr;
XrSpace g_localSpace = nullptr;
std::vector<XrSwapchain> g_swapchains;
std::vector<XrExtent2Di> g_swapchainExtents;
std::vector<std::vector<XrSwapchainImageD3D11KHR>> g_swapchainImages;
std::vector<std::vector<ID3D11RenderTargetView*>> g_swapchainRenderTargets;
std::vector<std::vector<ID3D11CommandList*>> g_brightnessCommandLists;
std::mutex g_viewMutex;
float g_latestStereoViews[22]{};
std::uint64_t g_latestStereoViewSequence = 0;
bool g_latestStereoViewsValid = false;
struct StereoViewSnapshot
{
    std::uint64_t sequence = 0;
    XrView views[2]{};
};
std::vector<StereoViewSnapshot> g_stereoViewHistory;
std::atomic<std::uint64_t> g_lastContentPoseSequence{0};
constexpr std::size_t ControllerStateFloatCount = 50;
constexpr std::size_t ControllerHandStride = 25;
std::mutex g_controllerMutex;
float g_latestControllerState[ControllerStateFloatCount]{};
std::uint64_t g_latestControllerSequence = 0;
bool g_latestControllerStateValid = false;
XrActionSet g_controllerActionSet = nullptr;
XrAction g_aimPoseAction = nullptr;
XrAction g_gripPoseAction = nullptr;
XrAction g_triggerAction = nullptr;
XrAction g_squeezeAction = nullptr;
XrAction g_thumbstickAction = nullptr;
XrAction g_thumbstickClickAction = nullptr;
XrAction g_primaryAction = nullptr;
XrAction g_secondaryAction = nullptr;
XrAction g_menuAction = nullptr;
XrPath g_handPaths[2]{};
XrSpace g_aimSpaces[2]{};
XrSpace g_gripSpaces[2]{};
PFN_xrDestroyInstance g_destroyInstance = nullptr;
PFN_xrDestroySession g_destroySession = nullptr;
PFN_xrDestroySwapchain g_destroySwapchain = nullptr;
PFN_xrAcquireSwapchainImage g_acquireSwapchainImage = nullptr;
PFN_xrWaitSwapchainImage g_waitSwapchainImage = nullptr;
PFN_xrReleaseSwapchainImage g_releaseSwapchainImage = nullptr;
PFN_xrDestroySpace g_destroySpace = nullptr;
PFN_xrLocateViews g_locateViews = nullptr;
PFN_xrPollEvent g_pollEvent = nullptr;
PFN_xrBeginSession g_beginSession = nullptr;
PFN_xrEndSession g_endSession = nullptr;
PFN_xrWaitFrame g_waitFrame = nullptr;
PFN_xrBeginFrame g_beginFrame = nullptr;
PFN_xrEndFrame g_endFrame = nullptr;
PFN_xrStringToPath g_stringToPath = nullptr;
PFN_xrPathToString g_pathToString = nullptr;
PFN_xrGetCurrentInteractionProfile g_getCurrentInteractionProfile = nullptr;
std::string g_controllerCompatibilityReport;
PFN_xrCreateActionSet g_createActionSet = nullptr;
PFN_xrDestroyActionSet g_destroyActionSet = nullptr;
PFN_xrCreateAction g_createAction = nullptr;
PFN_xrDestroyAction g_destroyAction = nullptr;
PFN_xrSuggestInteractionProfileBindings g_suggestBindings = nullptr;
PFN_xrAttachSessionActionSets g_attachActionSets = nullptr;
PFN_xrCreateActionSpace g_createActionSpace = nullptr;
PFN_xrSyncActions g_syncActions = nullptr;
PFN_xrGetActionStateBoolean g_getActionStateBoolean = nullptr;
PFN_xrGetActionStateFloat g_getActionStateFloat = nullptr;
PFN_xrGetActionStateVector2f g_getActionStateVector2f = nullptr;
PFN_xrLocateSpace g_locateSpace = nullptr;

void SetSessionStatus(const std::string& status)
{
    std::lock_guard<std::mutex> lock(g_sessionMutex);
    g_sessionStatus = status;
}

const char* SessionStateName(std::int32_t state)
{
    switch (state)
    {
        case 0: return "UNKNOWN";
        case 1: return "IDLE";
        case 2: return "READY";
        case 3: return "SYNCHRONIZED";
        case 4: return "VISIBLE";
        case 5: return "FOCUSED";
        case 6: return "STOPPING";
        case 7: return "LOSS_PENDING";
        case 8: return "EXITING";
        default: return "UNRECOGNIZED";
    }
}

void DestroyControllerActions()
{
    for (XrSpace& space : g_aimSpaces)
    {
        if (space != nullptr && g_destroySpace != nullptr)
        {
            g_destroySpace(space);
        }
        space = nullptr;
    }
    for (XrSpace& space : g_gripSpaces)
    {
        if (space != nullptr && g_destroySpace != nullptr)
        {
            g_destroySpace(space);
        }
        space = nullptr;
    }

    XrAction* actions[] = {
        &g_aimPoseAction,
        &g_gripPoseAction,
        &g_triggerAction,
        &g_squeezeAction,
        &g_thumbstickAction,
        &g_thumbstickClickAction,
        &g_primaryAction,
        &g_secondaryAction,
        &g_menuAction
    };
    for (XrAction* action : actions)
    {
        if (*action != nullptr && g_destroyAction != nullptr)
        {
            g_destroyAction(*action);
        }
        *action = nullptr;
    }
    if (g_controllerActionSet != nullptr && g_destroyActionSet != nullptr)
    {
        g_destroyActionSet(g_controllerActionSet);
    }
    g_controllerActionSet = nullptr;
    g_handPaths[0] = 0;
    g_handPaths[1] = 0;
    {
        std::lock_guard<std::mutex> lock(g_controllerMutex);
        std::fill(
            std::begin(g_latestControllerState),
            std::end(g_latestControllerState),
            0.0f);
        g_latestControllerSequence = 0;
        g_latestControllerStateValid = false;
    }
}

bool PathFromString(const char* text, XrPath& path)
{
    path = 0;
    return g_stringToPath != nullptr &&
           g_stringToPath(g_instance, text, &path) >= XR_SUCCESS &&
           path != 0;
}

bool CreateControllerAction(
    const char* name,
    const char* localizedName,
    std::int32_t type,
    XrAction& action,
    std::string& report)
{
    XrActionCreateInfo info{};
    info.type = XR_TYPE_ACTION_CREATE_INFO;
    info.actionType = type;
    info.countSubactionPaths = 2;
    info.subactionPaths = g_handPaths;
    strcpy_s(info.actionName, name);
    strcpy_s(info.localizedActionName, localizedName);
    const XrResult result = g_createAction(g_controllerActionSet, &info, &action);
    AppendLine(report, "xrCreateAction(" + std::string(name) + ")=" + std::to_string(result));
    return result >= XR_SUCCESS;
}

void AddSuggestedBinding(
    std::vector<XrActionSuggestedBinding>& bindings,
    XrAction action,
    const char* pathText)
{
    XrPath path = 0;
    if (PathFromString(pathText, path))
    {
        bindings.push_back({ action, path });
    }
}

void SuggestControllerBindings(
    const char* profileText,
    bool touchLayout,
    std::string& report)
{
    XrPath profile = 0;
    if (!PathFromString(profileText, profile))
    {
        AppendLine(report, "controllerProfilePath=unavailable");
        return;
    }

    std::vector<XrActionSuggestedBinding> bindings;
    AddSuggestedBinding(bindings, g_aimPoseAction, "/user/hand/left/input/aim/pose");
    AddSuggestedBinding(bindings, g_aimPoseAction, "/user/hand/right/input/aim/pose");
    AddSuggestedBinding(bindings, g_gripPoseAction, "/user/hand/left/input/grip/pose");
    AddSuggestedBinding(bindings, g_gripPoseAction, "/user/hand/right/input/grip/pose");
    AddSuggestedBinding(bindings, g_triggerAction, "/user/hand/left/input/trigger/value");
    AddSuggestedBinding(bindings, g_triggerAction, "/user/hand/right/input/trigger/value");
    AddSuggestedBinding(bindings, g_squeezeAction, "/user/hand/left/input/squeeze/value");
    AddSuggestedBinding(bindings, g_squeezeAction, "/user/hand/right/input/squeeze/value");
    AddSuggestedBinding(bindings, g_thumbstickAction, "/user/hand/left/input/thumbstick");
    AddSuggestedBinding(bindings, g_thumbstickAction, "/user/hand/right/input/thumbstick");
    AddSuggestedBinding(bindings, g_thumbstickClickAction, "/user/hand/left/input/thumbstick/click");
    AddSuggestedBinding(bindings, g_thumbstickClickAction, "/user/hand/right/input/thumbstick/click");
    AddSuggestedBinding(
        bindings,
        g_primaryAction,
        touchLayout ? "/user/hand/left/input/x/click" : "/user/hand/left/input/a/click");
    AddSuggestedBinding(bindings, g_primaryAction, "/user/hand/right/input/a/click");
    AddSuggestedBinding(
        bindings,
        g_secondaryAction,
        touchLayout ? "/user/hand/left/input/y/click" : "/user/hand/left/input/b/click");
    AddSuggestedBinding(bindings, g_secondaryAction, "/user/hand/right/input/b/click");
    AddSuggestedBinding(bindings, g_menuAction, "/user/hand/left/input/menu/click");

    XrInteractionProfileSuggestedBinding info{};
    info.type = XR_TYPE_INTERACTION_PROFILE_SUGGESTED_BINDING;
    info.interactionProfile = profile;
    info.countSuggestedBindings = static_cast<std::uint32_t>(bindings.size());
    info.suggestedBindings = bindings.data();
    const XrResult result = g_suggestBindings(g_instance, &info);
    AppendLine(
        report,
        "xrSuggestBindings(" + std::string(profileText) + ")=" +
            std::to_string(result));
}

bool CreateControllerActions(std::string& report)
{
    if (g_stringToPath == nullptr || g_createActionSet == nullptr ||
        g_destroyActionSet == nullptr || g_createAction == nullptr ||
        g_destroyAction == nullptr || g_suggestBindings == nullptr ||
        g_attachActionSets == nullptr || g_createActionSpace == nullptr ||
        g_syncActions == nullptr || g_getActionStateBoolean == nullptr ||
        g_getActionStateFloat == nullptr || g_getActionStateVector2f == nullptr ||
        g_locateSpace == nullptr)
    {
        AppendLine(report, "controllerActions=exports-unavailable");
        return false;
    }

    if (!PathFromString("/user/hand/left", g_handPaths[0]) ||
        !PathFromString("/user/hand/right", g_handPaths[1]))
    {
        AppendLine(report, "controllerActions=hand-paths-unavailable");
        return false;
    }

    XrActionSetCreateInfo actionSetInfo{};
    actionSetInfo.type = XR_TYPE_ACTION_SET_CREATE_INFO;
    strcpy_s(actionSetInfo.actionSetName, "gameplay_probe");
    strcpy_s(actionSetInfo.localizedActionSetName, "Gameplay Controller Probe");
    const XrResult actionSetResult =
        g_createActionSet(g_instance, &actionSetInfo, &g_controllerActionSet);
    AppendLine(report, "xrCreateActionSet=" + std::to_string(actionSetResult));
    if (actionSetResult < XR_SUCCESS)
    {
        DestroyControllerActions();
        return false;
    }

    const bool actionsCreated =
        CreateControllerAction("aim_pose", "Aim Pose", XR_ACTION_TYPE_POSE_INPUT, g_aimPoseAction, report) &&
        CreateControllerAction("grip_pose", "Grip Pose", XR_ACTION_TYPE_POSE_INPUT, g_gripPoseAction, report) &&
        CreateControllerAction("trigger", "Trigger", XR_ACTION_TYPE_FLOAT_INPUT, g_triggerAction, report) &&
        CreateControllerAction("squeeze", "Squeeze", XR_ACTION_TYPE_FLOAT_INPUT, g_squeezeAction, report) &&
        CreateControllerAction("thumbstick", "Thumbstick", XR_ACTION_TYPE_VECTOR2F_INPUT, g_thumbstickAction, report) &&
        CreateControllerAction("thumbstick_click", "Thumbstick Click", XR_ACTION_TYPE_BOOLEAN_INPUT, g_thumbstickClickAction, report) &&
        CreateControllerAction("primary", "Primary Button", XR_ACTION_TYPE_BOOLEAN_INPUT, g_primaryAction, report) &&
        CreateControllerAction("secondary", "Secondary Button", XR_ACTION_TYPE_BOOLEAN_INPUT, g_secondaryAction, report) &&
        CreateControllerAction("menu", "Menu Button", XR_ACTION_TYPE_BOOLEAN_INPUT, g_menuAction, report);
    if (!actionsCreated)
    {
        DestroyControllerActions();
        AppendLine(report, "controllerActions=create-failed");
        return false;
    }

    SuggestControllerBindings("/interaction_profiles/oculus/touch_controller", true, report);
    SuggestControllerBindings("/interaction_profiles/valve/index_controller", false, report);

    XrSessionActionSetsAttachInfo attachInfo{};
    attachInfo.type = XR_TYPE_SESSION_ACTION_SETS_ATTACH_INFO;
    attachInfo.countActionSets = 1;
    attachInfo.actionSets = &g_controllerActionSet;
    XrResult result = g_attachActionSets(g_session, &attachInfo);
    AppendLine(report, "xrAttachSessionActionSets=" + std::to_string(result));
    if (result < XR_SUCCESS)
    {
        DestroyControllerActions();
        AppendLine(report, "controllerActions=attach-failed");
        return false;
    }

    for (std::size_t hand = 0; hand < 2; ++hand)
    {
        XrActionSpaceCreateInfo spaceInfo{};
        spaceInfo.type = XR_TYPE_ACTION_SPACE_CREATE_INFO;
        spaceInfo.subactionPath = g_handPaths[hand];
        spaceInfo.poseInActionSpace.orientation.w = 1.0f;
        spaceInfo.action = g_aimPoseAction;
        result = g_createActionSpace(g_session, &spaceInfo, &g_aimSpaces[hand]);
        AppendLine(report, "xrCreateAimSpace[" + std::to_string(hand) + "]=" + std::to_string(result));
        if (result < XR_SUCCESS)
        {
            DestroyControllerActions();
            return false;
        }
        spaceInfo.action = g_gripPoseAction;
        result = g_createActionSpace(g_session, &spaceInfo, &g_gripSpaces[hand]);
        AppendLine(report, "xrCreateGripSpace[" + std::to_string(hand) + "]=" + std::to_string(result));
        if (result < XR_SUCCESS)
        {
            DestroyControllerActions();
            return false;
        }
    }

    AppendLine(report, "controllerActions=ready-read-only");
    return true;
}

XrActionStateFloat ReadFloatAction(XrAction action, XrPath handPath)
{
    XrActionStateGetInfo info{};
    info.type = XR_TYPE_ACTION_STATE_GET_INFO;
    info.action = action;
    info.subactionPath = handPath;
    XrActionStateFloat state{};
    state.type = XR_TYPE_ACTION_STATE_FLOAT;
    g_getActionStateFloat(g_session, &info, &state);
    return state;
}

XrActionStateBoolean ReadBooleanAction(XrAction action, XrPath handPath)
{
    XrActionStateGetInfo info{};
    info.type = XR_TYPE_ACTION_STATE_GET_INFO;
    info.action = action;
    info.subactionPath = handPath;
    XrActionStateBoolean state{};
    state.type = XR_TYPE_ACTION_STATE_BOOLEAN;
    g_getActionStateBoolean(g_session, &info, &state);
    return state;
}

void WritePose(float* values, const XrSpaceLocation& location)
{
    values[0] = location.pose.position.x;
    values[1] = location.pose.position.y;
    values[2] = location.pose.position.z;
    values[3] = location.pose.orientation.x;
    values[4] = location.pose.orientation.y;
    values[5] = location.pose.orientation.z;
    values[6] = location.pose.orientation.w;
    values[7] = static_cast<float>(location.locationFlags);
}

void UpdateControllerState(XrTime displayTime)
{
    if (g_controllerActionSet == nullptr)
    {
        return;
    }

    XrActiveActionSet activeSet{};
    activeSet.actionSet = g_controllerActionSet;
    XrActionsSyncInfo syncInfo{};
    syncInfo.type = XR_TYPE_ACTIONS_SYNC_INFO;
    syncInfo.countActiveActionSets = 1;
    syncInfo.activeActionSets = &activeSet;
    if (g_syncActions(g_session, &syncInfo) < XR_SUCCESS)
    {
        return;
    }

    float snapshot[ControllerStateFloatCount]{};
    for (std::size_t hand = 0; hand < 2; ++hand)
    {
        float* values = snapshot + hand * ControllerHandStride;
        XrSpaceLocation grip{};
        grip.type = XR_TYPE_SPACE_LOCATION;
        g_locateSpace(g_gripSpaces[hand], g_localSpace, displayTime, &grip);
        WritePose(values, grip);

        XrSpaceLocation aim{};
        aim.type = XR_TYPE_SPACE_LOCATION;
        g_locateSpace(g_aimSpaces[hand], g_localSpace, displayTime, &aim);
        WritePose(values + 8, aim);

        XrActionStateGetInfo thumbInfo{};
        thumbInfo.type = XR_TYPE_ACTION_STATE_GET_INFO;
        thumbInfo.action = g_thumbstickAction;
        thumbInfo.subactionPath = g_handPaths[hand];
        XrActionStateVector2f thumb{};
        thumb.type = XR_TYPE_ACTION_STATE_VECTOR2F;
        g_getActionStateVector2f(g_session, &thumbInfo, &thumb);
        const XrActionStateFloat trigger = ReadFloatAction(g_triggerAction, g_handPaths[hand]);
        const XrActionStateFloat squeeze = ReadFloatAction(g_squeezeAction, g_handPaths[hand]);
        const XrActionStateBoolean thumbstickClick =
            ReadBooleanAction(g_thumbstickClickAction, g_handPaths[hand]);
        const XrActionStateBoolean primary = ReadBooleanAction(g_primaryAction, g_handPaths[hand]);
        const XrActionStateBoolean secondary = ReadBooleanAction(g_secondaryAction, g_handPaths[hand]);
        const XrActionStateBoolean menu = ReadBooleanAction(g_menuAction, g_handPaths[hand]);

        values[16] = thumb.currentState.x;
        values[17] = thumb.currentState.y;
        values[18] = trigger.currentState;
        values[19] = squeeze.currentState;
        values[20] = primary.currentState != 0 ? 1.0f : 0.0f;
        values[21] = secondary.currentState != 0 ? 1.0f : 0.0f;
        values[22] = menu.currentState != 0 ? 1.0f : 0.0f;
        values[24] = thumbstickClick.currentState != 0 ? 1.0f : 0.0f;
        std::uint32_t activeFlags = 0;
        activeFlags |= (grip.locationFlags & XR_SPACE_LOCATION_POSITION_VALID_BIT) != 0 ? 1u : 0u;
        activeFlags |= (aim.locationFlags & XR_SPACE_LOCATION_POSITION_VALID_BIT) != 0 ? 2u : 0u;
        activeFlags |= thumb.isActive != 0 ? 4u : 0u;
        activeFlags |= trigger.isActive != 0 ? 8u : 0u;
        activeFlags |= squeeze.isActive != 0 ? 16u : 0u;
        activeFlags |= primary.isActive != 0 ? 32u : 0u;
        activeFlags |= secondary.isActive != 0 ? 64u : 0u;
        activeFlags |= menu.isActive != 0 ? 128u : 0u;
        activeFlags |= thumbstickClick.isActive != 0 ? 256u : 0u;
        values[23] = static_cast<float>(activeFlags);
    }

    {
        std::lock_guard<std::mutex> lock(g_controllerMutex);
        std::copy(std::begin(snapshot), std::end(snapshot), g_latestControllerState);
        ++g_latestControllerSequence;
        g_latestControllerStateValid = true;
    }

    // Sample diagnostic state roughly once per second; the render path above
    // continues using the same action data without extra per-frame work.
    if (g_openXRFrameCount.load() % 90 != 0)
    {
        return;
    }
    std::string compatibility;
    constexpr const char* actionNames[] = {
        "gripPose", "aimPose", "thumbstick", "trigger", "squeeze",
        "primary", "secondary", "menu", "thumbstickClick"
    };
    for (std::size_t hand = 0; hand < 2; ++hand)
    {
        std::string profile = "unavailable";
        if (g_getCurrentInteractionProfile != nullptr && g_pathToString != nullptr)
        {
            XrInteractionProfileState profileState{};
            profileState.type = XR_TYPE_INTERACTION_PROFILE_STATE;
            const XrResult result = g_getCurrentInteractionProfile(
                g_session, g_handPaths[hand], &profileState);
            if (result < XR_SUCCESS)
            {
                profile = "query-error(" + std::to_string(result) + ")";
            }
            else if (profileState.interactionProfile == 0)
            {
                profile = "none";
            }
            else
            {
                char path[256]{};
                std::uint32_t required = 0;
                const XrResult pathResult = g_pathToString(
                    g_instance, profileState.interactionProfile,
                    static_cast<std::uint32_t>(sizeof(path)), &required, path);
                profile = pathResult >= XR_SUCCESS
                    ? std::string(path)
                    : "path-error(" + std::to_string(pathResult) + ")";
            }
        }
        AppendLine(compatibility,
            "controllerProfile[" + std::to_string(hand) + "]=" + profile);
        const std::uint32_t mask =
            static_cast<std::uint32_t>(snapshot[hand * ControllerHandStride + 23]);
        std::string active;
        for (std::size_t bit = 0; bit < std::size(actionNames); ++bit)
        {
            if ((mask & (1u << bit)) != 0)
            {
                if (!active.empty())
                {
                    active += ',';
                }
                active += actionNames[bit];
            }
        }
        AppendLine(compatibility,
            "controllerAvailableInputs[" + std::to_string(hand) + "]=" +
                (active.empty() ? "none" : active));
    }
    {
        std::lock_guard<std::mutex> lock(g_sessionMutex);
        g_controllerCompatibilityReport = std::move(compatibility);
    }
}

bool CreateBrightnessPipeline(std::int64_t textureFormat, std::string& report)
{
    constexpr char shaderSource[] = R"(
Texture2D sourceTexture : register(t0);
SamplerState sourceSampler : register(s0);
cbuffer BrightnessParameters : register(b0)
{
    float brightnessScale;
    float3 padding;
};

struct VertexOutput
{
    float4 position : SV_POSITION;
    float2 uv : TEXCOORD0;
};

VertexOutput VSMain(uint vertexId : SV_VertexID)
{
    VertexOutput output;
    float2 uv = float2((vertexId << 1) & 2, vertexId & 2);
    output.position = float4(uv * float2(2.0, -2.0) + float2(-1.0, 1.0), 0.0, 1.0);
    output.uv = uv;
    return output;
}

float4 PSMain(VertexOutput input) : SV_TARGET
{
    float4 color = sourceTexture.SampleLevel(sourceSampler, input.uv, 0.0);
    return float4(saturate(color.rgb * brightnessScale), color.a);
}
)";

    ID3DBlob* vertexBytecode = nullptr;
    ID3DBlob* pixelBytecode = nullptr;
    ID3DBlob* errors = nullptr;
    HRESULT result = D3DCompile(
        shaderSource,
        sizeof(shaderSource) - 1,
        "SSVRBrightness",
        nullptr,
        nullptr,
        "VSMain",
        "vs_5_0",
        D3DCOMPILE_OPTIMIZATION_LEVEL3,
        0,
        &vertexBytecode,
        &errors);
    if (FAILED(result))
    {
        AppendLine(report, "brightnessVertexCompileHresult=" + std::to_string(result));
        if (errors != nullptr)
        {
            errors->Release();
        }
        return false;
    }
    if (errors != nullptr)
    {
        errors->Release();
        errors = nullptr;
    }

    result = D3DCompile(
        shaderSource,
        sizeof(shaderSource) - 1,
        "SSVRBrightness",
        nullptr,
        nullptr,
        "PSMain",
        "ps_5_0",
        D3DCOMPILE_OPTIMIZATION_LEVEL3,
        0,
        &pixelBytecode,
        &errors);
    if (FAILED(result))
    {
        AppendLine(report, "brightnessPixelCompileHresult=" + std::to_string(result));
        vertexBytecode->Release();
        if (errors != nullptr)
        {
            errors->Release();
        }
        return false;
    }
    if (errors != nullptr)
    {
        errors->Release();
    }

    result = g_device->CreateVertexShader(
        vertexBytecode->GetBufferPointer(),
        vertexBytecode->GetBufferSize(),
        nullptr,
            &g_brightnessVertexShader);
    if (SUCCEEDED(result))
    {
        result = g_device->CreatePixelShader(
            pixelBytecode->GetBufferPointer(),
            pixelBytecode->GetBufferSize(),
            nullptr,
            &g_brightnessPixelShader);
    }
    vertexBytecode->Release();
    pixelBytecode->Release();
    if (FAILED(result))
    {
        AppendLine(report, "brightnessShaderCreateHresult=" + std::to_string(result));
        return false;
    }

    D3D11_SAMPLER_DESC samplerDescription{};
    samplerDescription.Filter = D3D11_FILTER_MIN_MAG_MIP_POINT;
    samplerDescription.AddressU = D3D11_TEXTURE_ADDRESS_CLAMP;
    samplerDescription.AddressV = D3D11_TEXTURE_ADDRESS_CLAMP;
    samplerDescription.AddressW = D3D11_TEXTURE_ADDRESS_CLAMP;
    samplerDescription.MaxLOD = D3D11_FLOAT32_MAX;
    result = g_device->CreateSamplerState(&samplerDescription, &g_brightnessSampler);
    if (FAILED(result))
    {
        AppendLine(report, "brightnessSamplerCreateHresult=" + std::to_string(result));
        return false;
    }

    D3D11_BUFFER_DESC constantBufferDescription{};
    constantBufferDescription.ByteWidth = 16;
    constantBufferDescription.Usage = D3D11_USAGE_DEFAULT;
    constantBufferDescription.BindFlags = D3D11_BIND_CONSTANT_BUFFER;
    result = g_device->CreateBuffer(
        &constantBufferDescription,
        nullptr,
        &g_brightnessConstantBuffer);
    if (FAILED(result))
    {
        AppendLine(report, "brightnessConstantBufferCreateHresult=" + std::to_string(result));
        return false;
    }

    for (std::size_t eye = 0; eye < 2; ++eye)
    {
        D3D11_SHADER_RESOURCE_VIEW_DESC sourceViewDescription{};
        sourceViewDescription.Format = static_cast<DXGI_FORMAT>(textureFormat);
        sourceViewDescription.ViewDimension = D3D11_SRV_DIMENSION_TEXTURE2D;
        sourceViewDescription.Texture2D.MipLevels = 1;
        result = g_device->CreateShaderResourceView(
            g_unitySourceTextures[eye],
            &sourceViewDescription,
            &g_unitySourceViews[eye]);
        if (FAILED(result))
        {
            AppendLine(
                report,
                "brightnessSourceViewHresult[" + std::to_string(eye) + "]=" +
                    std::to_string(result));
            return false;
        }
    }

    g_brightnessCommandLists.resize(g_swapchainRenderTargets.size());
    for (std::size_t eye = 0; eye < g_swapchainRenderTargets.size(); ++eye)
    {
        auto& commandLists = g_brightnessCommandLists[eye];
        commandLists.resize(g_swapchainRenderTargets[eye].size(), nullptr);
        for (std::size_t image = 0; image < commandLists.size(); ++image)
        {
            ID3D11DeviceContext* deferredContext = nullptr;
            result = g_device->CreateDeferredContext(0, &deferredContext);
            if (FAILED(result) || deferredContext == nullptr)
            {
                AppendLine(report, "brightnessDeferredContextHresult=" + std::to_string(result));
                return false;
            }

            D3D11_VIEWPORT viewport{};
            viewport.Width = static_cast<float>(g_swapchainExtents[eye].width);
            viewport.Height = static_cast<float>(g_swapchainExtents[eye].height);
            viewport.MaxDepth = 1.0f;
            ID3D11RenderTargetView* renderTarget = g_swapchainRenderTargets[eye][image];
            deferredContext->RSSetViewports(1, &viewport);
            deferredContext->OMSetRenderTargets(1, &renderTarget, nullptr);
            deferredContext->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
            deferredContext->VSSetShader(g_brightnessVertexShader, nullptr, 0);
            deferredContext->PSSetShader(g_brightnessPixelShader, nullptr, 0);
            deferredContext->PSSetShaderResources(0, 1, &g_unitySourceViews[eye]);
            deferredContext->PSSetSamplers(0, 1, &g_brightnessSampler);
            deferredContext->PSSetConstantBuffers(0, 1, &g_brightnessConstantBuffer);
            deferredContext->Draw(3, 0);
            result = deferredContext->FinishCommandList(FALSE, &commandLists[image]);
            deferredContext->Release();
            if (FAILED(result) || commandLists[image] == nullptr)
            {
                AppendLine(report, "brightnessCommandListHresult=" + std::to_string(result));
                return false;
            }
        }
    }

    AppendLine(report, "brightnessPipeline=native-d3d11-shader");
    return true;
}

void FrameThreadMain()
{
    while (!g_stopRequested.load())
    {
        XrEventDataBuffer event{};
        event.type = XR_TYPE_EVENT_DATA_BUFFER;
        XrResult eventResult = XR_SUCCESS;

        while ((eventResult = g_pollEvent(g_instance, &event)) == XR_SUCCESS)
        {
            if (event.type == XR_TYPE_EVENT_DATA_SESSION_STATE_CHANGED)
            {
                const auto* changed =
                    reinterpret_cast<const XrEventDataSessionStateChanged*>(&event);
                std::string status =
                    "sessionState=" + std::string(SessionStateName(changed->state)) + "\n";

                if (changed->state == XR_SESSION_STATE_READY &&
                    !g_renderThreadSessionRunning)
                {
                    XrSessionBeginInfo beginInfo{};
                    beginInfo.type = XR_TYPE_SESSION_BEGIN_INFO;
                    beginInfo.primaryViewConfigurationType =
                        XR_VIEW_CONFIGURATION_TYPE_PRIMARY_STEREO;
                    const XrResult result = g_beginSession(g_session, &beginInfo);
                    status += "xrBeginSession=" + std::to_string(result) + "\n";
                    g_renderThreadSessionRunning = result >= XR_SUCCESS;
                    if (result < XR_SUCCESS)
                    {
                        status += "status=session-begin-error\n";
                        SetSessionStatus(status);
                        g_stopRequested.store(true);
                        break;
                    }
                }
                else if (changed->state == XR_SESSION_STATE_STOPPING &&
                         g_renderThreadSessionRunning)
                {
                    const XrResult result = g_endSession(g_session);
                    status += "xrEndSession=" + std::to_string(result) + "\n";
                    g_renderThreadSessionRunning = false;
                    if (result < XR_SUCCESS)
                    {
                        status += "status=session-end-error\n";
                        SetSessionStatus(status);
                        g_stopRequested.store(true);
                        break;
                    }
                }
                else if (changed->state == XR_SESSION_STATE_EXITING ||
                         changed->state == XR_SESSION_STATE_LOSS_PENDING)
                {
                    status += "status=runtime-exit\n";
                    SetSessionStatus(status);
                    g_stopRequested.store(true);
                    break;
                }

                status +=
                    g_renderThreadSessionRunning ? "status=running\n" : "status=waiting\n";
                SetSessionStatus(status);
            }

            event = {};
            event.type = XR_TYPE_EVENT_DATA_BUFFER;
        }

        if (eventResult < XR_SUCCESS)
        {
            SetSessionStatus(
                "xrPollEvent=" + std::to_string(eventResult) + "\nstatus=event-error\n");
            break;
        }

        if (g_stopRequested.load())
        {
            break;
        }

        if (!g_renderThreadSessionRunning)
        {
            return;
        }

        XrFrameWaitInfo waitInfo{};
        waitInfo.type = XR_TYPE_FRAME_WAIT_INFO;
        XrFrameState frameState{};
        frameState.type = XR_TYPE_FRAME_STATE;
        XrResult result = g_waitFrame(g_session, &waitInfo, &frameState);
        if (result < XR_SUCCESS)
        {
            SetSessionStatus(
                "xrWaitFrame=" + std::to_string(result) + "\nstatus=frame-error\n");
            break;
        }
        g_predictedDisplayPeriodNs.store(frameState.predictedDisplayPeriod);

        XrFrameBeginInfo beginInfo{};
        beginInfo.type = XR_TYPE_FRAME_BEGIN_INFO;
        result = g_beginFrame(g_session, &beginInfo);
        if (result < XR_SUCCESS)
        {
            SetSessionStatus(
                "xrBeginFrame=" + std::to_string(result) + "\nstatus=frame-error\n");
            break;
        }

        UpdateControllerState(frameState.predictedDisplayTime);

        XrFrameEndInfo endInfo{};
        endInfo.type = XR_TYPE_FRAME_END_INFO;
        endInfo.displayTime = frameState.predictedDisplayTime;
        endInfo.environmentBlendMode = XR_ENVIRONMENT_BLEND_MODE_OPAQUE;

        std::vector<XrView> locatedViews(g_swapchains.size());
        for (auto& view : locatedViews)
        {
            view.type = XR_TYPE_VIEW;
        }
        XrViewState viewState{};
        viewState.type = XR_TYPE_VIEW_STATE;
        XrViewLocateInfo locateInfo{};
        locateInfo.type = XR_TYPE_VIEW_LOCATE_INFO;
        locateInfo.viewConfigurationType = XR_VIEW_CONFIGURATION_TYPE_PRIMARY_STEREO;
        locateInfo.displayTime = frameState.predictedDisplayTime;
        locateInfo.space = g_localSpace;
        std::uint32_t locatedViewCount = 0;
        result = g_locateViews(
            g_session,
            &locateInfo,
            &viewState,
            static_cast<std::uint32_t>(locatedViews.size()),
            &locatedViewCount,
            locatedViews.data());

        std::vector<XrCompositionLayerProjectionView> projectionViews;
        XrCompositionLayerProjection projectionLayer{};
        const void* layers[1]{};
        bool projectionReady =
            result >= XR_SUCCESS &&
            locatedViewCount == g_swapchains.size() &&
            (viewState.viewStateFlags & XR_VIEW_STATE_ORIENTATION_VALID_BIT) != 0 &&
            (viewState.viewStateFlags & XR_VIEW_STATE_POSITION_VALID_BIT) != 0;

        if (projectionReady && frameState.shouldRender)
        {
            if (locatedViewCount >= 2)
            {
                const float separationScale = g_stereoSeparationScale.load();
                const XrVector3f center{
                    (locatedViews[0].pose.position.x + locatedViews[1].pose.position.x) * 0.5f,
                    (locatedViews[0].pose.position.y + locatedViews[1].pose.position.y) * 0.5f,
                    (locatedViews[0].pose.position.z + locatedViews[1].pose.position.z) * 0.5f
                };
                for (std::uint32_t index = 0; index < 2; ++index)
                {
                    XrVector3f& position = locatedViews[index].pose.position;
                    position.x = center.x + (position.x - center.x) * separationScale;
                    position.y = center.y + (position.y - center.y) * separationScale;
                    position.z = center.z + (position.z - center.z) * separationScale;
                }
            }

            {
                std::lock_guard<std::mutex> lock(g_viewMutex);
                for (std::uint32_t index = 0; index < locatedViewCount; ++index)
                {
                    const std::size_t offset = static_cast<std::size_t>(index) * 11;
                    const XrView& view = locatedViews[index];
                    g_latestStereoViews[offset + 0] = view.pose.position.x;
                    g_latestStereoViews[offset + 1] = view.pose.position.y;
                    g_latestStereoViews[offset + 2] = view.pose.position.z;
                    g_latestStereoViews[offset + 3] = view.pose.orientation.x;
                    g_latestStereoViews[offset + 4] = view.pose.orientation.y;
                    g_latestStereoViews[offset + 5] = view.pose.orientation.z;
                    g_latestStereoViews[offset + 6] = view.pose.orientation.w;
                    g_latestStereoViews[offset + 7] = view.fov.angleLeft;
                    g_latestStereoViews[offset + 8] = view.fov.angleRight;
                    g_latestStereoViews[offset + 9] = view.fov.angleUp;
                    g_latestStereoViews[offset + 10] = view.fov.angleDown;
                }
                ++g_latestStereoViewSequence;
                g_latestStereoViewsValid = true;
                StereoViewSnapshot snapshot{};
                snapshot.sequence = g_latestStereoViewSequence;
                snapshot.views[0] = locatedViews[0];
                snapshot.views[1] = locatedViews[1];
                g_stereoViewHistory.push_back(snapshot);
                if (g_stereoViewHistory.size() > 64)
                {
                    g_stereoViewHistory.erase(g_stereoViewHistory.begin());
                }
            }

            std::vector<XrView> contentViews = locatedViews;
            const std::uint64_t unityRenderSequence =
                g_latestUnityRenderSequence.load();
            if (unityRenderSequence != 0)
            {
                std::lock_guard<std::mutex> lock(g_viewMutex);
                const auto snapshot = std::find_if(
                    g_stereoViewHistory.rbegin(),
                    g_stereoViewHistory.rend(),
                    [unityRenderSequence](const StereoViewSnapshot& candidate)
                    {
                        return candidate.sequence == unityRenderSequence;
                    });
                if (snapshot != g_stereoViewHistory.rend())
                {
                    contentViews[0] = snapshot->views[0];
                    contentViews[1] = snapshot->views[1];
                    g_lastContentPoseSequence.store(unityRenderSequence);
                }
            }

            projectionViews.resize(locatedViewCount);
            for (std::uint32_t index = 0; index < locatedViewCount; ++index)
            {
                XrSwapchainImageAcquireInfo acquireInfo{};
                acquireInfo.type = XR_TYPE_SWAPCHAIN_IMAGE_ACQUIRE_INFO;
                std::uint32_t imageIndex = 0;
                result = g_acquireSwapchainImage(
                    g_swapchains[index], &acquireInfo, &imageIndex);
                if (result < XR_SUCCESS)
                {
                    projectionReady = false;
                    break;
                }

                XrSwapchainImageWaitInfo imageWaitInfo{};
                imageWaitInfo.type = XR_TYPE_SWAPCHAIN_IMAGE_WAIT_INFO;
                imageWaitInfo.timeout = XR_INFINITE_DURATION;
                result = g_waitSwapchainImage(g_swapchains[index], &imageWaitInfo);
                if (result < XR_SUCCESS ||
                    imageIndex >= g_swapchainRenderTargets[index].size())
                {
                    projectionReady = false;
                }
                else
                {
                    const float brightnessScale = g_brightnessScale.load();
                    const bool useBrightnessPipeline =
                        g_brightnessPipelineReady.load() &&
                        std::fabs(brightnessScale - 1.0f) > 0.0001f &&
                        index < g_brightnessCommandLists.size() &&
                        imageIndex < g_brightnessCommandLists[index].size() &&
                        g_brightnessCommandLists[index][imageIndex] != nullptr;
                    if (useBrightnessPipeline)
                    {
                        struct BrightnessParameters
                        {
                            float scale;
                            float padding[3];
                        } parameters{brightnessScale, {0.0f, 0.0f, 0.0f}};
                        g_deviceContext->UpdateSubresource(
                            g_brightnessConstantBuffer,
                            0,
                            nullptr,
                            &parameters,
                            0,
                            0);
                        // This is Unity's immediate context. Restore its complete
                        // state after the draw so the brightness pass cannot alter
                        // any later Unity rendering.
                        g_deviceContext->ExecuteCommandList(
                            g_brightnessCommandLists[index][imageIndex],
                            TRUE);
                    }
                    else
                    {
                        // Preserve the previously validated zero-shader copy path
                        // exactly at 100%, and whenever the optional pipeline is
                        // unavailable.
                        g_deviceContext->CopyResource(
                            g_swapchainImages[index][imageIndex].texture,
                            g_unitySourceTextures[index]);
                    }
                    g_firstUnityCameraCopyIssued.store(true);
                }

                XrSwapchainImageReleaseInfo releaseInfo{};
                releaseInfo.type = XR_TYPE_SWAPCHAIN_IMAGE_RELEASE_INFO;
                const XrResult releaseResult =
                    g_releaseSwapchainImage(g_swapchains[index], &releaseInfo);
                if (releaseResult < XR_SUCCESS)
                {
                    projectionReady = false;
                }

                if (!projectionReady)
                {
                    break;
                }

                auto& projectionView = projectionViews[index];
                projectionView.type = XR_TYPE_COMPOSITION_LAYER_PROJECTION_VIEW;
                projectionView.pose = contentViews[index].pose;
                projectionView.fov = contentViews[index].fov;
                projectionView.subImage.swapchain = g_swapchains[index];
                projectionView.subImage.imageRect.extent = g_swapchainExtents[index];
                projectionView.subImage.imageArrayIndex = 0;
            }
        }

        if (projectionReady && frameState.shouldRender)
        {
            projectionLayer.type = XR_TYPE_COMPOSITION_LAYER_PROJECTION;
            projectionLayer.space = g_localSpace;
            projectionLayer.viewCount = static_cast<std::uint32_t>(projectionViews.size());
            projectionLayer.views = projectionViews.data();
            layers[0] = &projectionLayer;
            endInfo.layerCount = 1;
            endInfo.layers = layers;
        }

        result = g_endFrame(g_session, &endInfo);
        if (result < XR_SUCCESS)
        {
            SetSessionStatus(
                "xrEndFrame=" + std::to_string(result) + "\nstatus=frame-error\n");
            break;
        }

        if (endInfo.layerCount == 1)
        {
            g_firstProjectionSubmitted.store(true);
            g_openXRFrameCount.fetch_add(1);
            const std::uint64_t unitySequence = g_latestUnityRenderSequence.load();
            if (unitySequence != 0)
            {
                const std::uint64_t previousSequence =
                    g_lastSubmittedUnitySequence.exchange(unitySequence);
                if (previousSequence == unitySequence)
                {
                    g_repeatedUnityFrameCount.fetch_add(1);
                }
            }
        }

        if (!g_renderThreadFirstFrameCompleted)
        {
            g_renderThreadFirstFrameCompleted = true;
            g_firstFrameCompleted.store(true);
            SetSessionStatus(
                "sessionState=RUNNING\n"
                "firstFrame=success\n"
                "projectionLayer=" +
                std::string(endInfo.layerCount == 1 ? "submitted\n" : "not-ready\n") +
                "projectionSource=unity-camera\n"
                "submittedLayerCount=" + std::to_string(endInfo.layerCount) + "\n"
                "status=running\n");
        }
        return;
    }

    if (!g_stopRequested.load())
    {
        g_stopRequested.store(true);
    }
}

void StopPersistentSession()
{
    g_brightnessPipelineReady.store(false);
    g_brightnessScale.store(1.0f);
    g_stereoSeparationScale.store(1.0f);
    g_stopRequested.store(true);
    // Stop can run on Unity's main thread while a previously queued plugin
    // event is executing on the render thread. Wait before releasing textures,
    // swapchains, or the OpenXR instance that callback may still be using.
    std::lock_guard<std::mutex> renderLock(g_renderCallbackMutex);
    if (g_frameThread.joinable())
    {
        g_frameThread.join();
    }

    for (auto& commandLists : g_brightnessCommandLists)
    {
        for (ID3D11CommandList* commandList : commandLists)
        {
            if (commandList != nullptr)
            {
                commandList->Release();
            }
        }
    }
    g_brightnessCommandLists.clear();

    for (auto& renderTargets : g_swapchainRenderTargets)
    {
        for (ID3D11RenderTargetView* renderTarget : renderTargets)
        {
            if (renderTarget != nullptr)
            {
                renderTarget->Release();
            }
        }
    }
    g_swapchainRenderTargets.clear();
    g_swapchainImages.clear();
    g_swapchainExtents.clear();

    for (XrSwapchain swapchain : g_swapchains)
    {
        if (swapchain != nullptr && g_destroySwapchain != nullptr)
        {
            g_destroySwapchain(swapchain);
        }
    }
    g_swapchains.clear();

    DestroyControllerActions();

    if (g_localSpace != nullptr && g_destroySpace != nullptr)
    {
        g_destroySpace(g_localSpace);
        g_localSpace = nullptr;
    }
    if (g_session != nullptr && g_destroySession != nullptr)
    {
        g_destroySession(g_session);
        g_session = nullptr;
    }
    if (g_instance != nullptr && g_destroyInstance != nullptr)
    {
        g_destroyInstance(g_instance);
        g_instance = nullptr;
    }
    if (g_loader != nullptr)
    {
        FreeLibrary(g_loader);
        g_loader = nullptr;
    }
    if (g_brightnessConstantBuffer != nullptr)
    {
        g_brightnessConstantBuffer->Release();
        g_brightnessConstantBuffer = nullptr;
    }
    if (g_brightnessSampler != nullptr)
    {
        g_brightnessSampler->Release();
        g_brightnessSampler = nullptr;
    }
    if (g_brightnessPixelShader != nullptr)
    {
        g_brightnessPixelShader->Release();
        g_brightnessPixelShader = nullptr;
    }
    if (g_brightnessVertexShader != nullptr)
    {
        g_brightnessVertexShader->Release();
        g_brightnessVertexShader = nullptr;
    }
    for (ID3D11ShaderResourceView*& sourceView : g_unitySourceViews)
    {
        if (sourceView != nullptr)
        {
            sourceView->Release();
            sourceView = nullptr;
        }
    }
    if (g_device != nullptr)
    {
        g_device->Release();
        g_device = nullptr;
    }
    for (ID3D11Texture2D*& sourceTexture : g_unitySourceTextures)
    {
        if (sourceTexture != nullptr)
        {
            sourceTexture->Release();
            sourceTexture = nullptr;
        }
    }
    if (g_deviceContext != nullptr)
    {
        g_deviceContext->Release();
        g_deviceContext = nullptr;
    }

    g_destroyInstance = nullptr;
    g_destroySession = nullptr;
    g_destroySwapchain = nullptr;
    g_acquireSwapchainImage = nullptr;
    g_waitSwapchainImage = nullptr;
    g_releaseSwapchainImage = nullptr;
    g_destroySpace = nullptr;
    g_locateViews = nullptr;
    g_pollEvent = nullptr;
    g_beginSession = nullptr;
    g_endSession = nullptr;
    g_waitFrame = nullptr;
    g_beginFrame = nullptr;
    g_endFrame = nullptr;
    g_stringToPath = nullptr;
    g_pathToString = nullptr;
    g_getCurrentInteractionProfile = nullptr;
    {
        std::lock_guard<std::mutex> lock(g_sessionMutex);
        g_controllerCompatibilityReport.clear();
    }
    g_createActionSet = nullptr;
    g_destroyActionSet = nullptr;
    g_createAction = nullptr;
    g_destroyAction = nullptr;
    g_suggestBindings = nullptr;
    g_attachActionSets = nullptr;
    g_createActionSpace = nullptr;
    g_syncActions = nullptr;
    g_getActionStateBoolean = nullptr;
    g_getActionStateFloat = nullptr;
    g_getActionStateVector2f = nullptr;
    g_locateSpace = nullptr;
    g_firstFrameCompleted.store(false);
    g_firstProjectionSubmitted.store(false);
    g_firstUnityCameraCopyIssued.store(false);
    g_latestUnityRenderSequence.store(0);
    g_unityRenderCount.store(0);
    g_openXRFrameCount.store(0);
    g_repeatedUnityFrameCount.store(0);
    g_lastSubmittedUnitySequence.store(0);
    g_predictedDisplayPeriodNs.store(0);
    g_lastContentPoseSequence.store(0);
    g_renderThreadSessionRunning = false;
    g_renderThreadFirstFrameCompleted = false;
    {
        std::lock_guard<std::mutex> lock(g_viewMutex);
        g_latestStereoViewSequence = 0;
        g_latestStereoViewsValid = false;
        g_stereoViewHistory.clear();
        std::fill(std::begin(g_latestStereoViews), std::end(g_latestStereoViews), 0.0f);
    }
    SetSessionStatus("status=stopped\n");
}

std::string StartPersistentSession(void* leftNativeTexture, void* rightNativeTexture)
{
    if (g_frameThread.joinable() || g_instance != nullptr)
    {
        return "status=already-started\n";
    }
    if (leftNativeTexture == nullptr || rightNativeTexture == nullptr)
    {
        return "status=texture-unavailable\n";
    }

    std::string report;
    g_unitySourceTextures[0] = static_cast<ID3D11Texture2D*>(leftNativeTexture);
    g_unitySourceTextures[1] = static_cast<ID3D11Texture2D*>(rightNativeTexture);
    g_unitySourceTextures[0]->AddRef();
    g_unitySourceTextures[1]->AddRef();
    g_unitySourceTextures[0]->GetDevice(&g_device);
    if (g_device == nullptr)
    {
        return "status=d3d11-device-unavailable\n";
    }
    g_device->GetImmediateContext(&g_deviceContext);
    if (g_deviceContext == nullptr)
    {
        StopPersistentSession();
        return "status=d3d11-context-unavailable\n";
    }

    D3D11_TEXTURE2D_DESC sourceDescriptions[2]{};
    for (std::uint32_t index = 0; index < 2; ++index)
    {
        g_unitySourceTextures[index]->GetDesc(&sourceDescriptions[index]);
        AppendLine(
            report,
            "unitySource[" + std::to_string(index) + "]=" +
                std::to_string(sourceDescriptions[index].Width) + "x" +
                std::to_string(sourceDescriptions[index].Height));
        AppendLine(
            report,
            "unitySourceFormat[" + std::to_string(index) + "]=" +
                std::to_string(static_cast<unsigned>(sourceDescriptions[index].Format)));
        AppendLine(
            report,
            "unitySourceDetails[" + std::to_string(index) + "]=" +
                std::string(DxgiFormatName(sourceDescriptions[index].Format)) +
                ", samples=" + std::to_string(sourceDescriptions[index].SampleDesc.Count) +
                ", mipLevels=" + std::to_string(sourceDescriptions[index].MipLevels) +
                ", arraySize=" + std::to_string(sourceDescriptions[index].ArraySize) +
                ", bindFlags=" + std::to_string(sourceDescriptions[index].BindFlags));
    }

    AppendLine(report, "d3d11FrameScheduling=unity-render-thread");
    AppendLine(report, "unityD3DFeatureLevel=" + FeatureLevelString(g_device->GetFeatureLevel()));

    LUID unityAdapterLuid{};
    bool unityAdapterIdentified = false;
    IDXGIDevice* dxgiDevice = nullptr;
    IDXGIAdapter* adapter = nullptr;
    DXGI_ADAPTER_DESC adapterDescription{};
    HRESULT adapterResult = g_device->QueryInterface(
        __uuidof(IDXGIDevice), reinterpret_cast<void**>(&dxgiDevice));
    if (SUCCEEDED(adapterResult))
    {
        adapterResult = dxgiDevice->GetAdapter(&adapter);
    }
    if (SUCCEEDED(adapterResult))
    {
        adapterResult = adapter->GetDesc(&adapterDescription);
    }
    if (SUCCEEDED(adapterResult))
    {
        unityAdapterLuid = adapterDescription.AdapterLuid;
        unityAdapterIdentified = true;
        AppendLine(report, "unityAdapter=" + WideToUtf8(adapterDescription.Description));
        AppendLine(report, "unityAdapterLuid=" + LuidString(unityAdapterLuid));
        AppendLine(report, "unityAdapterIds=vendor:" +
            std::to_string(adapterDescription.VendorId) + ", device:" +
            std::to_string(adapterDescription.DeviceId) + ", subsystem:" +
            std::to_string(adapterDescription.SubSysId) + ", revision:" +
            std::to_string(adapterDescription.Revision));
        AppendLine(report, "unityAdapterMemoryMiB=dedicatedVideo:" +
            std::to_string(adapterDescription.DedicatedVideoMemory / (1024 * 1024)) +
            ", dedicatedSystem:" +
            std::to_string(adapterDescription.DedicatedSystemMemory / (1024 * 1024)) +
            ", sharedSystem:" +
            std::to_string(adapterDescription.SharedSystemMemory / (1024 * 1024)));
    }
    else
    {
        AppendLine(
            report,
            "dxgiAdapterQueryHresult=" + std::to_string(static_cast<long>(adapterResult)));
    }
    if (adapter != nullptr)
    {
        adapter->Release();
    }
    if (dxgiDevice != nullptr)
    {
        dxgiDevice->Release();
    }

    const std::wstring activeRuntime = ReadActiveRuntime();
    const std::wstring runtimeOverride = ReadEnvironmentVariable(L"XR_RUNTIME_JSON");
    const std::wstring requestedRuntime =
        runtimeOverride.empty() ? activeRuntime : runtimeOverride;
    AppendLine(report, "systemActiveRuntime=" + DisplayPath(activeRuntime, "<not registered>"));
    AppendLine(report, "runtimeOverride=" + DisplayPath(runtimeOverride, "<not set>"));
    AppendLine(report, "requestedRuntime=" + DisplayPath(requestedRuntime, "<not available>"));

    std::wstring loaderPath;
    DWORD loaderError = ERROR_SUCCESS;
    g_loader = LoadOpenXrLoader(loaderPath, loaderError);
    if (g_loader == nullptr)
    {
        AppendLine(report, "loaderPath=" + DisplayPath(loaderPath, "<path unavailable>"));
        AppendLine(report, "loaderLoadError=" + std::to_string(loaderError));
        StopPersistentSession();
        return report + "status=loader-unavailable\n";
    }
    AppendLine(report, "loaderPath=" + WideToUtf8(loaderPath));
    if (!LogRequiredExtensionAvailability(g_loader, report))
    {
        StopPersistentSession();
        return report + "status=required-extension-unavailable\n";
    }

    const auto createInstance = LoadFunction<PFN_xrCreateInstance>(g_loader, "xrCreateInstance");
    g_destroyInstance = LoadFunction<PFN_xrDestroyInstance>(g_loader, "xrDestroyInstance");
    const auto getInstanceProperties =
        LoadFunction<PFN_xrGetInstanceProperties>(g_loader, "xrGetInstanceProperties");
    const auto getInstanceProcAddr =
        LoadFunction<PFN_xrGetInstanceProcAddr>(g_loader, "xrGetInstanceProcAddr");
    const auto getSystem = LoadFunction<PFN_xrGetSystem>(g_loader, "xrGetSystem");
    const auto getSystemProperties =
        LoadFunction<PFN_xrGetSystemProperties>(g_loader, "xrGetSystemProperties");
    const auto createSession = LoadFunction<PFN_xrCreateSession>(g_loader, "xrCreateSession");
    g_destroySession = LoadFunction<PFN_xrDestroySession>(g_loader, "xrDestroySession");
    const auto enumerateViews =
        LoadFunction<PFN_xrEnumerateViewConfigurationViews>(
            g_loader, "xrEnumerateViewConfigurationViews");
    const auto enumerateFormats =
        LoadFunction<PFN_xrEnumerateSwapchainFormats>(
            g_loader, "xrEnumerateSwapchainFormats");
    const auto createSwapchain =
        LoadFunction<PFN_xrCreateSwapchain>(g_loader, "xrCreateSwapchain");
    g_destroySwapchain =
        LoadFunction<PFN_xrDestroySwapchain>(g_loader, "xrDestroySwapchain");
    const auto enumerateSwapchainImages =
        LoadFunction<PFN_xrEnumerateSwapchainImages>(
            g_loader, "xrEnumerateSwapchainImages");
    g_acquireSwapchainImage =
        LoadFunction<PFN_xrAcquireSwapchainImage>(g_loader, "xrAcquireSwapchainImage");
    g_waitSwapchainImage =
        LoadFunction<PFN_xrWaitSwapchainImage>(g_loader, "xrWaitSwapchainImage");
    g_releaseSwapchainImage =
        LoadFunction<PFN_xrReleaseSwapchainImage>(g_loader, "xrReleaseSwapchainImage");
    const auto createReferenceSpace =
        LoadFunction<PFN_xrCreateReferenceSpace>(g_loader, "xrCreateReferenceSpace");
    g_destroySpace = LoadFunction<PFN_xrDestroySpace>(g_loader, "xrDestroySpace");
    g_locateViews = LoadFunction<PFN_xrLocateViews>(g_loader, "xrLocateViews");
    g_pollEvent = LoadFunction<PFN_xrPollEvent>(g_loader, "xrPollEvent");
    g_beginSession = LoadFunction<PFN_xrBeginSession>(g_loader, "xrBeginSession");
    g_endSession = LoadFunction<PFN_xrEndSession>(g_loader, "xrEndSession");
    g_waitFrame = LoadFunction<PFN_xrWaitFrame>(g_loader, "xrWaitFrame");
    g_beginFrame = LoadFunction<PFN_xrBeginFrame>(g_loader, "xrBeginFrame");
    g_endFrame = LoadFunction<PFN_xrEndFrame>(g_loader, "xrEndFrame");
    g_stringToPath = LoadFunction<PFN_xrStringToPath>(g_loader, "xrStringToPath");
    g_pathToString = LoadFunction<PFN_xrPathToString>(g_loader, "xrPathToString");
    g_getCurrentInteractionProfile =
        LoadFunction<PFN_xrGetCurrentInteractionProfile>(
            g_loader, "xrGetCurrentInteractionProfile");
    g_createActionSet = LoadFunction<PFN_xrCreateActionSet>(g_loader, "xrCreateActionSet");
    g_destroyActionSet = LoadFunction<PFN_xrDestroyActionSet>(g_loader, "xrDestroyActionSet");
    g_createAction = LoadFunction<PFN_xrCreateAction>(g_loader, "xrCreateAction");
    g_destroyAction = LoadFunction<PFN_xrDestroyAction>(g_loader, "xrDestroyAction");
    g_suggestBindings = LoadFunction<PFN_xrSuggestInteractionProfileBindings>(
        g_loader, "xrSuggestInteractionProfileBindings");
    g_attachActionSets = LoadFunction<PFN_xrAttachSessionActionSets>(
        g_loader, "xrAttachSessionActionSets");
    g_createActionSpace = LoadFunction<PFN_xrCreateActionSpace>(
        g_loader, "xrCreateActionSpace");
    g_syncActions = LoadFunction<PFN_xrSyncActions>(g_loader, "xrSyncActions");
    g_getActionStateBoolean = LoadFunction<PFN_xrGetActionStateBoolean>(
        g_loader, "xrGetActionStateBoolean");
    g_getActionStateFloat = LoadFunction<PFN_xrGetActionStateFloat>(
        g_loader, "xrGetActionStateFloat");
    g_getActionStateVector2f = LoadFunction<PFN_xrGetActionStateVector2f>(
        g_loader, "xrGetActionStateVector2f");
    g_locateSpace = LoadFunction<PFN_xrLocateSpace>(g_loader, "xrLocateSpace");

    if (createInstance == nullptr || g_destroyInstance == nullptr ||
        getInstanceProperties == nullptr ||
        getInstanceProcAddr == nullptr || getSystem == nullptr ||
        getSystemProperties == nullptr || createSession == nullptr ||
        g_destroySession == nullptr || enumerateViews == nullptr || enumerateFormats == nullptr ||
        createSwapchain == nullptr || g_destroySwapchain == nullptr ||
        enumerateSwapchainImages == nullptr || g_acquireSwapchainImage == nullptr ||
        g_waitSwapchainImage == nullptr || g_releaseSwapchainImage == nullptr ||
        createReferenceSpace == nullptr || g_destroySpace == nullptr || g_locateViews == nullptr ||
        g_pollEvent == nullptr ||
        g_beginSession == nullptr || g_endSession == nullptr || g_waitFrame == nullptr ||
        g_beginFrame == nullptr || g_endFrame == nullptr)
    {
        StopPersistentSession();
        return "status=loader-exports-missing\n";
    }

    const char* extensions[] = { "XR_KHR_D3D11_enable" };
    XrInstanceCreateInfo instanceCreateInfo{};
    instanceCreateInfo.type = XR_TYPE_INSTANCE_CREATE_INFO;
    strcpy_s(instanceCreateInfo.applicationInfo.applicationName, "SupermarketSimulatorVR");
    instanceCreateInfo.applicationInfo.applicationVersion = 1;
    strcpy_s(instanceCreateInfo.applicationInfo.engineName, "Unity");
    instanceCreateInfo.applicationInfo.engineVersion = 1;
    instanceCreateInfo.applicationInfo.apiVersion = MakeVersion(1, 0, 0);
    instanceCreateInfo.enabledExtensionCount = 1;
    instanceCreateInfo.enabledExtensionNames = extensions;
    XrResult result = createInstance(&instanceCreateInfo, &g_instance);
    AppendLine(report, "xrCreateInstance=" + std::to_string(result));
    if (result < XR_SUCCESS)
    {
        StopPersistentSession();
        return report + "status=instance-unavailable\n";
    }

    XrInstanceProperties instanceProperties{};
    instanceProperties.type = XR_TYPE_INSTANCE_PROPERTIES;
    result = getInstanceProperties(g_instance, &instanceProperties);
    AppendLine(report, "xrGetInstanceProperties=" + std::to_string(result));
    if (result >= XR_SUCCESS)
    {
        AppendLine(report, "runtimeName=" + std::string(instanceProperties.runtimeName));
        AppendLine(report, "runtimeVersion=" + VersionString(instanceProperties.runtimeVersion));
    }

    XrSystemGetInfo systemGetInfo{};
    systemGetInfo.type = XR_TYPE_SYSTEM_GET_INFO;
    systemGetInfo.formFactor = XR_FORM_FACTOR_HEAD_MOUNTED_DISPLAY;
    XrSystemId systemId = 0;
    result = getSystem(g_instance, &systemGetInfo, &systemId);
    AppendLine(report, "xrGetSystem(HMD)=" + std::to_string(result));
    if (result < XR_SUCCESS)
    {
        StopPersistentSession();
        return report + "status=hmd-unavailable\n";
    }

    PFN_xrVoidFunction requirementsFunction = nullptr;
    result = getInstanceProcAddr(
        g_instance, "xrGetD3D11GraphicsRequirementsKHR", &requirementsFunction);
    if (result < XR_SUCCESS || requirementsFunction == nullptr)
    {
        StopPersistentSession();
        return report + "status=d3d11-requirements-function-unavailable\n";
    }
    const auto getRequirements =
        reinterpret_cast<PFN_xrGetD3D11GraphicsRequirementsKHR>(requirementsFunction);
    XrGraphicsRequirementsD3D11KHR requirements{};
    requirements.type = XR_TYPE_GRAPHICS_REQUIREMENTS_D3D11_KHR;
    result = getRequirements(g_instance, systemId, &requirements);
    AppendLine(report, "xrGetD3D11GraphicsRequirementsKHR=" + std::to_string(result));
    if (result < XR_SUCCESS)
    {
        StopPersistentSession();
        return report + "status=d3d11-requirements-unavailable\n";
    }
    AppendLine(report, "runtimeAdapterLuid=" + LuidString(requirements.adapterLuid));
    AppendLine(report, "runtimeMinFeatureLevel=" + FeatureLevelString(requirements.minFeatureLevel));
    const bool adapterMatches = unityAdapterIdentified &&
        unityAdapterLuid.HighPart == requirements.adapterLuid.HighPart &&
        unityAdapterLuid.LowPart == requirements.adapterLuid.LowPart;
    const bool featureLevelSufficient =
        g_device->GetFeatureLevel() >= requirements.minFeatureLevel;
    AppendLine(report, "adapterLuidMatches=" + std::string(adapterMatches ? "true" : "false"));
    AppendLine(
        report,
        "featureLevelSufficient=" +
            std::string(featureLevelSufficient ? "true" : "false"));
    if (!adapterMatches || !featureLevelSufficient)
    {
        StopPersistentSession();
        return report + "status=graphics-device-incompatible\n";
    }

    XrGraphicsBindingD3D11KHR binding{};
    binding.type = XR_TYPE_GRAPHICS_BINDING_D3D11_KHR;
    binding.device = g_device;
    XrSessionCreateInfo sessionCreateInfo{};
    sessionCreateInfo.type = XR_TYPE_SESSION_CREATE_INFO;
    sessionCreateInfo.next = &binding;
    sessionCreateInfo.systemId = systemId;
    result = createSession(g_instance, &sessionCreateInfo, &g_session);
    AppendLine(report, "xrCreateSession=" + std::to_string(result));
    if (result < XR_SUCCESS)
    {
        StopPersistentSession();
        return report + "status=session-unavailable\n";
    }

    XrReferenceSpaceCreateInfo spaceCreateInfo{};
    spaceCreateInfo.type = XR_TYPE_REFERENCE_SPACE_CREATE_INFO;
    spaceCreateInfo.referenceSpaceType = XR_REFERENCE_SPACE_TYPE_LOCAL;
    spaceCreateInfo.poseInReferenceSpace.orientation.w = 1.0f;
    result = createReferenceSpace(g_session, &spaceCreateInfo, &g_localSpace);
    AppendLine(report, "xrCreateReferenceSpace(LOCAL)=" + std::to_string(result));
    if (result < XR_SUCCESS)
    {
        StopPersistentSession();
        return report + "status=reference-space-unavailable\n";
    }

    CreateControllerActions(report);

    std::uint32_t viewCount = 0;
    result = enumerateViews(
        g_instance, systemId, XR_VIEW_CONFIGURATION_TYPE_PRIMARY_STEREO,
        0, &viewCount, nullptr);
    if (result < XR_SUCCESS || viewCount == 0)
    {
        StopPersistentSession();
        return report + "status=stereo-views-unavailable\n";
    }
    std::vector<XrViewConfigurationView> views(viewCount);
    for (auto& view : views)
    {
        view.type = XR_TYPE_VIEW_CONFIGURATION_VIEW;
    }
    result = enumerateViews(
        g_instance, systemId, XR_VIEW_CONFIGURATION_TYPE_PRIMARY_STEREO,
        viewCount, &viewCount, views.data());
    if (result < XR_SUCCESS || viewCount != 2)
    {
        StopPersistentSession();
        return report + "status=stereo-views-unavailable\n";
    }

    XrSystemProperties systemProperties{};
    systemProperties.type = XR_TYPE_SYSTEM_PROPERTIES;
    result = getSystemProperties(g_instance, systemId, &systemProperties);
    if (result < XR_SUCCESS)
    {
        StopPersistentSession();
        return report + "status=system-properties-unavailable\n";
    }
    for (std::uint32_t index = 0; index < 2; ++index)
    {
        const auto& source = sourceDescriptions[index];
        const auto& view = views[index];
        if (source.Width == 0 || source.Height == 0 ||
            source.Width > view.maxImageRectWidth ||
            source.Height > view.maxImageRectHeight ||
            source.Width > systemProperties.graphicsProperties.maxSwapchainImageWidth ||
            source.Height > systemProperties.graphicsProperties.maxSwapchainImageHeight)
        {
            AppendLine(report, "eyeSourceExceedsRuntimeMaximum[" +
                std::to_string(index) + "]=" +
                std::to_string(source.Width) + "x" +
                std::to_string(source.Height));
            StopPersistentSession();
            return report + "status=eye-size-out-of-range\n";
        }
    }

    std::uint32_t formatCount = 0;
    result = enumerateFormats(g_session, 0, &formatCount, nullptr);
    if (result < XR_SUCCESS || formatCount == 0)
    {
        StopPersistentSession();
        return report + "status=swapchain-formats-unavailable\n";
    }
    std::vector<std::int64_t> formats(formatCount);
    result = enumerateFormats(g_session, formatCount, &formatCount, formats.data());
    if (result < XR_SUCCESS)
    {
        StopPersistentSession();
        return report + "status=swapchain-formats-unavailable\n";
    }
    std::string availableFormats;
    for (std::uint32_t index = 0; index < formatCount; ++index)
    {
        if (!availableFormats.empty())
        {
            availableFormats += ',';
        }
        availableFormats += std::to_string(formats[index]);
    }
    AppendLine(report, "swapchainFormats=" + availableFormats);

    // A typeless Unity eye texture can be viewed as either color encoding in
    // its own 8-bit family. For a typed source, keep the exact format: the
    // brightness SRV must be valid for that same texture as well as the copy.
    const auto sourceSupportsFormat = [](DXGI_FORMAT source, DXGI_FORMAT candidate)
    {
        return (source == candidate && source != DXGI_FORMAT_UNKNOWN) ||
            (source == DXGI_FORMAT_R8G8B8A8_TYPELESS &&
                (candidate == DXGI_FORMAT_R8G8B8A8_UNORM ||
                 candidate == DXGI_FORMAT_R8G8B8A8_UNORM_SRGB)) ||
            (source == DXGI_FORMAT_B8G8R8A8_TYPELESS &&
                (candidate == DXGI_FORMAT_B8G8R8A8_UNORM ||
                 candidate == DXGI_FORMAT_B8G8R8A8_UNORM_SRGB));
    };
    const auto usableFormat = [&](std::int64_t format)
    {
        const DXGI_FORMAT candidate = static_cast<DXGI_FORMAT>(format);
        if (!sourceSupportsFormat(sourceDescriptions[0].Format, candidate) ||
            !sourceSupportsFormat(sourceDescriptions[1].Format, candidate))
        {
            return false;
        }
        UINT support = 0;
        const HRESULT supportResult = g_device->CheckFormatSupport(candidate, &support);
        return SUCCEEDED(supportResult) &&
            (support & (D3D11_FORMAT_SUPPORT_RENDER_TARGET |
                        D3D11_FORMAT_SUPPORT_SHADER_SAMPLE)) ==
                (D3D11_FORMAT_SUPPORT_RENDER_TARGET |
                 D3D11_FORMAT_SUPPORT_SHADER_SAMPLE);
    };
    const std::int64_t preferredFormats[] = {
        DXGI_FORMAT_R8G8B8A8_UNORM_SRGB,
        DXGI_FORMAT_B8G8R8A8_UNORM_SRGB,
        DXGI_FORMAT_R8G8B8A8_UNORM,
        DXGI_FORMAT_B8G8R8A8_UNORM
    };
    std::int64_t selectedFormat = -1;
    for (const std::int64_t preferred : preferredFormats)
    {
        if (std::find(formats.begin(), formats.end(), preferred) != formats.end() &&
            usableFormat(preferred))
        {
            selectedFormat = preferred;
            break;
        }
    }
    if (selectedFormat < 0)
    {
        for (const std::int64_t advertised : formats)
        {
            if (usableFormat(advertised))
            {
                selectedFormat = advertised;
                break;
            }
        }
    }
    if (selectedFormat < 0)
    {
        AppendLine(report, "noCompatibleSwapchainFormatForUnitySources=true");
        const std::size_t diagnosticCount = std::min<std::size_t>(formats.size(), 64);
        for (std::size_t index = 0; index < diagnosticCount; ++index)
        {
            const DXGI_FORMAT candidate = static_cast<DXGI_FORMAT>(formats[index]);
            UINT support = 0;
            const HRESULT supportResult = g_device->CheckFormatSupport(candidate, &support);
            AppendLine(report,
                "formatCandidate[" + std::to_string(formats[index]) + "]=" +
                DxgiFormatName(candidate) +
                ", source0ViewCompatible=" +
                (sourceSupportsFormat(sourceDescriptions[0].Format, candidate) ? "true" : "false") +
                ", source1ViewCompatible=" +
                (sourceSupportsFormat(sourceDescriptions[1].Format, candidate) ? "true" : "false") +
                ", checkFormatSupportHresult=" + std::to_string(supportResult) +
                ", supportFlags=" + std::to_string(support));
        }
        if (formats.size() > diagnosticCount)
        {
            AppendLine(report, "formatCandidateDiagnosticsTruncated=" +
                std::to_string(formats.size() - diagnosticCount));
        }
        StopPersistentSession();
        return report + "status=swapchain-format-incompatible\n";
    }
    AppendLine(report, "swapchainFormat=" + std::to_string(selectedFormat));
    AppendLine(report, "swapchainFormatName=" +
        std::string(DxgiFormatName(static_cast<DXGI_FORMAT>(selectedFormat))));
    AppendLine(report, "stereoViewCount=" + std::to_string(viewCount));

    for (std::uint32_t index = 0; index < viewCount; ++index)
    {
        if (index >= 2 ||
            sourceDescriptions[index].Width == 0 ||
            sourceDescriptions[index].Height == 0 ||
            sourceDescriptions[index].SampleDesc.Count != 1)
        {
            StopPersistentSession();
            return report + "status=unity-source-size-mismatch\n";
        }

        XrSwapchainCreateInfo swapchainInfo{};
        swapchainInfo.type = XR_TYPE_SWAPCHAIN_CREATE_INFO;
        swapchainInfo.usageFlags =
            XR_SWAPCHAIN_USAGE_COLOR_ATTACHMENT_BIT | XR_SWAPCHAIN_USAGE_SAMPLED_BIT;
        swapchainInfo.format = selectedFormat;
        swapchainInfo.sampleCount = 1;
        swapchainInfo.width = sourceDescriptions[index].Width;
        swapchainInfo.height = sourceDescriptions[index].Height;
        swapchainInfo.faceCount = 1;
        swapchainInfo.arraySize = 1;
        swapchainInfo.mipCount = 1;
        XrSwapchain swapchain = nullptr;
        result = createSwapchain(g_session, &swapchainInfo, &swapchain);
        AppendLine(
            report,
            "xrCreateSwapchain[" + std::to_string(index) + "]=" + std::to_string(result));
        if (result < XR_SUCCESS)
        {
            StopPersistentSession();
            return report + "status=swapchain-unavailable\n";
        }
        g_swapchains.push_back(swapchain);
        g_swapchainExtents.push_back({
            static_cast<std::int32_t>(swapchainInfo.width),
            static_cast<std::int32_t>(swapchainInfo.height)
        });
        AppendLine(
            report,
            "swapchain[" + std::to_string(index) + "]=" +
            std::to_string(swapchainInfo.width) + "x" +
            std::to_string(swapchainInfo.height));

        std::uint32_t imageCount = 0;
        result = enumerateSwapchainImages(swapchain, 0, &imageCount, nullptr);
        if (result < XR_SUCCESS || imageCount == 0)
        {
            StopPersistentSession();
            return report + "status=swapchain-images-unavailable\n";
        }

        std::vector<XrSwapchainImageD3D11KHR> images(imageCount);
        for (auto& image : images)
        {
            image.type = XR_TYPE_SWAPCHAIN_IMAGE_D3D11_KHR;
        }
        result = enumerateSwapchainImages(
            swapchain,
            imageCount,
            &imageCount,
            reinterpret_cast<XrSwapchainImageBaseHeader*>(images.data()));
        if (result < XR_SUCCESS)
        {
            StopPersistentSession();
            return report + "status=swapchain-images-unavailable\n";
        }

        std::vector<ID3D11RenderTargetView*> renderTargets;
        renderTargets.reserve(imageCount);
        for (std::uint32_t imageIndex = 0; imageIndex < imageCount; ++imageIndex)
        {
            if (images[imageIndex].texture == nullptr)
            {
                StopPersistentSession();
                return report + "status=swapchain-texture-null\n";
            }

            D3D11_TEXTURE2D_DESC textureDescription{};
            images[imageIndex].texture->GetDesc(&textureDescription);
            D3D11_RENDER_TARGET_VIEW_DESC viewDescription{};
            viewDescription.Format = static_cast<DXGI_FORMAT>(selectedFormat);
            viewDescription.ViewDimension = D3D11_RTV_DIMENSION_TEXTURE2D;
            viewDescription.Texture2D.MipSlice = 0;
            ID3D11RenderTargetView* renderTarget = nullptr;
            const HRESULT createResult = g_device->CreateRenderTargetView(
                images[imageIndex].texture, &viewDescription, &renderTarget);
            if (FAILED(createResult) || renderTarget == nullptr)
            {
                AppendLine(
                    report,
                    "swapchainTextureFormat=" +
                        std::to_string(static_cast<unsigned>(textureDescription.Format)));
                AppendLine(
                    report,
                    "swapchainTextureBindFlags=0x" +
                        std::to_string(static_cast<unsigned>(textureDescription.BindFlags)));
                AppendLine(
                    report,
                    "createRenderTargetViewHresult=" +
                        std::to_string(static_cast<long>(createResult)));
                for (ID3D11RenderTargetView* created : renderTargets)
                {
                    created->Release();
                }
                StopPersistentSession();
                return report + "status=swapchain-render-target-unavailable\n";
            }
            renderTargets.push_back(renderTarget);
        }
        g_swapchainImages.push_back(std::move(images));
        g_swapchainRenderTargets.push_back(std::move(renderTargets));
        AppendLine(
            report,
            "swapchainImageCount[" + std::to_string(index) + "]=" +
            std::to_string(imageCount));
    }

    if (CreateBrightnessPipeline(selectedFormat, report))
    {
        g_brightnessPipelineReady.store(true);
    }
    else
    {
        g_brightnessPipelineReady.store(false);
        AppendLine(report, "brightnessPipeline=unavailable-copy-fallback");
    }

    g_stopRequested.store(false);
    g_firstFrameCompleted.store(false);
    g_firstProjectionSubmitted.store(false);
    g_firstUnityCameraCopyIssued.store(false);
    g_latestUnityRenderSequence.store(0);
    g_unityRenderCount.store(0);
    g_openXRFrameCount.store(0);
    g_repeatedUnityFrameCount.store(0);
    g_lastSubmittedUnitySequence.store(0);
    g_predictedDisplayPeriodNs.store(0);
    g_renderThreadSessionRunning = false;
    g_renderThreadFirstFrameCompleted = false;
    SetSessionStatus("status=waiting-for-ready\n");

    {
        std::lock_guard<std::mutex> lock(g_sessionMutex);
        AppendLine(report, "startupSnapshotBegin");
        report += g_sessionStatus;
        AppendLine(
            report,
            "firstFrame=" + std::string(g_firstFrameCompleted.load() ? "success" : "pending"));
        AppendLine(
            report,
            "firstProjection=" +
                std::string(g_firstProjectionSubmitted.load() ? "success" : "pending"));
        AppendLine(
            report,
            "firstUnityCameraCopy=" +
                std::string(g_firstUnityCameraCopyIssued.load() ? "issued" : "pending"));
        AppendLine(report, "startupSnapshotEnd");
    }
    AppendLine(report, "status=started");
    return report;
}

void __stdcall UnityRenderThreadOpenXRFrame(int)
{
    std::lock_guard<std::mutex> renderLock(g_renderCallbackMutex);
    if (!g_stopRequested.load() &&
        g_instance != nullptr &&
        g_session != nullptr)
    {
        FrameThreadMain();
    }
}
}

extern "C" __declspec(dllexport) int __cdecl SSVR_ProbeOpenXR(char* output, std::uint32_t capacity)
{
    try
    {
        return CopyReport(Probe(), output, capacity);
    }
    catch (...)
    {
        return CopyReport("status=native-exception\n", output, capacity);
    }
}

extern "C" __declspec(dllexport) int __cdecl SSVR_QueryStereoViewSizeLimits(
    StereoViewSizeLimits* sizeLimits,
    char* output,
    std::uint32_t capacity)
{
    if (sizeLimits == nullptr)
    {
        return CopyReport("status=output-unavailable\n", output, capacity);
    }
    try
    {
        return CopyReport(Probe(sizeLimits), output, capacity);
    }
    catch (...)
    {
        *sizeLimits = {};
        return CopyReport("status=native-exception\n", output, capacity);
    }
}

extern "C" __declspec(dllexport) int __cdecl SSVR_ProbeD3D11Session(
    void* nativeTexture,
    char* output,
    std::uint32_t capacity)
{
    try
    {
        return CopyReport(ProbeD3D11Session(nativeTexture), output, capacity);
    }
    catch (...)
    {
        return CopyReport("status=native-exception\n", output, capacity);
    }
}

extern "C" __declspec(dllexport) int __cdecl SSVR_StartD3D11FrameLoop(
    void* leftNativeTexture,
    void* rightNativeTexture,
    char* output,
    std::uint32_t capacity)
{
    try
    {
        return CopyReport(
            StartPersistentSession(leftNativeTexture, rightNativeTexture),
            output,
            capacity);
    }
    catch (...)
    {
        StopPersistentSession();
        return CopyReport("status=native-exception\n", output, capacity);
    }
}

extern "C" __declspec(dllexport) void* __cdecl SSVR_GetRenderEventFunc()
{
    return reinterpret_cast<void*>(&UnityRenderThreadOpenXRFrame);
}

extern "C" __declspec(dllexport) int __cdecl SSVR_GetLatestStereoViews(
    float* values,
    std::uint32_t valueCapacity,
    std::uint64_t* sequence)
{
    if (values == nullptr || sequence == nullptr || valueCapacity < 22)
    {
        return 0;
    }

    std::lock_guard<std::mutex> lock(g_viewMutex);
    if (!g_latestStereoViewsValid)
    {
        return 0;
    }

    std::copy(
        std::begin(g_latestStereoViews),
        std::end(g_latestStereoViews),
        values);
    *sequence = g_latestStereoViewSequence;
    return 1;
}

extern "C" __declspec(dllexport) int __cdecl SSVR_GetLatestControllerState(
    float* values,
    std::uint32_t valueCapacity,
    std::uint64_t* sequence)
{
    if (values == nullptr || sequence == nullptr ||
        valueCapacity < ControllerStateFloatCount)
    {
        return 0;
    }

    std::lock_guard<std::mutex> lock(g_controllerMutex);
    if (!g_latestControllerStateValid)
    {
        return 0;
    }

    std::copy(
        std::begin(g_latestControllerState),
        std::end(g_latestControllerState),
        values);
    *sequence = g_latestControllerSequence;
    return 1;
}

extern "C" __declspec(dllexport) int __cdecl SSVR_GetD3D11FrameLoopStatus(
    char* output,
    std::uint32_t capacity)
{
    std::lock_guard<std::mutex> lock(g_sessionMutex);
    return CopyReport(
        g_sessionStatus +
            g_controllerCompatibilityReport +
            "firstFrame=" +
            std::string(g_firstFrameCompleted.load() ? "success\n" : "pending\n") +
            "firstProjection=" +
            std::string(g_firstProjectionSubmitted.load() ? "success\n" : "pending\n") +
            "firstUnityCameraCopy=" +
            std::string(g_firstUnityCameraCopyIssued.load() ? "issued\n" : "pending\n") +
            "projectionSource=unity-camera\n"
            "verticalFlip=none\n"
            "stereoSeparationScale=" +
                std::to_string(g_stereoSeparationScale.load()) + "\n" +
            "openXRFrames=" + std::to_string(g_openXRFrameCount.load()) + "\n" +
            "unityStereoRenders=" + std::to_string(g_unityRenderCount.load()) + "\n" +
            "repeatedUnityFrames=" +
                std::to_string(g_repeatedUnityFrameCount.load()) + "\n" +
            "contentPoseSequence=" +
                std::to_string(g_lastContentPoseSequence.load()) + "\n" +
            "predictedDisplayPeriodNs=" +
                std::to_string(g_predictedDisplayPeriodNs.load()) + "\n",
        output,
        capacity);
}

extern "C" __declspec(dllexport) void __cdecl SSVR_NotifyUnityStereoFrame(
    std::uint64_t viewSequence)
{
    g_latestUnityRenderSequence.store(viewSequence);
    g_unityRenderCount.fetch_add(1);
}

extern "C" __declspec(dllexport) int __cdecl SSVR_SetBrightnessScale(float scale)
{
    if (!std::isfinite(scale))
    {
        return 0;
    }

    scale = std::clamp(scale, 0.5f, 1.5f);
    g_brightnessScale.store(scale);
    return g_brightnessPipelineReady.load() ? 1 : 0;
}

extern "C" __declspec(dllexport) int __cdecl SSVR_SetStereoSeparationScale(float scale)
{
    if (!std::isfinite(scale))
    {
        return 0;
    }

    g_stereoSeparationScale.store(std::clamp(scale, 0.0f, 2.0f));
    return 1;
}

extern "C" __declspec(dllexport) int __cdecl SSVR_GetFrameTimingStats(
    std::uint64_t* openXRFrames,
    std::uint64_t* unityRenders,
    std::uint64_t* repeatedUnityFrames,
    std::int64_t* predictedDisplayPeriodNs)
{
    if (openXRFrames == nullptr ||
        unityRenders == nullptr ||
        repeatedUnityFrames == nullptr ||
        predictedDisplayPeriodNs == nullptr)
    {
        return 0;
    }

    *openXRFrames = g_openXRFrameCount.load();
    *unityRenders = g_unityRenderCount.load();
    *repeatedUnityFrames = g_repeatedUnityFrameCount.load();
    *predictedDisplayPeriodNs = g_predictedDisplayPeriodNs.load();
    return 1;
}

extern "C" __declspec(dllexport) void __cdecl SSVR_StopD3D11FrameLoop()
{
    StopPersistentSession();
}
