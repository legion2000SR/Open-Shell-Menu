// Classic Shell (c) 2009-2017, Ivo Beltchev
// Open-Shell (c) 2017-2018, The Open-Shell Team
// Confidential information of Ivo Beltchev. Not for disclosure or distribution without prior written consent from the author

#include <stdafx.h>
#include <dbghelp.h>
#include <wuapi.h>
#include "StringUtils.h"
#include "ResourceHelper.h"
#include "TrackResources.h"
#include "ComHelper.h"
#include "Settings.h"
#include "psapi.h"
#include "Legacy.h"
#include "ShortcutDock.h"

#include "StartMenuDLL\StartMenuDLL.h"
#include "StartMenuDLL\SettingsUI.h"
#include "StartMenuDLL\resource.h"
#include "StartMenuDLL\LogManager.h"

// The temperature UI is a companion process. Never load a .NET runtime into Explorer.
static HANDLE g_TemperatureLauncher;
static HANDLE g_TemperatureProcess;
static ULONGLONG g_TemperatureLaunchTick;
static unsigned g_TemperatureFailures;

// CreateProcess can block on image validation and disk I/O. Keep the
// controller free to process the first Start command during tray startup.
static DWORD WINAPI StartTemperatureProcess( LPVOID )
{
	wchar_t exe[_MAX_PATH];
	DWORD len=GetModuleFileName(NULL,exe,_countof(exe));
	if (!len || len>=_countof(exe)) return 1;
	PathRemoveFileSpec(exe);
	if (!PathAppend(exe,L"NativeSensorHost.exe")) return 1;
	wchar_t command[_MAX_PATH+80];
	Sprintf(command,_countof(command),L"\"%s\" --tray --parent %u",exe,GetCurrentProcessId());
	STARTUPINFO startup={sizeof(startup)};
	startup.dwFlags=STARTF_USESHOWWINDOW;
	startup.wShowWindow=SW_SHOWNOACTIVATE;
	PROCESS_INFORMATION process={};
	if (!CreateProcess(exe,command,NULL,NULL,FALSE,0,NULL,NULL,&startup,&process))
		return GetLastError();
	CloseHandle(process.hThread);
	g_TemperatureProcess=process.hProcess;
	return 0;
}

static void LaunchTemperatureMonitor( void )
{
	DWORD enabled=0;
	CRegKey monitor;
	if (monitor.Open(HKEY_LOCAL_MACHINE,L"Software\\OpenShell\\OpenShell",KEY_READ|KEY_WOW64_64KEY)!=ERROR_SUCCESS ||
		monitor.QueryDWORDValue(L"TemperatureMonitorInstalled",enabled)!=ERROR_SUCCESS || !enabled) return;
	g_TemperatureLaunchTick=GetTickCount64();
	g_TemperatureLauncher=CreateThread(NULL,0,StartTemperatureProcess,NULL,0,NULL);
	if (!g_TemperatureLauncher)
		DllLogToFile(STARTUP_LOG,L"StartMenu: tray launcher failed: 0x%08X",GetLastError());
}

// Only read the worker's result after its thread handle is signalled.
static bool FinishTemperatureLaunch( void )
{
	if (!g_TemperatureLauncher) return true;
	if (WaitForSingleObject(g_TemperatureLauncher,0)!=WAIT_OBJECT_0) return false;
	DWORD error=0;
	GetExitCodeThread(g_TemperatureLauncher,&error);
	CloseHandle(g_TemperatureLauncher);
	g_TemperatureLauncher=NULL;
	if (error) DllLogToFile(STARTUP_LOG,L"StartMenu: temperature process failed: 0x%08X",error);
	return true;
}
// Reuse the Explorer watchdog. A clean shutdown includes MSI upgrades,
// normal elevation handoffs and duplicate instances. Never restart those.
static void CheckTemperatureMonitor( void )
{
	if (!FinishTemperatureLaunch() || !g_TemperatureProcess || WaitForSingleObject(g_TemperatureProcess,0)!=WAIT_OBJECT_0) return;
	DWORD code=0;
	GetExitCodeProcess(g_TemperatureProcess,&code);
	CloseHandle(g_TemperatureProcess);
	g_TemperatureProcess=NULL;
	if (!code) return;
	if (GetTickCount64()-g_TemperatureLaunchTick>=60000) g_TemperatureFailures=0;
	if (++g_TemperatureFailures<=3) LaunchTemperatureMonitor();
}

// Reuse the existing Explorer watchdog: check the schedule after sign-in
// and at most once per five minutes thereafter. Network work is asynchronous
// and occurs only when the configured interval is actually due.
static void CheckLegionShellUpdateSchedule()
{
	static ULONGLONG nextCheck=GetTickCount64()+30000;
	ULONGLONG now=GetTickCount64();
	if (now<nextCheck) return;
	nextCheck=now+5*60*1000;
	DllCheckForNewVersion();
}

static HHOOK g_StartHook;
// A targeted bootstrap message is only sent to the verified taskbar thread.
static const WPARAM EXPLORER_ATTACH_PING='CLSH';

static void UnhookStartMenu( void )
{
	if (g_StartHook)
		UnhookWindowsHookEx(g_StartHook);
	g_StartHook=NULL;
}

enum THookMode
{
	HOOK_NONE, // don't hook Explorer, running as a separate exe
	HOOK_NORMAL, // hook Explorer normally, no retry
	HOOK_STARTUP, // retry to hook Explorer
	HOOK_STARTUP2, // retry to hook Explorer (for secondary desktops)
};

static bool HookStartMenu( THookMode mode, HWND &menu )
{
	HMODULE hHookModule=GetModuleHandle(L"StartMenuDLL.dll");

	// find the Progman window and the start button

	DllLogToFile(STARTUP_LOG,L"StartMenu: hooking Explorer");
	HWND progWin=NULL;
	// On supported Windows 10/11 versions Explorer may start asynchronously.
	// Never sleep in the controller's message loop waiting for shell windows.
	// TIMER_HOOK retries attachment after the loop is running.
	progWin=FindWindowEx(NULL,NULL,L"Progman",NULL);
	if (!progWin)
		return false;
	DWORD process=0;
	DWORD thread=GetWindowThreadProcessId(progWin,&process);
	// Query the executable path without requesting VM_READ access to Explorer.
	// Never inject into a process whose identity we could not verify.
	HANDLE hProcess=OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION,FALSE,process);
	if (!hProcess)
	{
		DllLogToFile(STARTUP_LOG,L"StartMenu: failed to open process %d",process);
		return false;
	}
	wchar_t path[32768];
	DWORD pathLen=_countof(path);
	bool success=false;
	if (QueryFullProcessImageName(hProcess,0,path,&pathLen))
	{
		if (_wcsicmp(PathFindFileName(path),L"explorer.exe")==0)
			success=true;
		else
			DllLogToFile(STARTUP_LOG,L"StartMenu: found wrong process %s",path);
	}
	else
		DllLogToFile(STARTUP_LOG,L"StartMenu: failed to get process name");
	CloseHandle(hProcess);
	if (!success)
		return false;

	if (!FindTaskBar(process))
	{
		DllLogToFile(STARTUP_LOG,L"StartMenu: taskbar not ready; deferring attachment");
		return false;
	}

	if (mode==HOOK_NONE)
	{
		menu=ToggleStartMenu(-1,false);
		return true;
	}

	// install hooks in the explorer process
	DWORD taskbarProcess=0;
	thread=GetWindowThreadProcessId(g_TaskBar,&taskbarProcess);
	// A zero thread ID would install a global hook, not an Explorer hook.
	if (!thread || taskbarProcess!=process || !hHookModule) return false;
	// A taskbar HWND can exist before Explorer resumes processing messages.
	// Let the normal retry timer handle a stalled or replaced taskbar.
	DWORD_PTR reply=0;
	if (!SendMessageTimeout(g_TaskBar,WM_NULL,0,0,SMTO_BLOCK|SMTO_ABORTIFHUNG,200,&reply) ||
		GetWindowThreadProcessId(g_TaskBar,&taskbarProcess)!=thread || taskbarProcess!=process)
	{
		DllLogToFile(STARTUP_LOG,L"StartMenu: taskbar not responding or replaced; deferring attachment");
		return false;
	}
	g_StartHook=SetWindowsHookEx(WH_GETMESSAGE,HookInject,hHookModule,thread);
	if (!g_StartHook)
	{
		int err=GetLastError();
		DllLogToFile(STARTUP_LOG,L"StartMenu: hook failed: 0x%08X",err);
		return false;
	}
	// A failed post means the taskbar may have disappeared after the hook
	// was installed. Never leave that hook pending until the watchdog.
	if (!PostMessage(g_TaskBar,WM_NULL,EXPLORER_ATTACH_PING,0))
	{
		UnhookStartMenu();
		return false;
	}

	return true;
}

