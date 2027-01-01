#pragma once

#include <algorithm>
#include <vector>

// A per-invocation view of the Start button menu. Keep the original HMENU
// intact so a failed allocation or subclass never leaves a partially styled menu.
namespace StartContext
{
	enum
	{
		CMD_SETTINGS=1,
		CMD_HELP,
		CMD_EXIT,
		CMD_OPEN,
		CMD_OPEN_ALL,
		CMD_EXPLORER,
		CMD_OPEN_PINNED,
		CMD_RELOAD,
		CMD_WINX,
		CMD_TOGGLE_TEMPERATURE,
		CMD_SYSTEM_INFORMATION,
		CMD_CHECK_L2K_UPDATES,
		CMD_RUN_DIALOG,
		CMD_TASK_MANAGER,
		CMD_COMMAND_PROMPT,
		CMD_COMMAND_PROMPT_ADMIN,
		CMD_POWERSHELL,
		CMD_POWERSHELL_ADMIN,
		CMD_TASKBAR_FOLDERS,
		CMD_TASKBAR_LAYOUT,
		CMD_TOGGLE_DOCK,
	};


	struct Row
	{
		CString label;
		UINT command=0, state=0;
		bool divider=false;
	};

	static wchar_t Glyph( UINT command )
	{
		switch (command)
		{
			case CMD_TASKBAR_FOLDERS: return 0xE8B7;
			case CMD_TASKBAR_LAYOUT: return 0xE9E9;
			case CMD_TOGGLE_DOCK: return 0xE8A9;
			case CMD_SETTINGS: return 0xE713;
			case CMD_HELP: return 0xE897;
			case CMD_EXIT: return 0xE8BB;
			case CMD_OPEN: return 0xE8E5;
			case CMD_OPEN_ALL: return 0xE716;
			case CMD_EXPLORER: return 0xE8B7;
			case CMD_OPEN_PINNED: return 0xE718;
			case CMD_RELOAD: return 0xE72C;
			case CMD_WINX: return 0xE700;
			case CMD_TOGGLE_TEMPERATURE: return 0xE9CA;
			case CMD_SYSTEM_INFORMATION: return 0xE946;
			case CMD_CHECK_L2K_UPDATES: return 0xE896;
			case CMD_RUN_DIALOG: return 0xE8A7;
			case CMD_TASK_MANAGER: return 0xE9D9;
			case CMD_COMMAND_PROMPT: return 0xE756;
			case CMD_POWERSHELL: return 0xE943;
			case CMD_COMMAND_PROMPT_ADMIN:
			case CMD_POWERSHELL_ADMIN: return 0xEA18;
			default: return 0;
		}
	}

	// The Start button belongs to the Windows shell. In Custom mode it
	// follows the taskbar even when the app colour mode differs.
	static bool LightMode()
	{
		CRegKey key;
		DWORD light=1;
		if (key.Open(HKEY_CURRENT_USER,L"Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize",KEY_QUERY_VALUE)==ERROR_SUCCESS)
		{
			if (key.QueryDWORDValue(L"SystemUsesLightTheme",light)==ERROR_SUCCESS ||
				key.QueryDWORDValue(L"AppsUseLightTheme",light)==ERROR_SUCCESS)
				return light!=0;
		}
		COLORREF color=GetSysColor(COLOR_MENU);
		return (299*GetRValue(color)+587*GetGValue(color)+114*GetBValue(color))>=128000;
	}

	struct Popup
	{
		HMENU menu=NULL;
		HFONT text=NULL, heading=NULL, icons=NULL;
		HBRUSH background=NULL;
		std::vector<Row> rows;
		int dpi=96, width=0, line=0, gap=0;
		bool rtl=false, light=false;
		COLORREF accent=0, highlightColor=0, highlightInk=0;

		COLORREF Tint( COLORREF base, int percent ) const
		{
			auto blend=[percent](int a,int b) { return (a*(100-percent)+b*percent)/100; };
			return RGB(blend(GetRValue(base),GetRValue(accent)),blend(GetGValue(base),GetGValue(accent)),blend(GetBValue(base),GetBValue(accent)));
		}

