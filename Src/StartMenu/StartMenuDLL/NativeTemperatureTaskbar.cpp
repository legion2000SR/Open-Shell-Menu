#include "stdafx.h"
#include "NativeTemperatureTaskbar.h"
#include "Settings.h"

#include <commctrl.h>
#include <shellapi.h>
#include <cwchar>
#include <cstdio>

namespace NativeTemperatureTaskbar
{
namespace
{
    const wchar_t *const CLASS_NAME=L"OpenShell.NativeTemperature";
    const DWORD PACKET_MAGIC=0x4F53544D; // OSTM
    const UINT_PTR TIMER_ID=0x4F54;
    const int UNKNOWN_TEMPERATURE=-1;

    struct TemperaturePacket
    {
        DWORD magic;
        int cpuCelsius;
        int gpuCelsius;
    };

    HWND s_view=NULL, s_tooltip=NULL;
    HFONT s_font=NULL;
    UINT s_fontDpi=0;
    int s_cpu=UNKNOWN_TEMPERATURE, s_gpu=UNKNOWN_TEMPERATURE;
    ULONGLONG s_updated=0;
    wchar_t s_tip[160]=L"CPU N/A | GPU N/A";

    UINT WindowDpi(HWND hwnd)
    {
        HMODULE user=GetModuleHandleW(L"user32.dll");
        typedef UINT (WINAPI *GetDpiForWindowFn)(HWND);
        GetDpiForWindowFn getDpi=user?
            reinterpret_cast<GetDpiForWindowFn>(GetProcAddress(user,"GetDpiForWindow")):NULL;
        if (getDpi)
        {
            UINT dpi=getDpi(hwnd);
            if (dpi>=96 && dpi<=480) return dpi;
        }
        return 96;
    }

    void EnsureFont(HWND hwnd)
    {
        UINT dpi=WindowDpi(hwnd);
        if (s_font && s_fontDpi==dpi) return;
        if (s_font) DeleteObject(s_font);
        s_font=CreateFontW(-MulDiv(13,dpi,96),0,0,0,FW_SEMIBOLD,
            FALSE,FALSE,FALSE,DEFAULT_CHARSET,OUT_DEFAULT_PRECIS,
            CLIP_DEFAULT_PRECIS,CLEARTYPE_QUALITY,DEFAULT_PITCH,L"Segoe UI");
        s_fontDpi=dpi;
    }

    bool IsValidReading(int value) { return value>=0 && value<=149; }

    void UpdateTip()
    {
        swprintf_s(s_tip,L"CPU: %s   GPU: %s",
            IsValidReading(s_cpu)?L"Available":L"N/A",
            IsValidReading(s_gpu)?L"Available":L"N/A");
        if (!s_tooltip || !s_view) return;

        wchar_t cpu[32],gpu[32];
        if (IsValidReading(s_cpu)) swprintf_s(cpu,L"%d C",s_cpu);
        else wcscpy_s(cpu,L"N/A");
        if (IsValidReading(s_gpu)) swprintf_s(gpu,L"%d C",s_gpu);
        else wcscpy_s(gpu,L"N/A");
        swprintf_s(s_tip,L"CPU %s   |   GPU %s",cpu,gpu);

        TOOLINFOW ti={sizeof(ti)};
        ti.uFlags=TTF_IDISHWND|TTF_SUBCLASS;
        ti.hwnd=s_view;
        ti.uId=reinterpret_cast<UINT_PTR>(s_view);
        ti.lpszText=s_tip;
        SendMessageW(s_tooltip,TTM_UPDATETIPTEXTW,0,reinterpret_cast<LPARAM>(&ti));
        SendMessageW(s_tooltip,TTM_ACTIVATE,GetSettingBool(L"TempShowTooltip"),0);
    }

