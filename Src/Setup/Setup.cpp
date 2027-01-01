// Classic Shell (c) 2009-2017, Ivo Beltchev
// Open-Shell (c) 2017-2018, The Open-Shell Team
// Confidential information of Ivo Beltchev. Not for disclosure or distribution without prior written consent from the author

#define _WIN32_WINNT 0x0600
#include <windows.h>
#include <shlwapi.h>
#include <stdio.h>
#include <commctrl.h>
#include <restartmanager.h>
#include <vector>
#pragma comment(lib, "Rstrtmgr.lib")
#include "resource.h"
#include "StringUtils.h"
#include "FNVHash.h"

// Setup.exe is a bootstrap application that contains installers for x86, x64 and ARM64.
// It unpacks the right installer into the temp directory and executes it.

typedef BOOL (WINAPI *FIsWow64Process)( HANDLE hProcess, PBOOL Wow64Process );
typedef BOOL (WINAPI *FIsWow64Process2)( HANDLE hProcess, USHORT *pProcessMachine, USHORT *pNativeMachine );
typedef BOOL (WINAPI *FWow64DisableWow64FsRedirection)( PVOID* OldValue );
typedef BOOL (WINAPI *FWow64RevertWow64FsRedirection)( PVOID OldValue );



enum
{
	ERR_WRONG_OS=101, // the OS is too old, Windows 10 or newer is required
	ERR_OLD_VERSION, // detected version older than 1.0.0
	ERR_HASH_NOTFOUND, // the HASH resource is missing
	ERR_MSIRES_NOTFOUND, // missing MSI resource
	ERR_HASH_ERROR,
	ERR_VERRES_NOTFOUND, // missing version resource
	ERR_MSI_EXTRACTFAIL, // failed to extract the MSI file
	ERR_MSIEXEC, // msiexec failed to start
};

enum ExtractType
{
	None,
	x86,
	x64,
	ARM64
};

struct Chunk
{
	int start1, start2, len;
};

static bool IsExplorerShellRunning( void )
{
	HWND shellWindow=GetShellWindow();
	if (!shellWindow)
		return false;

	DWORD shellProcessId=0;
	GetWindowThreadProcessId(shellWindow,&shellProcessId);
	if (!shellProcessId)
		return false;

	DWORD currentSession=0;
	DWORD shellSession=0;
	if (!ProcessIdToSessionId(GetCurrentProcessId(),&currentSession) ||
		!ProcessIdToSessionId(shellProcessId,&shellSession) ||
		currentSession!=shellSession)
	{
		return false;
	}

	HANDLE process=OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION,FALSE,shellProcessId);
	if (!process)
		return false;

	wchar_t path[_MAX_PATH];
	DWORD pathSize=_countof(path);
	bool isExplorer=false;
	if (QueryFullProcessImageName(process,0,path,&pathSize))
		isExplorer=_wcsicmp(PathFindFileName(path),L"explorer.exe")==0;

	CloseHandle(process);
	return isExplorer;
}

static void RestoreExplorerShellIfNeeded( bool wasRunning )
{
	if (!wasRunning)
		return;

	// Restart Manager normally brings Explorer back before msiexec exits.
	// Give it a short grace period before applying our fallback so we don't
	// race a normal restart or create an extra Explorer process.
	for (int i=0;i<50;i++)
	{
		if (IsExplorerShellRunning())
			return;
		Sleep(100);
	}

	wchar_t explorerPath[_MAX_PATH];
	UINT len=GetWindowsDirectory(explorerPath,_countof(explorerPath));
	if (!len || len>=_countof(explorerPath) || !PathAppend(explorerPath,L"explorer.exe"))
		return;

	STARTUPINFO startupInfo={sizeof(startupInfo)};
	PROCESS_INFORMATION processInfo={};
	if (CreateProcess(explorerPath,NULL,NULL,NULL,FALSE,0,NULL,NULL,&startupInfo,&processInfo))
	{
		CloseHandle(processInfo.hThread);
		CloseHandle(processInfo.hProcess);
	}
}

static bool IsLegionShellAlreadyInstalled( void )
{
    HKEY key=NULL;
    bool installed=false;
    if (RegOpenKeyEx(HKEY_LOCAL_MACHINE,L"SOFTWARE\\OpenShell\\OpenShell",0,
        KEY_QUERY_VALUE|KEY_WOW64_64KEY,&key)==ERROR_SUCCESS)
    {
        wchar_t installPath[_MAX_PATH]={};
        DWORD type=0, size=sizeof(installPath);
        installed=RegQueryValueEx(key,L"Path",NULL,&type,
            (BYTE*)installPath,&size)==ERROR_SUCCESS &&
            (type==REG_SZ || type==REG_EXPAND_SZ) && installPath[0];
        RegCloseKey(key);
    }
    return installed;
}

// MSI can close the controller without closing Explorer. Its async launch
// also races with the old controller releasing the per-desktop mutex.
static bool AllowMenuRecovery(DWORD result, bool interactiveUpgrade, bool suppressed)
{
    return interactiveUpgrade && !suppressed &&
        (result==ERROR_SUCCESS || result==ERROR_SUCCESS_REBOOT_REQUIRED);
}

static bool SuppressMenuRecovery(const wchar_t *arg)
{
    return _wcsicmp(arg,L"NOSTART=1")==0 || _wcsnicmp(arg,L"REMOVE=",7)==0 ||
        _wcsnicmp(arg,L"/q",2)==0 || _wcsnicmp(arg,L"-q",2)==0 ||
        _wcsicmp(arg,L"/passive")==0 || _wcsicmp(arg,L"-passive")==0 ||
        _wcsicmp(arg,L"/uninstall")==0 || _wcsicmp(arg,L"/x")==0;
}

static DWORD CurrentControllerPid()
{
    HWND hook=FindWindow(L"OpenShellMenu.CStartHookWindow",L"StartHookWindow");
    DWORD pid=0;
    if (hook) GetWindowThreadProcessId(hook,&pid);
    return pid;
}

static bool ControllerReady(DWORD previousPid, bool requireReplacement)
{
    HWND hook=FindWindow(L"OpenShellMenu.CStartHookWindow",L"StartHookWindow");
    DWORD pid=0;
    if (!hook || !GetWindowThreadProcessId(hook,&pid) ||
        (requireReplacement && (pid==previousPid || !GetProp(hook,L"LegionShell.ControllerReady"))))
        return false;
    DWORD_PTR result=0;
    // A hidden window can exist before the message loop is ready, or belong
    // to a hung previous controller. Never treat its mere presence as success.
    return SendMessageTimeout(hook,WM_NULL,0,0,SMTO_ABORTIFHUNG|SMTO_BLOCK,200,&result)!=0;
}

