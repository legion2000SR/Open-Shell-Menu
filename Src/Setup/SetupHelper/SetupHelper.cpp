// Classic Shell (c) 2009-2017, Ivo Beltchev
// Open-Shell (c) 2017-2018, The Open-Shell Team
// Confidential information of Ivo Beltchev. Not for disclosure or distribution without prior written consent from the author

#define STRICT_TYPED_ITEMIDS
#define _ATL_CSTRING_EXPLICIT_CONSTRUCTORS	// some CString constructors will be explicit
#include <windows.h>
#include <tlhelp32.h>
#include <vector>
#include <atlstr.h>
#include "ResourceHelper.h"

///////////////////////////////////////////////////////////////////////////////

// Read only the registered installation path. Never close a process merely
// because it happens to have the same filename as a LegionShell component.
static bool ReadInstalledExe(const wchar_t* regPath, const wchar_t* exeName, wchar_t (&path)[_MAX_PATH])
{
    HKEY key=NULL;
    if (RegOpenKeyEx(HKEY_LOCAL_MACHINE,regPath,0,KEY_QUERY_VALUE|KEY_WOW64_64KEY,&key)!=ERROR_SUCCESS)
        return false;
    DWORD type=0, size=sizeof(path);
    LONG status=RegQueryValueEx(key,L"Path",0,&type,(BYTE*)path,&size);
    RegCloseKey(key);
    path[_countof(path)-1]=0;
    if (status!=ERROR_SUCCESS || type!=REG_SZ || !path[0]) return false;
    size_t len=wcslen(path);
    bool separator=path[len-1]!=L'\\' && path[len-1]!=L'/';
    if (len+(separator?1:0)+wcslen(exeName)>=_countof(path)) return false;
    if (separator) wcscat_s(path,L"\\");
    wcscat_s(path,exeName);
    return true;
}

static HANDLE OpenOwnedProcess(DWORD pid, const wchar_t* expected)
{
    if (!pid || pid==GetCurrentProcessId()) return NULL;
    DWORD currentSession=0, session=0;
    if (!ProcessIdToSessionId(GetCurrentProcessId(),&currentSession) ||
        !ProcessIdToSessionId(pid,&session) || session!=currentSession) return NULL;
    HANDLE process=OpenProcess(SYNCHRONIZE|PROCESS_QUERY_LIMITED_INFORMATION,FALSE,pid);
    if (!process) return NULL;
    wchar_t actual[_MAX_PATH]={};
    DWORD len=_countof(actual);
    if (!QueryFullProcessImageName(process,0,actual,&len) || _wcsicmp(actual,expected)!=0)
    {
        CloseHandle(process);
        return NULL;
    }
    return process;
}

static HANDLE OpenOwnedWindow(HWND hwnd, const wchar_t* expected)
{
    DWORD pid=0;
    if (hwnd) GetWindowThreadProcessId(hwnd,&pid);
    return OpenOwnedProcess(pid,expected);
}

static void LaunchExitCommand(const wchar_t* path)
{
    wchar_t command[_MAX_PATH+16]={};
    wcscpy_s(command,L"\"");
    wcscat_s(command,path);
    wcscat_s(command,L"\" -exit");
    STARTUPINFO startup={sizeof(startup)};
    PROCESS_INFORMATION process={};
    if (CreateProcess(path,command,NULL,NULL,FALSE,0,NULL,NULL,&startup,&process))
    {
        CloseHandle(process.hThread);
        WaitForSingleObject(process.hProcess,2000);
        CloseHandle(process.hProcess);
    }
}