static UINT g_TaskbarCreatedMsg; // the "TaskbarCreated" message

// CStartHookWindow is a hidden window that waits for the "TaskbarCreated" message and rehooks the explorer process
// Also when the start menu wants to shut down it sends WM_CLOSE to this window, which unhooks explorer and exits

const int WM_OPEN=WM_USER+10;

const int TIMER_HOOK=1;
const int TIMER_EXPLORER_WATCHDOG=2;
const int TIMER_EXIT_RETRY=3;
const UINT EXIT_RETRY_MS=500;
const ULONGLONG EXIT_RETRY_LIMIT_MS=15000;

// The temporary WH_GETMESSAGE hook is deliberately unhooked when the
// injected DLL reports WM_CLEAR. Track the Explorer/taskbar into which the
// DLL was actually loaded rather than treating a null HHOOK as failure.
struct ExplorerTaskbarIdentity
{
	HWND window=NULL;
	DWORD pid=0;
	DWORD thread=0;

	bool Matches( const ExplorerTaskbarIdentity &other ) const
	{
		return window && pid && thread && window==other.window && pid==other.pid && thread==other.thread;
	}
};

static ExplorerTaskbarIdentity ReadTaskbarIdentity( HWND hwnd )
{
	ExplorerTaskbarIdentity result;
	result.window=hwnd;
	if (hwnd) result.thread=GetWindowThreadProcessId(hwnd,&result.pid);
	return result;
}

static bool IsIntegratedTaskbarAlive( const ExplorerTaskbarIdentity &target )
{
	// Progman can briefly disappear during a shell layout change. A known,
	// live primary taskbar remains valid unless another desktop owns it.
	if (!target.Matches(ReadTaskbarIdentity(::FindWindow(L"Shell_TrayWnd",NULL)))) return false;
	HWND desktop=FindWindow(L"Progman",NULL);
	DWORD desktopPid=0;
	if (desktop && GetWindowThreadProcessId(desktop,&desktopPid) && desktopPid!=target.pid)
		return false;
	return true;
}

// The acknowledgement identifies the actual attached HWND and GUI thread,
// not whatever window happens to be in the controller's global g_TaskBar.
static bool AcceptTaskbarAcknowledgement( const ExplorerTaskbarIdentity &attempt,
	HWND acknowledged, DWORD thread, const ExplorerTaskbarIdentity &current )
{
	return acknowledged==attempt.window && thread==attempt.thread && attempt.Matches(current);
}

static bool VerifyExplorerRecoveryIdentity( void )
{
	const ExplorerTaskbarIdentity oldBar={reinterpret_cast<HWND>(static_cast<ULONG_PTR>(11)),21,31};
	const ExplorerTaskbarIdentity newBar={reinterpret_cast<HWND>(static_cast<ULONG_PTR>(12)),21,31};
	const ExplorerTaskbarIdentity newProcess={oldBar.window,22,31};
	const ExplorerTaskbarIdentity newThread={oldBar.window,21,32};
	const ExplorerTaskbarIdentity missing={};
	bool valid=AcceptTaskbarAcknowledgement(oldBar,oldBar.window,oldBar.thread,oldBar) &&
		!AcceptTaskbarAcknowledgement(oldBar,newBar.window,newBar.thread,newBar) &&
		!AcceptTaskbarAcknowledgement(newBar,oldBar.window,oldBar.thread,newBar) &&
		!AcceptTaskbarAcknowledgement(oldBar,oldBar.window,oldBar.thread,newProcess) &&
		!AcceptTaskbarAcknowledgement(oldBar,oldBar.window,oldBar.thread,newThread) &&
		!AcceptTaskbarAcknowledgement(oldBar,oldBar.window,oldBar.thread,missing) &&
		!AcceptTaskbarAcknowledgement(missing,NULL,0,missing);
	if (!valid) return false;

	HWND first=CreateWindowEx(0,L"STATIC",L"",0,0,0,0,0,HWND_MESSAGE,NULL,NULL,NULL);
	HWND second=CreateWindowEx(0,L"STATIC",L"",0,0,0,0,0,HWND_MESSAGE,NULL,NULL,NULL);
	const ExplorerTaskbarIdentity live=ReadTaskbarIdentity(first);
	valid=first && second && live.pid==GetCurrentProcessId() &&
		live.thread==GetCurrentThreadId() && live.Matches(ReadTaskbarIdentity(first)) &&
		!live.Matches(ReadTaskbarIdentity(second));
	if (first) DestroyWindow(first);
	valid=valid && !live.Matches(ReadTaskbarIdentity(first));
	if (second) DestroyWindow(second);
	return valid;
}

class CStartHookWindow: public CWindowImpl<CStartHookWindow>
{
public:

	DECLARE_WND_CLASS(L"OpenShellMenu.CStartHookWindow")

