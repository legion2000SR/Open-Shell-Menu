// LegionShell shortcut dock. Runs on the existing controller STA, outside Explorer.
#include "stdafx.h"
#include <dbghelp.h>
#include "StartMenuDLL/StartMenuDLL.h"
#include "ShortcutDock.h"
#include "ShortcutDockLayout.h"
#include <commdlg.h>
#include <windowsx.h>
#include <shlwapi.h>
#include <atomic>
#include <cwctype>
#include <memory>
#include <string>
#include <vector>

#pragma comment(lib,"comdlg32.lib")
#pragma comment(lib,"shlwapi.lib")
#pragma comment(lib,"comctl32.lib")

#ifndef WM_DPICHANGED
#define WM_DPICHANGED 0x02E0
#endif

namespace ShortcutDock
{
	using Path=std::wstring;
	constexpr UINT IconsReady=WM_APP+1, Refresh=WM_APP+2;
	constexpr size_t MaxPins=1024, MaxBytes=1024*1024;
	constexpr wchar_t ClassName[]=L"LegionShell.ShortcutDock";

	static Path UniqueName()
	{
		GUID id;
		wchar_t text[40];
		if (FAILED(CoCreateGuid(&id)) || !StringFromGUID2(id,text,_countof(text))) return {};
		return text;
	}

	static bool LocalPath(const Path &path)
	{
		return path.size()>=3 && path.size()<32768 && PathGetDriveNumberW(path.c_str())>=0 &&
			path[2]==L'\\' && path.find_first_of(L"\"|<>*?:",2)==Path::npos;
	}

	static bool IsLink(const Path &path)
	{
		const wchar_t *ext=PathFindExtensionW(path.c_str());
		return !_wcsicmp(ext,L".lnk") || !_wcsicmp(ext,L".url");
	}

	struct Pin
	{
		Path source,copy;
		Path Label() const
		{
			Path label=PathFindFileNameW(source.c_str());
			if (IsLink(source) && label.size()>4) label.resize(label.size()-4);
			return label.empty()?source:label;
		}
	};

	// Never use an arbitrary path from the registry for cleanup. Only GUID-named
	// shortcut copies directly inside our own folder can be removed.
	static bool OwnedName(const Path &leaf)
	{
		if (leaf.size()!=42 || leaf[0]!=L'{' || leaf[37]!=L'}' || leaf[38]!=L'.' || !IsLink(leaf)) return false;
		for (int i=1;i<37;++i)
			if ((i==9 || i==14 || i==19 || i==24)?leaf[i]!=L'-':!iswxdigit(leaf[i])) return false;
		return true;
	}

	struct Store
	{
		Path key,folder;
		std::vector<Pin> pins;

		Path Target(const Pin &pin) const { return pin.copy.empty()?pin.source:folder+L"\\"+pin.copy; }

		bool SafeFolder() const
		{
			DWORD attrs=GetFileAttributesW(folder.c_str());
			return attrs!=INVALID_FILE_ATTRIBUTES && (attrs&FILE_ATTRIBUTE_DIRECTORY) && !(attrs&FILE_ATTRIBUTE_REPARSE_POINT);
		}

		void Discard(const Pin &pin) const
		{
			if (!OwnedName(pin.copy) || !SafeFolder()) return;
			Path path=Target(pin);
			DWORD attrs=GetFileAttributesW(path.c_str());
			if (attrs==INVALID_FILE_ATTRIBUTES || (attrs&FILE_ATTRIBUTE_REPARSE_POINT)) return;
			if (attrs&FILE_ATTRIBUTE_READONLY) SetFileAttributesW(path.c_str(),attrs&~FILE_ATTRIBUTE_READONLY);
			DeleteFileW(path.c_str());
		}

		bool Load()
		{
			DWORD bytes=0;
			LSTATUS status=RegGetValueW(HKEY_CURRENT_USER,key.c_str(),L"Pins",RRF_RT_REG_MULTI_SZ,NULL,NULL,&bytes);
			if (status==ERROR_FILE_NOT_FOUND) { pins.clear(); return true; }
			if (status!=ERROR_SUCCESS || bytes>MaxBytes || bytes%sizeof(wchar_t)) return false;
			std::vector<wchar_t> data(bytes/sizeof(wchar_t)+2,0);
			if (RegGetValueW(HKEY_CURRENT_USER,key.c_str(),L"Pins",RRF_RT_REG_MULTI_SZ,NULL,data.data(),&bytes)!=ERROR_SUCCESS) return false;
			std::vector<Pin> saved;
			for (const wchar_t *p=data.data();*p;p+=wcslen(p)+1)
			{
				Path row=p;
				size_t split=row.find(L'|');
				if (split==Path::npos || saved.size()>=MaxPins) return false;
				Pin pin={row.substr(0,split),row.substr(split+1)};
				if (!LocalPath(pin.source) || (!pin.copy.empty() && (!OwnedName(pin.copy) || !IsLink(pin.source)))) return false;
				saved.push_back(pin);
			}
			pins.swap(saved);
			return true;
		}

