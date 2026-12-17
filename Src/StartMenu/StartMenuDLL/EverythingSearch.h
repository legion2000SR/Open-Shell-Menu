#pragma once

#include <commctrl.h>
#include <vector>

// Everything IPC v1, Unicode. The wire format uses 32-bit fields even on x64.
// https://www.voidtools.com/support/everything/sdk/ipc_c_example/
namespace EverythingSearch
{
	const DWORD QueryUnicode=2;
	const DWORD Limit=32;
	const DWORD MaxBytes=256*1024;
	struct Query
	{
		DWORD window, cookie, flags, offset, limit;
		wchar_t text[513];
	};
	struct List
	{
		DWORD totalFolders, totalFiles, totalItems, folders, files, count, offset;
	};
	struct Entry
	{
		DWORD flags, name, path;
	};
	static_assert(offsetof(Query,text)==20 && sizeof(List)==28 && sizeof(Entry)==12,"Everything IPC layout");

	struct Reply
	{
		DWORD cookie;
		bool received=false;
		std::vector<BYTE> bytes;
	};

	// Never retain a pointer into another process's WM_COPYDATA payload.
	inline LRESULT CALLBACK Receive(HWND hwnd, UINT msg, WPARAM wp, LPARAM lp, UINT_PTR id, DWORD_PTR data)
	{
		if (msg!=WM_COPYDATA)
			return DefSubclassProc(hwnd,msg,wp,lp);
		Reply &reply=*reinterpret_cast<Reply*>(data);
		const COPYDATASTRUCT *packet=reinterpret_cast<const COPYDATASTRUCT*>(lp);
		if (!packet || reply.received || packet->dwData!=reply.cookie || !packet->lpData ||
			packet->cbData<sizeof(List) || packet->cbData>MaxBytes) return FALSE;
		const BYTE *bytes=static_cast<const BYTE*>(packet->lpData);
		reply.bytes.assign(bytes,bytes+packet->cbData);
		reply.received=true;
		return TRUE;
	}

	inline HWND FindServer()
	{
		const wchar_t *classes[]={L"EVERYTHING_TASKBAR_NOTIFICATION",L"EVERYTHING_TASKBAR_NOTIFICATION_(1.5a)"};
		for (const auto cls: classes)
		{
			HWND server=FindWindowW(cls,NULL);
			DWORD pid=0;
			if (!server || !GetWindowThreadProcessId(server,&pid)) continue;
			HANDLE process=OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION,FALSE,pid);
			if (!process) continue;
			wchar_t path[1024];
			DWORD size=_countof(path);
			BOOL ok=QueryFullProcessImageNameW(process,0,path,&size);
			CloseHandle(process);
			if (ok && _wcsicmp(PathFindFileNameW(path),L"Everything.exe")==0)
				return server;
		}
		return NULL;
	}

	inline bool Request(const CString &text, int request, const volatile int &current, HANDLE stop, Reply &reply)
	{
		if (text.IsEmpty() || text.GetLength()>512 || request!=current) return false;
		HWND server=FindServer();
		if (!server) return false;

		// Each in-flight worker owns its reply window. Never wait on the menu thread.
		HWND window=CreateWindowExW(0,L"STATIC",NULL,0,0,0,0,0,HWND_MESSAGE,NULL,NULL,NULL);
		if (!window) return false;
		reply.cookie=static_cast<DWORD>(request);
		if (SetWindowSubclass(window,Receive,1,reinterpret_cast<DWORD_PTR>(&reply)))
		{
			Query query={HandleToULong(window),reply.cookie,0,0,Limit};
			const DWORD length=(text.GetLength()+1)*sizeof(wchar_t);
			memcpy(query.text,text.GetString(),length);
			COPYDATASTRUCT packet={QueryUnicode,static_cast<DWORD>(offsetof(Query,text)+length),&query};
			DWORD_PTR accepted=0;
			DWORD start=GetTickCount();
			if (SendMessageTimeoutW(server,WM_COPYDATA,reinterpret_cast<WPARAM>(window),
				reinterpret_cast<LPARAM>(&packet),SMTO_ABORTIFHUNG|SMTO_ERRORONEXIT,120,&accepted) && accepted)
			{
				while (!reply.received && current==request && GetTickCount()-start<350)
				{
					DWORD result=MsgWaitForMultipleObjects(1,&stop,FALSE,20,QS_SENDMESSAGE);
					if (result==WAIT_OBJECT_0 || result==WAIT_FAILED) break;
					MSG msg;
					// Peek dispatches sent messages, including synchronous IPC replies.
					PeekMessageW(&msg,window,WM_COPYDATA,WM_COPYDATA,PM_NOREMOVE);
				}
			}
			RemoveWindowSubclass(window,Receive,1);
		}
		DestroyWindow(window);
		return reply.received && current==request;
	}

	inline const wchar_t *ReadString(const std::vector<BYTE> &bytes, DWORD offset, size_t first)
	{
		if (offset<first || offset>=bytes.size() || offset%sizeof(wchar_t)) return NULL;
		const wchar_t *str=reinterpret_cast<const wchar_t*>(&bytes[offset]);
		size_t count=(bytes.size()-offset)/sizeof(wchar_t);
		for (size_t i=0;i<count && i<MAX_PATH;i++)
			if (!str[i]) return str;
		return NULL;
	}

	inline bool Decode(const std::vector<BYTE> &bytes, std::vector<CString> &paths)
	{
		List list;
		if (bytes.size()<sizeof(list) || bytes.size()>MaxBytes) return false;
		memcpy(&list,bytes.data(),sizeof(list));
		if (!list.count || list.count>Limit || list.offset) return false;
		size_t first=sizeof(list)+list.count*sizeof(Entry);
		if (first>bytes.size()) return false;
		for (DWORD i=0;i<list.count;i++)
		{
			Entry item;
			memcpy(&item,&bytes[sizeof(list)+i*sizeof(item)],sizeof(item));
			const wchar_t *name=ReadString(bytes,item.name,first);
			const wchar_t *dir=ReadString(bytes,item.path,first);
			if (!name || !dir) return false;
			// Only materialise local drive paths. Avoid UNC, shell namespaces and streams.
			if (!*name || wcspbrk(name,L"\\/:") || !wcscmp(name,L".") || !wcscmp(name,L"..") ||
				!((dir[0]>=L'A' && dir[0]<=L'Z') || (dir[0]>=L'a' && dir[0]<=L'z')) ||
				dir[1]!=L':' || (dir[2] && dir[2]!=L'\\') || wcspbrk(dir+2,L":/")) continue;
			CString path(dir);
			if (path[path.GetLength()-1]!=L'\\') path+=L'\\';
			path+=name;
			if (path.GetLength()<MAX_PATH) paths.push_back(path);
		}
		return !paths.empty();
	}
}