		~Popup()
		{
			if (menu) DestroyMenu(menu);
			if (background) DeleteObject(background);
			if (text) DeleteObject(text);
			if (heading) DeleteObject(heading);
			if (icons) DeleteObject(icons);
		}

		int Px( int value ) const { return MulDiv(value,dpi,96); }
		int LabelStart( const Row &row ) const { return Px(row.command?32:12); }
		int LabelEnd() const { return Px(10); }

		bool Prepare( HMENU source, HWND owner, POINT point )
		{
			MONITORINFO monitor={sizeof(monitor)};
			HMONITOR target=MonitorFromPoint(point,MONITOR_DEFAULTTONEAREST);
			if (!GetMonitorInfo(target,&monitor)) return false;
			dpi=ScaleForDpi(owner,96);
			// Explorer can dispatch the secondary click through a primary owner.
			if (HMODULE shcore=GetModuleHandle(L"shcore.dll"))
			{
				using DpiQuery=HRESULT (WINAPI *)(HMONITOR,UINT,UINT*,UINT*);
				auto query=reinterpret_cast<DpiQuery>(GetProcAddress(shcore,"GetDpiForMonitor"));
				UINT x=0,y=0;
				if (query && SUCCEEDED(query(target,0,&x,&y)) && y>=72 && y<=768) dpi=(int)y;
			}
			if (dpi<=0) return false;
			return Build(source,owner,monitor.rcWork,GetSettingInt(L"LegionAccentColor")&0xFFFFFF);
		}