		bool Commit(std::vector<Pin> &next)
		{
			Path data;
			for (auto &pin:next)
			{
				data+=pin.source+L"|"+pin.copy;
				data.push_back(0);
			}
			if (data.empty()) data.push_back(0);
			size_t bytes=(data.size()+1)*sizeof(wchar_t);
			CRegKey reg;
			if (bytes>MaxBytes || reg.Create(HKEY_CURRENT_USER,key.c_str())!=ERROR_SUCCESS ||
				RegSetValueExW(reg,L"Pins",0,REG_MULTI_SZ,(const BYTE*)data.c_str(),(DWORD)bytes)!=ERROR_SUCCESS) return false;
			pins.swap(next);
			return true;
		}

		bool Append(const std::vector<Path> &paths)
		{
			auto next=pins;
			for (auto &source:paths)
			{
				if (next.size()>=MaxPins) break;
				if (!LocalPath(source) || std::any_of(next.begin(),next.end(),[&](const Pin &p)
					{ return !_wcsicmp(p.source.c_str(),source.c_str()); })) continue;
				DWORD attrs=GetFileAttributesW(source.c_str());
				if (attrs==INVALID_FILE_ATTRIBUTES) continue;
				Pin pin={source,{}};
				if (!(attrs&FILE_ATTRIBUTE_DIRECTORY) && IsLink(source))
				{
					if (!CreateDirectoryW(folder.c_str(),NULL) && GetLastError()!=ERROR_ALREADY_EXISTS) continue;
					if (!SafeFolder()) continue;
					pin.copy=UniqueName()+source.substr(source.size()-4);
					if (!OwnedName(pin.copy) || !CopyFileW(source.c_str(),Target(pin).c_str(),TRUE)) continue;
				}
				next.push_back(pin);
			}
			if (next.size()==pins.size()) return false;
			if (Commit(next)) return true;
			for (size_t i=pins.size();i<next.size();++i) Discard(next[i]);
			return false;
		}

		bool MoveOrRemove(int index,int destination)
		{
			if (index<0 || index>=(int)pins.size() || index==destination || destination>=(int)pins.size()) return false;
			auto next=pins;
			next.erase(next.begin()+index);
			if (destination>=0) next.insert(next.begin()+destination,pins[index]);
			if (!Commit(next)) return false;
			if (destination<0) Discard(next[index]);
			return true;
		}
	};

	// Shell extensions may block on a slow target. Query only the visible page,
	// away from the controller message loop. No worker stays active between changes.
	struct Icon
	{
		Path path;
		std::atomic<HICON> image{nullptr};
		~Icon() { if (HICON h=image.load()) DestroyIcon(h); }
	};
	using Icons=std::vector<std::shared_ptr<Icon>>;
	struct IconJob
	{
		HWND owner;
		Icons pending;
		static DWORD WINAPI Run(void *context)
		{
			std::unique_ptr<IconJob> job(static_cast<IconJob*>(context));
			HRESULT init=CoInitializeEx(NULL,COINIT_APARTMENTTHREADED);
			for (auto &icon:job->pending)
			{
				if (icon.use_count()==1) continue;
				SHFILEINFOW info={};
				if (SHGetFileInfoW(icon->path.c_str(),0,&info,sizeof(info),SHGFI_ICON|SHGFI_LARGEICON))
				{
					icon->image=info.hIcon;
					if (icon.use_count()>1) PostMessage(job->owner,IconsReady,0,0);
				}
			}
			if (SUCCEEDED(init)) CoUninitialize();
			return 0;
		}
	};

	struct Display
	{
		HMONITOR monitor;
		MONITORINFOEXW info;
	};
	static BOOL CALLBACK Enumerate(HMONITOR monitor,HDC,LPRECT,LPARAM param)
	{
		Display display={monitor,{sizeof(MONITORINFOEXW)}};
		if (GetMonitorInfoW(monitor,&display.info))
			reinterpret_cast<std::vector<Display>*>(param)->push_back(display);
		return TRUE;
	}

	// Limit per-monitor coordinates to this tool window. In particular, do not
	// change the DPI context of the existing controller or its settings dialogs.
	struct DpiScope
	{
		using Change=HANDLE(WINAPI*)(HANDLE);
		Change change=(Change)GetProcAddress(GetModuleHandle(L"user32.dll"),"SetThreadDpiAwarenessContext");
		HANDLE old=change?change((HANDLE)(INT_PTR)-4):NULL; // PER_MONITOR_AWARE_V2
		~DpiScope() { if (old) change(old); }
	};

	static int MonitorDpi(HMONITOR monitor)
	{
		UINT x=96,y=96;
		HMODULE core=LoadLibraryExW(L"shcore.dll",NULL,LOAD_LIBRARY_SEARCH_SYSTEM32);
		if (core)
		{
			using Query=HRESULT(WINAPI*)(HMONITOR,UINT,UINT*,UINT*);
			auto query=(Query)GetProcAddress(core,"GetDpiForMonitor");
			if (!query || FAILED(query(monitor,0,&x,&y))) x=96;
			FreeLibrary(core);
		}
		return std::clamp((int)x,72,768);
	}

