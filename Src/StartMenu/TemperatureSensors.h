// Open-Shell native temperature sensor backend (Windows).
// No third-party monitoring application is required. No kernel drivers are installed.
// NVIDIA GPU temperature uses the NVML library shipped with the display driver.
// CPU package temperature is deliberately unavailable until a safe, signed
// hardware-specific backend is implemented; Windows has no universal CPU sensor API.
#pragma once
#include <windows.h>

namespace TemperatureSensors
{
struct Reading
{
    bool available;
    int celsius;
    Reading() : available(false), celsius(0) {}
};
struct Snapshot
{
    Reading cpu;
    Reading gpu;
};
Snapshot Read();
}