	// WM_CLEAR confirms that StartMenuDLL initialised inside Explorer.
	// A successful injection clears the temporary HHOOK, but must not
	// trigger repeated injections every time the watchdog runs.
	bool m_DllInitialized=false;
	bool m_Exiting=false;
	bool m_RecoveryEnabled=false;
	bool m_RetryScheduled=false;
	bool m_HasPendingOpen=false;
	ULONGLONG m_ExitDeadline=0;
	void RequestExit( void )
	{
		if (m_Exiting) return;
		m_HasPendingOpen=false;
		if (!m_DllInitialized || !IsIntegratedTaskbarAlive(m_Integrated))
		{
			PostMessage(WM_CLOSE);
			return;
		}
		// The Explorer hook may ignore MSG_EXIT while a drag or modal menu
		// interaction prevents closing. Retry only while an exit is pending.
		if (!m_ExitDeadline)
		{
			m_ExitDeadline=GetTickCount64()+EXIT_RETRY_LIMIT_MS;
			if (!SetTimer(TIMER_EXIT_RETRY,EXIT_RETRY_MS)) m_ExitDeadline=0;
		}
		::PostMessage(m_Integrated.window,RegisterWindowMessage(L"OpenShellMenu.StartMenuMsg"),MSG_EXIT,0);
	}
	WPARAM m_PendingCommand=0;
	LPARAM m_PendingParam=0;
	void ScheduleRecovery( UINT delay )
	{
		if (!m_RecoveryEnabled || m_Exiting || m_RetryScheduled) return;
		m_DllInitialized=false;
		::RemoveProp(m_hWnd,L"LegionShell.ExplorerAttached");
		m_Integrated={};
		m_Attempt={};
		m_LastHookAttemptTick=0;
		UnhookStartMenu();
		m_RetryScheduled=SetTimer(TIMER_HOOK,delay)!=0;
	}
	ExplorerTaskbarIdentity m_Integrated, m_Attempt;
	ULONGLONG m_LastHookAttemptTick=0;
	void MarkHookAttempt( void )
	{
		if (g_StartHook)
		{
			m_Attempt=ReadTaskbarIdentity(g_TaskBar);
			m_LastHookAttemptTick=GetTickCount64();
		}
	}

	BEGIN_MSG_MAP( CStartHookWindow )
		MESSAGE_HANDLER( WM_OPEN, OnOpen )
		MESSAGE_HANDLER( WM_SHORTCUT_DOCK, OnDock )
		MESSAGE_HANDLER( WM_CLOSE, OnClose )
		MESSAGE_HANDLER( WM_CLEAR, OnClear )
		MESSAGE_HANDLER( WM_TIMER, OnTimer )
		MESSAGE_HANDLER( g_TaskbarCreatedMsg, OnTaskbarCreated )
	END_MSG_MAP()

protected:
	// Handler prototypes:
	//  LRESULT MessageHandler(UINT uMsg, WPARAM wParam, LPARAM lParam, BOOL& bHandled);
	//  LRESULT CommandHandler(WORD wNotifyCode, WORD wID, HWND hWndCtl, BOOL& bHandled);
	//  LRESULT NotifyHandler(int idCtrl, LPNMHDR pnmh, BOOL& bHandled);
	LRESULT OnDock(UINT, WPARAM flags, LPARAM appearance, BOOL&)
	{
		if (!m_Exiting && m_RecoveryEnabled && m_DllInitialized)
			ShortcutDock::Configure((UINT)flags,(UINT)appearance);
		return 0;
	}
	LRESULT OnOpen( UINT uMsg, WPARAM wParam, LPARAM lParam, BOOL& bHandled );
	LRESULT OnClose( UINT uMsg, WPARAM wParam, LPARAM lParam, BOOL& bHandled );
	LRESULT OnClear( UINT uMsg, WPARAM wParam, LPARAM lParam, BOOL& bHandled );
	LRESULT OnTimer( UINT uMsg, WPARAM wParam, LPARAM lParam, BOOL& bHandled );
	LRESULT OnTaskbarCreated( UINT uMsg, WPARAM wParam, LPARAM lParam, BOOL& bHandled );
};

LRESULT CStartHookWindow::OnOpen( UINT uMsg, WPARAM wParam, LPARAM lParam, BOOL& bHandled )
{
	if (m_Exiting || !m_RecoveryEnabled) return 0;
	if (wParam==MSG_EXIT)
	{
		RequestExit();
		return 0;
	}
	if (m_ExitDeadline) return 0;
	if (m_DllInitialized && IsIntegratedTaskbarAlive(m_Integrated))
	{
		if (::PostMessage(m_Integrated.window,RegisterWindowMessage(L"OpenShellMenu.StartMenuMsg"),wParam,lParam))
			return 0;
		// A full message queue does not imply Explorer has crashed.
		if (IsIntegratedTaskbarAlive(m_Integrated)) return 0;
	}
	// Keep only the latest explicit open request while the shell is absent.
	if (wParam==MSG_OPEN || wParam==MSG_SETTINGS || wParam==MSG_TOGGLE || wParam==MSG_TOGGLENEW)
	{
		m_HasPendingOpen=true;
		// Repeated toggles during an outage coalesce to an explicit open.
		m_PendingCommand=wParam==MSG_TOGGLE?MSG_OPEN:wParam;
		m_PendingParam=lParam;
	}
	if (!g_StartHook || !IsIntegratedTaskbarAlive(m_Attempt)) ScheduleRecovery(USER_TIMER_MINIMUM);
	return 0;
}

LRESULT CStartHookWindow::OnClose( UINT uMsg, WPARAM wParam, LPARAM lParam, BOOL& bHandled )
{
	m_Exiting=true;
	KillTimer(TIMER_HOOK);
	KillTimer(TIMER_EXPLORER_WATCHDOG);
	KillTimer(TIMER_EXIT_RETRY);
	::RemoveProp(m_hWnd,L"LegionShell.ControllerReady");
	::RemoveProp(m_hWnd,L"LegionShell.ExplorerAttached");
	UnhookStartMenu();
	Sleep(100);
	PostQuitMessage(0);
	return 0;
}

LRESULT CStartHookWindow::OnClear( UINT uMsg, WPARAM wParam, LPARAM lParam, BOOL& bHandled )
{
	if (m_Exiting || !m_RecoveryEnabled || !g_StartHook) return 0;
	// Only acknowledge the taskbar we actually requested. Late messages
	// from a destroyed taskbar are ignored while recovery remains pending.
	ExplorerTaskbarIdentity current=ReadTaskbarIdentity(::FindWindow(L"Shell_TrayWnd",NULL));
	if (!AcceptTaskbarAcknowledgement(m_Attempt,(HWND)wParam,(DWORD)lParam,current) ||
		!IsIntegratedTaskbarAlive(current))
		return 0;
	UnhookStartMenu();
	KillTimer(TIMER_HOOK);
	m_RetryScheduled=false;
	m_Integrated=current;
	m_Attempt={};
	m_DllInitialized=true;
	::SetProp(m_hWnd,L"LegionShell.ExplorerAttached",current.window);
	if (m_HasPendingOpen)
	{
		m_HasPendingOpen=false;
		PostMessage(WM_OPEN,m_PendingCommand,m_PendingParam);
	}
	m_LastHookAttemptTick=0;
	DllLogToFile(STARTUP_LOG,L"StartMenu: Explorer DLL initialised; taskbar process=%u",m_Integrated.pid);
	return 0;
}

LRESULT CStartHookWindow::OnTaskbarCreated( UINT uMsg, WPARAM wParam, LPARAM lParam, BOOL& bHandled )
{
	if (m_Exiting || !m_RecoveryEnabled || m_ExitDeadline) return 0;
	// Explorer also broadcasts TaskbarCreated for some display changes.
	if (m_DllInitialized && IsIntegratedTaskbarAlive(m_Integrated))
		return 0;
	// Explorer can become ready while a slower fallback retry is pending.
	if (m_RetryScheduled)
		SetTimer(TIMER_HOOK,USER_TIMER_MINIMUM);
	else if (!g_StartHook || !IsIntegratedTaskbarAlive(m_Attempt))
		ScheduleRecovery(USER_TIMER_MINIMUM);
	return 0;
}