	class Dock final : public IDropTarget
	{
		LONG refs=1;
		HWND window=nullptr,tooltip=nullptr;
		bool registered=false,dragOver=false,testing=false;
		UINT flags=0;
		int hot=None,down=None;
		COLORREF accent=0,canvas=0,ink=0,border=0,highlight=0;
		Store store;
		Layout layout={};
		Icons icons;
		std::vector<Path> tips;
		Path device;

	public:
		friend int Verify();

		STDMETHODIMP QueryInterface(REFIID id,void **out) override
		{
			if (!out) return E_POINTER;
			*out=nullptr;
			if (id!=IID_IUnknown && id!=IID_IDropTarget) return E_NOINTERFACE;
			*out=static_cast<IDropTarget*>(this);
			AddRef();
			return S_OK;
		}
		STDMETHODIMP_(ULONG) AddRef() override { return InterlockedIncrement(&refs); }
		STDMETHODIMP_(ULONG) Release() override
		{
			ULONG remaining=InterlockedDecrement(&refs);
			if (!remaining) delete this;
			return remaining;
		}

		// The desktop and File Explorer supply CF_HDROP, including multi-select.
		// Never advertise MOVE. The source owns the originals and the data medium.
		static DWORD Effect(DWORD offered)
		{
			return (offered&DROPEFFECT_COPY)?DROPEFFECT_COPY:(offered&DROPEFFECT_LINK);
		}
		STDMETHODIMP DragEnter(IDataObject *data,DWORD,POINTL,DWORD *effect) override
		{
			FORMATETC format={CF_HDROP,NULL,DVASPECT_CONTENT,-1,TYMED_HGLOBAL};
			dragOver=window && data && data->QueryGetData(&format)==S_OK && Effect(*effect);
			*effect=dragOver?Effect(*effect):DROPEFFECT_NONE;
			if (window) InvalidateRect(window,NULL,FALSE);
			return S_OK;
		}
		STDMETHODIMP DragOver(DWORD,POINTL,DWORD *effect) override
		{
			*effect=window && dragOver?Effect(*effect):DROPEFFECT_NONE;
			return S_OK;
		}
		STDMETHODIMP DragLeave() override
		{
			dragOver=false;
			if (window) InvalidateRect(window,NULL,FALSE);
			return S_OK;
		}
		STDMETHODIMP Drop(IDataObject *data,DWORD,POINTL,DWORD *effect) override
		{
			DWORD chosen=dragOver?Effect(*effect):DROPEFFECT_NONE;
			*effect=DROPEFFECT_NONE;
			DragLeave();
			FORMATETC format={CF_HDROP,NULL,DVASPECT_CONTENT,-1,TYMED_HGLOBAL};
			STGMEDIUM medium={};
			if (chosen && data && SUCCEEDED(data->GetData(&format,&medium)))
			{
				if (medium.tymed==TYMED_HGLOBAL && medium.hGlobal && window &&
					AddFiles((HDROP)medium.hGlobal)) *effect=chosen;
				ReleaseStgMedium(&medium);
			}
			return S_OK;
		}

		bool Open()
		{
			if (!testing)
			{
				wchar_t dir[MAX_PATH];
				if (FAILED(SHGetFolderPathW(NULL,CSIDL_LOCAL_APPDATA,NULL,SHGFP_TYPE_CURRENT,dir))) return false;
				store.folder=Path(dir)+L"\\LegionShell.ShortcutDock";
				store.key=L"Software\\OpenShell\\StartMenu\\ShortcutDock";
			}
			if (!store.Load()) return false;
			wchar_t name[CCHDEVICENAME]={};
			DWORD bytes=sizeof(name);
			if (RegGetValueW(HKEY_CURRENT_USER,store.key.c_str(),L"Display",RRF_RT_REG_SZ,NULL,name,&bytes)==ERROR_SUCCESS)
				device=name;
			WNDCLASSW wc={};
			wc.lpfnWndProc=WindowProc;
			wc.hInstance=GetModuleHandle(NULL);
			wc.hCursor=LoadCursor(NULL,IDC_ARROW);
			wc.lpszClassName=ClassName;
			if (!RegisterClassW(&wc) && GetLastError()!=ERROR_CLASS_ALREADY_EXISTS) return false;
			window=CreateWindowExW(WS_EX_TOOLWINDOW|WS_EX_TOPMOST|WS_EX_NOACTIVATE,ClassName,L"LegionShell Shortcut Dock",
				WS_POPUP,0,0,1,1,NULL,NULL,wc.hInstance,this);
			if (!window) return false;
			registered=SUCCEEDED(RegisterDragDrop(window,this));
			if (!registered) DragAcceptFiles(window,TRUE);
			return true;
		}

		void Close()
		{
			if (registered) RevokeDragDrop(window);
			if (window) DestroyWindow(window);
			window=nullptr;
		}