		bool Build( HMENU source, HWND owner, const RECT &work, COLORREF color )
		{
			const int count=GetMenuItemCount(source);
			if (count<=0) return false;
			menu=CreatePopupMenu();
			light=LightMode();
			COLORREF canvas=light?RGB(249,249,250):RGB(29,29,32);
			accent=color;
			highlightColor=Tint(canvas,light?13:20);
			int brightness=(299*GetRValue(accent)+587*GetGValue(accent)+114*GetBValue(accent))/1000;
			if (light && brightness>155) accent=Tint(RGB(0,0,0),15000/brightness);
			if (!light && brightness<95) accent=Tint(RGB(255,255,255),15500/(255-brightness));
			highlightInk=Tint(light?RGB(0,0,0):RGB(255,255,255),light?68:70);
			background=CreateSolidBrush(canvas);
			AddTrackedObject(background);
			// Match the tray's 9 pt labels and 14 px glyphs at 96 DPI.
			text=CreateFont(-Px(12),0,0,0,FW_NORMAL,0,0,0,DEFAULT_CHARSET,0,0,CLEARTYPE_QUALITY,0,L"Segoe UI");
			heading=CreateFont(-Px(12),0,0,0,FW_SEMIBOLD,0,0,0,DEFAULT_CHARSET,0,0,CLEARTYPE_QUALITY,0,L"Segoe UI");
			icons=CreateFont(-Px(14),0,0,0,FW_NORMAL,0,0,0,DEFAULT_CHARSET,0,0,ANTIALIASED_QUALITY,0,L"Segoe MDL2 Assets");
			if (!menu || !background || !text || !heading || !icons) return false;
			MENUINFO info={sizeof(info)};
			info.fMask=MIM_BACKGROUND|MIM_STYLE;
			info.hbrBack=background;
			info.dwStyle=MNS_NOCHECK;
			if (!SetMenuInfo(menu,&info)) return false;

			rows.resize(count);
			int dividers=0;
			for (int i=0;i<count;i++)
			{
				Row &row=rows[i];
				MENUITEMINFO item={sizeof(item)};
				item.fMask=MIIM_FTYPE|MIIM_ID|MIIM_STATE|MIIM_STRING|MIIM_SUBMENU;
				if (!GetMenuItemInfo(source,i,TRUE,&item) || item.hSubMenu) return false;
				row.command=item.wID;
				row.state=item.fState;
				row.divider=(item.fType&MFT_SEPARATOR)!=0;
				if (row.divider)
				{
					dividers++;
					item.fState=MFS_DISABLED;
					item.wID=0;
				}
				else
				{
					int len=(int)item.cch;
					if (len<=0) return false;
					item.dwTypeData=row.label.GetBuffer(len+1);
					item.cch=len+1;
					BOOL ok=GetMenuItemInfo(source,i,TRUE,&item);
					row.label.ReleaseBuffer(ok?(int)item.cch:0);
					if (!ok) return false;
				}
				item.fMask=MIIM_ID|MIIM_STATE|MIIM_DATA|MIIM_FTYPE;
				item.fType=MFT_OWNERDRAW;
				item.dwItemData=(ULONG_PTR)&row;
				if (!row.divider)
				{
					item.fMask|=MIIM_STRING;
					item.dwTypeData=const_cast<LPWSTR>((LPCWSTR)row.label);
					item.cch=row.label.GetLength();
				}
				if (!InsertMenuItem(menu,i,TRUE,&item)) return false;
			}

			if (count==dividers) return false;
			const int available=work.bottom-work.top-Px(24);
			gap=Px(6);
			const int limit=(available-dividers*gap)/(count-dividers);
			if (limit<Px(19)) return false;
			HDC dc=GetDC(owner);
			if (!dc) return false;
			HGDIOBJ old=SelectObject(dc,text);
			width=Px(156);
			int minimum=Px(19);
			for (const Row &row:rows)
			{
				if (row.divider) continue;
				SelectObject(dc,row.command?text:heading);
				RECT rc={};
				DrawText(dc,row.label,-1,&rc,DT_CALCRECT|DT_SINGLELINE);
				// Use the same insets as Paint, including the shorter title inset.
				width=(std::max)(width,int(rc.right)+LabelStart(row)+LabelEnd()+Px(2));
				minimum=(std::max)(minimum,int(rc.bottom)+Px(2));
			}
			SelectObject(dc,old);
			ReleaseDC(owner,dc);
			// Let taller script fonts expand the row. If that will not fit,
			// Show keeps the original scrollable system menu.
			line=(std::max)(minimum,(std::min)(Px(22),limit));
			return line<=limit && width<=work.right-work.left-Px(32);
		}

