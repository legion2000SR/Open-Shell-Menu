#include "stdafx.h"
#include "TemperatureSensors.h"
#include <cstdlib>
#include <cwchar>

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

// Legacy AMD ADL Overdrive5 interface. Only supported adapters report a value.
// Modern AMD GPUs may require the ADLX SDK and will correctly return unavailable.
typedef void* (__cdecl *AdlAlloc)(int);
typedef int (__cdecl *AdlCreate)(AdlAlloc, int);
typedef int (__cdecl *AdlDestroy)();
typedef int (__cdecl *AdlAdapterCount)(int*);
typedef int (__cdecl *AdlActive)(int, int*);
typedef int (__cdecl *AdlTemperature)(int, int, void*);
struct AdlTemp { int size; int millidegrees; };
void* __cdecl AllocateAdl(int size) { return size > 0 ? malloc(static_cast<size_t>(size)) : NULL; }
Reading ReadAmdGpu()
{
    Reading reading;
    wchar_t system[MAX_PATH];
    UINT n = GetSystemDirectoryW(system, MAX_PATH);
    if (!n || n >= MAX_PATH || n + 17 >= MAX_PATH) return reading;
#ifdef _WIN64
    wcscat_s(system, L"\\atiadlxx.dll");
#else
    wcscat_s(system, L"\\atiadlxy.dll");
#endif
    HMODULE lib = LoadLibraryExW(system, NULL, LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR | LOAD_LIBRARY_SEARCH_DEFAULT_DIRS);
    if (!lib) return reading;
    AdlCreate create = reinterpret_cast<AdlCreate>(GetProcAddress(lib, "ADL_Main_Control_Create"));
    AdlDestroy destroy = reinterpret_cast<AdlDestroy>(GetProcAddress(lib, "ADL_Main_Control_Destroy"));
    AdlAdapterCount count = reinterpret_cast<AdlAdapterCount>(GetProcAddress(lib, "ADL_Adapter_NumberOfAdapters_Get"));
    AdlActive active = reinterpret_cast<AdlActive>(GetProcAddress(lib, "ADL_Adapter_Active_Get"));
    AdlTemperature temperature = reinterpret_cast<AdlTemperature>(GetProcAddress(lib, "ADL_Overdrive5_Temperature_Get"));
    if (create && destroy && count && active && temperature && create(AllocateAdl, 1) == 0)
    {
        int adapters = 0;
        if (count(&adapters) == 0 && adapters > 0 && adapters <= 64)
        {
            for (int i = 0; i < adapters; ++i)
            {
                int enabled = 0;
                AdlTemp sensor = {sizeof(AdlTemp), 0};
                if (active(i, &enabled) == 0 && enabled && temperature(i, 0, &sensor) == 0 &&
                    sensor.millidegrees >= 0 && sensor.millidegrees < 150000)
                {
                    reading.available = true;
                    reading.celsius = (sensor.millidegrees + 500) / 1000;
                    break;
                }
            }
        }
        destroy();
    }
    FreeLibrary(lib);
    return reading;
}

Snapshot Read()
{
    Snapshot result;
    Nvml api;
    if (!api.Load() || api.init() != 0) { result.gpu = ReadAmdGpu(); return result; }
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
    if (!result.gpu.available) result.gpu = ReadAmdGpu();
    return result;
}
}
