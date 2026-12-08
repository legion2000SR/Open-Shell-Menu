#include "TemperatureSensors.h"

namespace TemperatureSensors
{
namespace
{
typedef int NvmlReturn;
typedef void* NvmlDevice;
typedef NvmlReturn (__cdecl *InitFn)();
typedef NvmlReturn (__cdecl *ShutdownFn)();
typedef NvmlReturn (__cdecl *HandleFn)(unsigned int, NvmlDevice*);
typedef NvmlReturn (__cdecl *TemperatureFn)(NvmlDevice, unsigned int, unsigned int*);
const unsigned int NVML_TEMPERATURE_GPU = 0;

struct Nvml
{
    HMODULE module;
    InitFn init;
    ShutdownFn shutdown;
    HandleFn handle;
    TemperatureFn temperature;
    Nvml() : module(NULL), init(NULL), shutdown(NULL), handle(NULL), temperature(NULL) {}
    ~Nvml() { if (module) FreeLibrary(module); }
    bool Load()
    {
        // Load from System32 rather than the working directory to avoid DLL hijacking.
        wchar_t system[MAX_PATH];
        UINT n = GetSystemDirectoryW(system, MAX_PATH);
        if (!n || n >= MAX_PATH || n + 11 >= MAX_PATH) return false;
        wcscat_s(system, L"\\nvml.dll");
        module = LoadLibraryExW(system, NULL, LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR | LOAD_LIBRARY_SEARCH_DEFAULT_DIRS);
        if (!module) return false;
        init = reinterpret_cast<InitFn>(GetProcAddress(module, "nvmlInit_v2"));
        shutdown = reinterpret_cast<ShutdownFn>(GetProcAddress(module, "nvmlShutdown"));
        handle = reinterpret_cast<HandleFn>(GetProcAddress(module, "nvmlDeviceGetHandleByIndex_v2"));
        temperature = reinterpret_cast<TemperatureFn>(GetProcAddress(module, "nvmlDeviceGetTemperature"));
        return init && shutdown && handle && temperature;
    }
};
}

Snapshot Read()
{
    Snapshot result;
    Nvml api;
    if (!api.Load() || api.init() != 0) return result;
    NvmlDevice device = NULL;
    if (api.handle(0, &device) == 0 && device)
    {
        unsigned int degrees = 0;
        if (api.temperature(device, NVML_TEMPERATURE_GPU, &degrees) == 0 && degrees < 150)
        {
            result.gpu.available = true;
            result.gpu.celsius = static_cast<int>(degrees);
        }
    }
    api.shutdown();
    return result;
}
}
