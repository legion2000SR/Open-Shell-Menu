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
	// Move by visible position, keeping disabled IDs in their existing slots.
	bool Move(DWORD mask,int from,int to)
	{
		int slots[12], count=0;
		for (int i=0;i<12;i++)
			if (mask&(1u<<ids[i])) slots[count++]=i;
		if (from<0 || to<0 || from>=count || to>=count || from==to) return false;
		int item=ids[slots[from]];
		int step=from<to?1:-1;
		for (int i=from;i!=to;i+=step) ids[slots[i]]=ids[slots[i+step]];
		ids[slots[to]]=item;
		return true;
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

// Painting and pointer handling share the same gutters and odd final row.
inline RECT Tile(const RECT &area,int count,int slot,int pad)
{
	int height=(area.bottom-area.top)/((count+1)/2);
	int top=area.top+(slot/2)*height;
	int mid=(area.left+area.right)/2;
	RECT tile={(slot&1)?mid+pad:area.left,top,(slot&1)||slot==count-1?area.right:mid,top+height-pad};
	return tile;
}

inline int Hit(const RECT &area,int count,int pad,POINT pt)
{
	if (count<2 || !PtInRect(&area,pt)) return -1;
	for (int slot=0;slot<count;slot++)
	{
		RECT tile=Tile(area,count,slot,pad);
		if (PtInRect(&tile,pt)) return slot;
	}
	return -1;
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
	// Five readings with two disabled gaps. Moving to the wide row shifts
	// the visible items only. A cancelled or out-of-range move changes nothing.
	if (!order.Move(0x75,0,4) || order.Move(0x75,4,-1)) return false;
	order.Encode(value);
	if (wcscmp(value,L"2143560789AB")!=0 || !order.Move(0x75,4,0)) return false;
	order.Encode(value);
	if (wcscmp(value,L"0123456789AB")!=0) return false;
	RECT area={10,10,222,166};
	if (Hit(area,5,4,POINT{120,12})!=1 || Hit(area,5,4,POINT{118,12})!=-1 ||
		Hit(area,5,4,POINT{210,120})!=4 || Hit(area,5,4,POINT{20,59})!=-1 ||
		Hit(area,1,4,POINT{20,12})!=-1) return false;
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