		void Apply(UINT options,COLORREF color)
		{
			flags=options;
			accent=color;
			Relayout(layout.first);
		}

	private:
		bool AddFiles(HDROP files)
		{
			std::vector<Path> paths;
			UINT count=DragQueryFileW(files,0xffffffff,NULL,0);
			for (UINT i=0;i<count && i<MaxPins;++i)
			{
				UINT length=DragQueryFileW(files,i,NULL,0);
				if (!length || length>=32768) continue;
				Path path(length+1,0);
				if (DragQueryFileW(files,i,path.data(),length+1)!=length) continue;
				path.resize(length);
				paths.push_back(path);
			}
			if (!store.Append(paths)) return false;
			Relayout((int)store.pins.size());
			return true;
		}

		void Palette()
		{
			HIGHCONTRASTW contrast={sizeof(contrast)};
			if (SystemParametersInfoW(SPI_GETHIGHCONTRAST,sizeof(contrast),&contrast,0) && (contrast.dwFlags&HCF_HIGHCONTRASTON))
			{
				canvas=GetSysColor(COLOR_WINDOW);
				border=ink=GetSysColor(COLOR_WINDOWTEXT);
				highlight=GetSysColor(COLOR_HIGHLIGHT);
				return;
			}
			CRegKey key;
			DWORD light=1;
			if (key.Open(HKEY_CURRENT_USER,L"Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize",KEY_QUERY_VALUE)==ERROR_SUCCESS &&
				key.QueryDWORDValue(L"SystemUsesLightTheme",light)!=ERROR_SUCCESS)
				key.QueryDWORDValue(L"AppsUseLightTheme",light);
			canvas=light?RGB(249,249,250):RGB(29,29,32);
			ink=light?RGB(29,29,32):RGB(235,235,239);
			border=light?RGB(205,205,211):RGB(76,76,82);
			auto mix=[](int a,int b) { return (a*3+b)/4; };
			highlight=RGB(mix(GetRValue(canvas),GetRValue(accent)),mix(GetGValue(canvas),GetGValue(accent)),mix(GetBValue(canvas),GetBValue(accent)));
		}

		void LoadIcons()
		{
			Icons visible;
			auto job=std::make_unique<IconJob>();
			job->owner=window;
			for (int i=layout.first;i<layout.first+layout.visible;++i)
			{
				Path path=store.Target(store.pins[i]);
				auto found=std::find_if(icons.begin(),icons.end(),[&](auto &icon){ return icon->path==path; });
				if (found!=icons.end()) visible.push_back(*found);
				else
				{
					auto icon=std::make_shared<Icon>();
					icon->path=path;
					visible.push_back(icon);
					job->pending.push_back(icon);
				}
			}
			icons.swap(visible);
			if (!job->pending.empty() && !testing)
			{
				auto *work=job.release();
				if (!QueueUserWorkItem(IconJob::Run,work,WT_EXECUTEDEFAULT)) delete work;
			}
		}

		RECT Slot(int i) const
		{
			const int x=layout.pad+(layout.vertical?0:i*layout.step);
			const int y=layout.pad+(layout.vertical?i*layout.step:0);
			return {x,y,x+layout.step,y+layout.step};
		}

		void Tooltips()
		{
			if (tooltip) DestroyWindow(tooltip);
			tooltip=CreateWindowExW(WS_EX_TOPMOST,TOOLTIPS_CLASSW,NULL,WS_POPUP|TTS_ALWAYSTIP|TTS_NOPREFIX,
				CW_USEDEFAULT,CW_USEDEFAULT,CW_USEDEFAULT,CW_USEDEFAULT,window,NULL,GetModuleHandle(NULL),NULL);
			if (!tooltip) return;
			tips.clear();
			tips.reserve(layout.Slots());
			for (int i=0;i<layout.Slots();++i)
			{
				int id=layout.Item(i);
				tips.push_back(id>=0?store.pins[id].Label():id==Add?L"Add shortcut or drop desktop icons here":
					id==Next?L"Next shortcuts":L"Previous shortcuts");
				TOOLINFOW tool={sizeof(tool)};
				tool.uFlags=TTF_SUBCLASS;
				tool.hwnd=window;
				tool.uId=i+1;
				tool.rect=Slot(i);
				tool.lpszText=tips.back().data();
				SendMessageW(tooltip,TTM_ADDTOOLW,0,(LPARAM)&tool);
			}
		}

