// Disposable x64 runner only. Exercise the shipped DLL without installation,
// Explorer hooks or keyboard input. See Compare-DesktopBuilds.ps1.
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#define UNICODE
#define _UNICODE
#include <windows.h>
#include <ole2.h>
#include <psapi.h>
#include <cstdio>
#include <cwchar>

static void Pump(DWORD ms)
{
    ULONGLONG end=GetTickCount64()+ms;
    for (;;)
    {
        MSG message;
        while (PeekMessage(&message,nullptr,0,0,PM_REMOVE))
        {
            TranslateMessage(&message);
            DispatchMessage(&message);
        }
        ULONGLONG now=GetTickCount64();
        if (now>=end) return;
        MsgWaitForMultipleObjects(0,nullptr,FALSE,(DWORD)(end-now),QS_ALLINPUT);
    }
}

static ULONGLONG Cpu()
{
    FILETIME start,exit,kernel,user;
    if (!GetProcessTimes(GetCurrentProcess(),&start,&exit,&kernel,&user)) return 0;
    auto value=[](FILETIME f) { return (ULONGLONG(f.dwHighDateTime)<<32)|f.dwLowDateTime; };
    return value(kernel)+value(user);
}

// Capture resources after warm-up and after the repeated-open run so caching
// during initialisation is distinguishable from later resource growth.
static bool Resources(const char *label)
{
    PROCESS_MEMORY_COUNTERS_EX memory={};
    DWORD handles=0;
    if (!GetProcessMemoryInfo(GetCurrentProcess(),(PROCESS_MEMORY_COUNTERS*)&memory,sizeof(memory)) ||
        !GetProcessHandleCount(GetCurrentProcess(),&handles)) return false;
    printf("%s %.3f %lu %lu %lu\n",label,memory.PrivateUsage/1048576.,handles,
        GetGuiResources(GetCurrentProcess(),GR_GDIOBJECTS),GetGuiResources(GetCurrentProcess(),GR_USEROBJECTS));
    return true;
}

int wmain()
{
    wchar_t env[64]={};
    if (!GetEnvironmentVariable(L"RUNNER_ENVIRONMENT",env,64) || wcscmp(env,L"github-hosted")) return 2;
    SetErrorMode(SEM_FAILCRITICALERRORS|SEM_NOGPFAULTERRORBOX);
    SetProcessDPIAware();
    if (FAILED(OleInitialize(nullptr))) return 3;
    HMODULE dll=LoadLibraryEx(L"StartMenuDLL.dll",nullptr,LOAD_LIBRARY_SEARCH_APPLICATION_DIR|LOAD_LIBRARY_SEARCH_SYSTEM32);
    if (!dll) { printf("Load error %lu\n",GetLastError()); return 4; }
    // Both shipped binaries expose these same x64 C++ exports.
    auto wait=(void(*)())GetProcAddress(dll,"?WaitDllInitThread@@YAXXZ");
    auto update=(void(*)())GetProcAddress(dll,"?DllUpdateSettings@@YAXXZ");
    auto init=(void(*)(bool))GetProcAddress(dll,"?InitManagers@@YAX_N@Z");
    auto close=(void(*)(bool))GetProcAddress(dll,"?CloseManagers@@YAX_N@Z");
    auto find=(HWND(*)(DWORD))GetProcAddress(dll,"?FindTaskBar@@YAPEAUHWND__@@K@Z");
    auto toggle=(HWND(*)(int,bool))GetProcAddress(dll,"?ToggleStartMenu@@YAPEAUHWND__@@H_N@Z");
    if (!wait || !update || !init || !close || !find || !toggle) return 5;
    wait();
    update();
    init(true);
    // A local geometry fixture for FindTaskBar. It owns no shell hooks.
    WNDCLASS wc={};
    wc.lpfnWndProc=DefWindowProc;
    wc.hInstance=GetModuleHandle(nullptr);
    wc.lpszClassName=L"Shell_TrayWnd";
    if (!RegisterClass(&wc)) return 6;
    HWND bar=CreateWindowEx(WS_EX_TOOLWINDOW,wc.lpszClassName,L"Menu benchmark",WS_POPUP,
        0,GetSystemMetrics(SM_CYSCREEN)-40,GetSystemMetrics(SM_CXSCREEN),40,
        nullptr,nullptr,wc.hInstance,nullptr);
    if (!bar || find(GetCurrentProcessId())!=bar) return 7;
    LARGE_INTEGER freq;
    QueryPerformanceFrequency(&freq);
    for (int i=0;i<=50;i++)
    {
        LARGE_INTEGER start,finish;
        QueryPerformanceCounter(&start);
        HWND menu=toggle(-1,false);
        wchar_t name[80]={};
        if (!menu || !IsWindowVisible(menu) || !GetClassName(menu,name,80) ||
            wcscmp(name,L"OpenShell.CMenuContainer")) return 8;
        UpdateWindow(menu);
        QueryPerformanceCounter(&finish);
        printf("OPEN %d %.4f\n",i,1000.0*(finish.QuadPart-start.QuadPart)/freq.QuadPart);
        fflush(stdout);
        Pump(180);
        if (IsWindow(menu)) SendMessage(menu,WM_CLOSE,0,0);
        Pump(170);
        if (IsWindow(menu)) return 9;
        if (i==10)
        {
            Pump(5000);
            if (!Resources("WARM")) return 10;
        }
    }
    Pump(5000);
    ULONGLONG start=Cpu();
    Pump(10000);
    ULONGLONG finish=Cpu();
    PROCESS_MEMORY_COUNTERS_EX memory={};
    if (!GetProcessMemoryInfo(GetCurrentProcess(),(PROCESS_MEMORY_COUNTERS*)&memory,sizeof(memory)) ||
        !start || finish<start) return 10;
    printf("IDLE %.3f %.3f %.3f\n",memory.PrivateUsage/1048576.,memory.WorkingSetSize/1048576.,(finish-start)/10000.);
    if (!Resources("END")) return 10;
    fflush(stdout);
    close(true);
    DestroyWindow(bar);
    OleUninitialize();
    return 0;
}
