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

// Windows Explorer may keep a LegionShell shell-extension DLL loaded even
// after StartMenu.exe exits. MSI's automatic Restart Manager request can then
// return ERROR_FAIL_SHUTDOWN (351), producing the "unable to automatically
// close all requested applications" popup. Offer an EXPLICIT, user-approved
// Explorer shutdown before MSI starts, rather than force-killing Explorer or
// suppressing FilesInUse detection. We resume/restore Explorer in all cases.
struct ExplorerUpgradeSession
{
    DWORD handle=0;
    bool active=false;
};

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

static bool PrepareExplorerUpgradeSession( ExplorerUpgradeSession *session,
    bool quiet, bool *cancelled )
{
    if (cancelled) *cancelled=false;
    if (!session || quiet || !IsLegionShellAlreadyInstalled() ||
        !IsExplorerShellRunning())
        return true;

    int choice=MessageBox(NULL,
        L"Windows Explorer currently runs the LegionShell shell extensions. "
        L"Replacing them can fail while Explorer still has the DLLs open.\n\n"
        L"Would you like Setup to ask Windows Restart Manager to close "
        L"Explorer gracefully for the upgrade and restart it afterwards?\n\n"
        L"Save any work in File Explorer windows first. Your taskbar and "
        L"desktop may briefly disappear.\n\n"
        L"Yes: safely restart Explorer for the upgrade.\n"
        L"No: continue using the normal Windows Installer handling "
        L"(which may still show Files in Use).\n"
        L"Cancel: do not install.",
        L"LegionShell - Windows Explorer upgrade",MB_YESNOCANCEL|
        MB_ICONQUESTION|MB_DEFBUTTON1);
    if (choice==IDNO)
        return true;
    if (choice!=IDYES)
    {
        if (cancelled) *cancelled=true;
        return false;
    }

    HWND shell=GetShellWindow();
    DWORD pid=0;
    if (!shell || !GetWindowThreadProcessId(shell,&pid) || !pid)
        return true; // Explorer already exited after the prompt.

    HANDLE process=OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION,
        FALSE,pid);
    FILETIME created={};
    FILETIME exited={},kernel={},user={};
    const bool gotStart=process &&
        GetProcessTimes(process,&created,&exited,&kernel,&user)!=FALSE;
    if (process) CloseHandle(process);
    if (!gotStart)
    {
        MessageBox(NULL,
            L"Windows could not identify the Explorer process safely. "
            L"Please close Explorer manually or reboot before upgrading.",
            L"LegionShell setup",MB_OK|MB_ICONWARNING);
        if (cancelled) *cancelled=true;
        return false;
    }

    WCHAR key[CCH_RM_SESSION_KEY+1]={};
    RM_UNIQUE_PROCESS explorer={}; // Declare before any error jumps.
    DWORD err=RmStartSession(&session->handle,0,key);
    if (err!=ERROR_SUCCESS)
        goto failed;

    explorer.dwProcessId=pid;
    explorer.ProcessStartTime=created;
    err=RmRegisterResources(session->handle,0,NULL,1,&explorer,0,NULL);
    if (err!=ERROR_SUCCESS)
        goto failed;

    // Never use RmForceShutdown. Windows has the final say about unsaved
    // work, hung processes and whether Explorer can be closed safely.
    err=RmShutdown(session->handle,0,NULL);
    if (err!=ERROR_SUCCESS)
        goto failed;
    session->active=true;
    return true;

failed:
    if (session->handle)
    {
        RmRestart(session->handle,0,NULL);
        RmEndSession(session->handle);
        session->handle=0;
    }
    // Restart Manager may have closed Explorer before failing on another
    // resource. Never leave the desktop gone on this early-abort path.
    RestoreExplorerShellIfNeeded(true);
    wchar_t message[600]={};
    Sprintf(message,_countof(message),
        L"Windows could not gracefully close Explorer (Restart Manager "
        L"error %lu). No files have been replaced.\n\n"
        L"Would you like to continue using Windows Installer's normal "
        L"Files in Use handling? Windows may ask to close applications "
        L"or require a restart to complete the upgrade.\n\n"
        L"Yes: continue with Windows Installer.\n"
        L"No: cancel this upgrade without changing the installation.",err);
    int fallbackChoice=MessageBox(NULL,message,L"LegionShell setup",
        MB_YESNO|MB_ICONWARNING|MB_DEFBUTTON2);
    if (fallbackChoice==IDYES)
        return true; // No active RM session; the MSI handles locked files.
    if (cancelled) *cancelled=true;
    return false;
}