		void Relayout(int offset)
		{
			if (!window) return;
			DpiScope context;
			std::vector<Display> screens;
			EnumDisplayMonitors(NULL,NULL,Enumerate,(LPARAM)&screens);
			if (screens.empty()) return;
			auto screen=&screens.front();
			for (auto &candidate:screens)
			{
				if (device==candidate.info.szDevice) { screen=&candidate; break; }
				if (candidate.info.dwFlags&MONITORINFOF_PRIMARY) screen=&candidate;
			}
			RECT work=screen->info.rcWork;
			if (work.right-work.left<8 || work.bottom-work.top<8) return;
			layout=Arrange(work.left,work.top,work.right,work.bottom,MonitorDpi(screen->monitor),
				flags&DOCK_EDGE_MASK,(int)store.pins.size(),offset);
			hot=down=None;
			if (GetCapture()==window) ReleaseCapture();
			Palette();
			LoadIcons();
			Tooltips();
			int radius=layout.step/2;
			HRGN region=CreateRoundRectRgn(0,0,layout.width+1,layout.height+1,radius,radius);
			if (region && !SetWindowRgn(window,region,FALSE)) DeleteObject(region);
			SetWindowPos(window,HWND_TOPMOST,layout.x,layout.y,layout.width,layout.height,
				SWP_NOACTIVATE|(testing?0:SWP_SHOWWINDOW));
			InvalidateRect(window,NULL,FALSE);
		}

		void Paint(HDC target)
		{
			if (!layout.step) return;
			const int width=layout.width,height=layout.height,step=layout.step;
			HDC dc=CreateCompatibleDC(target);
			HBITMAP bitmap=CreateCompatibleBitmap(target,width,height);
			if (!dc || !bitmap)
			{
				if (dc) DeleteDC(dc);
				if (bitmap) DeleteObject(bitmap);
				return;
			}
			auto previous=SelectObject(dc,bitmap);
			auto oldBrush=SelectObject(dc,GetStockObject(DC_BRUSH));
			auto oldPen=SelectObject(dc,GetStockObject(DC_PEN));
			SetDCBrushColor(dc,canvas);
			RECT full={0,0,width,height};
			FillRect(dc,&full,(HBRUSH)GetStockObject(DC_BRUSH));
			SetDCPenColor(dc,dragOver?accent:border);
			RoundRect(dc,0,0,width,height,step/2,step/2);
			for (int i=0;i<layout.Slots();++i)
			{
				int id=layout.Item(i);
				RECT cell=Slot(i);
				const int x=(cell.left+cell.right)/2,y=(cell.top+cell.bottom)/2;
				const bool active=(dragOver && id==Add) || (!dragOver && id==hot);
				if (active)
				{
					SetDCBrushColor(dc,highlight);
					SetDCPenColor(dc,highlight);
					RoundRect(dc,cell.left,cell.top,cell.right,cell.bottom,step/3,step/3);
				}
				if (id>=0)
				{
					HICON icon=icons[id-layout.first]->image.load();
					if (!icon) icon=LoadIcon(NULL,IDI_APPLICATION);
					const int size=step*(active?81:70)/100;
					DrawIconEx(dc,x-size/2,y-size/2,icon,size,size,0,NULL,DI_NORMAL);
					continue;
				}
				bool disabled=(id==Previous && !layout.first) || (id==Next && layout.first+layout.visible==layout.count);
				HPEN stroke=CreatePen(PS_SOLID,(std::max)(2,step/17),disabled?border:ink);
				auto saved=SelectObject(dc,stroke);
				int span=step/5;
				if (id==Add)
				{
					MoveToEx(dc,x-span,y,NULL); LineTo(dc,x+span+1,y);
					MoveToEx(dc,x,y-span,NULL); LineTo(dc,x,y+span+1);
				}
				else
				{
					int sign=id==Next?1:-1, delta=sign*span/2;
					POINT points[]={{x-delta,y-span},{x+delta,y},{x-delta,y+span}};
					if (layout.vertical)
						for (auto &point:points) point={x+point.y-y,y+point.x-x};
					Polyline(dc,points,3);
				}
				SelectObject(dc,saved);
				DeleteObject(stroke);
			}
			BitBlt(target,0,0,width,height,dc,0,0,SRCCOPY);
			SelectObject(dc,oldBrush);
			SelectObject(dc,oldPen);
			SelectObject(dc,previous);
			DeleteObject(bitmap);
			DeleteDC(dc);
		}

		void Activate(int id)
		{
			if (id==Previous || id==Next)
			{
				int offset=layout.first+(id==Previous?-layout.visible:layout.visible);
				if (offset>=layout.count || (id==Previous && layout.first==0)) return;
				Relayout(offset);
			}
			else if (id==Add)
			{
				std::vector<wchar_t> file(32768);
				OPENFILENAMEW dialog={sizeof(dialog)};
				dialog.hwndOwner=window;
				dialog.lpstrTitle=L"Add to Shortcut Dock";
				dialog.lpstrFilter=L"Shortcuts and applications\0*.lnk;*.url;*.exe\0All files\0*.*\0";
				dialog.lpstrFile=file.data();
				dialog.nMaxFile=(DWORD)file.size();
				dialog.Flags=OFN_FILEMUSTEXIST|OFN_PATHMUSTEXIST|OFN_NOCHANGEDIR|OFN_NODEREFERENCELINKS;
				if (GetOpenFileNameW(&dialog) && window)
				{
					if (store.Append({file.data()})) Relayout((int)store.pins.size());
					else MessageBoxW(window,L"Choose a local item that is not already on the dock.",L"Shortcut Dock",MB_ICONINFORMATION);
				}
			}
			else if (id>=0 && id<(int)store.pins.size())
			{
				// The only launch path. Let the shell honour the shortcut, its
				// working directory, arguments, associations and security prompts.
				Path target=store.Target(store.pins[id]);
				SHELLEXECUTEINFOW execute={sizeof(execute)};
				execute.hwnd=window;
				execute.lpFile=target.c_str();
				execute.nShow=SW_SHOWNORMAL;
				ShellExecuteExW(&execute);
			}
		}