    void OpenSettings()
    {
        HMODULE module=GetModuleHandleW(L"StartMenuDLL.dll");
        if (!module) return;
        wchar_t path[MAX_PATH];
        DWORD n=GetModuleFileNameW(module,path,_countof(path));
        if (!n || n>=_countof(path)) return;
        wchar_t *end=wcsrchr(path,L'\\');
        if (!end || end-path+14>=_countof(path)) return;
        wcscpy_s(end+1,_countof(path)-(end+1-path),L"StartMenu.exe");
        ShellExecuteW(NULL,L"open",path,L"-settings",NULL,SW_SHOWNORMAL);
    }

    void DrawTextPart(HDC dc, RECT area, int x, const wchar_t *label,
                      int temp, COLORREF normalColor, COLORREF warnColor,
                      int threshold)
    {
        wchar_t value[32];
        if (IsValidReading(temp)) swprintf_s(value,L"%d\u00B0C",temp);
        else wcscpy_s(value,L"N/A");
        wchar_t text[64];
        swprintf_s(text,L"%s %s",label,value);

        SIZE size={0};
        GetTextExtentPoint32W(dc,text,(int)wcslen(text),&size);
        RECT rc={x,area.top,x+size.cx+3,area.bottom};
        COLORREF color=IsValidReading(temp)&&temp>=threshold?warnColor:normalColor;
        SetTextColor(dc,color);
        DrawTextW(dc,text,-1,&rc,DT_LEFT|DT_VCENTER|DT_SINGLELINE|DT_NOPREFIX);
    }