static int ExitStartMenu(const wchar_t* regPath, const wchar_t* exeName,
    const wchar_t* updaterClass, const wchar_t* hookClass, bool direct)
{
    wchar_t path[_MAX_PATH]={}, updatePath[_MAX_PATH]={};
    if (!ReadInstalledExe(regPath,exeName,path)) return 0;

    // Ask the updater to close first, while the controller is shutting down.
    HWND updateOwner=FindWindow(updaterClass,NULL);
    HANDLE updater=NULL;
    if (ReadInstalledExe(regPath,direct?L"Update.exe":L"ClassicShellUpdate.exe",updatePath))
        updater=OpenOwnedWindow(updateOwner,updatePath);
    if (updater) PostMessage(updateOwner,WM_CLEAR,0,0);

    HWND hook=FindWindow(hookClass,L"StartHookWindow");
    HANDLE oldProcess=OpenOwnedWindow(hook,path);
    // WM_OPEN = WM_USER+10; MSG_EXIT = 8 (StartMenuDLL.h).
    // Send to the verified existing controller rather than loading the
    // installed DLL in a second -exit process during a file replacement.
    bool sent=direct && oldProcess && PostMessage(hook,WM_USER+10,8,0);
    if (!sent)
        LaunchExitCommand(path); // legacy compatibility / a starting controller

    if (oldProcess)
    {
        const ULONGLONG end=GetTickCount64()+15000;
        DWORD stopped=WAIT_TIMEOUT;
        do
        {
            stopped=WaitForSingleObject(oldProcess,500);
            if (stopped!=WAIT_TIMEOUT) break;
            // Old versions can drop an exit while the menu is temporarily
            // busy. Never post to a recycled HWND or another process.
            if (direct)
            {
                HWND current=FindWindow(hookClass,L"StartHookWindow");
                DWORD pid=0;
                if (current && GetWindowThreadProcessId(current,&pid) &&
                    pid==GetProcessId(oldProcess))
                    PostMessage(current,WM_USER+10,8,0);
            }
        } while (GetTickCount64()<end);
        CloseHandle(oldProcess);
        if (stopped==WAIT_OBJECT_0)
            Sleep(300); // allow the Explorer DLL's final unload to complete
        else
            OutputDebugStringW(L"LegionShell setup: controller did not exit; Windows will handle locked files.\n");
    }
    if (updater)
    {
        WaitForSingleObject(updater,2000);
        CloseHandle(updater);
    }
    return 0;
}

struct SensorProcess
{
    DWORD pid;
    HANDLE handle;
};

static BOOL CALLBACK CloseSensorWindow(HWND hwnd, LPARAM param)
{
    auto* processes=reinterpret_cast<std::vector<SensorProcess>*>(param);
    if (!IsWindowVisible(hwnd)) return TRUE;
    DWORD pid=0;
    GetWindowThreadProcessId(hwnd,&pid);
    for (const auto& process:*processes)
        if (pid==process.pid && WaitForSingleObject(process.handle,0)==WAIT_TIMEOUT)
        {
            PostMessage(hwnd,WM_CLOSE,0,0);
            break;
        }
    return TRUE;
}

// Signal the tray, close visible standalone information windows owned by
// the same installed helper, and wait for the actual process handles.
// An elevated tray can be signalled through its same-user medium-integrity
// event even when Windows does not let this installer open its process.
static void ExitTemperatureTray()
{
    wchar_t path[_MAX_PATH]={};
    std::vector<SensorProcess> processes;
    if (ReadInstalledExe(L"SOFTWARE\\OpenShell\\OpenShell",L"NativeSensorHost.exe",path))
    {
        HANDLE snapshot=CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS,0);
        if (snapshot!=INVALID_HANDLE_VALUE)
        {
            PROCESSENTRY32 entry={sizeof(entry)};
            if (Process32First(snapshot,&entry)) do
            {
                if (_wcsicmp(entry.szExeFile,L"NativeSensorHost.exe")==0)
                    if (HANDLE process=OpenOwnedProcess(entry.th32ProcessID,path))
                        processes.push_back({entry.th32ProcessID,process});
            } while (Process32Next(snapshot,&entry));
            CloseHandle(snapshot);
        }
    }
    HANDLE event=OpenEvent(EVENT_MODIFY_STATE,FALSE,L"Local\\LegionShellTemperatureTrayStopV1");
    if (event)
    {
        SetEvent(event);
        CloseHandle(event);
    }
    if (!processes.empty()) EnumWindows(CloseSensorWindow,reinterpret_cast<LPARAM>(&processes));
    const ULONGLONG end=GetTickCount64()+5000;
    for (const auto& process:processes)
    {
        ULONGLONG now=GetTickCount64();
        DWORD wait=now<end?(DWORD)(end-now):0;
        if (WaitForSingleObject(process.handle,wait)!=WAIT_OBJECT_0)
            OutputDebugStringW(L"LegionShell setup: sensor helper still running; Windows will handle locked files.\n");
        CloseHandle(process.handle);
    }
    // The elevated helper may not have been queryable. Its stop event is
    // independent of our handle list; let its shutdown run before MSI.
    if (event && processes.empty()) Sleep(750);
}

int ExitStartMenu()
{
    ExitStartMenu(L"SOFTWARE\\OpenShell\\OpenShell",L"StartMenu.exe",
        L"OpenShellUpdate.COwnerWindow",L"OpenShellMenu.CStartHookWindow",true);
    ExitTemperatureTray();
    // Legacy Classic Shell is a separate installation. Retain the established
    // exit command only for its own registered program.
    ExitStartMenu(L"SOFTWARE\\IvoSoft\\ClassicShell",L"ClassicStartMenu.exe",
        L"ClassicShellUpdate.COwnerWindow",L"ClassicStartMenu.CStartHookWindow",false);
    return 0;
}