		void Menu(POINT pt)
		{
			POINT local=pt;
			ScreenToClient(window,&local);
			const int id=layout.Hit(local.x,local.y);
			enum { OpenItem=1, Earlier, Later, Remove, Pick, Hide, EdgeBase=10, ScreenBase=20 };
			HMENU menu=CreatePopupMenu();
			if (!menu) return;
			if (id>=0)
			{
				AppendMenuW(menu,MF_STRING,OpenItem,L"Open shortcut");
				AppendMenuW(menu,id==0?MF_GRAYED:MF_STRING,Earlier,layout.vertical?L"Move up":L"Move left");
				AppendMenuW(menu,id+1==layout.count?MF_GRAYED:MF_STRING,Later,layout.vertical?L"Move down":L"Move right");
				AppendMenuW(menu,MF_STRING,Remove,L"Remove from dock");
				AppendMenuW(menu,MF_SEPARATOR,0,NULL);
			}
			AppendMenuW(menu,MF_STRING,Pick,L"Add shortcut...");
			HMENU positions=CreatePopupMenu();
			const wchar_t *edges[]={L"Top",L"Bottom",L"Left",L"Right"};
			for (UINT i=0;i<_countof(edges);++i)
				AppendMenuW(positions,(flags&DOCK_EDGE_MASK)==i?MF_CHECKED:MF_STRING,EdgeBase+i,edges[i]);
			AppendMenuW(menu,MF_POPUP|((flags&DOCK_LOCK_EDGE)?MF_GRAYED:0),(UINT_PTR)positions,L"Position");
			std::vector<Display> screens;
			EnumDisplayMonitors(NULL,NULL,Enumerate,(LPARAM)&screens);
			if (screens.size()>1 || !device.empty())
			{
				HMENU monitors=CreatePopupMenu();
				AppendMenuW(monitors,device.empty()?MF_CHECKED:MF_STRING,ScreenBase,L"Follow primary display");
				for (size_t i=0;i<screens.size();++i)
				{
					const auto &info=screens[i].info;
					const auto &rc=info.rcMonitor;
					Path label=info.szDevice;
					if (label.starts_with(L"\\\\.\\")) label.erase(0,4);
					label+=L"  ("+std::to_wstring(rc.right-rc.left)+L" x "+std::to_wstring(rc.bottom-rc.top)+L")";
					if (info.dwFlags&MONITORINFOF_PRIMARY) label+=L"  Primary";
					AppendMenuW(monitors,device==info.szDevice?MF_CHECKED:MF_STRING,ScreenBase+1+i,label.c_str());
				}
				AppendMenuW(menu,MF_POPUP,(UINT_PTR)monitors,L"Display");
			}
			AppendMenuW(menu,MF_SEPARATOR,0,NULL);
			AppendMenuW(menu,(flags&DOCK_LOCK_SHOW)?MF_GRAYED:MF_STRING,Hide,L"Hide Shortcut Dock");
			SetForegroundWindow(window);
			int command=TrackPopupMenuEx(menu,TPM_RETURNCMD|TPM_RIGHTBUTTON,pt.x,pt.y,window,NULL);
			DestroyMenu(menu);
			if (!window || !command) return;
			PostMessage(window,WM_NULL,0,0);
			if (command==Pick) Activate(Add);
			else if (command==OpenItem) Activate(id);
			else if (command>=Earlier && command<=Remove)
			{
				int destination=command==Remove?-1:id+(command==Earlier?-1:1);
				if (store.MoveOrRemove(id,destination))
					Relayout(destination<0?layout.first:std::clamp(layout.first,destination-layout.visible+1,destination));
			}
			else if (command>=ScreenBase && command<=ScreenBase+(int)screens.size())
			{
				Path name=command==ScreenBase?L"":screens[command-ScreenBase-1].info.szDevice;
				CRegKey reg;
				if (reg.Create(HKEY_CURRENT_USER,store.key.c_str())==ERROR_SUCCESS &&
					reg.SetStringValue(L"Display",name.c_str())==ERROR_SUCCESS)
				{
					device=name;
					Relayout(layout.first);
				}
			}
			else if (command==Hide || (command>=EdgeBase && command<EdgeBase+4))
			{
				if (HWND taskbar=FindWindowW(L"Shell_TrayWnd",NULL))
					PostMessage(taskbar,RegisterWindowMessage(L"OpenShellMenu.StartMenuMsg"),MSG_SHORTCUT_DOCK,
						command==Hide?-1:command-EdgeBase);
			}
		}