static void FinishExplorerUpgradeSession( ExplorerUpgradeSession *session,
    bool explorerWasRunning )
{
    if (!session || !session->handle)
        return;
    // Required even when shutdown or installation returned an error.
    RmRestart(session->handle,0,NULL);
    RmEndSession(session->handle);
    session->handle=0;
    if (session->active)
        RestoreExplorerShellIfNeeded(explorerWasRunning);
    session->active=false;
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

static void CheckExplorerAttachment()
{
    HWND taskbar=FindWindow(L"Shell_TrayWnd",NULL);
    if (!taskbar) return; // no shell/taskbar to attach to yet
    const ULONGLONG end=GetTickCount64()+5000;
    do
    {
        HWND hook=FindWindow(L"OpenShellMenu.CStartHookWindow",L"StartHookWindow");
        HWND currentTaskbar=FindWindow(L"Shell_TrayWnd",NULL);
        if (!currentTaskbar || (hook && GetProp(hook,L"LegionShell.ExplorerAttached")==currentTaskbar)) return;
        Sleep(100);
    } while (GetTickCount64()<end);
    // The controller's existing watchdog will keep retrying. Starting a
    // duplicate will not repair an Explorer that is still initialising.
    OutputDebugStringW(L"LegionShell setup: controller ready; Explorer attachment still pending.\n");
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
			(VerifyExplorerRestartManagerLink() &&
			 AllowMenuRecovery(ERROR_SUCCESS,true,false) &&
			 AllowMenuRecovery(ERROR_SUCCESS_REBOOT_REQUIRED,true,false) &&
			 !AllowMenuRecovery(ERROR_INSTALL_USEREXIT,true,false) &&
			 !AllowMenuRecovery(ERROR_SUCCESS,false,false) &&
			 !AllowMenuRecovery(ERROR_SUCCESS,true,SuppressMenuRecovery(L"NOSTART=1")) &&
			 SuppressMenuRecovery(L"REMOVE=ALL") && SuppressMenuRecovery(L"/qn"))) ? 0 : 1;
	}

	wchar_t cmdLine[2048];
	if (wcsstr(lpCmdLine,L"%MSI%") || wcsstr(lpCmdLine,L"%msi%"))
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
	const bool interactiveUpgrade=explorerWasRunning && !bQuiet && IsLegionShellAlreadyInstalled();
	const DWORD controllerBefore=interactiveUpgrade?CurrentControllerPid():0;
	ExplorerUpgradeSession explorerSession={};
	bool userCancelled=false;
	// Do NOT pre-emptively shut down the user's desktop Explorer process.
	// Restart Manager may restore an Explorer process without recovering the
	// shell/taskbar on the primary display (particularly multi-monitor setups).
	// Let Windows Installer's normal Files-in-Use/Restart Manager handling
	// negotiate locked shell extensions and, if required, schedule a reboot.
	// The previous PrepareExplorerUpgradeSession code remains unused until
	// reliable interactive multi-monitor shell restoration can be tested.
	// This also preserves the user's current Explorer windows and layout.

	// start the installer
	STARTUPINFO startupInfo={sizeof(startupInfo)};
	PROCESS_INFORMATION processInfo;
	memset(&processInfo,0,sizeof(processInfo));
	BOOL ret=CreateProcess(NULL,cmdLine,NULL,NULL,TRUE,0,NULL,NULL,&startupInfo,&processInfo);
	if (extractType == ARM64)
		Wow64RevertWow64FsRedirection(wow64FsRedirVal);
	if (!ret)
	{
		DeleteFile(msiName);
		FinishExplorerUpgradeSession(&explorerSession,explorerWasRunning);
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
		CloseHandle(processInfo.hProcess);
		DeleteFile(msiName);

		// Resume Explorer even on MSI failure, otherwise an unsuccessful
		// upgrade could leave the desktop/taskbar missing.
		FinishExplorerUpgradeSession(&explorerSession,explorerWasRunning);
		// MSI can stop Explorer through its own Restart Manager even
		// without the bootstrapper's optional preflight, and it may fail to
		// bring Explorer back on BOTH success and failure. Always restore
		// a shell that was present before interactive setup started.
		RestoreExplorerShellIfNeeded(explorerWasRunning);
		const bool successful=AllowMenuRecovery(code,interactiveUpgrade,suppressMenuRecovery);
		const bool rolledBack=interactiveUpgrade && !suppressMenuRecovery && controllerBefore &&
			code!=ERROR_SUCCESS && code!=ERROR_SUCCESS_REBOOT_REQUIRED && code!=ERROR_SUCCESS_REBOOT_INITIATED;
		if (successful || rolledBack)
		{
			// A reboot-required result may legitimately leave the old controller
			// running. On rollback, restore the old installation, not a new one.
			if (RestoreStartMenuAfterExplorerUpgrade(controllerBefore,successful && code==ERROR_SUCCESS))
			{
				if (successful && code==ERROR_SUCCESS) CheckExplorerAttachment();
			}
			else OutputDebugStringW(L"LegionShell setup: no responsive Start menu after bounded recovery; use StartMenu.exe or restart Windows.\n");
		}

		return code;
	}
}