static bool WaitForController(DWORD previousPid, bool requireReplacement, DWORD waitMs)
{
    const ULONGLONG deadline=GetTickCount64()+waitMs;
    do
    {
        if (ControllerReady(previousPid,requireReplacement)) return true;
        Sleep(100);
    } while (GetTickCount64()<deadline);
    return false;
}

enum class TrayState { Missing, Unresponsive, Pending, Ready };

// Persisted numbers are read by HardwareReadings.Recovery. Keep them stable.
enum class RecoveryStep : DWORD
{
    Healthy=0, NoController=1, NoDesktop=2, UnknownProcess=3, Asking=4,
    Declined=5, Replaced=6, Recovered=7, Pending=8, SessionFailed=9,
    RegistrationFailed=10, RestartRequested=11, NoShellAtLaunch=12,
    InstallerFailed=13, RebootInitiated=14
};

static RecoveryStep ChooseRecovery(TrayState state, bool controller, bool desktop, bool identified)
{
    if (state==TrayState::Ready) return RecoveryStep::Healthy;
    if (state==TrayState::Pending && !controller) return RecoveryStep::NoController;
    if (!desktop) return RecoveryStep::NoDesktop;
    if (!identified) return RecoveryStep::UnknownProcess;
    return RecoveryStep::Asking;
}

// Bounded per-user diagnostics. Never store command lines, user names or paths.
static void RecordUpgrade(const wchar_t *field,DWORD value)
{
    HKEY key=NULL;
    if (RegCreateKeyExW(HKEY_CURRENT_USER,L"Software\\OpenShell\\LegionShell\\Recovery",0,NULL,
        REG_OPTION_NON_VOLATILE,KEY_SET_VALUE,NULL,&key,NULL)!=ERROR_SUCCESS) return;
    RegSetValueExW(key,field,0,REG_DWORD,(const BYTE*)&value,sizeof(value));
    RegCloseKey(key);
}

static void RecordRecovery(RecoveryStep step)
{
    RecordUpgrade(L"RecoveryStep",static_cast<DWORD>(step));
}

static void BeginUpgradeTrace()
{
    FILETIME stamp;
    GetSystemTimeAsFileTime(&stamp);
    ULARGE_INTEGER utc;
    utc.LowPart=stamp.dwLowDateTime;
    utc.HighPart=stamp.dwHighDateTime;
    RecordUpgrade(L"StartedUtc",(DWORD)(utc.QuadPart/10000000ULL-11644473600ULL));
    const wchar_t *fields[]={L"LaunchError",L"MsiResult",L"Controller",L"InitialTray",L"RestartConsent",
        L"ShutdownResult",L"RestartResult",L"FinalTray",L"WaitMs",L"RecoveryStep",L"RecoveryError",
        L"SecondaryBefore",L"SecondaryExpected",L"SecondaryReady",L"SecondaryFinal"};
    for (auto field:fields) RecordUpgrade(field,MAXDWORD);
}

static TrayState ClassifyTray(bool present, bool responsive, bool attached)
{
    if (!present) return TrayState::Missing;
    if (!responsive) return TrayState::Unresponsive;
    return attached?TrayState::Ready:TrayState::Pending;
}

// Match by display device name. Coordinates and DPI can change while MSI runs,
// and a screen above the primary has negative Y coordinates.
struct SecondaryTrays
{
    wchar_t devices[32][CCHDEVICENAME];
    DWORD count, expected, ready;

    int Slot(const MONITORINFOEXW &info) const
    {
        if ((info.dwFlags&MONITORINFOF_PRIMARY) || !info.szDevice[0]) return -1;
        for (DWORD i=0;i<count;i++)
            if (!_wcsicmp(info.szDevice,devices[i])) return (int)i;
        return -1;
    }

    void Remember(const MONITORINFOEXW &info)
    {
        if (count>=_countof(devices) || !info.szDevice[0] ||
            (info.dwFlags&MONITORINFOF_PRIMARY) || Slot(info)>=0) return;
        wcscpy_s(devices[count],info.szDevice);
        count++;
    }
};
static SecondaryTrays secondaries={};

static bool VisibleTray(HWND tray,DWORD desktopPid)
{
    DWORD pid=0;
    RECT bounds={};
    return desktopPid && GetWindowThreadProcessId(tray,&pid) && pid==desktopPid &&
        IsWindowVisible(tray) && GetWindowRect(tray,&bounds) && !IsRectEmpty(&bounds);
}

static bool TrayResponds(HWND tray)
{
    DWORD_PTR result=0;
    return SendMessageTimeout(tray,WM_NULL,0,0,
        SMTO_ABORTIFHUNG|SMTO_BLOCK|SMTO_ERRORONEXIT,250,&result)!=0;
}

static void RememberSecondaries()
{
    DWORD pid=0;
    if (!GetWindowThreadProcessId(GetShellWindow(),&pid)) return;
    HWND tray=NULL;
    for (unsigned i=0;i<_countof(secondaries.devices);i++)
    {
        tray=FindWindowEx(NULL,tray,L"Shell_SecondaryTrayWnd",NULL);
        if (!tray) break;
        MONITORINFOEXW info={};
        info.cbSize=sizeof(info);
        if (VisibleTray(tray,pid) && GetMonitorInfoW(MonitorFromWindow(tray,MONITOR_DEFAULTTONEAREST),&info))
            secondaries.Remember(info);
    }
    RecordUpgrade(L"SecondaryBefore",secondaries.count);
}

static BOOL CALLBACK MatchSecondary(HMONITOR monitor,HDC,LPRECT,LPARAM data)
{
    MONITORINFOEXW info={};
    info.cbSize=sizeof(info);
    if (GetMonitorInfoW(monitor,&info))
    {
        int slot=secondaries.Slot(info);
        if (slot>=0) reinterpret_cast<HMONITOR*>(data)[slot]=monitor;
    }
    return TRUE;
}