		static LRESULT CALLBACK WindowProc(HWND hwnd,UINT msg,WPARAM w,LPARAM l)
		{
			if (msg==WM_NCCREATE)
				SetWindowLongPtr(hwnd,GWLP_USERDATA,(LONG_PTR)((CREATESTRUCT*)l)->lpCreateParams);
			// Shell UI and OLE can pump messages, including a request to hide.
			CComPtr<IDropTarget> lifetime=(Dock*)GetWindowLongPtr(hwnd,GWLP_USERDATA);
			auto self=static_cast<Dock*>(lifetime.p);
			if (self && self->window) return self->Handle(msg,w,l);
			return DefWindowProc(hwnd,msg,w,l);
		}

		LRESULT Handle(UINT msg,WPARAM w,LPARAM l)
		{
			switch (msg)
			{
				case WM_PAINT:
				{
					PAINTSTRUCT paint;
					HDC dc=BeginPaint(window,&paint);
					Paint(dc);
					EndPaint(window,&paint);
					return 0;
				}
				case WM_ERASEBKGND: return 1;
				case WM_MOUSEACTIVATE: return MA_NOACTIVATE;
				case WM_DISPLAYCHANGE: case WM_DPICHANGED: case WM_SETTINGCHANGE: case WM_THEMECHANGED:
					PostMessage(window,Refresh,0,0);
					return 0;
				case Refresh: Relayout(layout.first); return 0;
				case IconsReady: InvalidateRect(window,NULL,FALSE); return 0;
				case WM_DROPFILES:
					AddFiles((HDROP)w);
					DragFinish((HDROP)w);
					return 0;
				case WM_CONTEXTMENU: Menu({GET_X_LPARAM(l),GET_Y_LPARAM(l)}); return 0;
				case WM_MOUSEWHEEL:
					if (layout.paged) Activate(GET_WHEEL_DELTA_WPARAM(w)>0?Previous:Next);
					return 0;
				case WM_MOUSEMOVE: case WM_MOUSELEAVE:
				{
					int id=msg==WM_MOUSELEAVE?None:layout.Hit(GET_X_LPARAM(l),GET_Y_LPARAM(l));
					if (id!=hot)
					{
						hot=id;
						if (hot!=None)
						{
							TRACKMOUSEEVENT track={sizeof(track),TME_LEAVE,window};
							TrackMouseEvent(&track);
						}
						InvalidateRect(window,NULL,FALSE);
					}
					return 0;
				}
				case WM_LBUTTONDOWN:
					down=layout.Hit(GET_X_LPARAM(l),GET_Y_LPARAM(l));
					if (down!=None) SetCapture(window);
					return 0;
				case WM_CAPTURECHANGED: down=None; return 0;
				case WM_LBUTTONUP:
				{
					int start=down,stop=layout.Hit(GET_X_LPARAM(l),GET_Y_LPARAM(l));
					down=None;
					if (GetCapture()==window) ReleaseCapture();
					if (start==stop) Activate(start);
					else if (start>=0 && stop>=0 && store.MoveOrRemove(start,stop)) Relayout(layout.first);
					return 0;
				}
				case WM_CLOSE: return 0; // the controller owns the lifetime
			}
			return DefWindowProc(window,msg,w,l);
		}
	};

	void Configure(UINT flags,COLORREF accent)
	{
		static Dock *active=nullptr;
		if (!(flags&DOCK_SHOW))
		{
			if (active)
			{
				Dock *previous=active;
				active=nullptr;
				previous->Close();
				previous->Release();
			}
			return;
		}
		DpiScope context;
		if (!active)
		{
			active=new Dock;
			if (!active->Open())
			{
				active->Release();
				active=nullptr;
				return;
			}
		}
		active->Apply(flags,accent);
	}

	// Exercise the installed controller with a hidden real OLE target and a Shell
	// multi-selection. The fixture never uses the user's dock key or launches a pin.
	static bool MakeLink(const Path &path)
	{
		wchar_t exe[MAX_PATH]={};
		CComPtr<IShellLinkW> link;
		if (!GetModuleFileNameW(NULL,exe,_countof(exe)) ||
			FAILED(link.CoCreateInstance(CLSID_ShellLink)) || FAILED(link->SetPath(exe)) ||
			FAILED(link->SetArguments(L"--verify-explorer-recovery"))) return false;
		CComQIPtr<IPersistFile> file(link);
		return file && SUCCEEDED(file->Save(path.c_str(),TRUE));
	}

