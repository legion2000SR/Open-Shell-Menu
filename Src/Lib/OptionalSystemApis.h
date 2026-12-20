#pragma once

#include <windows.h>
#include <wininet.h>
#include <mmsystem.h>
#include <wtsapi32.h>
#include <cwchar>

// These optional APIs are only needed for explicit operations or an update
// check. Never resolve them in DllMain, a global constructor, or the menu
// loader. Search only Windows' system directory, not Explorer's working
// directory, PATH, or a user-writable app folder.
namespace OptionalSystemApis
{
	class SystemLibrary
	{
	public:
		explicit SystemLibrary( const wchar_t *name ) :
			m_Module(LoadLibraryExW(name,NULL,LOAD_LIBRARY_SEARCH_SYSTEM32)) {}
		~SystemLibrary( void ) { if (m_Module) FreeLibrary(m_Module); }
		SystemLibrary( const SystemLibrary & )=delete;
		SystemLibrary &operator=( const SystemLibrary & )=delete;

		template<class Proc> Proc Resolve( const char *name ) const
		{
			return m_Module?reinterpret_cast<Proc>(GetProcAddress(m_Module,name)):nullptr;
		}

		// Async PlaySound can outlive the call that started it. Retain its
		// module for the process after first use (no repeated reference leaks
		// if the Start menu DLL is detached and attached again).
		bool Pin( void ) const
		{
			HMODULE pinned=NULL;
			return m_Module && GetModuleHandleExW(
				GET_MODULE_HANDLE_EX_FLAG_PIN|GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS,
				reinterpret_cast<LPCWSTR>(m_Module),&pinned)!=FALSE;
		}

	private:
		HMODULE m_Module;
	};

	// Each synchronous download owns its module reference until all WinINet
	// handles have been closed. Missing libraries or exports use the same
	// normal download failure path, not a loader exception in Explorer.
	class WinInet
	{
	private:
		SystemLibrary module{L"wininet.dll"};

	public:
		decltype(&::InternetOpenW) open=module.Resolve<decltype(&::InternetOpenW)>("InternetOpenW");
		decltype(&::InternetCrackUrlW) crackUrl=module.Resolve<decltype(&::InternetCrackUrlW)>("InternetCrackUrlW");
		decltype(&::InternetConnectW) connect=module.Resolve<decltype(&::InternetConnectW)>("InternetConnectW");
		decltype(&::HttpOpenRequestW) openRequest=module.Resolve<decltype(&::HttpOpenRequestW)>("HttpOpenRequestW");
		decltype(&::HttpSendRequestW) sendRequest=module.Resolve<decltype(&::HttpSendRequestW)>("HttpSendRequestW");
		decltype(&::HttpQueryInfoW) queryInfo=module.Resolve<decltype(&::HttpQueryInfoW)>("HttpQueryInfoW");
		decltype(&::InternetQueryOptionW) queryOption=module.Resolve<decltype(&::InternetQueryOptionW)>("InternetQueryOptionW");
		decltype(&::InternetReadFile) readFile=module.Resolve<decltype(&::InternetReadFile)>("InternetReadFile");
		decltype(&::InternetCloseHandle) close=module.Resolve<decltype(&::InternetCloseHandle)>("InternetCloseHandle");

		explicit operator bool( void ) const
		{
			return open && crackUrl && connect && openRequest && sendRequest &&
				queryInfo && queryOption && readFile && close;
		}
	};

	inline BOOL PlayOptionalSound( const wchar_t *sound, HMODULE instance, DWORD flags )
	{
		using Proc=decltype(&::PlaySoundW);
		// A function-local static is initialized on first actual sound use.
		static const Proc play=[]() -> Proc
		{
			SystemLibrary module(L"winmm.dll");
			Proc fn=module.Resolve<Proc>("PlaySoundW");
			return fn && module.Pin()?fn:nullptr;
		}();
		return play?play(sound,instance,flags):FALSE;
	}

	inline BOOL DisconnectCurrentSession( void )
	{
		SystemLibrary module(L"wtsapi32.dll");
		auto disconnect=module.Resolve<decltype(&::WTSDisconnectSession)>("WTSDisconnectSession");
		return disconnect?disconnect(WTS_CURRENT_SERVER_HANDLE,WTS_CURRENT_SESSION,FALSE):FALSE;
	}

	// Regression test: resolve exactly the production exports in a normal
	// Windows process, parse a URL offline, and test a missing library.
	// Never play audio, contact a network, or disconnect the user in CI.
	inline bool Verify( void )
	{
		SystemLibrary missing(L"LegionShell-optional-api-test-missing-41918.dll");
		if (missing.Resolve<FARPROC>("NoSuchExport")) return false;
		WinInet inet;
		if (!inet) return false;
		wchar_t host[64]={},path[64]={};
		URL_COMPONENTSW parts={sizeof(parts)};
		parts.lpszHostName=host;
		parts.dwHostNameLength=_countof(host);
		parts.lpszUrlPath=path;
		parts.dwUrlPathLength=_countof(path);
		if (!inet.crackUrl(L"https://example.invalid/test",0,0,&parts) ||
			parts.nScheme!=INTERNET_SCHEME_HTTPS || parts.nPort!=443 ||
			std::wcscmp(host,L"example.invalid")!=0 || std::wcscmp(path,L"/test")!=0)
			return false;
		SystemLibrary audio(L"winmm.dll"),sessions(L"wtsapi32.dll");
		return audio.Resolve<decltype(&::PlaySoundW)>("PlaySoundW") &&
			sessions.Resolve<decltype(&::WTSDisconnectSession)>("WTSDisconnectSession");
	}
}