static bool VerifySecondaryDisplays()
{
    SecondaryTrays before={};
    MONITORINFOEXW upper={};
    wcscpy_s(upper.szDevice,L"DISPLAY2");
    upper.rcMonitor={0,-1080,1920,0};
    before.Remember(upper);
    before.Remember(upper); // duplicates during Explorer restart
    upper.rcMonitor={-2560,0,0,1440};
    if (before.count!=1 || before.Slot(upper)!=0) return false;
    upper.dwFlags=MONITORINFOF_PRIMARY;
    if (before.Slot(upper)!=-1) return false;
    upper.dwFlags=0;
    wcscpy_s(upper.szDevice,L"DISPLAY3");
    return before.Slot(upper)==-1;
}

static TrayState CombineTrays(TrayState primary,DWORD expected,DWORD present,DWORD ready)
{
    if (primary==TrayState::Missing || primary==TrayState::Unresponsive) return primary;
    if (present<expected) return TrayState::Missing;
    return ready<expected?TrayState::Unresponsive:primary;
}

static TrayState ProbeSecondaries(TrayState primary,DWORD pid)
{
    secondaries.expected=secondaries.ready=0;
    if (!secondaries.count || primary==TrayState::Missing || primary==TrayState::Unresponsive)
        return primary;
    HMONITOR monitors[_countof(secondaries.devices)]={};
    if (!EnumDisplayMonitors(NULL,NULL,MatchSecondary,reinterpret_cast<LPARAM>(monitors))) return primary;
    for (DWORD i=0;i<secondaries.count;i++) if (monitors[i]) secondaries.expected++;
    DWORD present=0;
    HWND tray=NULL;
    for (unsigned i=0;i<_countof(monitors) && present<secondaries.expected;i++)
    {
        tray=FindWindowEx(NULL,tray,L"Shell_SecondaryTrayWnd",NULL);
        if (!tray) break;
        if (!VisibleTray(tray,pid)) continue;
        HMONITOR monitor=MonitorFromWindow(tray,MONITOR_DEFAULTTONEAREST);
        for (DWORD j=0;j<secondaries.count;j++)
            if (monitor && monitor==monitors[j])
            {
                monitors[j]=NULL;
                present++;
                if (TrayResponds(tray)) secondaries.ready++;
                else return TrayState::Unresponsive; // bound the wait on a stalled desktop
                break;
            }
    }
    return CombineTrays(primary,secondaries.expected,present,secondaries.ready);
}

static TrayState ProbeTray()
{
    HWND tray=FindWindow(L"Shell_TrayWnd",NULL);
    DWORD desktopPid=0;
    bool present=tray && GetWindowThreadProcessId(GetShellWindow(),&desktopPid) && VisibleTray(tray,desktopPid);
    bool responsive=present && TrayResponds(tray);
    HWND hook=FindWindow(L"OpenShellMenu.CStartHookWindow",L"StartHookWindow");
    TrayState primary=ClassifyTray(present,responsive,hook && GetProp(hook,L"LegionShell.ExplorerAttached")==tray && ControllerReady(0,true));
    return ProbeSecondaries(primary,desktopPid);
}

static TrayState WaitForTray()
{
    const ULONGLONG deadline=GetTickCount64()+12000;
    HWND last=NULL;
    unsigned consecutive=0;
    for (;;)
    {
        HWND tray=FindWindow(L"Shell_TrayWnd",NULL);
        TrayState state=ProbeTray();
        if (state==TrayState::Ready && tray && tray==FindWindow(L"Shell_TrayWnd",NULL))
        {
            consecutive=tray==last?consecutive+1:1;
            last=tray;
            if (consecutive>=5) return state;
        }
        else consecutive=0;
        if (GetTickCount64()>=deadline)
            return state==TrayState::Ready?TrayState::Pending:state;
        Sleep(250);
    }
}

// Only after an interactive upgrade and explicit consent. Recheck the
// original shell after the prompt so a replacement Explorer is left alone.
static void RestartFailedTray(HWND original, DWORD pid, FILETIME created, bool pendingApproved)
{
    DWORD current=0;
    if (!original || original!=GetShellWindow() || !IsExplorerShellRunning() ||
        !GetWindowThreadProcessId(original,&current) || current!=pid)
        return RecordRecovery(RecoveryStep::Replaced);
    TrayState state=ProbeTray();
    if (state==TrayState::Ready) return RecordRecovery(RecoveryStep::Recovered);
    if (state==TrayState::Pending && !pendingApproved) return RecordRecovery(RecoveryStep::Pending);
    RM_UNIQUE_PROCESS shell={};
    shell.dwProcessId=pid;
    shell.ProcessStartTime=created;
    WCHAR key[CCH_RM_SESSION_KEY+1]={};
    DWORD session=0;
    DWORD error=RmStartSession(&session,0,key);
    if (error!=ERROR_SUCCESS)
    {
        RecordUpgrade(L"RecoveryError",error);
        return RecordRecovery(RecoveryStep::SessionFailed);
    }
    error=RmRegisterResources(session,0,NULL,1,&shell,0,NULL);
    if (error!=ERROR_SUCCESS)
    {
        RecordUpgrade(L"RecoveryError",error);
        RecordRecovery(RecoveryStep::RegistrationFailed);
    }
    else
    {
        RecordRecovery(RecoveryStep::RestartRequested);
        // Never force shutdown. Resume even after a partial shutdown.
        RecordUpgrade(L"ShutdownResult",RmShutdown(session,0,NULL));
        RecordUpgrade(L"RestartResult",RmRestart(session,0,NULL));
    }
    RmEndSession(session);
}