LRESULT CStartHookWindow::OnTimer( UINT uMsg, WPARAM wParam, LPARAM lParam, BOOL& bHandled )
{
	if (m_Exiting || !m_RecoveryEnabled) return 0;
	if (wParam==TIMER_EXIT_RETRY)
	{
		if (!m_ExitDeadline) { KillTimer(TIMER_EXIT_RETRY); return 0; }
		if (GetTickCount64()>=m_ExitDeadline)
		{
			m_ExitDeadline=0;
			KillTimer(TIMER_EXIT_RETRY);
			DllLogToFile(STARTUP_LOG,L"StartMenu: graceful exit timed out; leaving Explorer intact");
			return 0;
		}
		RequestExit();
		return 0;
	}
	if (m_ExitDeadline) return 0;
	if (wParam==TIMER_EXPLORER_WATCHDOG)
	{
		CheckTemperatureMonitor();
		CheckLegionShellUpdateSchedule();
		if (m_DllInitialized)
		{
			if (!IsIntegratedTaskbarAlive(m_Integrated))
				ScheduleRecovery(USER_TIMER_MINIMUM);
		}
		else if (!g_StartHook || !IsIntegratedTaskbarAlive(m_Attempt) ||
			GetTickCount64()-m_LastHookAttemptTick>=6000)
			ScheduleRecovery(1000);
	}
	else if (wParam==TIMER_HOOK)
	{
		if (!m_RetryScheduled) return 0;
		if (m_DllInitialized)
		{
			m_RetryScheduled=false;
			KillTimer(TIMER_HOOK);
			return 0;
		}
		if (!g_StartHook)
		{
			HWND menu=NULL;
			HookStartMenu(HOOK_NORMAL,menu);
		}
		if (g_StartHook)
		{
			m_RetryScheduled=false;
			MarkHookAttempt();
			KillTimer(TIMER_HOOK);
			DllLogToFile(STARTUP_LOG,L"StartMenu: Explorer injection requested");
		}
		else
		{
			// Keep the short sign-in and TaskbarCreated retries one-shot.
			KillTimer(TIMER_HOOK);
			m_RetryScheduled=SetTimer(TIMER_HOOK,1000)!=0;
		}
	}
	return 0;
}

enum
{
	CMD_NONE=-1,
	CMD_TOGGLE_NEW=-2,
};

static const GUID IID_IWpnTileSink={0xe716b283,0x6be7,0x4e6f,{0xa8,0x8f,0x1c,0xde,0x47,0xd5,0xe3,0x55}};
interface IWpnTileSink : public IUnknown
{
public:
	virtual HRESULT STDMETHODCALLTYPE TileSessionUpdated(unsigned long,void const *,unsigned long) = 0;
	virtual HRESULT STDMETHODCALLTYPE TileSessionNotificationCleared(unsigned long,void const *,unsigned long) = 0;
	virtual HRESULT STDMETHODCALLTYPE TileSessionImageDownloadUpdated(unsigned long,int) = 0;
	virtual HRESULT STDMETHODCALLTYPE TileRequestNotificationCompleted(void const * ptr64,unsigned long) = 0;
	virtual HRESULT STDMETHODCALLTYPE TileSessionImageDownloadUpdated2(unsigned long,int) = 0;
};

class CWpnTileSink : public IWpnTileSink
{
	// from IUnknown
	virtual HRESULT STDMETHODCALLTYPE QueryInterface( REFIID riid, void **ppvObject );
	virtual ULONG STDMETHODCALLTYPE AddRef( void ) { return 1; }
	virtual ULONG STDMETHODCALLTYPE Release( void ) { return 1; }

	virtual HRESULT STDMETHODCALLTYPE TileSessionUpdated(unsigned long a,void const *b,unsigned long c)
	{
		return S_OK;
	}

	virtual HRESULT STDMETHODCALLTYPE TileSessionNotificationCleared(unsigned long a,void const *b,unsigned long c)
	{
		return S_OK;
	}

	virtual HRESULT STDMETHODCALLTYPE TileSessionImageDownloadUpdated(unsigned long a,int b)
	{
		return S_OK;
	}

	virtual HRESULT STDMETHODCALLTYPE TileRequestNotificationCompleted(void const * a,unsigned long b)
	{
		return S_OK;
	}

	virtual HRESULT STDMETHODCALLTYPE TileSessionImageDownloadUpdated2(unsigned long a,int b)
	{
		return S_OK;
	}
};

HRESULT STDMETHODCALLTYPE CWpnTileSink::QueryInterface( REFIID riid, void **ppvObject )
{
	*ppvObject=NULL;
	if (riid==IID_IUnknown || riid==IID_IWpnTileSink)
	{
		*ppvObject=this;
		return S_OK;
	}
	return E_NOINTERFACE;
}

MIDL_INTERFACE("0e467ac1-65f2-48d6-8bf2-375430548a87")
IWpnPresentationEndpoint : public IUnknown
{
public:
	virtual HRESULT STDMETHODCALLTYPE TileCreateSession( unsigned long * ) = 0;
	virtual HRESULT STDMETHODCALLTYPE TileCloseSession( unsigned long ) = 0;
	virtual HRESULT STDMETHODCALLTYPE TileUpdateSession( unsigned long,const void *,unsigned long ) = 0; // (1, str, 1)
	virtual HRESULT STDMETHODCALLTYPE TileRequestNotification( const void *, unsigned long ) = 0; // (str, 1)*/
};

const CLSID CLSID_WpnPlatform={0x0c9281f9, 0x6da1, 0x4006, {0x87, 0x29, 0xde, 0x6e, 0x6b, 0x61, 0x58, 0x1c}};
MIDL_INTERFACE("9fa045cb-b9b3-47ba-842f-e2ab458f2b0c")
IWpnPlatform : public IUnknown
{
public:
	virtual HRESULT STDMETHODCALLTYPE CreateAppEndpoint( struct IWpnAppEndpoint **ppEndpoint )	= 0;
	virtual HRESULT STDMETHODCALLTYPE CreatePresentationEndpoint(struct IWpnPresentationEndpoint ** ppEndpoint )	= 0;
/*	virtual HRESULT STDMETHODCALLTYPE CreateRegistrationEndpoint(struct IWpnRegistrationEndpoint * ptr64 * ptr64)	= 0;
	virtual HRESULT STDMETHODCALLTYPE CreateSettingsEndpoint(struct IWpnSettingsEndpoint * ptr64 * ptr64)	= 0;
	virtual HRESULT STDMETHODCALLTYPE CreateIdleTaskEndpoint(struct IWpnIdleTaskEndpoint * ptr64 * ptr64)	= 0;
	virtual HRESULT STDMETHODCALLTYPE CreateTestEndpoint(struct IWpnTestEndpoint * ptr64 * ptr64)	= 0;*/
};

//const wchar_t *g_AppId=L"microsoft.windowscommunicationsapps_8wekyb3d8bbwe!microsoft.windowslive.mail";
//const wchar_t *g_AppId=L"Microsoft.BingNews_8wekyb3d8bbwe!AppexNews";
//const wchar_t *g_AppId=L"Microsoft.WindowsStore_8wekyb3d8bbwe!App";
//const wchar_t *g_AppId=L"Microsoft.BingWeather_8wekyb3d8bbwe!App";
const wchar_t *g_AppId=L"microsoft.windowscommunicationsapps_8wekyb3d8bbwe!microsoft.windowslive.calendar";