	int Verify()
	{
		for (int edge=Top;edge<=Right;++edge)
		{
			for (int dpi:{96,144,192})
			{
				auto make=[&](int n,int offset=0){return Arrange(-1280,-1000,0,-40,dpi,edge,n,offset);};
				auto empty=make(0),one=make(1),two=make(2),full=make(80,500);
				if (empty.Slots()!=1 || empty.Item(0)!=Add || two.Slots()!=3 ||
					(two.vertical?two.height-one.height:two.width-one.width)!=two.step) return 10;
				if (full.x<-1280 || full.y<-1000 || full.x+full.width>0 || full.y+full.height>-40 ||
					!full.paged || full.Item(0)!=Previous || full.Item(full.Slots()-3)!=79 ||
					full.Item(full.Slots()-2)!=Next || full.Item(full.Slots()-1)!=Add) return 11;
				if ((edge==Top && two.y>=-520) || (edge==Bottom && two.y<=-520) ||
					(edge==Left && two.x>=-640) || (edge==Right && two.x<=-640)) return 12;
			}
		}
		if (Dock::Effect(DROPEFFECT_MOVE)!=DROPEFFECT_NONE || OwnedName(L"..\\source.lnk") ||
			LocalPath(L"relative.lnk") || LocalPath(L"shell:appsFolder")) return 13;

		wchar_t temp[MAX_PATH]={};
		DWORD length=GetTempPathW(_countof(temp),temp);
		Path unique=UniqueName();
		if (!length || length>=_countof(temp) || unique.empty()) return 14;
		Path base=Path(temp)+L"LegionShellDock-"+unique;
		if (!CreateDirectoryW(base.c_str(),NULL)) return 15;
		Path first=base+L"\\First shortcut.lnk",second=base+L"\\Second.lnk";
		DpiScope context;
		Dock *dock=new Dock;
		dock->testing=true;
		auto &store=dock->store;
		store.key=L"Software\\OpenShell\\StartMenu\\DockTest-"+unique;
		store.folder=base+L"\\Copies";
		auto check=[&]() -> int
		{
			if (!MakeLink(first) || !MakeLink(second) || !dock->Open() || !dock->registered) return 16;
			dock->Apply(DOCK_SHOW,RGB(224,63,72));
			auto empty=dock->layout;
			if (IsWindowVisible(dock->window) || empty.Slots()!=1) return 17;

			PIDLIST_ABSOLUTE a=ILCreateFromPathW(first.c_str()),b=ILCreateFromPathW(second.c_str());
			PCIDLIST_ABSOLUTE selection[]={a,b};
			CComPtr<IShellItemArray> items;
			HRESULT hr=a && b?SHCreateShellItemArrayFromIDLists(2,selection,&items):E_FAIL;
			CoTaskMemFree(a);
			CoTaskMemFree(b);
			CComPtr<IDataObject> data;
			if (FAILED(hr) || FAILED(items->BindToHandler(NULL,BHID_DataObject,IID_PPV_ARGS(&data)))) return 18;
			auto drop=[&]()
			{
				DWORD allowed=DROPEFFECT_COPY|DROPEFFECT_MOVE;
				dock->DragEnter(data,0,{},&allowed);
				if (allowed!=DROPEFFECT_COPY) return (DWORD)DROPEFFECT_MOVE;
				dock->Drop(data,0,{},&allowed);
				return allowed;
			};
			if (drop()!=DROPEFFECT_COPY || store.pins.size()!=2 || dock->layout.width!=empty.width+2*empty.step) return 19;
			if (drop()!=DROPEFFECT_NONE || store.pins.size()!=2 || !PathFileExistsW(first.c_str()) ||
				!PathFileExistsW(second.c_str())) return 20;
			data.Release();
			items.Release();
			auto copy=store.Target(store.pins.front());
			if (copy==first || !DeleteFileW(first.c_str()) || !PathFileExistsW(copy.c_str())) return 21;
			CComPtr<IShellLinkW> link;
			if (FAILED(link.CoCreateInstance(CLSID_ShellLink))) return 22;
			CComQIPtr<IPersistFile> file(link);
			wchar_t arguments[128]={};
			if (!file || FAILED(file->Load(copy.c_str(),STGM_READ)) ||
				FAILED(link->GetArguments(arguments,_countof(arguments))) || wcscmp(arguments,L"--verify-explorer-recovery")) return 23;
			file.Release();
			link.Release();
			if (!store.MoveOrRemove(0,1) || !store.Load() || store.pins.size()!=2 || store.Target(store.pins[1])!=copy) return 24;
			if (!store.MoveOrRemove(0,-1) || !PathFileExistsW(second.c_str()) ||
				!store.MoveOrRemove(0,-1) || PathFileExistsW(copy.c_str()) || !store.Load() || !store.pins.empty()) return 25;
			dock->Apply(DOCK_SHOW|Left,RGB(0,80,170));
			if (!dock->layout.vertical || dock->layout.Slots()!=1) return 26;
			return 0;
		};
		int result=check();
		dock->Close();
		for (auto &pin:store.pins) store.Discard(pin);
		RegDeleteKeyW(HKEY_CURRENT_USER,store.key.c_str());
		DeleteFileW(first.c_str());
		DeleteFileW(second.c_str());
		RemoveDirectoryW(store.folder.c_str());
		RemoveDirectoryW(base.c_str());
		dock->Release();
		return result;
	}
}