static void CheckExplorerAttachment(bool rebootRequired)
{
    ULONGLONG started=GetTickCount64();
    TrayState state=WaitForTray();
    RecordUpgrade(L"WaitMs",(DWORD)(GetTickCount64()-started));
    RecordUpgrade(L"InitialTray",(DWORD)state);
    RecordUpgrade(L"SecondaryExpected",secondaries.expected);
    RecordUpgrade(L"SecondaryReady",secondaries.ready);
    RecordUpgrade(L"FinalTray",(DWORD)state);
    if (state==TrayState::Ready) return RecordRecovery(RecoveryStep::Healthy);
    // A working Windows taskbar with a missing controller needs a controller
    // launch, not an Explorer restart. A stalled tray is a separate failure.
    const bool pending=state==TrayState::Pending;
    const bool controller=!pending || ControllerReady(0,true);
    HWND desktop=GetShellWindow();
    DWORD pid=0;
    const bool shell=controller && desktop && GetWindowThreadProcessId(desktop,&pid) && IsExplorerShellRunning();
    FILETIME created={},exited={},kernel={},user={};
    bool known=false;
    if (shell)
    {
        HANDLE process=OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION,FALSE,pid);
        known=process && GetProcessTimes(process,&created,&exited,&kernel,&user);
        if (!known) RecordUpgrade(L"RecoveryError",GetLastError());
        if (process) CloseHandle(process);
    }
    const RecoveryStep action=ChooseRecovery(state,controller,shell,known);
    RecordRecovery(action);
    if (action==RecoveryStep::Asking)
    {
        wchar_t message[640]={};
        Sprintf(message,_countof(message),L"%s\n\n%sAsk Windows to restart Explorer?\n\n"
            L"Save any work in File Explorer first. Folder windows may close and the desktop may briefly disappear.",
            pending?L"The taskbar responds but LegionShell has not connected.":
            secondaries.expected>secondaries.ready?L"A taskbar on another display is missing or not responding.":
            L"The Windows taskbar is missing or not responding.",
            rebootRequired?L"Windows still requires a reboot to finish this upgrade. ":L"");
        const int consent=MessageBox(NULL,message,
            L"LegionShell taskbar recovery",MB_YESNO|MB_DEFBUTTON2|MB_ICONWARNING|MB_SETFOREGROUND);
        RecordUpgrade(L"RestartConsent",consent==IDYES?1:0);
        if (consent!=IDYES)
        {
            RecordRecovery(RecoveryStep::Declined);
            RecordUpgrade(L"FinalTray",(DWORD)ProbeTray());
            return;
        }
        RestartFailedTray(desktop,pid,created,pending);
    }
    if (action!=RecoveryStep::NoController)
    {
        RestoreExplorerShellIfNeeded(true);
        state=WaitForTray();
        RecordUpgrade(L"FinalTray",(DWORD)state);
    }
    if (state==TrayState::Ready) return;
    MessageBox(NULL,state==TrayState::Pending?
        L"The Windows taskbar responds, but LegionShell has not confirmed its connection. If Start is still missing, run StartMenu.exe from your LegionShell installation folder.":
        L"The taskbar is still unavailable. Press Ctrl+Shift+Esc, select Windows Explorer and choose Restart. If absent, run explorer.exe from Task Manager.",
        L"LegionShell setup",MB_OK|MB_ICONWARNING|MB_SETFOREGROUND);
}

static bool RestoreStartMenuAfterExplorerUpgrade(DWORD previousPid, bool requireReplacement)
{
    // The MSI owns the primary asynchronous launch; avoid a duplicate if
    // its controller has already started and can actually process messages.
    if (WaitForController(previousPid,requireReplacement,3000)) return true;

    HKEY key=NULL;
    if (RegOpenKeyEx(HKEY_LOCAL_MACHINE,L"SOFTWARE\\OpenShell\\OpenShell",0,
        KEY_QUERY_VALUE|KEY_WOW64_64KEY,&key)!=ERROR_SUCCESS)
        return false;
    wchar_t installPath[_MAX_PATH]={};
    DWORD type=0,bytes=sizeof(installPath);
    LONG status=RegQueryValueEx(key,L"Path",NULL,&type,
        (BYTE*)installPath,&bytes);
    RegCloseKey(key);
    installPath[_countof(installPath)-1]=0;
    if (status!=ERROR_SUCCESS || type!=REG_SZ || !installPath[0])
        return false;
    if (!PathAppend(installPath,L"StartMenu.exe"))
        return false;
    DWORD attributes=GetFileAttributes(installPath);
    if (attributes==INVALID_FILE_ATTRIBUTES || (attributes&FILE_ATTRIBUTE_DIRECTORY))
        return false;

    // Close the race while reading the registry; make at most one recovery
    // launch. The controller's desktop mutex protects concurrent MSI starts.
    if (ControllerReady(previousPid,requireReplacement)) return true;
    wchar_t command[_MAX_PATH+32]={};
    Sprintf(command,_countof(command),L"\"%s\" -postinstall",installPath);
    STARTUPINFO startupInfo={sizeof(startupInfo)};
    PROCESS_INFORMATION processInfo={};
    if (!CreateProcess(installPath,command,NULL,NULL,FALSE,0,NULL,NULL,
        &startupInfo,&processInfo)) return false;
    CloseHandle(processInfo.hThread);
    CloseHandle(processInfo.hProcess);
    return WaitForController(previousPid,requireReplacement,12000);
}

// Safe, non-mutating CI smoke test: start and close an empty RM session.
static bool VerifyExplorerRestartManagerLink( void )
{
    DWORD handle=0;
    WCHAR key[CCH_RM_SESSION_KEY+1]={};
    DWORD status=RmStartSession(&handle,0,key);
    if (status!=ERROR_SUCCESS)
        return false;
    return RmEndSession(handle)==ERROR_SUCCESS;
}

static bool WriteFileXOR( HANDLE hFile, const unsigned char *buf, int size )
{
	if (size<=0) return true;
	// Decode in bounded blocks instead of allocating and copying a whole
	// embedded installer section. Keep the exact byte/short-write checks.
	unsigned char block[64*1024];
	while (size>0)
	{
		DWORD count=(DWORD)(size<(int)sizeof(block)?size:(int)sizeof(block));
		for (DWORD i=0;i<count;i++) block[i]=buf[i]^0xFF;
		DWORD written=0;
		if (!WriteFile(hFile,block,count,&written,NULL) || written!=count) return false;
		buf+=count;
		size-=count;
	}
	return true;
}

// Use a per-user, uniquely named MSI rather than the shared ProgramData root.
// Standard users do not generally have write access to C:\\ProgramData.
// Reserve the name with GetTempFileName, then rename it to an .msi file
// before extraction so two installers cannot overwrite one another.
static bool MakeTemporaryMsiPath( wchar_t *msiPath, size_t capacity )
{
	wchar_t tempDir[_MAX_PATH]={};
	DWORD len=GetTempPathW(_countof(tempDir),tempDir);
	if (!len || len>=_countof(tempDir))
		return false;

	wchar_t reserved[_MAX_PATH]={};
	if (!GetTempFileNameW(tempDir,L"L2K",0,reserved))
		return false;

	// Append the MSI extension while preserving a unique, reserved name.
	if (wcslen(reserved)+4>=capacity)
	{
		DeleteFileW(reserved);
		SetLastError(ERROR_BUFFER_OVERFLOW);
		return false;
	}
	wcscpy_s(msiPath,capacity,reserved);
	wcscat_s(msiPath,capacity,L".msi");
	if (!MoveFileW(reserved,msiPath))
	{
		DWORD error=GetLastError();
		DeleteFileW(reserved);
		SetLastError(error);
		return false;
	}
	return true;
}