static DWORD g_winVer = GetVersionEx(GetModuleHandle(L"user32.dll"));

bool WasOsUpgrade()
{
	CRegKey regKey;
	if (regKey.Open(HKEY_LOCAL_MACHINE, L"Software\\OpenShell\\OpenShell", KEY_READ | KEY_WOW64_64KEY) == ERROR_SUCCESS)
	{
		DWORD ver;
		if (regKey.QueryDWORDValue(L"WinVersion", ver) == ERROR_SUCCESS)
		{
			if (ver < g_winVer)
				return true;
		}
	}

	return false;
}

// starts new instance of StartMenu.exe with "-upgrade" command line parameter
// UAC dialog is shown to ensure it will run with administrator privileges
void RunOsUpgradeTaskAsAdmin()
{
#ifdef _WIN64
	wchar_t path[_MAX_PATH] = L"%windir%\\System32\\StartMenuHelper64.dll";
#else
	wchar_t path[_MAX_PATH] = L"%windir%\\System32\\StartMenuHelper32.dll";
#endif
	DoEnvironmentSubst(path, _countof(path));
	if (GetFileAttributes(path) != INVALID_FILE_ATTRIBUTES)
	{
		GetModuleFileName(NULL, path, _countof(path));
		CoInitialize(NULL);
		ShellExecute(NULL, L"runas", path, L"-upgrade", NULL, SW_SHOWNORMAL);
		CoUninitialize();
	}
}

DWORD PerformOsUpgradeTask(bool silent)
{
	CRegKey regKey;
	DWORD error = regKey.Open(HKEY_LOCAL_MACHINE, L"Software\\OpenShell\\OpenShell", KEY_WRITE | KEY_WOW64_64KEY);
	const wchar_t *nl = error == ERROR_SUCCESS ? L"\r\n\r\n" : L"\r\n";
	if (error == ERROR_SUCCESS)
	{
		regKey.SetDWORDValue(L"WinVersion", g_winVer);

		// run regsvr32 StartMenuHelper
#ifdef _WIN64
		wchar_t cmdLine[_MAX_PATH] = L"regsvr32 /s \"%windir%\\System32\\StartMenuHelper64.dll\"";
#else
		wchar_t cmdLine[_MAX_PATH] = L"regsvr32 /s \"%windir%\\System32\\StartMenuHelper32.dll\"";
#endif
		DoEnvironmentSubst(cmdLine, _countof(cmdLine));

		wchar_t exe[_MAX_PATH] = L"%windir%\\System32\\regsvr32.exe";
		DoEnvironmentSubst(exe, _countof(exe));

		STARTUPINFO startupInfo = { sizeof(startupInfo) };
		PROCESS_INFORMATION processInfo;
		memset(&processInfo, 0, sizeof(processInfo));
		if (CreateProcess(exe, cmdLine, NULL, NULL, FALSE, 0, NULL, NULL, &startupInfo, &processInfo))
		{
			CloseHandle(processInfo.hThread);
			WaitForSingleObject(processInfo.hProcess, INFINITE);
			GetExitCodeProcess(processInfo.hProcess, &error);
			CloseHandle(processInfo.hProcess);
		}
		else
		{
			error = GetLastError();
		}
	}

	if (!silent)
	{
		if (error)
		{
			wchar_t msg[1024];
			int len = Sprintf(msg, _countof(msg), L"%s%s", DllLoadStringEx(IDS_UPGRADE_ERROR), nl);
			FormatMessage(FORMAT_MESSAGE_FROM_SYSTEM | FORMAT_MESSAGE_IGNORE_INSERTS, NULL, error, 0, msg + len, _countof(msg) - len, NULL);
			MessageBox(NULL, msg, DllLoadStringEx(IDS_APP_TITLE), MB_OK | MB_ICONERROR);
		}
		else
		{
			MessageBox(NULL, DllLoadStringEx(IDS_UPGRADE_SUCCESS), DllLoadStringEx(IDS_APP_TITLE), MB_OK | MB_ICONINFORMATION);
		}
	}

	return error;
}

// For -reload: asks the running menu to exit and waits until its process has ended, not just released the mutex, so
// that it is out of Explorer before this process hooks it. Then this process owns the mutex and carries on as the menu.
// Returns false if the running menu wasn't found or didn't exit in time; it is left running then
static bool TakeOverFromRunningMenu( HANDLE hMutex )
{
	const DWORD EXIT_TIMEOUT=20000; // includes the controller's bounded graceful exit retries
	const DWORD MUTEX_TIMEOUT=2000; // ms; the mutex is released just before the process ends

	HWND hwnd=FindWindow(L"OpenShellMenu.CStartHookWindow",L"StartHookWindow");
	DWORD pid=0;
	HANDLE hProcess=(hwnd && GetWindowThreadProcessId(hwnd,&pid))?OpenProcess(SYNCHRONIZE,FALSE,pid):NULL;
	if (!hProcess)
	{
		// A controller may already be exiting or still creating its window.
		// If the mutex becomes available, continue without a second instance.
		DWORD wait=WaitForSingleObject(hMutex,2000);
		if (wait==WAIT_OBJECT_0 || wait==WAIT_ABANDONED) return true;
		DllLogToFile(STARTUP_LOG,L"StartMenu: reload - the running menu was not found");
		return false;
	}

	DllLogToFile(STARTUP_LOG,L"StartMenu: reload - asking the running menu to exit");
	PostMessage(hwnd,WM_OPEN,MSG_EXIT,0);
	DWORD wait=WaitForSingleObject(hProcess,EXIT_TIMEOUT);
	CloseHandle(hProcess);
	if (wait==WAIT_OBJECT_0)
		wait=WaitForSingleObject(hMutex,MUTEX_TIMEOUT);
	if (wait==WAIT_OBJECT_0 || wait==WAIT_ABANDONED)
		return true;
	DllLogToFile(STARTUP_LOG,L"StartMenu: reload - the running menu did not exit");
	return false;
}

