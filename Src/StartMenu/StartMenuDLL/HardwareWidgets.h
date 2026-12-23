#pragma once

// Read-only, bounded snapshot from WidgetFeed.cs. Never wait for a sensor
// or keep a mapping alive across helper restarts.
namespace HardwareWidgets
{
// Keep sensor IDs stable in shared memory. Only the menu changes presentation.
// Each ID is a hex digit. Ignore invalid/duplicate IDs and append missing ones.
struct Order
{
	int ids[12];
	void Parse(const wchar_t *value)
	{
		unsigned int seen=0;
		int count=0;
		for (int i=0;value && i<12 && value[i];i++)
		{
			wchar_t ch=value[i];
			int id=ch>=L'0' && ch<=L'9'?ch-L'0':ch==L'A'?10:ch==L'B'?11:-1;
			if (id<0 || (seen&(1u<<id))) continue;
			ids[count++]=id;
			seen|=1u<<id;
		}
		for (int id=0;id<12;id++)
			if (!(seen&(1u<<id))) ids[count++]=id;
	}
	void Encode(wchar_t (&value)[13]) const
	{
		for (int i=0;i<12;i++) value[i]=L"0123456789AB"[ids[i]];
		value[12]=0;
	}
};

struct Line
{
	DWORD color;
	int samples[24];
};
struct Frame
{
	DWORD sequence, version, tick, mask;
	Line lines[12];
};
static_assert(sizeof(Frame)==1216,"Widget feed layout mismatch");

inline bool Valid( const Frame &data, DWORD now )
{
	return data.sequence && !(data.sequence&1) && data.version==1 &&
		data.mask && !(data.mask&~0xfffu) && now-data.tick<=65000;
}

inline bool Read( Frame &data )
{
	HANDLE file=OpenFileMapping(FILE_MAP_READ,FALSE,L"Local\\LegionShell.StartWidgets.v1");
	if (!file) return false;
	const Frame *view=(const Frame*)MapViewOfFile(file,FILE_MAP_READ,0,0,sizeof(Frame));
	CloseHandle(file);
	if (!view) return false;
	const volatile DWORD *sequence=&view->sequence;
	DWORD before=*sequence;
	MemoryBarrier();
	memcpy(&data,view,sizeof(data));
	MemoryBarrier();
	DWORD after=*sequence;
	UnmapViewOfFile(view);
	return before==after && before==data.sequence && Valid(data,GetTickCount());
}

inline int Count( DWORD mask )
{
	int count=0;
	for (;mask;mask&=mask-1) count++;
	return count;
}

inline int Height( DWORD mask, int dpi, int available )
{
	int rows=(Count(mask)+1)/2;
	if (!rows) return 0;
	int row=MulDiv(52,dpi,96);
	if (row*rows>available/3) row=available/(3*rows);
	return row>=MulDiv(24,dpi,96)?row*rows:0;
}

inline RECT Bounds( const RECT &content, int height )
{
	RECT rc={content.left,content.top-height,content.right,content.top};
	return rc;
}

inline bool Verify()
{
	Order order;
	wchar_t value[13];
	order.Parse(L"B!B420");
	order.Encode(value);
	if (wcscmp(value,L"B4201356789A")!=0) return false;
	order.Parse(L"");
	order.Encode(value);
	if (wcscmp(value,L"0123456789AB")!=0) return false;
	Frame f={};
	f.sequence=2; f.version=1; f.mask=1; f.tick=100;
	if (!Valid(f,110) || Valid(f,66000)) return false;
	f.sequence=3;
	if (Valid(f,110)) return false;
	f.sequence=4; f.mask=4096;
	return !Valid(f,110) && Height(0,96,900)==0 && Height(1,96,900)==52 &&
		Height(3,144,1200)==78 && Height(0xfff,96,900)==300 &&
		Height(0xfff,192,600)==0;
}
}