static int ExtractMsi( HINSTANCE hInstance, const wchar_t *msiName, ExtractType extractType, bool bQuiet )
{
	void *pRes=NULL;
	HRSRC hResInfo=FindResource(hInstance,MAKEINTRESOURCE(IDR_MSI_CHECKSUM),L"MSI_FILE");
	if (hResInfo)
	{
		HGLOBAL hRes=LoadResource(hInstance,hResInfo);
		pRes=LockResource(hRes);
	}
	if (!pRes)
	{
		if (!bQuiet)
		{
			wchar_t strTitle[256];
			if (!LoadString(hInstance,IDS_APP_TITLE,strTitle,_countof(strTitle))) strTitle[0]=0;
			wchar_t strText[256];
			if (!LoadString(hInstance,IDS_ERR_INTERNAL,strText,_countof(strText))) strText[0]=0;
			MessageBox(NULL,strText,strTitle,MB_OK|MB_ICONERROR);
		}
		return ERR_HASH_NOTFOUND;
	}
	unsigned int hash0=((unsigned int*)pRes)[extractType-1];
	const Chunk *pChunks=NULL;
	int chunkCount=0;
	if (extractType==x64)
	{
		chunkCount=((unsigned int*)pRes)[3];
		pChunks=(Chunk*)((unsigned int*)pRes+4);
	}
	if (extractType==ARM64)
	{
		int x64chunkCount=((unsigned int*)pRes)[3];
		const Chunk *px64Chunks=(Chunk*)((unsigned int*)pRes+4);

		chunkCount=((unsigned int*)(px64Chunks+x64chunkCount))[0];
		pChunks = (Chunk*)((unsigned int*)(px64Chunks+x64chunkCount)+1);
	}

	// extract the installer
	const unsigned char *pRes32=NULL;
	hResInfo=FindResource(hInstance,MAKEINTRESOURCE(IDR_MSI_FILE32),L"MSI_FILE");
	if (hResInfo)
	{
		HGLOBAL hRes=LoadResource(hInstance,hResInfo);
		pRes32=(unsigned char*)LockResource(hRes);
	}
	if (!pRes32)
	{
		if (!bQuiet)
		{
			wchar_t strTitle[256];
			if (!LoadString(hInstance,IDS_APP_TITLE,strTitle,_countof(strTitle))) strTitle[0]=0;
			wchar_t strText[256];
			if (!LoadString(hInstance,IDS_ERR_INTERNAL,strText,_countof(strText))) strText[0]=0;
			MessageBox(NULL,strText,strTitle,MB_OK|MB_ICONERROR);
		}
		return ERR_MSIRES_NOTFOUND;
	}
	const unsigned char *pRes64=NULL, *pResArm64=NULL;
	int size32=SizeofResource(hInstance,hResInfo);
	unsigned int hash;
	int size64=0, sizeArm64=0;
	if (extractType==x64)
	{
		HRSRC hResInfo=FindResource(hInstance,MAKEINTRESOURCE(IDR_MSI_FILE64),L"MSI_FILE");
		if (hResInfo)
		{
			HGLOBAL hRes=LoadResource(hInstance,hResInfo);
			pRes64=(unsigned char*)LockResource(hRes);
		}
		if (!pRes64)
		{
			if (!bQuiet)
			{
				wchar_t strTitle[256];
				if (!LoadString(hInstance,IDS_APP_TITLE,strTitle,_countof(strTitle))) strTitle[0]=0;
				wchar_t strText[256];
				if (!LoadString(hInstance,IDS_ERR_INTERNAL,strText,_countof(strText))) strText[0]=0;
				MessageBox(NULL,strText,strTitle,MB_OK|MB_ICONERROR);
			}
			return ERR_MSIRES_NOTFOUND;
		}

		size64=SizeofResource(hInstance,hResInfo);
		hash=FNV_HASH0;
		int start=0;
		int pos=0;
		for (int i=0;i<chunkCount;i++)
		{
			const Chunk &chunk=pChunks[i];
			if (start<chunk.start2)
				hash=CalcFNVHash(pRes64+pos,chunk.start2-start,hash);
			hash=CalcFNVHash(pRes32+chunk.start1,chunk.len,hash);
			pos+=chunk.start2-start;
			start=chunk.start2+chunk.len;
		}
		if (pos<size64)
			hash=CalcFNVHash(pRes64+pos,size64-pos,hash);
	}
	else if (extractType==ARM64)
	{
		HRSRC hResInfo=FindResource(hInstance,MAKEINTRESOURCE(IDR_MSI_FILEARM64),L"MSI_FILE");
		if (hResInfo)
		{
			HGLOBAL hRes=LoadResource(hInstance,hResInfo);
			pResArm64=(unsigned char*)LockResource(hRes);
		}
		if (!pResArm64)
		{
			if (!bQuiet)
			{
				wchar_t strTitle[256];
				if (!LoadString(hInstance,IDS_APP_TITLE,strTitle,_countof(strTitle))) strTitle[0]=0;
				wchar_t strText[256];
				if (!LoadString(hInstance,IDS_ERR_INTERNAL,strText,_countof(strText))) strText[0]=0;
				MessageBox(NULL,strText,strTitle,MB_OK|MB_ICONERROR);
			}
			return ERR_MSIRES_NOTFOUND;
		}

		sizeArm64=SizeofResource(hInstance,hResInfo);
		hash=FNV_HASH0;
		int start=0;
		int pos=0;
		for (int i=0;i<chunkCount;i++)
		{
			const Chunk& chunk = pChunks[i];
			if (start<chunk.start2)
				hash=CalcFNVHash(pResArm64+pos,chunk.start2-start,hash);
			hash=CalcFNVHash(pRes32+chunk.start1,chunk.len,hash);
			pos+=chunk.start2-start;
			start=chunk.start2+chunk.len;
		}
		if (pos<sizeArm64)
			hash=CalcFNVHash(pResArm64+pos,sizeArm64-pos,hash);
	}
	else
		hash=CalcFNVHash(pRes32,size32);
	if (hash!=hash0)
	{
		if (!bQuiet)
		{
			wchar_t strTitle[256];
			if (!LoadString(hInstance,IDS_APP_TITLE,strTitle,_countof(strTitle))) strTitle[0]=0;
			wchar_t strText[256];
			if (!LoadString(hInstance,IDS_ERR_CORRUPTED,strText,_countof(strText))) strText[0]=0;
			wchar_t message[1024];
			Sprintf(message,_countof(message),strText,msiName);
			MessageBox(NULL,message,strTitle,MB_OK|MB_ICONERROR);
		}
		return ERR_HASH_ERROR;
	}

	HANDLE hFile=CreateFile(msiName,GENERIC_WRITE,0,NULL,CREATE_ALWAYS,FILE_ATTRIBUTE_NORMAL,NULL);
	if (hFile==INVALID_HANDLE_VALUE)
	{
		wchar_t strTitle[256];
		if (!LoadString(hInstance,IDS_APP_TITLE,strTitle,_countof(strTitle))) strTitle[0]=0;
		wchar_t strText[256];
		if (!LoadString(hInstance,IDS_ERR_EXTRACT,strText,_countof(strText))) strText[0]=0;

		wchar_t message[1024];
		Sprintf(message,_countof(message),strText,msiName);
		if (!bQuiet)
		{
			MessageBox(NULL,message,strTitle,MB_OK|MB_ICONERROR);
		}
		return ERR_MSI_EXTRACTFAIL;
	}
	bool writeOk=true;
	if (extractType==x64)
	{
		int start=0;
		int pos=0;
		for (int i=0;i<chunkCount;i++)
		{
			const Chunk &chunk=pChunks[i];
			if (start<chunk.start2)
				writeOk=WriteFileXOR(hFile,pRes64+pos,chunk.start2-start) && writeOk;
			writeOk=WriteFileXOR(hFile,pRes32+chunk.start1,chunk.len) && writeOk;
			pos+=chunk.start2-start;
			start=chunk.start2+chunk.len;
		}
		if (pos<size64)
			writeOk=WriteFileXOR(hFile,pRes64+pos,size64-pos) && writeOk;
	}
	else if (extractType==ARM64)
	{
		int start=0;
		int pos=0;
		for (int i=0;i<chunkCount;i++)
		{
			const Chunk &chunk=pChunks[i];
			if (start<chunk.start2)
				writeOk=WriteFileXOR(hFile,pResArm64+pos,chunk.start2-start) && writeOk;
			writeOk=WriteFileXOR(hFile,pRes32+chunk.start1,chunk.len) && writeOk;
			pos+=chunk.start2-start;
			start=chunk.start2+chunk.len;
		}
		if (pos<sizeArm64)
			writeOk=WriteFileXOR(hFile,pResArm64+pos,sizeArm64-pos) && writeOk;
	}
	else
	{
		writeOk=WriteFileXOR(hFile,pRes32,size32) && writeOk;
	}
	if (!CloseHandle(hFile))
		writeOk=false;
	if (!writeOk)
	{
		DeleteFileW(msiName);
		if (!bQuiet)
		{
			wchar_t title[256];
			if (!LoadString(hInstance,IDS_APP_TITLE,title,_countof(title))) title[0]=0;
			wchar_t message[512];
			Sprintf(message,_countof(message),L"Failed while writing the temporary installer '%s'. Check free disk space and TEMP folder permissions.",msiName);
			MessageBox(NULL,message,title,MB_OK|MB_ICONERROR);
		}
		return ERR_MSI_EXTRACTFAIL;
	}

	return 0;
}

