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
		PinKind kind=PinKind::Shortcut;
		bool IsShortcut() const { return kind==PinKind::Shortcut; }

		Path Label() const
		{
			if (kind==PinKind::Divider) return L"Divider - drag to move or right-click for options";
			if (kind==PinKind::Spacer) return L"Blank spacer - drag to move or right-click for options";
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
		bool locked=false;

		Path Target(const Pin &pin) const { return pin.copy.empty()?pin.source:folder+L"\\"+pin.copy; }

		bool SafeFolder() const
		{
			DWORD attrs=GetFileAttributesW(folder.c_str());
			return attrs!=INVALID_FILE_ATTRIBUTES && (attrs&FILE_ATTRIBUTE_DIRECTORY) && !(attrs&FILE_ATTRIBUTE_REPARSE_POINT);
		}

		void Discard(const Pin &pin) const
		{
			if (!pin.IsShortcut() || !OwnedName(pin.copy) || !SafeFolder()) return;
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
				// Old records start with an absolute path. An empty path is
				// reserved for the two exact, non-executable section markers.
				if (row==L"|divider") saved.push_back({{}, {}, PinKind::Divider});
				else if (row==L"|spacer") saved.push_back({{}, {}, PinKind::Spacer});
				else
				{
					Pin pin={row.substr(0,split),row.substr(split+1)};
					if (!LocalPath(pin.source) || (!pin.copy.empty() && (!OwnedName(pin.copy) || !IsLink(pin.source)))) return false;
					saved.push_back(pin);
				}
			}
			pins.swap(saved);
			return true;
		}

		bool Commit(std::vector<Pin> &next)
		{
			Path data;
			for (auto &pin:next)
			{
				if (pin.IsShortcut()) data+=pin.source+L"|"+pin.copy;
				else data+=pin.kind==PinKind::Divider?L"|divider":L"|spacer";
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

		bool Insert(const std::vector<Path> &paths,int index)
		{
			if (locked || index<0 || index>(int)pins.size()) return false;
			auto next=pins;
			int end=index;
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
				next.insert(next.begin()+end++,pin);
			}
			if (end==index) return false;
			if (Commit(next)) return true;
			// Only remove the newly copied shortcuts if persistence fails.
			// The older pins can now be on either side of the inserted range.
			for (int i=index;i<end;++i) Discard(next[i]);
			return false;
		}

		bool Append(const std::vector<Path> &paths) { return Insert(paths,(int)pins.size()); }

		bool InsertSeparator(int index,PinKind kind)
		{
			if (locked || index<0 || index>(int)pins.size() || pins.size()>=MaxPins || kind==PinKind::Shortcut) return false;
			auto next=pins;
			next.insert(next.begin()+index,Pin{{},{},kind});
			return Commit(next);
		}

		bool ToggleSeparator(int index)
		{
			if (locked || index<0 || index>=(int)pins.size() || pins[index].IsShortcut()) return false;
			auto next=pins;
			next[index].kind=next[index].kind==PinKind::Divider?PinKind::Spacer:PinKind::Divider;
			return Commit(next);
		}

		bool MoveOrRemove(int index,int destination)
		{
			if (locked || index<0 || index>=(int)pins.size() || index==destination || destination>=(int)pins.size()) return false;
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
		bool registered=false,dragOver=false,testing=false,highContrast=false;
		UINT flags=0;
		int hot=None,down=None,iconSize=StandardIcon,iconFirst=0,opacity=DefaultOpacity;
		bool resizing=false,moving=false;
		POINT dragOrigin={},pressOrigin={};
		int insertAt=None,dropAt=None;
		int preview=StandardIcon,dragOffset=0;
		RECT work={};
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
		STDMETHODIMP DragEnter(IDataObject *data,DWORD,POINTL pt,DWORD *effect) override
		{
			FORMATETC format={CF_HDROP,NULL,DVASPECT_CONTENT,-1,TYMED_HGLOBAL};
			dragOver=window && data && data->QueryGetData(&format)==S_OK;
			*effect=UpdateDrop(pt,*effect);
			if (window) InvalidateRect(window,NULL,FALSE);
			return S_OK;
		}
		STDMETHODIMP DragOver(DWORD,POINTL pt,DWORD *effect) override
		{
			*effect=UpdateDrop(pt,*effect);
			return S_OK;
		}
		STDMETHODIMP DragLeave() override
		{
			dragOver=false;
			dropAt=None;
			if (window) InvalidateRect(window,NULL,FALSE);
			return S_OK;
		}
		STDMETHODIMP Drop(IDataObject *data,DWORD,POINTL pt,DWORD *effect) override
		{
			// Recompute from the final screen position rather than trusting
			// the last hover event (a quick release may have moved further).
			const DWORD chosen=UpdateDrop(pt,*effect);
			const int boundary=dropAt;
			*effect=DROPEFFECT_NONE;
			DragLeave();
			FORMATETC format={CF_HDROP,NULL,DVASPECT_CONTENT,-1,TYMED_HGLOBAL};
			STGMEDIUM medium={};
			if (chosen && data && SUCCEEDED(data->GetData(&format,&medium)))
			{
				if (medium.tymed==TYMED_HGLOBAL && medium.hGlobal && window &&
					AddFiles((HDROP)medium.hGlobal,boundary)) *effect=chosen;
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
			window=CreateWindowExW(WS_EX_TOOLWINDOW|WS_EX_NOACTIVATE,ClassName,L"LegionShell Shortcut Dock",
				WS_POPUP,0,0,1,1,NULL,NULL,wc.hInstance,this);
			if (!window) return false;
			registered=SUCCEEDED(RegisterDragDrop(window,this));
			if (!registered) DragAcceptFiles(window,TRUE);
			return true;
		}

		void Close()
		{
			resizing=false;
			ResetPress();
			if (window && GetCapture()==window) ReleaseCapture();
			if (registered) RevokeDragDrop(window);
			if (window) DestroyWindow(window);
			window=nullptr;
		}

		void Apply(UINT options,UINT appearance)
		{
			flags=LOWORD(options);
			store.locked=(flags&DOCK_CONTENTS_LOCKED)!=0;
			const int requested=HIWORD(options);
			iconSize=requested?std::clamp(requested,MinIcon,MaxIcon):StandardIcon;
			accent=appearance&0xffffff;
			opacity=ReadOpacity(appearance);
			// Change bands once. Subsequent layout, theme and page changes
			// must leave a covered dock behind the user's open applications.
			const bool topmost=(flags&DOCK_TOPMOST)!=0;
			if (topmost!=((GetWindowLongPtr(window,GWL_EXSTYLE)&WS_EX_TOPMOST)!=0))
				SetWindowPos(window,topmost?HWND_TOPMOST:HWND_NOTOPMOST,0,0,0,0,SWP_NOMOVE|SWP_NOSIZE|SWP_NOACTIVATE);
			Relayout(layout.first);
		}

	private:
		DWORD UpdateDrop(POINTL screen,DWORD offered)
		{
			DpiScope context;
			POINT pt={screen.x,screen.y};
			const DWORD chosen=window && dragOver && !store.locked?Effect(offered):DROPEFFECT_NONE;
			const int boundary=chosen && ScreenToClient(window,&pt)?layout.DropBoundary(pt.x,pt.y):None;
			if (boundary!=dropAt)
			{
				dropAt=boundary;
				if (window) InvalidateRect(window,NULL,FALSE);
			}
			return boundary>=0?chosen:DROPEFFECT_NONE;
		}

		bool AddFiles(HDROP files,int boundary)
		{
			if (store.locked || boundary<0 || boundary>(int)store.pins.size()) return false;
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
			if (!store.Insert(paths,boundary)) return false;
			Relayout(layout.first,boundary);
			return true;
		}

		void Palette()
		{
			HIGHCONTRASTW contrast={sizeof(contrast)};
			highContrast=SystemParametersInfoW(SPI_GETHIGHCONTRAST,sizeof(contrast),&contrast,0) && (contrast.dwFlags&HCF_HIGHCONTRASTON);
			if (highContrast)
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

		void ApplyOpacity()
		{
			const BYTE alpha=(BYTE)OpacityAlpha(opacity,highContrast);
			const LONG_PTR style=GetWindowLongPtr(window,GWL_EXSTYLE);
			if (alpha<255)
			{
				if (!(style&WS_EX_LAYERED))
					SetWindowLongPtr(window,GWL_EXSTYLE,style|WS_EX_LAYERED);
				BYTE previous=0;
				DWORD mode=0;
				if ((style&WS_EX_LAYERED) && GetLayeredWindowAttributes(window,NULL,&previous,&mode) &&
					mode==LWA_ALPHA && previous==alpha) return;
				// A constant nonzero alpha retains input for the entire dock.
				// If compositing fails, fall back to an opaque usable window.
				if (SetLayeredWindowAttributes(window,0,alpha,LWA_ALPHA)) return;
			}
			const LONG_PTR current=GetWindowLongPtr(window,GWL_EXSTYLE);
			if (current&WS_EX_LAYERED)
			{
				SetWindowLongPtr(window,GWL_EXSTYLE,current&~(LONG_PTR)WS_EX_LAYERED);
				RedrawWindow(window,NULL,NULL,RDW_INVALIDATE|RDW_FRAME|RDW_ALLCHILDREN);
			}
		}

		void LoadIcons()
		{
			Icons visible;
			auto job=std::make_unique<IconJob>();
			job->owner=window;
			for (int i=layout.first;i<layout.first+layout.visible;++i)
			{
				if (!store.pins[i].IsShortcut()) { visible.emplace_back(); continue; }
				Path path=store.Target(store.pins[i]);
				auto found=std::find_if(icons.begin(),icons.end(),[&](auto &icon){ return icon && icon->path==path; });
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
			iconFirst=layout.first;
			if (!job->pending.empty() && !testing)
			{
				auto *work=job.release();
				if (!QueueUserWorkItem(IconJob::Run,work,WT_EXECUTEDEFAULT)) delete work;
			}
		}

		RECT Slot(int i) const
		{
			const int start=layout.pad+layout.Begin(i),end=layout.pad+layout.ends[i];
			if (layout.vertical) return {layout.pad,start,layout.width-layout.pad,end};
			return {start,layout.pad,end,layout.height-layout.pad};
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
				tips.push_back(id>=0?store.pins[id].Label():id==Add?(store.locked?L"Dock locked - right-click to unlock":L"Add shortcut or drop desktop icons here"):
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

		Layout ArrangePins(int dpi,int offset,int size) const
		{
			return Arrange(work.left,work.top,work.right,work.bottom,dpi,flags&DOCK_EDGE_MASK,
				(int)store.pins.size(),offset,size,[&](int i){return store.pins[i].kind;});
		}

		void Relayout(int offset,int reveal=-1)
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
			work=screen->info.rcWork;
			if (work.right-work.left<8 || work.bottom-work.top<8) return;
			const int dpi=MonitorDpi(screen->monitor);
			layout=ArrangePins(dpi,offset,iconSize);
			if (reveal>=0 && (reveal<layout.first || reveal>=layout.first+layout.visible))
				layout=ArrangePins(dpi,reveal,iconSize);
			resizing=false;
			ResetPress();
			dropAt=None;
			hot=None;
			if (GetCapture()==window) ReleaseCapture();
			Palette();
			ApplyOpacity();
			LoadIcons();
			Tooltips();
			Place();
		}

		void Place()
		{
			int radius=layout.step/2;
			HRGN region=(flags&DOCK_SQUARE_CORNERS)?CreateRectRgn(0,0,layout.width,layout.height):
				CreateRoundRectRgn(0,0,layout.width+1,layout.height+1,radius,radius);
			if (region && !SetWindowRgn(window,region,FALSE)) DeleteObject(region);
			SetWindowPos(window,NULL,layout.x,layout.y,layout.width,layout.height,
				SWP_NOACTIVATE|SWP_NOZORDER|(testing?0:SWP_SHOWWINDOW));
			InvalidateRect(window,NULL,FALSE);
		}

		bool Request(TMenuMsgParam preference,int value) const
		{
			// The installed test uses its own hidden window as the receiver.
			HWND taskbar=testing?window:FindWindowW(L"Shell_TrayWnd",NULL);
			return taskbar && PostMessage(taskbar,RegisterWindowMessage(L"OpenShellMenu.StartMenuMsg"),preference,value);
		}

		int Hit(POINT pt) const
		{
			if (!(flags&DOCK_LOCK_SIZE) && layout.OnGrip(pt.x,pt.y)) return Grip;
			return layout.Hit(pt.x,pt.y);
		}

		void ResizeCursor() const
		{
			SetCursor(LoadCursor(NULL,layout.vertical?IDC_SIZEWE:IDC_SIZENS));
		}

		void ResetPress()
		{
			down=None;
			insertAt=None;
			if (moving)
			{
				moving=false;
				hot=None;
				if (tooltip) SendMessage(tooltip,TTM_ACTIVATE,TRUE,0);
				if (window) InvalidateRect(window,NULL,FALSE);
			}
		}

		void CancelPress()
		{
			ResetPress();
			if (window && GetCapture()==window) ReleaseCapture();
		}

		void UpdateMove(POINT pt)
		{
			if (down<0 || GetCapture()!=window) return;
			const bool starting=!moving;
			if (starting)
			{
				if ((std::max)(std::abs(pt.x-pressOrigin.x),std::abs(pt.y-pressOrigin.y))<Scale(4,layout.dpi)) return;
				moving=true;
				hot=down;
				if (tooltip) SendMessage(tooltip,TTM_ACTIVATE,FALSE,0);
				// Capture beyond the exposed dock only during the user's drag.
				if (!testing) SetForegroundWindow(window);
				if (GetCapture()!=window) { ResetPress(); return; }
			}
			int boundary=store.locked?None:layout.InsertionBoundary(pt.x,pt.y,down);
			if (MoveDestination(down,boundary,layout.count)==None) boundary=None;
			if (starting || boundary!=insertAt)
			{
				insertAt=boundary;
				InvalidateRect(window,NULL,FALSE);
			}
		}

		void MovePage(int id,POINT screen)
		{
			int offset=id==Previous?layout.previous:layout.first+layout.visible;
			if (offset>=layout.count || (id==Previous && layout.first==0)) return;
			// Only reconfigure the visible page. Keep the original drag index,
			// capture and saved order until the button is released.
			layout=ArrangePins(layout.dpi,offset,iconSize);
			insertAt=None;
			LoadIcons();
			Tooltips();
			if (tooltip) SendMessage(tooltip,TTM_ACTIVATE,FALSE,0);
			Place();
			if (ScreenToClient(window,&screen)) UpdateMove(screen);
		}

		void BeginResize(POINT pt)
		{
			// Capture outside the non-activating tool window for this gesture
			// only. Screen coordinates stay stable while the dock re-centres.
			if (!ClientToScreen(window,&pt)) return;
			if (!testing) SetForegroundWindow(window);
			SetCapture(window);
			if (GetCapture()!=window) return;
			dragOrigin=pt;
			dragOffset=layout.first;
			preview=iconSize;
			resizing=true;
			down=None;
			hot=Grip;
			if (tooltip) SendMessage(tooltip,TTM_ACTIVATE,FALSE,0);
			if (!testing) ResizeCursor();
			InvalidateRect(window,NULL,FALSE);
		}

		void PreviewResize(POINT pt)
		{
			if (!ClientToScreen(window,&pt)) return;
			int size=DragSize(iconSize,layout.dpi,layout.edge,pt.x-dragOrigin.x,pt.y-dragOrigin.y);
			if (preview==size) return;
			preview=size;
			// No monitor enumeration, shell icon lookups, tooltip rebuilds
			// or registry writes on the mouse-move path.
			layout=ArrangePins(layout.dpi,dragOffset,preview);
			Place();
		}

		void EndResize(bool commit)
		{
			if (!resizing) return;
			resizing=false;
			if (commit && preview!=iconSize && Request(MSG_DOCK_ICON_SIZE,preview)) iconSize=preview;
			Relayout(dragOffset);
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
			SetDCPenColor(dc,dropAt>=0?accent:border);
			if (flags&DOCK_SQUARE_CORNERS) Rectangle(dc,0,0,width,height);
			else RoundRect(dc,0,0,width,height,step/2,step/2);
			for (int i=0;i<layout.Slots();++i)
			{
				int id=layout.Item(i);
				RECT cell=Slot(i);
				const int x=(cell.left+cell.right)/2,y=(cell.top+cell.bottom)/2;
				const bool active=(dropAt==layout.count && id==Add &&
					dropAt>layout.first+layout.visible) || (!dragOver && id==hot && !(store.locked && id==Add));
				if (active)
				{
					SetDCBrushColor(dc,highlight);
					SetDCPenColor(dc,highlight);
					if (flags&DOCK_SQUARE_CORNERS) Rectangle(dc,cell.left,cell.top,cell.right,cell.bottom);
					else RoundRect(dc,cell.left,cell.top,cell.right,cell.bottom,step/3,step/3);
				}
				if (id>=0 && !store.pins[id].IsShortcut())
				{
					// Blank gaps are discoverable on hover without adding a
					// permanent mark. Lines run across the dock on all four edges.
					if (store.pins[id].kind==PinKind::Divider)
					{
						const int half=(std::max)(1,layout.icon*3/8);
						const int pen=(std::max)(1,Scale(1,layout.dpi));
						RECT bar=layout.vertical?RECT{x-half,y-pen/2,x+half,y-pen/2+pen}:
							RECT{x-pen/2,y-half,x-pen/2+pen,y+half};
						SetDCBrushColor(dc,active?ink:RGB((GetRValue(ink)+GetRValue(canvas))/2,
							(GetGValue(ink)+GetGValue(canvas))/2,(GetBValue(ink)+GetBValue(canvas))/2));
						FillRect(dc,&bar,(HBRUSH)GetStockObject(DC_BRUSH));
					}
					continue;
				}
				if (id>=0)
				{
					// A resize preview can temporarily reveal uncached pins.
					const int index=id-iconFirst;
					HICON icon=index>=0 && index<(int)icons.size() && icons[index]?icons[index]->image.load():NULL;
					if (!icon) icon=LoadIcon(NULL,IDI_APPLICATION);
					const int size=active?(std::min)(layout.icon+Scale(5,layout.dpi),step):layout.icon;
					DrawIconEx(dc,x-size/2,y-size/2,icon,size,size,0,NULL,DI_NORMAL);
					continue;
				}
				bool disabled=(id==Previous && !layout.first) || (id==Next && layout.first+layout.visible==layout.count);
				if (id==Add)
				{
					const auto glyph=PlusGlyph(layout.icon,layout.dpi);
					const RECT horizontal={x-glyph.before-glyph.arm,y-glyph.before,x+glyph.after+glyph.arm,y+glyph.after};
					const RECT vertical={x-glyph.before,y-glyph.before-glyph.arm,x+glyph.after,y+glyph.after+glyph.arm};
					SetDCBrushColor(dc,store.locked?border:ink);
					FillRect(dc,&horizontal,(HBRUSH)GetStockObject(DC_BRUSH));
					FillRect(dc,&vertical,(HBRUSH)GetStockObject(DC_BRUSH));
				}
				else
				{
					HPEN stroke=CreatePen(PS_SOLID,(std::max)(2,step/17),disabled?border:ink);
					auto saved=SelectObject(dc,stroke);
					int span=step/5;
					int sign=id==Next?1:-1, delta=sign*span/2;
					POINT points[]={{x-delta,y-span},{x+delta,y},{x-delta,y+span}};
					if (layout.vertical)
						for (auto &point:points) point={x+point.y-y,y+point.x-x};
					Polyline(dc,points,3);
					SelectObject(dc,saved);
					DeleteObject(stroke);
				}
			}
			const int marker=dragOver?dropAt:(moving?insertAt:None);
			if (marker>=0)
			{
				const int position=layout.InsertionPixel(marker);
				if (position!=None)
				{
					int line=(std::max)(1,Scale(3,layout.dpi)),half=(std::max)(1,layout.icon*2/5);
					RECT mark=layout.vertical?RECT{width/2-half,position-line/2,width/2+half,position-line/2+line}:
						RECT{position-line/2,height/2-half,position-line/2+line,height/2+half};
					SetDCBrushColor(dc,ink);
					FillRect(dc,&mark,(HBRUSH)GetStockObject(DC_BRUSH));
				}
			}
			if (!(flags&DOCK_LOCK_SIZE) && layout.pad>=2)
			{
				const bool active=resizing || hot==Grip;
				const int half=(std::min)(Scale(active?19:13,layout.dpi),step/3);
				const int line=(std::max)(1,layout.pad/2);
				const int inset=layout.pad-line;
				int x=width/2-half,y=height/2-half;
				if (layout.vertical) x=layout.edge==Left?width-inset-line:inset;
				else y=layout.edge==Top?height-inset-line:inset;
				COLORREF colour=active?accent:border;
				SetDCPenColor(dc,colour);
				SetDCBrushColor(dc,colour);
				RoundRect(dc,x,y,x+(layout.vertical?line:2*half),y+(layout.vertical?2*half:line),line,line);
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
				int offset=id==Previous?layout.previous:layout.first+layout.visible;
				if (offset>=layout.count || (id==Previous && layout.first==0)) return;
				Relayout(offset);
			}
			else if (id==Add)
			{
				if (store.locked) return;
				std::vector<wchar_t> file(32768);
				OPENFILENAMEW dialog={sizeof(dialog)};
				dialog.hwndOwner=window;
				dialog.lpstrTitle=L"Add to Shortcut Dock";
				dialog.lpstrFilter=L"Shortcuts and applications\0*.lnk;*.url;*.exe\0All files\0*.*\0";
				dialog.lpstrFile=file.data();
				dialog.nMaxFile=(DWORD)file.size();
				dialog.Flags=OFN_FILEMUSTEXIST|OFN_PATHMUSTEXIST|OFN_NOCHANGEDIR|OFN_NODEREFERENCELINKS;
				if (GetOpenFileNameW(&dialog) && window && !store.locked)
				{
					if (store.Append({file.data()})) Relayout((int)store.pins.size());
					else MessageBoxW(window,L"Choose a local item that is not already on the dock.",L"Shortcut Dock",MB_ICONINFORMATION);
				}
			}
			else if (id>=0 && id<(int)store.pins.size() && store.pins[id].IsShortcut())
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
			const int id=Hit(local);
			enum { OpenItem=1, Earlier, Later, Remove, Pick, Hide, ToggleTop, AddDivider, AddSpacer,
				EdgeBase=10, SizeBase=14, ChangeSeparator=19, OpacityBase=20, CornersBase=30, ToggleLock=32, ScreenBase=1000 };
			constexpr int sizes[]={MinIcon,CompactIcon,StandardIcon,LargeIcon,MaxIcon};
			constexpr int opacities[]={MinOpacity,40,60,75,85,90,DefaultOpacity};
			const wchar_t *names[]={L"Small (16 px)",L"Compact (20 px)",L"Standard (32 px)",L"Large (48 px)",L"Extra large (64 px)"};
			HMENU menu=CreatePopupMenu();
			if (!menu) return;
			if (id>=0)
			{
				if (store.pins[id].IsShortcut())
					AppendMenuW(menu,MF_STRING,OpenItem,L"Open shortcut");
				else
					AppendMenuW(menu,store.locked?MF_GRAYED:MF_STRING,ChangeSeparator,store.pins[id].kind==PinKind::Divider?
						L"Change to blank spacer":L"Change to divider line");
				AppendMenuW(menu,store.locked || id==0?MF_GRAYED:MF_STRING,Earlier,layout.vertical?L"Move up":L"Move left");
				AppendMenuW(menu,store.locked || id+1==layout.count?MF_GRAYED:MF_STRING,Later,layout.vertical?L"Move down":L"Move right");
				AppendMenuW(menu,store.locked?MF_GRAYED:MF_STRING,Remove,L"Remove from dock");
				AppendMenuW(menu,MF_SEPARATOR,0,NULL);
			}
			AppendMenuW(menu,store.locked?MF_GRAYED:MF_STRING,Pick,L"Add shortcut...");
			const UINT addFlags=!store.locked && store.pins.size()<MaxPins?MF_STRING:MF_GRAYED;
			AppendMenuW(menu,addFlags,AddDivider,id>=0?L"Add divider after this item":L"Add divider");
			AppendMenuW(menu,addFlags,AddSpacer,id>=0?L"Add blank spacer after this item":L"Add blank spacer");
			HMENU sizing=CreatePopupMenu();
			for (int i=0;i<(int)_countof(sizes);++i)
				AppendMenuW(sizing,iconSize==sizes[i]?MF_CHECKED:MF_STRING,SizeBase+i,names[i]);
			Path sizeLabel=L"Size ("+std::to_wstring(iconSize)+L" px)";
			AppendMenuW(menu,MF_POPUP|((flags&DOCK_LOCK_SIZE)?MF_GRAYED:0),(UINT_PTR)sizing,sizeLabel.c_str());
			AppendMenuW(menu,((flags&DOCK_TOPMOST)?MF_CHECKED:0)|((flags&DOCK_LOCK_TOPMOST)?MF_GRAYED:0),ToggleTop,L"Always on top");
			AppendMenuW(menu,(store.locked?MF_CHECKED:0)|((flags&DOCK_LOCK_CONTENTS_SETTING)?MF_GRAYED:0),ToggleLock,L"Lock dock");
			HMENU opacityMenu=CreatePopupMenu();
			if (opacityMenu)
			{
				for (int i=0;i<(int)_countof(opacities);++i)
				{
					Path label=std::to_wstring(opacities[i])+L"%";
					AppendMenuW(opacityMenu,opacity==opacities[i]?MF_CHECKED:MF_STRING,OpacityBase+i,label.c_str());
				}
				Path label=L"Opacity ("+std::to_wstring(opacity)+L"%)";
				if (!AppendMenuW(menu,MF_POPUP|((flags&DOCK_LOCK_OPACITY)?MF_GRAYED:0),(UINT_PTR)opacityMenu,label.c_str()))
					DestroyMenu(opacityMenu);
			}
			HMENU cornersMenu=CreatePopupMenu();
			if (cornersMenu)
			{
				AppendMenuW(cornersMenu,(flags&DOCK_SQUARE_CORNERS)?MF_STRING:MF_CHECKED,CornersBase,L"Rounded");
				AppendMenuW(cornersMenu,(flags&DOCK_SQUARE_CORNERS)?MF_CHECKED:MF_STRING,CornersBase+1,L"Square");
				if (!AppendMenuW(menu,MF_POPUP|((flags&DOCK_LOCK_CORNERS)?MF_GRAYED:0),(UINT_PTR)cornersMenu,L"Corner style"))
					DestroyMenu(cornersMenu);
			}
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
			else if (command==AddDivider || command==AddSpacer)
			{
				const int index=id>=0?id+1:(int)store.pins.size();
				if (store.InsertSeparator(index,command==AddDivider?PinKind::Divider:PinKind::Spacer))
					Relayout(layout.first,index);
			}
			else if (command==ChangeSeparator)
			{
				if (store.ToggleSeparator(id)) Relayout(layout.first,id);
			}
			else if (command>=Earlier && command<=Remove)
			{
				int destination=command==Remove?-1:id+(command==Earlier?-1:1);
				if (store.MoveOrRemove(id,destination))
					Relayout(layout.first,destination);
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
			else if (command>=OpacityBase && command<OpacityBase+(int)_countof(opacities))
			{
				if (!(flags&DOCK_LOCK_OPACITY)) Request(MSG_DOCK_OPACITY,opacities[command-OpacityBase]);
			}
			else if (command==CornersBase || command==CornersBase+1)
			{
				if (!(flags&DOCK_LOCK_CORNERS)) Request(MSG_DOCK_CORNERS,command-CornersBase);
			}
			else if (command==ToggleTop) Request(MSG_DOCK_TOPMOST,(flags&DOCK_TOPMOST)?0:1);
			else if (command==ToggleLock && !(flags&DOCK_LOCK_CONTENTS_SETTING)) Request(MSG_DOCK_CONTENTS_LOCKED,store.locked?0:1);
			else if (command>=SizeBase && command<SizeBase+(int)_countof(sizes))
				Request(MSG_DOCK_ICON_SIZE,sizes[command-SizeBase]);
			else if (command==Hide || (command>=EdgeBase && command<EdgeBase+4))
				Request(MSG_SHORTCUT_DOCK,command==Hide?-1:command-EdgeBase);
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
			POINT pt={GET_X_LPARAM(l),GET_Y_LPARAM(l)};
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
				{
					// Legacy file-drop fallback also honours the drop point.
					POINT location={};
					HDROP files=(HDROP)w;
					if (DragQueryPoint(files,&location))
						AddFiles(files,layout.DropBoundary(location.x,location.y));
					DragFinish(files);
					return 0;
				}
				case WM_SETCURSOR:
					if (resizing || (LOWORD(l)==HTCLIENT && GetCursorPos(&pt) && ScreenToClient(window,&pt) && Hit(pt)==Grip))
					{
						ResizeCursor();
						return TRUE;
					}
					break;
				case WM_KEYDOWN:
					if (w==VK_ESCAPE)
					{
						if (resizing) { EndResize(false); return 0; }
						if (down!=None || moving) { CancelPress(); return 0; }
					}
					break;
				case WM_CANCELMODE:
					if (resizing) EndResize(false);
					else CancelPress();
					break;
				case WM_CONTEXTMENU:
					if (resizing) EndResize(false);
					else if (moving) CancelPress();
					else Menu(pt);
					return 0;
				case WM_MOUSEWHEEL:
					if (!resizing && layout.paged)
					{
						int id=GET_WHEEL_DELTA_WPARAM(w)>0?Previous:Next;
						if (moving) MovePage(id,pt);
						else Activate(id);
					}
					return 0;
				case WM_MOUSEMOVE: case WM_MOUSELEAVE:
				{
					if (resizing)
					{
						if (msg==WM_MOUSEMOVE) PreviewResize(pt);
						return 0;
					}
					if (msg==WM_MOUSEMOVE && down>=0 && (w&MK_LBUTTON)) UpdateMove(pt);
					if (moving) return 0;
					int id=msg==WM_MOUSELEAVE?None:Hit(pt);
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
					ResetPress();
					down=Hit(pt);
					pressOrigin=pt;
					if (down==Grip) BeginResize(pt);
					else if (down!=None)
					{
						SetCapture(window);
						if (GetCapture()!=window) ResetPress();
					}
					return 0;
				case WM_CAPTURECHANGED:
					ResetPress();
					EndResize(false);
					return 0;
				case WM_LBUTTONUP:
				{
					if (resizing)
					{
						PreviewResize(pt);
						EndResize(true);
						return 0;
					}
					// Also handle a quick press-and-release with no intermediate
					// move message. Once a drag begins, it never launches a pin.
					if (down>=0) UpdateMove(pt);
					const int start=down,stop=Hit(pt);
					const bool dragged=moving;
					const int destination=MoveDestination(start,insertAt,layout.count);
					CancelPress();
					if (dragged)
					{
						if (destination>=0 && store.MoveOrRemove(start,destination))
							Relayout(layout.first,destination);
					}
					else if (start!=None && start==stop) Activate(start);
					return 0;
				}
				case WM_CLOSE: return 0; // the controller owns the lifetime
			}
			return DefWindowProc(window,msg,w,l);
		}
	};

	void Configure(UINT flags,UINT appearance)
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
		active->Apply(flags,appearance);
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
				auto boundary=[](const Layout &l,int slot,int quarter)
				{
					const int start=l.Begin(slot),end=l.ends[slot];
					const int pos=l.pad+start+(end-start)*quarter/4;
					return l.DropBoundary(l.vertical?l.width/2:pos,l.vertical?pos:l.height/2);
				};
				if (boundary(empty,0,2)!=0 || boundary(two,0,1)!=0 || boundary(two,0,3)!=1 ||
					boundary(two,1,1)!=1 || boundary(two,1,3)!=2 || boundary(two,2,2)!=2 ||
					two.DropBoundary(-1,0)!=None || two.DropBoundary(two.width,0)!=None ||
					two.DropBoundary(0,two.height)!=None) return 55;
				// Mixed-width pages must not skip a shortcut in either direction.
				auto mixed=[&](int offset)
				{
					return Arrange(-1280,-1000,0,-40,dpi,edge,100,offset,StandardIcon,[](int i)
					{
						return i%5==1?PinKind::Divider:i%5==3?PinKind::Spacer:PinKind::Shortcut;
					});
				};
				auto page=mixed(0);
				if (!page.paged || boundary(page,0,2)!=page.first ||
					boundary(page,page.Slots()-2,2)!=page.first+page.visible ||
					boundary(page,page.Slots()-1,2)!=page.count) return 56;
				if (page.visible<4 || boundary(page,2,1)!=1 || boundary(page,2,3)!=2 ||
					boundary(page,4,1)!=3 || boundary(page,4,3)!=4) return 57;
				while (page.first+page.visible<page.count)
				{
					auto next=mixed(page.first+page.visible);
					if (next.first<=page.first || next.first>page.first+page.visible) return 38;
					page=next;
				}
				while (page.first)
				{
					auto prev=mixed(page.previous);
					if (prev.first>=page.first || prev.first+prev.visible<page.first) return 39;
					page=prev;
				}
				auto compact=Arrange(-1280,-1000,0,-40,dpi,edge,2,0,CompactIcon);
				if (compact.width>=two.width || compact.height>=two.height ||
					compact.icon!=Scale(CompactIcon,dpi) || two.step!=Scale(46,dpi)) return 27;
				for (int size:{MinIcon,CompactIcon,25,StandardIcon,LargeIcon,MaxIcon})
				{
					auto dock=Arrange(-1280,-1000,0,-40,dpi,edge,2,0,size);
					const int grip=GripDepth(dpi);
					if (dock.Thickness()!=Scale(size,dpi)+2*grip || dock.step!=Cell(size,dpi)) return 36;
					auto hit=[&](int distance)
					{
						int x=edge==Left?dock.width-1-distance:edge==Right?distance:dock.width/2;
						int y=edge==Top?dock.height-1-distance:edge==Bottom?distance:dock.height/2;
						return dock.OnGrip(x,y);
					};
					if (!hit(grip-1) || hit(grip)) return 37;
				}
				int x=edge==Left?two.width-1:edge==Right?0:two.width/2;
				int y=edge==Top?two.height-1:edge==Bottom?0:two.height/2;
				if (!two.OnGrip(x,y) || two.OnGrip(two.width-1-x,two.height-1-y)) return 28;
				auto drag=[&](int pixels)
				{
					return DragSize(StandardIcon,dpi,edge,edge==Left?pixels:edge==Right?-pixels:0,
						edge==Top?pixels:edge==Bottom?-pixels:0);
				};
				if (drag(compact.Thickness()-two.Thickness())!=CompactIcon || drag(0)!=StandardIcon ||
					drag(-500)!=MinIcon || drag(500)!=MaxIcon) return 29;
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
		Path third=base+L"\\Third.lnk",fourth=base+L"\\Fourth.lnk";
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
				const RECT add=dock->Slot(dock->layout.Slots()-1);
				POINT point={(add.left+add.right)/2,(add.top+add.bottom)/2};
				if (!ClientToScreen(dock->window,&point)) return (DWORD)DROPEFFECT_MOVE;
				const POINTL screen={point.x,point.y};
				dock->DragEnter(data,0,screen,&allowed);
				if (allowed!=DROPEFFECT_COPY || dock->dropAt!=(int)store.pins.size()) return (DWORD)DROPEFFECT_MOVE;
				dock->Drop(data,0,screen,&allowed);
				return allowed;
			};
			if (drop()!=DROPEFFECT_COPY || store.pins.size()!=2 || dock->layout.width!=empty.width+2*empty.step) return 19;
			if (drop()!=DROPEFFECT_NONE || store.pins.size()!=2 || !PathFileExistsW(first.c_str()) ||
				!PathFileExistsW(second.c_str())) return 20;
			data.Release();
			items.Release();

			// Start with the original two-link format, round-trip both section
			// styles, and verify that neither marker can resolve to a file.
			const auto firstTarget=store.Target(store.pins[0]),secondTarget=store.Target(store.pins[1]);
			if (!store.Load() || store.pins.size()!=2 ||
				!store.InsertSeparator(1,PinKind::Divider) || !store.InsertSeparator(2,PinKind::Spacer) ||
				!store.Load() || store.pins.size()!=4 || store.pins[1].kind!=PinKind::Divider ||
				store.pins[2].kind!=PinKind::Spacer || !store.Target(store.pins[1]).empty() ||
				!store.Target(store.pins[2]).empty() || store.ToggleSeparator(0)) return 40;
			for (int edge=Top;edge<=Right;++edge)
			{
				dock->Apply(MAKELONG(DOCK_SHOW|edge,CompactIcon),RGB(224,63,72));
				if (dock->icons.size()!=4 || dock->icons[1] || dock->icons[2]) return 41;
				for (int i=0;i<4;++i)
				{
					RECT slot=dock->Slot(i);
					POINT centre={(slot.left+slot.right)/2,(slot.top+slot.bottom)/2};
					if (dock->Hit(centre)!=i) return 42;
				}
				auto point=[&](int i,int quarter)
				{
					RECT cell=dock->Slot(i);
					return dock->layout.vertical?POINT{(cell.left+cell.right)/2,cell.top+(cell.bottom-cell.top)*quarter/4}:
						POINT{cell.left+(cell.right-cell.left)*quarter/4,(cell.top+cell.bottom)/2};
				};
				auto send=[&](UINT msg,POINT p)
				{
					SendMessage(dock->window,msg,msg==WM_LBUTTONUP?0:MK_LBUTTON,MAKELPARAM(p.x,p.y));
				};
				// Move the first pin beyond the last icon (over the add area).
				send(WM_LBUTTONDOWN,point(0,2));
				send(WM_MOUSEMOVE,point(4,2));
				if (!dock->moving || dock->insertAt!=4 || store.Target(store.pins[0])!=firstTarget) return 48;
				send(WM_LBUTTONUP,point(4,2));
				if (dock->moving || GetCapture()==dock->window || !store.Load() ||
					store.Target(store.pins[3])!=firstTarget || store.Target(store.pins[2])!=secondTarget) return 49;
				// Move it back just before the first divider with the marker.
				send(WM_LBUTTONDOWN,point(3,2));
				send(WM_MOUSEMOVE,point(0,1));
				if (!dock->moving || dock->insertAt!=0) return 50;
				send(WM_LBUTTONUP,point(0,1));
				if (!store.Load() || store.Target(store.pins[0])!=firstTarget ||
					store.pins[1].kind!=PinKind::Divider || store.pins[2].kind!=PinKind::Spacer ||
					store.Target(store.pins[3])!=secondTarget) return 51;
				// Escape and dropping away from the dock cannot change the
				// saved order or activate a shortcut.
				send(WM_LBUTTONDOWN,point(0,2));
				send(WM_MOUSEMOVE,point(3,3));
				SendMessage(dock->window,WM_KEYDOWN,VK_ESCAPE,0);
				send(WM_LBUTTONUP,point(3,3));
				if (dock->moving || dock->down!=None || GetCapture()==dock->window ||
					store.Target(store.pins[0])!=firstTarget) return 52;
				send(WM_LBUTTONDOWN,point(3,2));
				send(WM_MOUSEMOVE,point(0,1));
				const POINT away=dock->layout.vertical?POINT{-20,20}:POINT{20,-20};
				send(WM_LBUTTONUP,away);
				if (dock->moving || !store.Load() || store.Target(store.pins[0])!=firstTarget ||
					store.Target(store.pins[3])!=secondTarget) return 53;

				// Inspect actual GDI output for the add glyph. Both arms have
				// matching lengths and the four diagonals remain background.
				dock->hot=None;
				const auto glyph=PlusGlyph(dock->layout.icon,dock->layout.dpi);
				const POINT c=point(4,2);
				HDC screen=GetDC(NULL),dc=CreateCompatibleDC(screen);
				HBITMAP bmp=CreateCompatibleBitmap(screen,dock->layout.width,dock->layout.height);
				ReleaseDC(NULL,screen);
				bool plus=false;
				if (dc && bmp)
				{
					HGDIOBJ old=SelectObject(dc,bmp);
					dock->Paint(dc);
					const int loX=c.x-glyph.before-glyph.arm,hiX=c.x+glyph.after+glyph.arm-1;
					const int loY=c.y-glyph.before-glyph.arm,hiY=c.y+glyph.after+glyph.arm-1;
					plus=GetPixel(dc,c.x,c.y)==dock->ink &&
						GetPixel(dc,loX,c.y)==dock->ink && GetPixel(dc,hiX,c.y)==dock->ink &&
						GetPixel(dc,c.x,loY)==dock->ink && GetPixel(dc,c.x,hiY)==dock->ink &&
						GetPixel(dc,loX,loY)==dock->canvas && GetPixel(dc,hiX,hiY)==dock->canvas;
					SelectObject(dc,old);
				}
				if (bmp) DeleteObject(bmp);
				if (dc) DeleteDC(dc);
				if (!plus) return 54;
			}
			if (!store.MoveOrRemove(1,2) || !store.ToggleSeparator(1) || !store.Load() ||
				store.pins.size()!=4 || store.pins[1].kind!=PinKind::Divider ||
				!store.MoveOrRemove(2,-1) || !store.MoveOrRemove(1,-1) || !store.Load() ||
				store.pins.size()!=2 || store.Target(store.pins[0])!=firstTarget ||
				store.Target(store.pins[1])!=secondTarget || !PathFileExistsW(firstTarget.c_str()) ||
				!PathFileExistsW(secondTarget.c_str())) return 43;
			dock->Apply(DOCK_SHOW,RGB(224,63,72));

			// Change the real window style, then check a routine layout pass
			// cannot promote the dock. Exercise capture, cancellation and a
			// single save on release without sending commands to Explorer.
			HWND hwnd=dock->window;
			auto topmost=[&](){ return (GetWindowLongPtr(hwnd,GWL_EXSTYLE)&WS_EX_TOPMOST)!=0; };
			auto corner=[&](bool square)
			{
				HRGN r=CreateRectRgn(0,0,0,0);
				if (!r) return false;
				const bool valid=GetWindowRgn(hwnd,r)!=ERROR &&
					(PtInRegion(r,0,0)!=FALSE)==square &&
					PtInRegion(r,dock->layout.width/2,dock->layout.height/2);
				DeleteObject(r);
				return valid;
			};
			auto checkOpacity=[&](int percent)
			{
				const BYTE expected=(BYTE)OpacityAlpha(percent,dock->highContrast);
				const LONG_PTR style=GetWindowLongPtr(hwnd,GWL_EXSTYLE);
				if (dock->opacity!=percent || (style&WS_EX_TRANSPARENT)) return false;
				if (expected==255) return !(style&WS_EX_LAYERED);
				BYTE alpha=0;
				DWORD mode=0;
				return (style&WS_EX_LAYERED) && GetLayeredWindowAttributes(hwnd,NULL,&alpha,&mode) &&
					alpha==expected && mode==LWA_ALPHA;
			};
			for (int edge=Top;edge<=Right;++edge)
			{
				dock->Apply(MAKELONG(DOCK_SHOW|edge|DOCK_SQUARE_CORNERS,CompactIcon),PackAppearance(RGB(224,63,72),75));
				const auto square=dock->layout;
				if (topmost() || !checkOpacity(75) || !corner(true) || dock->accent!=RGB(224,63,72)) return 44;
				dock->Apply(MAKELONG(DOCK_SHOW|edge,CompactIcon),PackAppearance(0,MinOpacity));
				if (!checkOpacity(MinOpacity) || !corner(false) || dock->layout.width!=square.width ||
					dock->layout.height!=square.height || topmost() || store.pins.size()!=2) return 45;
				dock->Relayout(0);
				if (!checkOpacity(MinOpacity) || !corner(false) || topmost()) return 46;
				dock->Apply(MAKELONG(DOCK_SHOW|edge|DOCK_TOPMOST|DOCK_SQUARE_CORNERS,CompactIcon),PackAppearance(0,DefaultOpacity));
				if (!checkOpacity(DefaultOpacity) || !corner(true) || !topmost()) return 47;
			}
			dock->Apply(MAKELONG(DOCK_SHOW|DOCK_TOPMOST,CompactIcon),0);
			if (!topmost() || dock->iconSize!=CompactIcon || !checkOpacity(DefaultOpacity) || !corner(false)) return 30;
			dock->Apply(MAKELONG(DOCK_SHOW|DOCK_SQUARE_CORNERS,StandardIcon),PackAppearance(0,85));
			dock->Relayout(0);
			if (topmost() || dock->iconSize!=StandardIcon || !checkOpacity(85) || !corner(true)) return 31;
			const auto standard=dock->layout;
			const int delta=Scale(CompactIcon,standard.dpi)-standard.icon;
			auto gesture=[&]()
			{
				SendMessage(hwnd,WM_LBUTTONDOWN,MK_LBUTTON,MAKELPARAM(standard.width/2,standard.height-1));
				SendMessage(hwnd,WM_MOUSEMOVE,MK_LBUTTON,MAKELPARAM(standard.width/2,standard.height-1+delta));
			};
			const UINT notice=RegisterWindowMessage(L"OpenShellMenu.StartMenuMsg");
			MSG pending={};
			gesture();
			if (!dock->resizing || dock->preview!=CompactIcon || dock->layout.height>=standard.height) return 32;
			SendMessage(hwnd,WM_KEYDOWN,VK_ESCAPE,0);
			if (dock->resizing || GetCapture()==hwnd || dock->layout.height!=standard.height ||
				PeekMessage(&pending,hwnd,notice,notice,PM_REMOVE)) return 33;
			gesture();
			SendMessage(hwnd,WM_LBUTTONUP,0,MAKELPARAM(dock->layout.width/2,dock->layout.height-1));
			if (dock->resizing || topmost() || dock->iconSize!=CompactIcon || !checkOpacity(85) || !corner(true) ||
				!PeekMessage(&pending,hwnd,notice,notice,PM_REMOVE) || pending.wParam!=MSG_DOCK_ICON_SIZE ||
				pending.lParam!=CompactIcon || PeekMessage(&pending,hwnd,notice,notice,PM_REMOVE)) return 34;
			dock->Apply(MAKELONG(DOCK_SHOW|DOCK_LOCK_SIZE|DOCK_TOPMOST,LargeIcon),0);
			if (!topmost() || dock->Hit({dock->layout.width/2,dock->layout.height-1})==Grip ||
				store.pins.size()!=2) return 35;

			// Real CF_HDROP multi-selection on every edge. The final
			// coordinates determine where both new pins go, in source order.
			if (!MakeLink(third) || !MakeLink(fourth)) return 58;
			PIDLIST_ABSOLUTE c=ILCreateFromPathW(third.c_str()),d=ILCreateFromPathW(fourth.c_str());
			PCIDLIST_ABSOLUTE added[]={c,d};
			CComPtr<IShellItemArray> newItems;
			HRESULT newHr=c && d?SHCreateShellItemArrayFromIDLists(2,added,&newItems):E_FAIL;
			CoTaskMemFree(c);
			CoTaskMemFree(d);
			CComPtr<IDataObject> newData;
			if (FAILED(newHr) || FAILED(newItems->BindToHandler(NULL,BHID_DataObject,IID_PPV_ARGS(&newData)))) return 59;
			// The Shell may enumerate a selection in a different order from
			// the supplied PIDLs. Check the order actually offered in CF_HDROP.
			FORMATETC dropFormat={CF_HDROP,NULL,DVASPECT_CONTENT,-1,TYMED_HGLOBAL};
			STGMEDIUM dropMedium={};
			if (FAILED(newData->GetData(&dropFormat,&dropMedium))) return 76;
			Path sourceOrder[2];
			if (dropMedium.tymed==TYMED_HGLOBAL && dropMedium.hGlobal)
			{
				HDROP files=(HDROP)dropMedium.hGlobal;
				if (DragQueryFileW(files,0xffffffff,NULL,0)==2)
					for (UINT i=0;i<2;++i)
					{
						const UINT length=DragQueryFileW(files,i,NULL,0);
						if (!length || length>=32768) continue;
						Path path(length+1,0);
						if (DragQueryFileW(files,i,path.data(),length+1)==length)
						{
							path.resize(length);
							sourceOrder[i]=std::move(path);
						}
					}
			}
			ReleaseStgMedium(&dropMedium);
			auto sameFile=[](const Path &a,const Path &b)
			{
				auto info=[](const Path &path,BY_HANDLE_FILE_INFORMATION &result)
				{
					HANDLE h=CreateFileW(path.c_str(),FILE_READ_ATTRIBUTES,
						FILE_SHARE_READ|FILE_SHARE_WRITE|FILE_SHARE_DELETE,NULL,OPEN_EXISTING,0,NULL);
					if (h==INVALID_HANDLE_VALUE) return false;
					const bool ok=GetFileInformationByHandle(h,&result)!=FALSE;
					CloseHandle(h);
					return ok;
				};
				BY_HANDLE_FILE_INFORMATION x={},y={};
				return info(a,x) && info(b,y) && x.dwVolumeSerialNumber==y.dwVolumeSerialNumber &&
					x.nFileIndexHigh==y.nFileIndexHigh && x.nFileIndexLow==y.nFileIndexLow;
			};
			if (!((sameFile(sourceOrder[0],third) && sameFile(sourceOrder[1],fourth)) ||
				(sameFile(sourceOrder[0],fourth) && sameFile(sourceOrder[1],third)))) return 77;
			for (int edge=Top;edge<=Right;++edge)
			{
				dock->Apply(MAKELONG(DOCK_SHOW|edge,CompactIcon),0);
				if (!store.InsertSeparator(1,PinKind::Divider)) return 60;
				dock->Relayout(0);
				auto screenPoint=[&](int slot,int quarter)
				{
					const RECT cell=dock->Slot(slot);
					POINT pt=dock->layout.vertical?
						POINT{(cell.left+cell.right)/2,cell.top+(cell.bottom-cell.top)*quarter/4}:
						POINT{cell.left+(cell.right-cell.left)*quarter/4,(cell.top+cell.bottom)/2};
					ClientToScreen(dock->window,&pt);
					return POINTL{pt.x,pt.y};
				};
				// Lock protects the store itself, not just disabled commands.
				// Verify a direct removal, reorder, separator change, and add are
				// rejected; exercise the real OLE target and mouse capture too.
				dock->Apply(MAKELONG(DOCK_SHOW|edge|DOCK_CONTENTS_LOCKED,CompactIcon),0);
				if (!store.locked || store.MoveOrRemove(0,-1) || store.MoveOrRemove(0,2) ||
					store.ToggleSeparator(1) || store.InsertSeparator(1,PinKind::Spacer) ||
					store.Insert({third},1) || store.Append({fourth}) || !store.Load() ||
					store.pins.size()!=3 || store.Target(store.pins[0])!=firstTarget ||
					store.pins[1].kind!=PinKind::Divider || store.Target(store.pins[2])!=secondTarget) return 70;
				const auto lockedPoint=screenPoint(1,3);
				DWORD blocked=DROPEFFECT_COPY|DROPEFFECT_MOVE;
				dock->DragEnter(newData,0,lockedPoint,&blocked);
				if (blocked!=DROPEFFECT_NONE || dock->dropAt!=None) return 71;
				blocked=DROPEFFECT_COPY|DROPEFFECT_MOVE;
				dock->Drop(newData,0,lockedPoint,&blocked);
				if (blocked!=DROPEFFECT_NONE || store.pins.size()!=3) return 72;
				const RECT from=dock->Slot(0),to=dock->Slot(2);
				const LPARAM fromPos=MAKELPARAM((from.left+from.right)/2,(from.top+from.bottom)/2);
				const LPARAM toPos=MAKELPARAM((to.left+to.right)/2,(to.top+to.bottom)/2);
				SendMessage(dock->window,WM_LBUTTONDOWN,MK_LBUTTON,fromPos);
				SendMessage(dock->window,WM_MOUSEMOVE,MK_LBUTTON,toPos);
				if (!dock->moving || dock->insertAt!=None) return 73;
				SendMessage(dock->window,WM_LBUTTONUP,0,toPos);
				if (dock->moving || GetCapture()==dock->window || !store.Load() ||
					store.Target(store.pins[0])!=firstTarget || store.Target(store.pins[2])!=secondTarget) return 74;
				dock->Apply(MAKELONG(DOCK_SHOW|edge,CompactIcon),0);
				if (store.locked) return 75;
				// Unlock immediately restores normal insertion.
				const auto start=screenPoint(0,1),middle=screenPoint(1,3),end=screenPoint(3,2);
				DWORD effect=DROPEFFECT_COPY|DROPEFFECT_MOVE;
				dock->DragEnter(newData,0,start,&effect);
				if (effect!=DROPEFFECT_COPY || dock->dropAt!=0) return 61;
				dock->DragOver(0,middle,&effect);
				if (effect!=DROPEFFECT_COPY || dock->dropAt!=2) return 62;
				dock->DragLeave();
				if (dock->dropAt!=None || dock->dragOver || store.pins.size()!=3) return 63;
				effect=DROPEFFECT_MOVE;
				dock->DragEnter(newData,0,middle,&effect);
				if (effect!=DROPEFFECT_NONE || dock->dropAt!=None) return 64;
				dock->DragLeave();
				effect=DROPEFFECT_COPY|DROPEFFECT_MOVE;
				dock->DragEnter(newData,0,end,&effect);
				dock->Drop(newData,0,{dock->layout.x-20,dock->layout.y-20},&effect);
				if (effect!=DROPEFFECT_NONE || store.pins.size()!=3 || dock->dragOver) return 65;
				effect=DROPEFFECT_COPY|DROPEFFECT_MOVE;
				dock->DragEnter(newData,0,end,&effect);
				if (effect!=DROPEFFECT_COPY || dock->dropAt!=3) return 66;
				dock->Drop(newData,0,middle,&effect);
				if (effect!=DROPEFFECT_COPY || dock->dropAt!=None || dock->dragOver ||
					!store.Load() || store.pins.size()!=5) return 67;
				if (store.Target(store.pins[0])!=firstTarget || store.pins[1].kind!=PinKind::Divider ||
					!sameFile(store.pins[2].source,sourceOrder[0]) || !sameFile(store.pins[3].source,sourceOrder[1]) ||
					store.Target(store.pins[4])!=secondTarget) return 78;
				if (!PathFileExistsW(third.c_str()) || !PathFileExistsW(fourth.c_str()) ||
					!PathFileExistsW(store.Target(store.pins[2]).c_str()) ||
					!PathFileExistsW(store.Target(store.pins[3]).c_str())) return 79;
				// Re-dropping existing pins does not duplicate or move them.
				effect=DROPEFFECT_COPY;
				dock->DragEnter(newData,0,screenPoint(0,1),&effect);
				dock->Drop(newData,0,screenPoint(0,1),&effect);
				if (effect!=DROPEFFECT_NONE || store.pins.size()!=5) return 68;
				if (!store.MoveOrRemove(2,-1) || !store.MoveOrRemove(2,-1) ||
					!store.MoveOrRemove(1,-1) || !store.Load() || store.pins.size()!=2 ||
					store.Target(store.pins[0])!=firstTarget || store.Target(store.pins[1])!=secondTarget) return 69;
				dock->Relayout(0);
			}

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
		DeleteFileW(third.c_str());
		DeleteFileW(fourth.c_str());
		RemoveDirectoryW(store.folder.c_str());
		RemoveDirectoryW(base.c_str());
		dock->Release();
		return result;
	}
}