static bool IsControllerReady(const wchar_t* path)
{
    HWND hook=FindWindow(L"OpenShellMenu.CStartHookWindow",L"StartHookWindow");
    if (!hook || !GetProp(hook,L"LegionShell.ControllerReady")) return false;
    HANDLE process=OpenOwnedWindow(hook,path);
    if (!process) return false;
    DWORD_PTR result=0;
    bool ready=WaitForSingleObject(process,0)==WAIT_TIMEOUT &&
        SendMessageTimeout(hook,WM_NULL,0,0,SMTO_ABORTIFHUNG|SMTO_BLOCK,200,&result)!=0;
    CloseHandle(process);
    return ready;
}

// Run only after MSI commit, in the impersonated installing user's session.
// Do not depend on a FileKey executable custom action on maintenance (the
// executable may not have been reinstalled). Wait for the helper, not for the
// desktop application to exit. The entire readiness check is bounded.
static int LaunchStartMenu()
{
    wchar_t path[_MAX_PATH]={};
    if (!ReadInstalledExe(L"SOFTWARE\\OpenShell\\OpenShell",L"StartMenu.exe",path)) return 1;
    DWORD attributes=GetFileAttributes(path);
    if (attributes==INVALID_FILE_ATTRIBUTES || (attributes&FILE_ATTRIBUTE_DIRECTORY)) return 1;
    if (IsControllerReady(path)) return 0;

    const ULONGLONG end=GetTickCount64()+20000;
    for (int attempt=0;attempt<2 && GetTickCount64()<end;attempt++)
    {
        if (IsControllerReady(path)) return 0;
        wchar_t command[_MAX_PATH+32]={};
        wcscpy_s(command,L"\"");
        wcscat_s(command,path);
        wcscat_s(command,L"\" -postinstall");
        STARTUPINFO startup={sizeof(startup)};
        PROCESS_INFORMATION process={};
        if (!CreateProcess(path,command,NULL,NULL,FALSE,0,NULL,NULL,&startup,&process))
        {
            // A transient file replacement may make the first launch fail.
            Sleep(200);
            continue;
        }
        CloseHandle(process.hThread);
        bool exited=false;
        do
        {
            if (IsControllerReady(path))
            {
                CloseHandle(process.hProcess);
                return 0;
            }
            exited=WaitForSingleObject(process.hProcess,100)==WAIT_OBJECT_0;
        } while (!exited && GetTickCount64()<end);
        CloseHandle(process.hProcess);
        if (!exited) break; // a still-starting controller must not be duplicated
        Sleep(200);
    }
    OutputDebugStringW(L"LegionShell setup: no responsive Start menu after MSI commit.\n");
    return 1; // MSI ignores a post-commit launch error; CI tests readiness.
}

int FixVersion( void )
{
	HKEY hKey=NULL;
	if (RegCreateKeyEx(HKEY_LOCAL_MACHINE,L"SOFTWARE\\OpenShell\\OpenShell",0,NULL,REG_OPTION_NON_VOLATILE,KEY_READ|KEY_WRITE|KEY_WOW64_64KEY,NULL,&hKey,NULL)==ERROR_SUCCESS)
	{
		DWORD winVer=GetVersionEx(GetModuleHandle(L"user32.dll"));
		RegSetValueEx(hKey,L"WinVersion",NULL,REG_DWORD,(BYTE*)&winVer,sizeof(DWORD));
		RegCloseKey(hKey);
	}
	return 0;
}

///////////////////////////////////////////////////////////////////////////////

// Setup Helper - performs custom actions during Open-Shell install/uninstall
// Usage:
//   exitSM // exits the start menu if it is running
//   launchSM // restores the controller following an MSI commit
//   fixVersion // sets the correct OS version

int WINAPI wWinMain( HINSTANCE hInstance, HINSTANCE hPrevInstance, LPTSTR lpstrCmdLine, int nCmdShow )
{
//	MessageBox(NULL,lpstrCmdLine,L"Command Line",MB_OK|MB_SYSTEMMODAL);

	int count;
	wchar_t *const *params=CommandLineToArgvW(lpstrCmdLine,&count);
	if (!params) return 1;

	for (;count>0;count--,params++)
	{
		if (_wcsicmp(params[0],L"exitSM")==0)
		{
			return ExitStartMenu();
		}
		if (_wcsicmp(params[0],L"launchSM")==0)
		{
			return LaunchStartMenu();
		}
		if (_wcsicmp(params[0],L"fixVersion")==0)
		{
			return FixVersion();
		}
	}
	return 1;
}