int APIENTRY wWinMain( HINSTANCE hInstance, HINSTANCE hPrevInstance, LPTSTR lpCmdLine, int nCmdShow )
{
	// get installer version
	VS_FIXEDFILEINFO *pVer=NULL;
	{
		void *pRes=NULL;
		HRSRC hResInfo=FindResource(hInstance,MAKEINTRESOURCE(VS_VERSION_INFO),RT_VERSION);
		if (hResInfo)
		{
			HGLOBAL hRes=LoadResource(hInstance,hResInfo);
			pRes=LockResource(hRes);
		}
		if (pRes)
			pVer=(VS_FIXEDFILEINFO*)((char*)pRes+40);
	}

	int count;
	wchar_t *const *params=CommandLineToArgvW(lpCmdLine,&count);
	if (!params) count=0;

	ExtractType extractType=None;
	bool bQuiet=false;
	bool suppressMenuRecovery=false;
	bool bVerifyDefaultExtract=false;
	bool bVerifyExplorerPreflight=false;
	for (;count>0;count--,params++)
	{
		if (SuppressMenuRecovery(params[0])) suppressMenuRecovery=true;
		if (_wcsicmp(params[0],L"help")==0 || _wcsicmp(params[0],L"/help")==0 || _wcsicmp(params[0],L"/h")==0 || _wcsicmp(params[0],L"/?")==0)
		{
			wchar_t strTitle[256];
			if (!LoadString(hInstance,IDS_APP_TITLE,strTitle,_countof(strTitle))) strTitle[0]=0;
			wchar_t strText[4096];
			if (!LoadString(hInstance,IDS_HELP,strText,_countof(strText))) strText[0]=0;

			MessageBox(NULL,strText,strTitle,MB_OK);
			return 0;
		}
		if (_wcsicmp(params[0],L"extract32")==0)
			extractType=x86;
		if (_wcsicmp(params[0],L"extract64")==0)
			extractType=x64;
		if (_wcsicmp(params[0],L"extractARM64")==0)
			extractType=ARM64;
		if (_wcsicmp(params[0],L"--verify-default-extract")==0)
			bVerifyDefaultExtract=true;
		if (_wcsicmp(params[0],L"--verify-explorer-preflight")==0)
			bVerifyExplorerPreflight=true;
		if (_wcsicmp(params[0],L"/qn")==0 || _wcsicmp(params[0],L"/q")==0 || _wcsicmp(params[0],L"/quiet")==0 || _wcsicmp(params[0],L"/passive")==0)
		{
			bQuiet=true;
		}
	}

	if (!pVer)
	{
		if (!bQuiet)
		{
			wchar_t strTitle[256];
			if (!LoadString(hInstance,IDS_APP_TITLE,strTitle,_countof(strTitle))) strTitle[0]=0;
			wchar_t strText[256];
			if (!LoadString(hInstance,IDS_ERR_INTERNAL,strText,_countof(strText))) strText[0]=0;
			MessageBox(NULL,strText,strTitle,MB_OK|MB_ICONERROR);
		}
		return ERR_VERRES_NOTFOUND;
	}

	if (extractType != None)
	{
		wchar_t msiName[_MAX_PATH];
		Sprintf(msiName,_countof(msiName),L"OpenShellSetup%s_%d_%d_%d.msi",(extractType==x86?L"32":(extractType==x64?L"64":L"ARM64")),HIWORD(pVer->dwProductVersionMS),LOWORD(pVer->dwProductVersionMS),HIWORD(pVer->dwProductVersionLS));
		return ExtractMsi(hInstance,msiName,extractType,bQuiet);
	}

	// check Windows version
	#pragma warning(suppress:4996)
	WORD winVer=LOWORD(GetVersion());
	winVer=MAKEWORD(HIBYTE(winVer),LOBYTE(winVer));
	if (winVer<0xA00)
	{
		if (!bQuiet)
		{
			wchar_t strTitle[256];
			if (!LoadString(hInstance,IDS_APP_TITLE,strTitle,_countof(strTitle))) strTitle[0]=0;
			wchar_t strText[256];
			lstrcpyn(strText,L"LegionShell requires Windows 10 or Windows 11.",_countof(strText));
			MessageBox(NULL,strText,strTitle,MB_OK|MB_ICONERROR);
		}
		return ERR_WRONG_OS;
	}

	// Resolve WOW64 APIs for architecture selection.
	HMODULE hKernel32=GetModuleHandle(L"kernel32.dll");
	FIsWow64Process isWow64Process=(FIsWow64Process)GetProcAddress(hKernel32,"IsWow64Process");
	FWow64DisableWow64FsRedirection wow64DisableWow64FsRedirection=(FWow64DisableWow64FsRedirection)GetProcAddress(hKernel32,"Wow64DisableWow64FsRedirection");
	FWow64RevertWow64FsRedirection wow64RevertWow64FsRedirection=(FWow64RevertWow64FsRedirection)GetProcAddress(hKernel32,"Wow64RevertWow64FsRedirection");
	if (!isWow64Process || !wow64DisableWow64FsRedirection || !wow64RevertWow64FsRedirection)
	{
		if (!bQuiet)
		{
			wchar_t strTitle[256];
			if (!LoadString(hInstance,IDS_APP_TITLE,strTitle,_countof(strTitle))) strTitle[0]=0;
			wchar_t strText[256];
			lstrcpyn(strText,L"LegionShell requires Windows 10 or Windows 11.",_countof(strText));
			MessageBox(NULL,strText,strTitle,MB_OK|MB_ICONERROR);
		}
		return ERR_WRONG_OS;
	}

	// Use IsWow64Process2 if it's available (Windows 10 1511+), otherwise fall back to IsWow64Process
	FIsWow64Process2 isWow64Process2=(FIsWow64Process2)GetProcAddress(hKernel32,"IsWow64Process2");
	if (isWow64Process2)
	{
		USHORT processMachine = 0, nativeMachine = 0;
		isWow64Process2(GetCurrentProcess(), &processMachine, &nativeMachine);
		extractType=nativeMachine==IMAGE_FILE_MACHINE_AMD64?x64:nativeMachine==IMAGE_FILE_MACHINE_ARM64?ARM64:x86;
	}
	else
	{
		BOOL x64=FALSE;
		isWow64Process(GetCurrentProcess(),&x64);
		extractType=x64?ExtractType::x64:x86;
	}

	wchar_t msiName[_MAX_PATH]={};
	if (!MakeTemporaryMsiPath(msiName,_countof(msiName)))
	{
		DWORD error=GetLastError();
		if (!bQuiet)
		{
			wchar_t strTitle[256];
			if (!LoadString(hInstance,IDS_APP_TITLE,strTitle,_countof(strTitle))) strTitle[0]=0;
			wchar_t message[384];
			Sprintf(message,_countof(message),L"Cannot prepare a temporary installer in your user profile (Windows error %lu). Check your TEMP folder permissions and available disk space.",error);
			MessageBox(NULL,message,strTitle,MB_OK|MB_ICONERROR);
		}
		return ERR_MSI_EXTRACTFAIL;
	}
	int ex=ExtractMsi(hInstance,msiName,extractType,bQuiet);
	if (ex)
	{
		DeleteFileW(msiName);
		return ex;
	}
	// CI exercises this exact normal-installation extraction path, without
	// invoking msiexec or modifying the machine.
	if (bVerifyDefaultExtract || bVerifyExplorerPreflight)
	{
		DeleteFileW(msiName);
		return (!bVerifyExplorerPreflight ||
			(VerifyExplorerRestartManagerLink() && VerifySecondaryDisplays() &&
             CombineTrays(TrayState::Ready,0,0,0)==TrayState::Ready &&
             CombineTrays(TrayState::Ready,2,1,1)==TrayState::Missing &&
             CombineTrays(TrayState::Ready,2,2,1)==TrayState::Unresponsive &&
             CombineTrays(TrayState::Pending,1,1,1)==TrayState::Pending &&
             CombineTrays(TrayState::Unresponsive,1,1,1)==TrayState::Unresponsive &&
             CombineTrays(TrayState::Ready,1,1,1)==TrayState::Ready &&
			 ClassifyTray(false,false,true)==TrayState::Missing &&
			 ClassifyTray(true,false,true)==TrayState::Unresponsive &&
			 ClassifyTray(true,true,false)==TrayState::Pending &&
			 ClassifyTray(true,true,true)==TrayState::Ready &&
			 ChooseRecovery(TrayState::Ready,true,true,true)==RecoveryStep::Healthy &&
			 ChooseRecovery(TrayState::Missing,false,true,true)==RecoveryStep::Asking &&
			 ChooseRecovery(TrayState::Unresponsive,false,true,true)==RecoveryStep::Asking &&
			 ChooseRecovery(TrayState::Missing,true,false,false)==RecoveryStep::NoDesktop &&
			 ChooseRecovery(TrayState::Unresponsive,true,true,false)==RecoveryStep::UnknownProcess &&
			 ChooseRecovery(TrayState::Pending,true,true,true)==RecoveryStep::Asking &&
			 ChooseRecovery(TrayState::Pending,false,true,true)==RecoveryStep::NoController &&
			 AllowMenuRecovery(ERROR_SUCCESS,true,false) &&
			 AllowMenuRecovery(ERROR_SUCCESS_REBOOT_REQUIRED,true,false) &&
			 !AllowMenuRecovery(ERROR_INSTALL_USEREXIT,true,false) &&
			 !AllowMenuRecovery(ERROR_SUCCESS,false,false) &&
			 !AllowMenuRecovery(ERROR_SUCCESS,true,SuppressMenuRecovery(L"NOSTART=1")) &&
			 SuppressMenuRecovery(L"REMOVE=ALL") && SuppressMenuRecovery(L"/qn"))) ? 0 : 1;
	}

	wchar_t cmdLine[2048];
	// The updater passes exactly one private switch. Keep interactive shell
	// recovery, Windows elevation and cancellation available. Never request a reboot.
	if (_wcsicmp(lpCmdLine,L"--auto-update")==0)
	{
		if (!IsLegionShellAlreadyInstalled() || !IsExplorerShellRunning())
		{
			DeleteFileW(msiName);
			return ERROR_INSTALL_USEREXIT;
		}
		Sprintf(cmdLine,_countof(cmdLine),L"msiexec.exe /i \"%s\" /passive /norestart",msiName);
	}
	else if (wcsstr(lpCmdLine,L"%MSI%") || wcsstr(lpCmdLine,L"%msi%"))
	{
		suppressMenuRecovery=true; // custom msiexec commands can remove or extract
		SetEnvironmentVariable(L"MSI",msiName);
		Sprintf(cmdLine,_countof(cmdLine),L"msiexec.exe %s",lpCmdLine);
		DoEnvironmentSubst(cmdLine,_countof(cmdLine));
	}
	else
	{
		Sprintf(cmdLine,_countof(cmdLine),L"msiexec.exe /i \"%s\" %s",msiName,lpCmdLine);
	}

	// On ARM64 we must launch msiexec.exe from system32 and not syswow64 as would otherwise happen
	PVOID wow64FsRedirVal=NULL;
	if (extractType == ARM64)
		Wow64DisableWow64FsRedirection(&wow64FsRedirVal);

	// Remember whether this interactive session had the Explorer desktop shell.
	// If Restart Manager closes it during MSI processing but fails to bring it
	// back, restore only the shell that was present before setup started.
	const bool explorerWasRunning=IsExplorerShellRunning();
	const DWORD controllerBefore=explorerWasRunning && !bQuiet?CurrentControllerPid():0;
	const bool traceUpgrade=!bQuiet && !suppressMenuRecovery &&
		(controllerBefore!=0 || IsLegionShellAlreadyInstalled());
	const bool interactiveUpgrade=explorerWasRunning && traceUpgrade;
	if (traceUpgrade)
	{
		BeginUpgradeTrace();
		if (interactiveUpgrade) RememberSecondaries();
		if (!explorerWasRunning) RecordRecovery(RecoveryStep::NoShellAtLaunch);
	}
	// No Explorer shutdown before installation.
	// start the installer
	STARTUPINFO startupInfo={sizeof(startupInfo)};
	PROCESS_INFORMATION processInfo;
	memset(&processInfo,0,sizeof(processInfo));
	BOOL ret=CreateProcess(NULL,cmdLine,NULL,NULL,TRUE,0,NULL,NULL,&startupInfo,&processInfo);
	const DWORD launchError=ret?ERROR_SUCCESS:GetLastError();
	if (extractType == ARM64)
		Wow64RevertWow64FsRedirection(wow64FsRedirVal);
	if (!ret)
	{
		if (traceUpgrade)
		{
			RecordUpgrade(L"LaunchError",launchError);
			RecordRecovery(RecoveryStep::InstallerFailed);
		}
		DeleteFile(msiName);
		// Even when msiexec fails to start, do not strand a previously
		// running interactive Explorer desktop.
		RestoreExplorerShellIfNeeded(explorerWasRunning);
		if (!bQuiet)
		{
			wchar_t strTitle[256];
			if (!LoadString(hInstance,IDS_APP_TITLE,strTitle,_countof(strTitle))) strTitle[0]=0;
			wchar_t strText[256];
			if (!LoadString(hInstance,IDS_ERR_MSIEXEC,strText,_countof(strText))) strText[0]=0;
			MessageBox(NULL,strText,strTitle,MB_OK|MB_ICONERROR);
		}
		return ERR_MSIEXEC;
	}
	else
	{
		CloseHandle(processInfo.hThread);
		// wait for the installer to finish
		WaitForSingleObject(processInfo.hProcess,INFINITE);
		DWORD code;
		GetExitCodeProcess(processInfo.hProcess,&code);
		if (traceUpgrade) RecordUpgrade(L"MsiResult",code);
		CloseHandle(processInfo.hProcess);
		DeleteFile(msiName);

		// Resume Explorer even on MSI failure, otherwise an unsuccessful
		// upgrade could leave the desktop/taskbar missing.
		// MSI can stop Explorer through its own Restart Manager even
		// without the bootstrapper's optional preflight, and it may fail to
		// bring Explorer back on BOTH success and failure. Always restore
		// a shell that was present before interactive setup started.
		RestoreExplorerShellIfNeeded(explorerWasRunning);
		const bool successful=AllowMenuRecovery(code,interactiveUpgrade,suppressMenuRecovery);
		const bool rolledBack=interactiveUpgrade && !suppressMenuRecovery && controllerBefore &&
			code!=ERROR_SUCCESS && code!=ERROR_SUCCESS_REBOOT_REQUIRED && code!=ERROR_SUCCESS_REBOOT_INITIATED;
		if (interactiveUpgrade && !successful)
			RecordRecovery(code==ERROR_SUCCESS_REBOOT_INITIATED?RecoveryStep::RebootInitiated:RecoveryStep::InstallerFailed);
		if (successful || rolledBack)
		{
			// A reboot-required result may legitimately leave the old controller
			// running. On rollback, restore the old installation, not a new one.
			const bool restored=RestoreStartMenuAfterExplorerUpgrade(controllerBefore,successful && code==ERROR_SUCCESS);
			RecordUpgrade(L"Controller",restored?1:0);
			if (!restored)
				OutputDebugStringW(L"LegionShell setup: no responsive Start menu after bounded recovery; use StartMenu.exe or restart Windows.\n");
			if (successful)
            {
                CheckExplorerAttachment(code==ERROR_SUCCESS_REBOOT_REQUIRED);
                RecordUpgrade(L"SecondaryFinal",secondaries.ready);
            }
		}

		return code;
	}
}
