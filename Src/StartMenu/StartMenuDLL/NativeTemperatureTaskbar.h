#pragma once

#include <windows.h>

// The sensor reader runs outside Explorer. Only this small Win32 child window
// is hosted by Open-Shell inside the primary taskbar.
namespace NativeTemperatureTaskbar
{
    void Attach(HWND taskbar);
    void Detach();
    void Reposition();
    void ReloadSettings();
}
