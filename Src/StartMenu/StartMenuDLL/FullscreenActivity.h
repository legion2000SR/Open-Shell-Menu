#pragma once
#include "TaskbarRenderPolicy.h"

// Foreground fullscreen detection is deliberately independent of process names,
// game launchers and GPU vendors. Do not mistake a maximised titled window,
// Explorer's desktop or the taskbar for a fullscreen application.
inline bool IsLegionFullscreen(HWND active)
{
	if (!active || active==GetDesktopWindow() || active==GetShellWindow() ||
		!IsWindowVisible(active) || IsIconic(active)) return false;
	DWORD pid=0,shellPid=0;
	GetWindowThreadProcessId(active,&pid);
	GetWindowThreadProcessId(GetShellWindow(),&shellPid);
	if (!pid || pid==GetCurrentProcessId() || pid==shellPid) return false;
	wchar_t cls[64]={};
	if (!GetClassName(active,cls,_countof(cls)) || wcscmp(cls,L"Progman")==0 ||
		wcscmp(cls,L"WorkerW")==0 || wcscmp(cls,L"Shell_TrayWnd")==0 ||
		wcscmp(cls,L"Shell_SecondaryTrayWnd")==0) return false;
	if (IsZoomed(active) && (GetWindowLongPtr(active,GWL_STYLE)&WS_CAPTION)==WS_CAPTION)
		return false;
	RECT rect={};
	if (!GetClientRect(active,&rect)) return false;
	POINT first={rect.left,rect.top},last={rect.right,rect.bottom};
	if (!ClientToScreen(active,&first) || !ClientToScreen(active,&last)) return false;
	HMONITOR monitor=MonitorFromWindow(active,MONITOR_DEFAULTTONULL);
	MONITORINFO info={sizeof(info)};
	if (!monitor || !GetMonitorInfo(monitor,&info)) return false;
	const RECT &m=info.rcMonitor;
	return TaskbarRenderPolicy::CoversMonitor(first.x,first.y,last.x,last.y,m.left,m.top,m.right,m.bottom);
}