		void Paint( const DRAWITEMSTRUCT &item, const Row &row ) const
		{
			HDC dc=item.hDC;
			int saved=SaveDC(dc);
			if (!saved) return;
			RECT rc=item.rcItem;
			FillRect(dc,&rc,background);
			bool disabled=(item.itemState&(ODS_DISABLED|ODS_GRAYED))!=0;
			bool hot=!disabled && (item.itemState&ODS_SELECTED)!=0;
			if (row.divider)
			{
				InflateRect(&rc,-Px(10),0);
				rc.top=(rc.top+rc.bottom)/2;
				rc.bottom=rc.top+(std::max)(1,Px(1));
				SetDCBrushColor(dc,light?RGB(218,218,223):RGB(62,62,68));
				FillRect(dc,&rc,(HBRUSH)GetStockObject(DC_BRUSH));
				RestoreDC(dc,saved);
				return;
			}
			const COLORREF ink=light?RGB(29,29,32):RGB(235,235,239);
			const COLORREF muted=light?RGB(103,103,110):RGB(170,170,178);
			if (hot)
			{
				RECT highlight=rc;
				InflateRect(&highlight,-Px(2),-Px(1));
				SelectObject(dc,GetStockObject(NULL_PEN));
				SelectObject(dc,GetStockObject(DC_BRUSH));
				SetDCBrushColor(dc,highlightColor);
				RoundRect(dc,highlight.left,highlight.top,highlight.right,highlight.bottom,Px(8),Px(8));
			}
			SetBkMode(dc,TRANSPARENT);
			bool right=rtl && !(GetLayout(dc)&LAYOUT_RTL);
			RECT icon=rc;
			if (right) icon.left=rc.right-Px(30);
			else icon.right=rc.left+Px(30);
			if (hot || !row.command)
			{
				RECT mark=icon;
				mark.left=right?rc.right-Px(6):rc.left+Px(4);
				mark.right=mark.left+Px(2);
				InflateRect(&mark,0,-Px(4));
				SetDCBrushColor(dc,accent);
				FillRect(dc,&mark,(HBRUSH)GetStockObject(DC_BRUSH));
			}
			if (row.command)
			{
				bool checked=(item.itemState&ODS_CHECKED)!=0;
				wchar_t glyph=checked?0xE73E:Glyph(row.command);
				if (!disabled && (hot || checked))
				{
					int cx=(icon.left+icon.right)/2,cy=(icon.top+icon.bottom)/2;
					int radius=(std::min)(Px(9),int(rc.bottom-rc.top)/2-Px(1));
					SelectObject(dc,GetStockObject(NULL_PEN));
					SelectObject(dc,GetStockObject(DC_BRUSH));
					SetDCBrushColor(dc,Tint(light?RGB(255,255,255):RGB(34,34,38),light?20:28));
					RoundRect(dc,cx-radius,cy-radius,cx+radius,cy+radius,Px(8),Px(8));
				}
				SelectObject(dc,icons);
				SetTextColor(dc,disabled?muted:(checked || hot?highlightInk:accent));
				DrawText(dc,&glyph,1,&icon,DT_SINGLELINE|DT_VCENTER|DT_CENTER|DT_NOPREFIX);
			}
			rc.left+=right?LabelEnd():LabelStart(row);
			rc.right-=right?LabelStart(row):LabelEnd();
			SelectObject(dc,row.command?text:heading);
			SetTextColor(dc,disabled && row.command?muted:ink);
			UINT flags=DT_VCENTER|DT_SINGLELINE|DT_END_ELLIPSIS;
			if (item.itemState&ODS_NOACCEL) flags|=DT_HIDEPREFIX;
			if (right) flags|=DT_RIGHT;
			if (rtl) flags|=DT_RTLREADING;
			DrawText(dc,row.label,-1,&rc,flags);
			RestoreDC(dc,saved);
		}

		LRESULT Mnemonic( wchar_t key ) const
		{
			int current=-1, first=-1, next=-1, matches=0;
			for (int i=0;i<(int)rows.size();i++)
			{
				const Row &row=rows[i];
				if (!row.command || row.divider || (row.state&MFS_DISABLED)) continue;
				if (GetMenuState(menu,i,MF_BYPOSITION)&MF_HILITE) current=i;
			}
			for (int i=0;i<(int)rows.size();i++)
			{
				const Row &row=rows[i];
				if (!row.command || row.divider || (row.state&MFS_DISABLED)) continue;
				for (int j=0;j+1<row.label.GetLength();j++)
				{
					if (row.label[j]!=L'&') continue;
					wchar_t ch=row.label[++j];
					if (ch==L'&') continue;
					if (CompareStringOrdinal(&ch,1,&key,1,TRUE)==CSTR_EQUAL)
					{
						if (first<0) first=i;
						if (i>current && next<0) next=i;
						matches++;
					}
					break;
				}
			}
			if (!matches) return MAKELRESULT(0,MNC_IGNORE);
			return MAKELRESULT(next<0?first:next,matches==1?MNC_EXECUTE:MNC_SELECT);
		}

