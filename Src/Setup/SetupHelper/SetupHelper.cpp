// Classic Shell (c) 2009-2017, Ivo Beltchev
// Open-Shell (c) 2017-2018, The Open-Shell Team
// Confidential information of Ivo Beltchev. Not for disclosure or distribution without prior written consent from the author

#define STRICT_TYPED_ITEMIDS
#define _ATL_CSTRING_EXPLICIT_CONSTRUCTORS	// some CString constructors will be explicit
#include <windows.h>
#include <atlstr.h>
#include "ResourceHelper.h"

///////////////////////////////////////////////////////////////////////////////

// The Start-menu DLL is injected into Explorer. A second process running
// StartMenu.exe -exit only POSTS the exit request. Waiting for that short-
// lived request process to exit does not mean the running Start menu (or
// the in-Explorer DLL) has finished cleaning up. On upgrades, finish this
// handoff before Windows Installer reaches InstallValidate / Restart Manager.
// Classic Explorer or other shell extensions may still keep Explorer open;
// in that case the normal Restart Manager dialog is intentional and must
// never be bypassed.
static HANDLE OpenRunningStartMenu(const wchar_t* hookClass)
{
    HWND hook=FindWindow(hookClass,L"StartHookWindow");
    DWORD pid=0;
    if (!hook || !GetWindowThreadProcessId(hook,&pid) || !pid)
        return NULL;
    return OpenProcess(SYNCHRONIZE,FALSE,pid);
}

int ExitStartMenu(const wchar_t* regPath, const wchar_t* exeName,
    const wchar_t* updaterClass, const wchar_t* hookClass)
{
    HANDLE oldProcess=OpenRunningStartMenu(hookClass);
    HKEY hKey=NULL;
    if (RegOpenKeyEx(HKEY_LOCAL_MACHINE,regPath,0,
        KEY_QUERY_VALUE|KEY_WOW64_64KEY,&hKey)==ERROR_SUCCESS)
    {
        DWORD type=0;
        wchar_t path[_MAX_PATH]={};
        DWORD size=sizeof(path);
        if (RegQueryValueEx(hKey,L"Path",0,&type,(BYTE*)path,&size)==ERROR_SUCCESS &&
            type==REG_SZ && path[0])
        {
            // Pass CreateProcess an explicit application name so a path
            // such as C:\\Program Files\\Open-Shell cannot be interpreted
            // as an executable at C:\\Program.exe. Quote argv[0] too.
            // RegQueryValueEx does not guarantee a terminator if the
            // registry value was written incorrectly. Bound the input
            // before appending a separator or the executable filename.
            path[_countof(path)-1]=0;
            size_t len=wcslen(path);
            const bool addSeparator=len>0 &&
                path[len-1]!=L'\\' && path[len-1]!=L'/';
            if (len+ (addSeparator?1:0) + wcslen(exeName)<_countof(path))
            {
                if (addSeparator)
                    wcscat_s(path,L"\\");
                wcscat_s(path,exeName);
                HANDLE file=CreateFile(path,GENERIC_READ,
                    FILE_SHARE_READ|FILE_SHARE_WRITE|FILE_SHARE_DELETE,
                    NULL,OPEN_EXISTING,FILE_ATTRIBUTE_NORMAL,NULL);
                if (file!=INVALID_HANDLE_VALUE)
                {
                    CloseHandle(file);
                    wchar_t command[_MAX_PATH+16]={};
                    wcscpy_s(command,L"\"");
                    wcscat_s(command,path);
                    wcscat_s(command,L"\" -exit");
                    STARTUPINFO startupInfo={sizeof(startupInfo)};
                    PROCESS_INFORMATION processInfo={};
                    if (CreateProcess(path,command,NULL,NULL,FALSE,0,
                        NULL,NULL,&startupInfo,&processInfo))
                    {
                        CloseHandle(processInfo.hThread);
                        // The launcher normally returns immediately; never
                        // let a stuck desktop application block the MSI.
                        WaitForSingleObject(processInfo.hProcess,2000);
                        CloseHandle(processInfo.hProcess);
                    }
                }
            }
        }
        RegCloseKey(hKey);
    }

    if (oldProcess)
    {
        // The Explorer DLL's clean-unload thread sleeps briefly before it
        // posts WM_CLOSE to StartMenu. It is important to wait for the
        // ORIGINAL process, not just the one-off -exit command.
        DWORD stopped=WaitForSingleObject(oldProcess,7500);
        CloseHandle(oldProcess);
        if (stopped==WAIT_OBJECT_0)
            Sleep(300); // Allow FreeLibraryAndExitThread to finish.
    }

    HWND updateOwner=FindWindow(updaterClass,NULL);
    if (updateOwner)
        PostMessage(updateOwner,WM_CLEAR,0,0);
    return 0;
}

// Request the current-session sensor tray to exit before MSI can replace
// NativeSensorHost.exe. A separate administrator-elevated helper may outlive
// StartMenu.exe; replacing its running file causes Windows Installer to
// rename the old file to a random .rbf rollback filename, which Windows 11
// can then retain as its system-tray Settings label.
// The helper creates this same-user event with a medium integrity label.
// No process is force-killed, no tray preferences are changed, and an older
// helper without the event remains subject to standard MSI Restart Manager.
void ExitTemperatureTray()
{
	HANDLE h=OpenEvent(EVENT_MODIFY_STATE,FALSE,
		L"Local\\LegionShellTemperatureTrayStopV1");
	if (!h) return;
	BOOL signalled=SetEvent(h);
	CloseHandle(h);
	if (signalled)
		Sleep(750); // Bound the grace period; never hang MSI on sensor access.
}

int ExitStartMenu()
{
	// terminate Open-Shell Start Menu in clean way
	ExitStartMenu(L"SOFTWARE\\OpenShell\\OpenShell", L"StartMenu.exe", L"OpenShellUpdate.COwnerWindow", L"OpenShellMenu.CStartHookWindow");

	// try to terminate also ClassicShell Start Menu (to make upgrade a bit easier)
	ExitStartMenu(L"SOFTWARE\\IvoSoft\\ClassicShell", L"ClassicStartMenu.exe", L"ClassicShellUpdate.COwnerWindow", L"ClassicStartMenu.CStartHookWindow");
	ExitTemperatureTray();

	return 0;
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
		if (_wcsicmp(params[0],L"fixVersion")==0)
		{
			return FixVersion();
		}
	}
	return 1;
}