int WINAPI wWinMain( HINSTANCE hInstance, HINSTANCE hPrevInstance, LPTSTR lpstrCmdLine, int nCmdShow )
{
	if (wcscmp(lpstrCmdLine,L"--verify-startup-options")==0)
	{
		int delay=0;
		bool enabled=DllReadStartupOptions(delay);
		WaitDllInitThread();
		return enabled==DllGetSettingBool(L"AutoStart") && delay==DllGetSettingInt(L"AutoStartDelay")?0:1;
	}
	// Read the committed settings through the real DLL loader in a fresh process.
	constexpr wchar_t dockCheckPrefix[]=L"--verify-dock-settings ";
	if (wcsncmp(lpstrCmdLine,dockCheckPrefix,_countof(dockCheckPrefix)-1)==0)
	{
		int expectedOpacity=0,expectedCorners=0,expectedLocked=0;
		if (swscanf_s(lpstrCmdLine+_countof(dockCheckPrefix)-1,L"%d %d %d",&expectedOpacity,&expectedCorners,&expectedLocked)!=3) return 1;
		WaitDllInitThread();
		return DllGetSettingInt(L"ShortcutDockOpacity")==expectedOpacity &&
			DllGetSettingInt(L"ShortcutDockCorners")==expectedCorners &&
			DllGetSettingBool(L"ShortcutDockLocked")==!!expectedLocked?0:1;
	}
	if (wcscmp(lpstrCmdLine,L"--verify-shortcut-dock")==0)
	{
		if (FAILED(OleInitialize(NULL))) return 1;
		int result=ShortcutDock::Verify();
		OleUninitialize();
		return result;
	}
	if (wcscmp(lpstrCmdLine,L"--verify-explorer-recovery")==0)
		return VerifyExplorerRecoveryIdentity()?0:1;
	if (wcscmp(lpstrCmdLine,L"--verify-search-optimisation")==0)
		return DllVerifySearchMatching()?0:1;
	if (wcscmp(lpstrCmdLine,L"--verify-icon-optimisation")==0)
		return DllVerifyIconOptimisation()?0:1;
	if (wcscmp(lpstrCmdLine,L"--verify-optional-dependencies")==0)
		return DllVerifyOptionalDependencies()?0:1;
	if (wcscmp(lpstrCmdLine,L"--verify-menu-rendering")==0)
		return DllVerifyMenuRendering()?0:1;
	if (wcscmp(lpstrCmdLine,L"--verify-adaptive-taskbar")==0)
		return DllVerifyAdaptiveTaskbar()?0:1;
/*	CoInitialize(NULL);
	{
		CComPtr<IWpnPlatform> pWpnPlatform;
		HRESULT hr=pWpnPlatform.CoCreateInstance(CLSID_WpnPlatform);
		CComPtr<IWpnPresentationEndpoint> pUnknown;
		hr=pWpnPlatform->CreatePresentationEndpoint(&pUnknown);
		CWpnTileSink sink;
		DWORD cookie;
		CComQIPtr<IConnectionPoint> pConnectionPoint=pUnknown;
		hr=pConnectionPoint->Advise(&sink,&cookie);
		CComPtr<IWpnPresentationEndpoint> pWpnPresentationEndpoint=pUnknown;
		DWORD session;
		hr=pWpnPresentationEndpoint->TileCreateSession(&session);
		struct
		{
			const wchar_t *appid;
			void *ptr1;
			void *ptr2;
			__int64 idx;
		} request={g_AppId,0,0,1};
		hr=pWpnPresentationEndpoint->TileRequestNotification(&request,1);

		MSG msg;
	while(true)
	{
		struct
		{
			const wchar_t *appid;
			__int64 idx;
		} updateData={g_AppId,1};
		hr=pWpnPresentationEndpoint->TileUpdateSession(session,&updateData,1);

		while (PeekMessage(&msg,0,0,0,PM_REMOVE))
//		while (GetMessage(&msg,0,0,0))
		{
			TranslateMessage(&msg);
			DispatchMessage(&msg);
		}
		Sleep(100);
	}
		int q=0;
	}
	CoUninitialize();
	return 0;*/
/*	DWORD count;
	pStore->GetCount(&count);
	for (DWORD i=0;i<count;i++)
	{
		PROPERTYKEY key;
		if (SUCCEEDED(pStore->GetAt(i,&key)))
		{
			CComString pPropName;
			PSGetNameFromPropertyKey(key,&pPropName);
			PROPVARIANT val;
			PropVariantInit(&val);
			pStore->GetValue(key,&val);
			PropVariantClear(&val);
		}
	}*/

	// one-time import from Classic Shell
	ImportLegacyData();

	DllLogToFile(STARTUP_LOG,L"StartMenu: start '%s'",lpstrCmdLine);

	// Profiling is opt-in. The launcher supplies its Stopwatch/QPC start
	// value so the tray and controller can use the same elapsed timeline.
	wchar_t profileTicks[32]={};
	DWORD profileLen=GetEnvironmentVariable(L"LEGIONSHELL_STARTUP_TICKS",profileTicks,_countof(profileTicks));
	LONGLONG origin=(profileLen && profileLen<_countof(profileTicks))?_wtoi64(profileTicks):0;
	LARGE_INTEGER frequency={};
	if (origin>0) QueryPerformanceFrequency(&frequency);
	auto elapsedUs=[&]() -> ULONG_PTR
	{
		LARGE_INTEGER now;
		if (!frequency.QuadPart || !QueryPerformanceCounter(&now) || now.QuadPart<=origin) return 0;
		double us=double(now.QuadPart-origin)*1000000.0/frequency.QuadPart;
		return us<3600000000.0?(ULONG_PTR)us:0;
	};
	ULONG_PTR initStart=elapsedUs();
	const bool startup=wcsstr(lpstrCmdLine,L"-startup")!=NULL;
	const bool autorun=wcsstr(lpstrCmdLine,L"-autorun")!=NULL;
	const bool postInstall=wcscmp(lpstrCmdLine,L"-postinstall")==0;
	const bool controllerOnly=(postInstall || !*lpstrCmdLine || !wcscmp(lpstrCmdLine,L"-startup") ||
		!wcscmp(lpstrCmdLine,L"-autorun") || !wcscmp(lpstrCmdLine,L"-exit") || !wcscmp(lpstrCmdLine,L"-reload"));
	const bool compareFull=initStart && GetEnvironmentVariable(L"LEGIONSHELL_PROFILE_FULL",NULL,0)>0;
	if (compareFull) WaitDllInitThread();
	int delay=0;
	if (startup || autorun)
	{
		if (!startup && WasOsUpgrade())
		{
			WaitDllInitThread();
			MessageBox(NULL, DllLoadStringEx(IDS_UPGRADE_WIN), DllLoadStringEx(IDS_APP_TITLE), MB_OK);
			RunOsUpgradeTaskAsAdmin();
		}
		bool enabled;
		if (compareFull)
		{
			enabled=DllGetSettingBool(L"AutoStart");
			delay=DllGetSettingInt(L"AutoStartDelay");
		}
		else enabled=DllReadStartupOptions(delay);
		if (!enabled)
		{
			DllLogToFile(STARTUP_LOG,L"StartMenu: quit - no AutoStart");
			return 0;
		}
#ifdef BUILD_BETA
		if (startup && GetKeyState(VK_SHIFT)<0) return 0;
#endif
	}
	ULONG_PTR initEnd=elapsedUs();
	if (delay>0) Sleep(delay);

	if (wcsstr(lpstrCmdLine,L"-upgrade"))
	{
		WaitDllInitThread();

		if (WasOsUpgrade())
		{
			const bool silent = wcsstr(lpstrCmdLine, L"-silent") != nullptr;
			return PerformOsUpgradeTask(silent);
		}

		return 0;
	}

	const wchar_t *pCmd=wcsstr(lpstrCmdLine,L"-cmd ");
	if (pCmd)
	{
		WaitDllInitThread();
		CoInitialize(NULL);
		wchar_t command[100];
		GetToken(pCmd+5,command,_countof(command),L" ");
		if (DllExecuteNamedCommand(command))
		{
			MSG msg;
			while (PeekMessage(&msg,0,0,0,PM_REMOVE))
			{
				TranslateMessage(&msg);
				DispatchMessage(&msg);
			}
		}
		CoUninitialize();
		return 0;
	}

#ifndef _WIN64
	const wchar_t *pSaveAdmx=wcsstr(lpstrCmdLine,L"-saveadmx ");
	if (pSaveAdmx)
	{
		WaitDllInitThread();
		wchar_t language[100];
		GetToken(pSaveAdmx+10,language,_countof(language),L" ");
		HMODULE dll=NULL;
		if (language[0])
		{
			wchar_t path[_MAX_PATH];
			GetCurrentDirectory(_countof(path),path);
			PathAppend(path,language);
			PathAddExtension(path,L".dll");
			dll=LoadLibraryEx(path,NULL,LOAD_LIBRARY_AS_DATAFILE|LOAD_LIBRARY_AS_IMAGE_RESOURCE);
		}
		DllLoadTranslationResources(dll,NULL);
		if (!DllSaveAdmx(COMPONENT_MENU,"OpenShellStartMenu.admx","OpenShellStartMenu.adml","MenuADMX.txt"))
			return 1;
		if (!DllSaveAdmx(COMPONENT_SHARED,"OpenShell.admx","OpenShell.adml","OpenShellADMX.txt"))
			return 1;
		return 0;
	}
#endif

	wchar_t path[_MAX_PATH];
	GetModuleFileName(NULL,path,_countof(path));
	*PathFindFileName(path)=0;
	SetCurrentDirectory(path);
	const wchar_t *pRunAs=wcsstr(lpstrCmdLine,L"-runas");
	if (pRunAs)
	{
		pRunAs+=7;
		CoInitialize(NULL);
		wchar_t exe[_MAX_PATH];
		const wchar_t *args=NULL;
		CComString strExe, strArgs;
		if (SUCCEEDED(SHEvaluateSystemCommandTemplate(pRunAs,&strExe,NULL,&strArgs)))
		{
			args=strArgs;
			Strcpy(exe,_countof(exe),strExe);
		}
		else
		{
			args=SeparateArguments(pRunAs,exe);
		}
		SHELLEXECUTEINFO execute={sizeof(execute),SEE_MASK_DOENVSUBST|SEE_MASK_FLAG_LOG_USAGE};
		execute.lpFile=exe;
		execute.lpParameters=args;
		execute.nShow=SW_SHOWNORMAL;
		ShellExecuteEx(&execute);
		CoUninitialize();
		return 0;
	}

	// Explorer initializes its own settings before attaching the taskbar.
	// Keep full initialization for command modes and the standalone editor.
	if (!controllerOnly)
		WaitDllInitThread();
	int open=CMD_NONE;
	if (wcsstr(lpstrCmdLine,L"-togglenew")!=NULL) open=CMD_TOGGLE_NEW;
	else if (wcsstr(lpstrCmdLine,L"-toggle")!=NULL) open=MSG_TOGGLE;
	else if (wcsstr(lpstrCmdLine,L"-open")!=NULL) open=MSG_OPEN;
	else if (wcsstr(lpstrCmdLine,L"-settings")!=NULL) open=MSG_SETTINGS;
	else if (wcsstr(lpstrCmdLine,L"-reloadsettings")!=NULL) open=MSG_RELOADSETTINGS;
	else if (wcsstr(lpstrCmdLine,L"-exit")!=NULL) open=MSG_EXIT;
	// -reload: make the running menu exit, then start as usual (the Reload command on the start button's context menu)
	bool bReload=(open==CMD_NONE && wcsstr(lpstrCmdLine,L"-reload")!=NULL);

	{
		const wchar_t *pXml=wcsstr(lpstrCmdLine,L"-xml ");
		if (pXml)
		{
			wchar_t xml[_MAX_PATH];
			GetToken(pXml+5,xml,_countof(xml),L" ");
			CoInitialize(NULL);
			bool res=DllImportSettingsXml(xml);
			CoUninitialize();
			if (res)
				open=MSG_RELOADSETTINGS;
			else
				return 1;
		}
	}

	{
		const wchar_t *pBackup=wcsstr(lpstrCmdLine,L"-backup ");
		if (pBackup)
		{
			wchar_t xml[_MAX_PATH];
			GetToken(pBackup+8,xml,_countof(xml),L" ");
			CoInitialize(NULL);
			bool res=DllExportSettingsXml(xml);
			CoUninitialize();
			return res?0:1;
		}
	}

	const wchar_t *pNoHook=wcsstr(lpstrCmdLine,L"-nohook");
	bool bHookExplorer=!pNoHook;
	if (pNoHook)
	{
		pNoHook+=7;
		if (*pNoHook=='1') MiniDumpType=MiniDumpNormal;
		if (*pNoHook=='2') MiniDumpType=MiniDumpWithDataSegs;
		if (*pNoHook=='3') MiniDumpType=MiniDumpWithFullMemory;
	}

	if (!bHookExplorer)
		SetUnhandledExceptionFilter(TopLevelFilter);

	// Allow the installed editor to be exercised without attaching to Explorer.
	const bool testDockSettings=wcscmp(lpstrCmdLine,L"-testsettings dock")==0;
#ifdef BUILD_SETUP
	if (testDockSettings || wcscmp(lpstrCmdLine,L"-testsettings")==0)
#else
	if (wcsstr(lpstrCmdLine,L"-testsettings")!=NULL || GetKeyState(VK_SHIFT)<0)
#endif
	{
		WaitDllInitThread();
		CoInitialize(NULL);
		InitManagers(true);
		EditSettings(true,testDockSettings?IDS_DOCK_SETTINGS:0);
		CloseManagers(true);
		CoUninitialize();
#ifdef TRACK_GDI_RESOURCES
		DllDumpResourceLeaks();
#endif
		return 0;
	}

	// prevent multiple instances from running on the same desktop
	// the assumption is that multiple desktops for the same user will have different name (but may repeat across users)
	wchar_t userName[256];
	DWORD len=_countof(userName);
	if (!GetUserName(userName,&len))
	{
		DllLogToFile(STARTUP_LOG,L"StartMenu: failed to query user name");
		return 1;
	}
	len=0;
	HANDLE desktop=GetThreadDesktop(GetCurrentThreadId());
	if (!desktop || (GetUserObjectInformation(desktop,UOI_NAME,NULL,0,&len) || GetLastError()!=ERROR_INSUFFICIENT_BUFFER) || len<sizeof(wchar_t))
	{
		DllLogToFile(STARTUP_LOG,L"StartMenu: failed to query desktop name size");
		return 1;
	}
	wchar_t *deskName=(wchar_t*)malloc(len);
	if (!deskName)
	{
		DllLogToFile(STARTUP_LOG,L"StartMenu: out of memory querying desktop name");
		return 1;
	}
	if (!GetUserObjectInformation(desktop,UOI_NAME,deskName,len,&len))
	{
		DllLogToFile(STARTUP_LOG,L"StartMenu: failed to query desktop name");
		free(deskName);
		return 1;
	}
	bool bDefaultDesktop=(_wcsicmp(deskName,L"Default")==0);

	wchar_t mutexName[1024];
	Sprintf(mutexName,_countof(mutexName),L"OpenShellMenu.Mutex.%s.%s",userName,deskName);
	free(deskName);

	if (open==CMD_NONE)
		DllLogToFile(STARTUP_LOG,L"StartMenu: mutex %s",mutexName);
	HWND progWin=FindWindowEx(NULL,NULL,L"Progman",NULL);
	DWORD process=0;
	if (progWin)
		GetWindowThreadProcessId(progWin,&process);

	HANDLE hMutex=NULL;
	if (bHookExplorer)
	{
		SetLastError(ERROR_SUCCESS);
		hMutex=CreateMutex(NULL,TRUE,mutexName);
		DWORD mutexError=GetLastError();
		if (!hMutex && mutexError!=ERROR_ACCESS_DENIED) return 1;
		// An outgoing controller may still own the desktop mutex when MSI
		// launches its replacement. Never terminate a running instance.
		if (postInstall && hMutex && mutexError==ERROR_ALREADY_EXISTS)
		{
			DWORD wait=WaitForSingleObject(hMutex,18000);
			if (wait!=WAIT_OBJECT_0 && wait!=WAIT_ABANDONED)
			{
				DllLogToFile(STARTUP_LOG,L"StartMenu: postinstall mutex handover timed out");
				CloseHandle(hMutex);
				return 2;
			}
			mutexError=ERROR_SUCCESS;
		}
		if ((mutexError==ERROR_ALREADY_EXISTS || mutexError==ERROR_ACCESS_DENIED) && bReload && hMutex)
		{
			if (!TakeOverFromRunningMenu(hMutex))
			{
				CloseHandle(hMutex);
				return 2;
			}
			mutexError=ERROR_SUCCESS;
		}
		if (mutexError==ERROR_ALREADY_EXISTS || mutexError==ERROR_ACCESS_DENIED)
		{
			if (open!=CMD_NONE)
			{
				if (process) AllowSetForegroundWindow(process);
				HWND hwnd=FindWindow(L"OpenShellMenu.CStartHookWindow",L"StartHookWindow");
				WPARAM command=open==CMD_TOGGLE_NEW?MSG_TOGGLENEW:open;
				// Route through the controller, which knows whether the current
				// Explorer is attached. Direct posts during recovery were lost.
				if (hwnd)
					PostMessage(hwnd,WM_OPEN,command,0);
				else if (progWin && (open==MSG_TOGGLE || open==CMD_TOGGLE_NEW))
				{
					// The controller may still be creating its window at sign-in.
					HWND taskBar=FindTaskBar(process);
					if (taskBar)
						PostMessage(taskBar,RegisterWindowMessage(L"OpenShellMenu.StartMenuMsg"),command,0);
					else
						PostMessage(progWin,WM_SYSCOMMAND,SC_TASKLIST,open==CMD_TOGGLE_NEW?'WSMK':'CSM');
				}
			}
			if (open==MSG_EXIT && hMutex)
			{
				DWORD wait=WaitForSingleObject(hMutex,2000);
				if (wait==WAIT_OBJECT_0 || wait==WAIT_ABANDONED) ReleaseMutex(hMutex);
			}
			if (hMutex) CloseHandle(hMutex);
			if (open==CMD_NONE)
				DllLogToFile(STARTUP_LOG,L"StartMenu: exit (mutex exists)");
			return 0;
		}
	}
	if (open!=CMD_NONE && open!=MSG_OPEN && open!=MSG_SETTINGS)
	{
		if (hMutex) { ReleaseMutex(hMutex); CloseHandle(hMutex); }
		return 0;
	}

	OleInitialize(NULL);
	if (!bHookExplorer)
	{
		DllUpdateSettings();
		InitManagers(true);
	}
	CStartHookWindow window;
	window.m_RecoveryEnabled=bHookExplorer;
	if (!window.Create(NULL,NULL,L"StartHookWindow",WS_POPUP))
	{
		if (!bHookExplorer) CloseManagers(true);
		OleUninitialize();
		if (hMutex) { ReleaseMutex(hMutex); CloseHandle(hMutex); }
		return 1;
	}

	g_TaskbarCreatedMsg=RegisterWindowMessage(L"TaskbarCreated");
	typedef BOOL (WINAPI *tChangeWindowMessageFilterEx)(HWND hWnd, UINT message, DWORD action, PCHANGEFILTERSTRUCT pChangeFilterStruct );
	HMODULE hUser32=GetModuleHandle(L"user32.dll");
	tChangeWindowMessageFilterEx ChangeWindowMessageFilterEx=(tChangeWindowMessageFilterEx)GetProcAddress(hUser32,"ChangeWindowMessageFilterEx");
	if (ChangeWindowMessageFilterEx)
	{
		ChangeWindowMessageFilterEx(window,g_TaskbarCreatedMsg,MSGFLT_ADD,NULL);
		ChangeWindowMessageFilterEx(window,WM_CLEAR,MSGFLT_ADD,NULL);
		ChangeWindowMessageFilterEx(window,WM_OPEN,MSGFLT_ADD,NULL);
		ChangeWindowMessageFilterEx(window,WM_CLOSE,MSGFLT_ADD,NULL);
	}
	else
	{
		ChangeWindowMessageFilter(g_TaskbarCreatedMsg,MSGFLT_ADD);
		ChangeWindowMessageFilter(WM_CLEAR,MSGFLT_ADD);
		ChangeWindowMessageFilter(WM_OPEN,MSGFLT_ADD);
		ChangeWindowMessageFilter(WM_CLOSE,MSGFLT_ADD);
	}

	MSG msg;
	HWND menu=NULL;
	bool initialHookReady=HookStartMenu(bHookExplorer?(bDefaultDesktop?HOOK_STARTUP:HOOK_STARTUP2):HOOK_NONE,menu);
	if (!initialHookReady && bHookExplorer)
	{
		// A transient Explorer access/identity failure must not kill the
		// replacement Start menu. Retry once the shell is ready.
		DllLogToFile(STARTUP_LOG,L"StartMenu: Explorer hook unavailable at startup; retrying");
		initialHookReady=true;
	}
	if (initialHookReady)
	{
		if (bHookExplorer && g_StartHook)
			window.MarkHookAttempt();
		if (bHookExplorer && !g_StartHook)
			window.ScheduleRecovery(125);
		if (bHookExplorer)
			window.SetTimer(TIMER_EXPLORER_WATCHDOG,3000);
		if (bHookExplorer && open>=0)
			window.PostMessage(WM_OPEN,open,MSG_OPEN);
		if (bHookExplorer && open==CMD_NONE && IsWin11())
			LaunchTemperatureMonitor();
		if (initStart && initEnd)
		{
			SetProp(window,L"LegionShell.InitStartUs",(HANDLE)initStart);
			SetProp(window,L"LegionShell.InitEndUs",(HANDLE)initEnd);
			SetProp(window,L"LegionShell.PumpUs",(HANDLE)elapsedUs());
		}
		SetProp(window,L"LegionShell.ControllerReady",reinterpret_cast<HANDLE>(static_cast<ULONG_PTR>(1)));
		DllLogToFile(STARTUP_LOG,L"StartMenu: start message loop");
		while ((bHookExplorer || IsWindow(menu)) && GetMessage(&msg,0,0,0)>0)
		{
			TranslateMessage(&msg);
			DispatchMessage(&msg);
		}
	}
	DllLogToFile(STARTUP_LOG,L"StartMenu: end message loop");
	if (FinishTemperatureLaunch())
	{
		if (g_TemperatureProcess) CloseHandle(g_TemperatureProcess);
	}
	else CloseHandle(g_TemperatureLauncher);
	ShortcutDock::Configure(0,0);
	window.DestroyWindow();
	if (!bHookExplorer)
	{
		CloseManagers(true);
	}
	OleUninitialize();

	if (hMutex) { ReleaseMutex(hMutex); CloseHandle(hMutex); }
#ifdef TRACK_GDI_RESOURCES
	DllDumpResourceLeaks();
#endif
	return 0;
}
