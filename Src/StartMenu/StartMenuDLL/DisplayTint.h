#pragma once

// Match Windows display names rather than taskbar discovery order or coordinates.
namespace DisplayTint
{
struct Profile
{
	const wchar_t *device, *enabled, *opacity, *color;
};

static const Profile profiles[]={
	{ L"\\\\.\\DISPLAY1", L"TaskbarTintDisplay1", L"TaskbarTintDisplay1Opacity", L"TaskbarTintDisplay1Color" },
	{ L"\\\\.\\DISPLAY2", L"TaskbarTintDisplay2", L"TaskbarTintDisplay2Opacity", L"TaskbarTintDisplay2Color" },
	{ L"\\\\.\\DISPLAY3", L"TaskbarTintDisplay3", L"TaskbarTintDisplay3Opacity", L"TaskbarTintDisplay3Color" },
	{ L"\\\\.\\DISPLAY4", L"TaskbarTintDisplay4", L"TaskbarTintDisplay4Opacity", L"TaskbarTintDisplay4Color" },
	{ L"\\\\.\\DISPLAY5", L"TaskbarTintDisplay5", L"TaskbarTintDisplay5Opacity", L"TaskbarTintDisplay5Color" },
	{ L"\\\\.\\DISPLAY6", L"TaskbarTintDisplay6", L"TaskbarTintDisplay6Opacity", L"TaskbarTintDisplay6Color" },
	{ L"\\\\.\\DISPLAY7", L"TaskbarTintDisplay7", L"TaskbarTintDisplay7Opacity", L"TaskbarTintDisplay7Color" },
	{ L"\\\\.\\DISPLAY8", L"TaskbarTintDisplay8", L"TaskbarTintDisplay8Opacity", L"TaskbarTintDisplay8Color" },
};

static inline const Profile *Find( const wchar_t *device )
{
	for (const auto &profile : profiles)
		if (_wcsicmp(profile.device,device)==0) return &profile;
	return NULL;
}

static inline const Profile *ForMonitor( HMONITOR monitor )
{
	MONITORINFOEX info={};
	info.cbSize=sizeof(info);
	return monitor && GetMonitorInfo(monitor,&info)?Find(info.szDevice):NULL;
}

static inline bool Verify()
{
	return Find(L"\\\\.\\DISPLAY1")==&profiles[0] && Find(L"\\\\.\\display2")==&profiles[1] &&
		!Find(L"\\\\.\\DISPLAY10") && !Find(L"");
}
}