    LRESULT CALLBACK ViewProc(HWND hwnd,UINT msg,WPARAM wParam,LPARAM lParam)
    {
        switch (msg)
        {
        case WM_MOUSEACTIVATE: return MA_NOACTIVATE;
        case WM_ERASEBKGND: return 1;
        case WM_LBUTTONUP:
            OpenSettings();
            return 0;
        case WM_COPYDATA:
        {
            const COPYDATASTRUCT *copy=reinterpret_cast<const COPYDATASTRUCT*>(lParam);
            if (!copy || copy->dwData!=PACKET_MAGIC ||
                copy->cbData!=sizeof(TemperaturePacket) || !copy->lpData)
                return FALSE;
            const TemperaturePacket *packet=
                reinterpret_cast<const TemperaturePacket*>(copy->lpData);
            if (packet->magic!=PACKET_MAGIC ||
                (packet->cpuCelsius!=-1 && !IsValidReading(packet->cpuCelsius)) ||
                (packet->gpuCelsius!=-1 && !IsValidReading(packet->gpuCelsius)))
                return FALSE;
            s_cpu=packet->cpuCelsius;
            s_gpu=packet->gpuCelsius;
            s_updated=GetTickCount64();
            UpdateTip();
            InvalidateRect(hwnd,NULL,FALSE);
            return TRUE;
        }
        case WM_TIMER:
            if (wParam==TIMER_ID)
            {
                // Avoid marking a healthy slow poll (up to 30 seconds) stale.
                int interval=GetSettingInt(L"TempRefreshSeconds");
                if (interval<1) interval=1;
                if (interval>30) interval=30;
                ULONGLONG staleAfter=static_cast<ULONGLONG>(interval)*2000ULL+5000ULL;
                if (staleAfter<15000ULL) staleAfter=15000ULL;
                if (s_updated && GetTickCount64()-s_updated>staleAfter)
                {
                    s_cpu=s_gpu=UNKNOWN_TEMPERATURE;
                    s_updated=0;
                    UpdateTip();
                    InvalidateRect(hwnd,NULL,FALSE);
                }
                Reposition();
                return 0;
            }
            break;
        case WM_PAINT:
        {
            PAINTSTRUCT ps;
            HDC dc=BeginPaint(hwnd,&ps);
            RECT rc;
            GetClientRect(hwnd,&rc);
            HBRUSH bg=CreateSolidBrush(RGB(27,25,28));
            FillRect(dc,&rc,bg);
            DeleteObject(bg);
            HPEN pen=CreatePen(PS_SOLID,1,RGB(85,38,43));
            HGDIOBJ oldPen=SelectObject(dc,pen);
            HGDIOBJ oldBrush=SelectObject(dc,GetStockObject(NULL_BRUSH));
            RoundRect(dc,0,0,rc.right,rc.bottom,9,9);
            SelectObject(dc,oldBrush);
            SelectObject(dc,oldPen);
            DeleteObject(pen);

            EnsureFont(hwnd);
            HGDIOBJ oldFont=s_font?SelectObject(dc,s_font):NULL;
            SetBkMode(dc,TRANSPARENT);
            bool cpu=GetSettingBool(L"TempShowCpu");
            bool gpu=GetSettingBool(L"TempShowGpu");
            COLORREF normal=(COLORREF)GetSettingInt(L"TempTextColor");
            COLORREF warning=(COLORREF)GetSettingInt(L"TempWarningColor");
            int threshold=GetSettingInt(L"TempWarningThreshold");
            if (threshold<30 || threshold>115) threshold=85;

            RECT area={0,0,rc.right,rc.bottom};
            if (cpu && gpu)
            {
                int half=rc.right/2;
                DrawTextPart(dc,area,10,L"CPU",s_cpu,normal,warning,threshold);
                DrawTextPart(dc,area,half,L"GPU",s_gpu,normal,warning,threshold);
            }
            else if (cpu)
                DrawTextPart(dc,area,14,L"CPU",s_cpu,normal,warning,threshold);
            else if (gpu)
                DrawTextPart(dc,area,14,L"GPU",s_gpu,normal,warning,threshold);
            if (oldFont) SelectObject(dc,oldFont);
            EndPaint(hwnd,&ps);
            return 0;
        }
        case WM_NCDESTROY:
            KillTimer(hwnd,TIMER_ID);
            if (s_tooltip)
            {
                DestroyWindow(s_tooltip);
                s_tooltip=NULL;
            }
            if (s_font)
            {
                DeleteObject(s_font);
                s_font=NULL;
                s_fontDpi=0;
            }
            s_view=NULL;
            return DefWindowProcW(hwnd,msg,wParam,lParam);
        }
        return DefWindowProcW(hwnd,msg,wParam,lParam);
    }
}

void Reposition()
{
    if (!s_view || !IsWindow(s_view)) return;
    HWND taskbar=GetParent(s_view);
    if (!taskbar || !IsWindow(taskbar) || !GetSettingBool(L"EnableTemperatureMonitor") ||
        (!GetSettingBool(L"TempShowCpu") && !GetSettingBool(L"TempShowGpu")))
    {
        ShowWindow(s_view,SW_HIDE);
        return;
    }

    RECT bar={0};
    if (!GetClientRect(taskbar,&bar))
    {
        ShowWindow(s_view,SW_HIDE);
        return;
    }

    UINT dpi=WindowDpi(taskbar);
    int width=MulDiv(GetSettingBool(L"TempShowCpu") && GetSettingBool(L"TempShowGpu")?187:104,dpi,96);
    int height=MulDiv(29,dpi,96);
    int spacing=MulDiv(8,dpi,96);
    int y=(bar.bottom-bar.top-height)/2;
    if (bar.right<bar.bottom*3 || y<0)
    {
        // No support for narrow or vertical taskbars in this experimental view.
        ShowWindow(s_view,SW_HIDE);
        return;
    }

    int x=-1;
    HWND tray=FindWindowExW(taskbar,NULL,L"TrayNotifyWnd",NULL);
    RECT trayRect={0};
    if (tray && IsWindowVisible(tray) && GetWindowRect(tray,&trayRect))
    {
        MapWindowPoints(NULL,taskbar,reinterpret_cast<POINT*>(&trayRect),2);
        if (trayRect.left>width+spacing && trayRect.left<bar.right)
            x=trayRect.left-width-spacing;
    }

    if (x<0)
    {
        // Modern Windows 11 taskbars can host the notification area in XAML
        // without an exposed TrayNotifyWnd. The old code hid the entire
        // temperature display in this case. Use a conservative right-hand
        // inset instead, keeping room for the clock and notification icons.
        // This does not reserve space in the XAML layout; it remains
        // experimental and must be checked on the user's Windows build.
        int rightInset=MulDiv(250,dpi,96);
        x=bar.right-rightInset-width;
        if (bar.right<MulDiv(800,dpi,96) || x<MulDiv(160,dpi,96))
        {
            ShowWindow(s_view,SW_HIDE);
            return;
        }
    }

    // The layout timer fires every two seconds. Do not move or re-stack a
    // window that is already in the correct position: repeated SetWindowPos
    // calls generate needless Explorer window notifications and repaints.
    if (IsWindowVisible(s_view))
    {
        RECT current={0};
        if (GetWindowRect(s_view,&current))
        {
            MapWindowPoints(NULL,taskbar,reinterpret_cast<POINT*>(&current),2);
            if (current.left==x && current.top==y &&
                current.right-current.left==width &&
                current.bottom-current.top==height)
                return;
        }
    }

    SetWindowPos(s_view,HWND_TOP,x,y,width,height,SWP_NOACTIVATE|SWP_SHOWWINDOW);
}

void ReloadSettings()
{
    if (!s_view) return;
    if (!GetSettingBool(L"EnableTemperatureMonitor"))
    {
        // Never show a previous session's last reading when re-enabled.
        s_cpu=s_gpu=UNKNOWN_TEMPERATURE;
        s_updated=0;
    }
    Reposition();
    UpdateTip();
    InvalidateRect(s_view,NULL,FALSE);
}

void Attach(HWND taskbar)
{
    if (!taskbar || !IsWindow(taskbar) || s_view) return;
    if (GetWindowThreadProcessId(taskbar,NULL)!=GetCurrentThreadId()) return;

    HINSTANCE instance=GetModuleHandleW(L"StartMenuDLL.dll");
    if (!instance) return;
    WNDCLASSEXW wc={sizeof(wc)};
    wc.lpfnWndProc=ViewProc;
    wc.hInstance=instance;
    wc.lpszClassName=CLASS_NAME;
    wc.hCursor=LoadCursor(NULL,IDC_ARROW);
    wc.hbrBackground=NULL;
    if (!RegisterClassExW(&wc) && GetLastError()!=ERROR_CLASS_ALREADY_EXISTS)
        return;
    s_view=CreateWindowExW(0,CLASS_NAME,L"Open-Shell temperatures",
        WS_CHILD|WS_CLIPSIBLINGS,0,0,1,1,taskbar,NULL,instance,NULL);
    if (!s_view) return;

    s_tooltip=CreateWindowExW(WS_EX_TOPMOST,TOOLTIPS_CLASSW,NULL,
        WS_POPUP|TTS_ALWAYSTIP,0,0,0,0,s_view,NULL,instance,NULL);
    if (s_tooltip)
    {
        TOOLINFOW ti={sizeof(ti)};
        ti.uFlags=TTF_IDISHWND|TTF_SUBCLASS;
        ti.hwnd=s_view;
        ti.uId=reinterpret_cast<UINT_PTR>(s_view);
        ti.lpszText=s_tip;
        SendMessageW(s_tooltip,TTM_ADDTOOLW,0,reinterpret_cast<LPARAM>(&ti));
        UpdateTip();
    }

    SetTimer(s_view,TIMER_ID,2000,NULL);
    Reposition();
}

void Detach()
{
    if (s_view && IsWindow(s_view)) DestroyWindow(s_view);
    s_view=NULL;
    // A DLL must explicitly unregister its window class before unloading.
    HINSTANCE instance=GetModuleHandleW(L"StartMenuDLL.dll");
    if (instance)
        UnregisterClassW(CLASS_NAME,instance);
}
} // namespace NativeTemperatureTaskbar