		static LRESULT CALLBACK Owner( HWND hwnd, UINT msg, WPARAM wp, LPARAM lp, UINT_PTR id, DWORD_PTR data )
		{
			Popup &popup=*(Popup*)data;
			if (msg==WM_NCDESTROY) RemoveWindowSubclass(hwnd,Owner,id);
			if (msg==WM_MENUCHAR && (HMENU)lp==popup.menu) return popup.Mnemonic(LOWORD(wp));
			if (msg==WM_MEASUREITEM && lp && !wp)
			{
				auto &item=*(MEASUREITEMSTRUCT*)lp;
				if (item.CtlType==ODT_MENU)
					for (const Row &row:popup.rows)
						if (item.itemData==(ULONG_PTR)&row)
						{
							item.itemWidth=popup.width;
							item.itemHeight=row.divider?popup.gap:popup.line;
							return TRUE;
						}
			}
			if (msg==WM_DRAWITEM && lp && !wp)
			{
				auto &item=*(DRAWITEMSTRUCT*)lp;
				if (item.CtlType==ODT_MENU && (HMENU)item.hwndItem==popup.menu)
					for (const Row &row:popup.rows)
						if (item.itemData==(ULONG_PTR)&row)
						{
							popup.Paint(item,row);
							return TRUE;
						}
			}
			return DefSubclassProc(hwnd,msg,wp,lp);
		}
	};

	// Exercise the actual owner-drawn menu without hooking a live taskbar.
	static bool VerifyLayout()
	{
		Popup source;
		source.menu=CreatePopupMenu();
		if (!source.menu ||
			!AppendMenu(source.menu,MF_GRAYED,0,L"LegionShell") ||
			!AppendMenu(source.menu,MF_SEPARATOR,0,NULL) ||
			!AppendMenu(source.menu,MF_STRING,CMD_OPEN,L"Open Start menu folder (current user)") ||
			!AppendMenu(source.menu,MF_CHECKED,CMD_TOGGLE_DOCK,L"Show Shortcut Dock") ||
			!AppendMenu(source.menu,MF_STRING,CMD_SETTINGS,L"&Settings")) return false;
		const RECT area={-1280,-1080,0,-40};
		for (int dpi:{96,120,144,192})
		{
			Popup popup;
			popup.dpi=dpi;
			if (!popup.Build(source.menu,NULL,area,RGB(224,63,72)) ||
				popup.line!=popup.Px(22) || popup.gap!=popup.Px(6) || popup.rows.size()!=5 ||
				!(popup.rows[3].state&MFS_CHECKED) || HIWORD(popup.Mnemonic(L's'))!=MNC_EXECUTE) return false;
			const Row &row=popup.rows[2];
			HDC dc=GetDC(NULL);
			if (!dc) return false;
			HGDIOBJ old=SelectObject(dc,popup.text);
			SIZE label={};
			BOOL measured=GetTextExtentPoint32(dc,row.label,row.label.GetLength(),&label);
			SelectObject(dc,old);
			ReleaseDC(NULL,dc);
			int room=popup.width-popup.LabelStart(row)-popup.LabelEnd();
			if (!measured || label.cx>room || label.cy>popup.line || room-label.cx>popup.Px(5)) return false;
		}
		Popup narrow;
		const RECT tiny={0,0,120,70};
		return !narrow.Build(source.menu,NULL,tiny,RGB(224,63,72));
	}

	static int Show( HMENU source, HWND owner, POINT point, bool rtl )
	{
		UINT flags=TPM_RIGHTBUTTON|TPM_RETURNCMD|(rtl?TPM_LAYOUTRTL:0);
		HIGHCONTRAST hc={sizeof(hc)};
		Popup popup;
		popup.rtl=rtl;
		UINT_PTR token=(UINT_PTR)&popup;
		bool modern=SystemParametersInfo(SPI_GETHIGHCONTRAST,sizeof(hc),&hc,0) &&
			!(hc.dwFlags&HCF_HIGHCONTRASTON) && popup.Prepare(source,owner,point) &&
			SetWindowSubclass(owner,Popup::Owner,token,(DWORD_PTR)&popup);
		int result=TrackPopupMenu(modern?popup.menu:source,flags,point.x,point.y,0,owner,NULL);
		if (modern && IsWindow(owner)) RemoveWindowSubclass(owner,Popup::Owner,token);
		return result;
	}
}
