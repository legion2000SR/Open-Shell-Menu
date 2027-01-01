#pragma once

// Read-only, bounded snapshot from WidgetFeed.cs. Never wait for a sensor
// or keep a mapping alive across helper restarts.
namespace HardwareWidgets
{
const int Channels=14;
// Keep sensor IDs stable in shared memory. Only the menu changes presentation.
// Each ID is a hex digit. Ignore invalid/duplicate IDs and append missing ones.
struct Order
{
	int ids[Channels];
	void Parse(const wchar_t *value)
	{
		unsigned int seen=0;
		int count=0;
		for (int i=0;value && i<Channels && value[i];i++)
		{
			wchar_t ch=value[i];
			int id=ch>=L'0' && ch<=L'9'?ch-L'0':ch>=L'A' && ch<=L'D'?10+ch-L'A':-1;
			if (id<0 || (seen&(1u<<id))) continue;
			ids[count++]=id;
			seen|=1u<<id;
		}
		for (int id=0;id<Channels;id++)
			if (!(seen&(1u<<id))) ids[count++]=id;
	}
	// Move by visible position, keeping disabled IDs in their existing slots.
	bool Move(DWORD mask,int from,int to)
	{
		int slots[Channels], count=0;
		for (int i=0;i<Channels;i++)
			if (mask&(1u<<ids[i])) slots[count++]=i;
		if (from<0 || to<0 || from>=count || to>=count || from==to) return false;
		int item=ids[slots[from]];
		int step=from<to?1:-1;
		for (int i=from;i!=to;i+=step) ids[slots[i]]=ids[slots[i+step]];
		ids[slots[to]]=item;
		return true;
	}
	void Encode(wchar_t (&value)[Channels+1]) const
	{
		for (int i=0;i<Channels;i++) value[i]=L"0123456789ABCD"[ids[i]];
		value[Channels]=0;
	}
};

struct Line
{
	DWORD color;
	int samples[24]; // Network rates in 10 B/s steps, Vcore in mV, all other readings in tenths.
};
struct Frame
{
	DWORD sequence, version, tick, mask;
	Line lines[Channels];
};
static_assert(sizeof(Frame)==1416,"Widget feed layout mismatch");

inline bool Valid( const Frame &data, DWORD now )
{
	return data.sequence && !(data.sequence&1) && data.version==3 &&
		data.mask && !(data.mask&~0x3fffu) && now-data.tick<=65000;
}

inline bool Read( Frame &data )
{
	HANDLE file=OpenFileMapping(FILE_MAP_READ,FALSE,L"Local\\LegionShell.StartWidgets.v3");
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

enum TileSize { Standard, Compact, Wide, Large };

inline TileSize SizeOf(DWORD sizes,int id)
{
	unsigned int size=(sizes>>(2*id))&3;
	return static_cast<TileSize>(size);
}

inline TileSize StepSize(TileSize size,bool increase)
{
	switch (size)
	{
	case Compact: return increase?Standard:Compact;
	case Standard: return increase?Wide:Compact;
	case Wide: return increase?Large:Standard;
	default: return increase?Large:Wide;
	}
}

// A publication can change only its timestamp or hidden readings. Retain
// the new snapshot without forcing a repaint; compact tiles display only
// the latest value, while standard/wide tiles also display the history.
inline DWORD MergeSnapshot(Frame &current, Frame *next, DWORD sizes)
{
	if (!next)
	{
		if (!current.sequence) return 0;
		current.sequence=0;
		return current.mask;
	}
	if (next->sequence==current.sequence && next->tick==current.tick) return 0;
	const DWORD selected=current.mask;
	DWORD dirty=current.sequence?0:selected;
	for (int i=0;i<Channels;i++)
	{
		const DWORD bit=1u<<i;
		if (!(next->mask&bit)) memset(&next->lines[i],0xff,sizeof(Line));
		if (!(selected&bit)) continue;
		const Line &before=current.lines[i], &after=next->lines[i];
		if (before.color!=after.color ||
			(SizeOf(sizes,i)==Compact ? before.samples[23]!=after.samples[23] :
				memcmp(before.samples,after.samples,sizeof(before.samples))!=0))
			dirty|=bit;
	}
	current=*next;
	current.mask=selected;
	return dirty;
}

inline const wchar_t *Key(int id)
{
	static const wchar_t *const keys[]={L"WidgetCpu",L"WidgetGpu",L"WidgetCpuLoad",L"WidgetGpuLoad",
		L"WidgetRam",L"WidgetVram",L"WidgetCpuPower",L"WidgetGpuPower",L"WidgetDownload",L"WidgetUpload",L"WidgetFan",L"WidgetDrive",L"WidgetBoardFan",L"WidgetVcore"};
	return keys[id];
}

inline RECT Bounds(const RECT &content,int height)
{
	RECT rc={content.left,content.top-height,content.right,content.top};
	return rc;
}

// Slot geometry is stable throughout a drag. Settings follow the sensor ID.
struct Layout
{
	int ids[Channels], row[Channels], units[Channels+1];
	int count=0, rows=0;
	DWORD compactSlots=0;

	Layout(DWORD mask,const Order &order,DWORD sizes)
	{
		for (int id : order.ids)
			if (mask&(1u<<id))
			{
				if (SizeOf(sizes,id)==Compact) compactSlots|=1u<<count;
				ids[count++]=id;
			}
		units[0]=0;
		for (int slot=0;slot<count;)
		{
			TileSize size=SizeOf(sizes,ids[slot]);
			bool pair=size<Wide && slot+1<count && SizeOf(sizes,ids[slot+1])<Wide;
			bool compact=size==Compact && (!pair || SizeOf(sizes,ids[slot+1])==Compact);
			row[slot++]=rows;
			if (pair) row[slot++]=rows;
			units[rows+1]=units[rows]+(size==Large?80:compact?36:52);
			rows++;
		}
	}

	int Height(int dpi,int available) const
	{
		if (!rows) return 0;
		int desired=MulDiv(units[rows],dpi,96);
		int cap=available/3;
		int minimum=rows*MulDiv(24,dpi,96);
		if (cap<minimum) return 0;
		return desired<cap?desired:cap;
	}

	RECT Tile(const RECT &area,int slot,int dpi) const
	{
		int r=row[slot], pad=MulDiv(4,dpi,96), mid=(area.left+area.right)/2;
		int h=area.bottom-area.top;
		int minimum=MulDiv(24,dpi,96);
		if (minimum*rows>h) minimum=h/rows;
		int extra=h-minimum*rows, weight=units[rows]-24*rows;
		auto edge=[&](int index) { return area.top+minimum*index+MulDiv(extra,units[index]-24*index,weight); };
		RECT tile={slot>0 && row[slot-1]==r?mid+pad:area.left,edge(r),
			slot+1<count && row[slot+1]==r?mid:area.right,edge(r+1)-pad};
		// A standard neighbour sets the row height, not the compact tile's hit area.
		if (compactSlots&(1u<<slot))
		{
			int bottom=tile.top+MulDiv(36,dpi,96)-pad;
			if (tile.bottom>bottom) tile.bottom=bottom;
		}
		return tile;
	}

	// Only a drag may land in the gutter or the unused part of a short tile.
	// Keep the original row and column edges fixed throughout the preview.
	int Drop(const RECT &area,int dpi,POINT pt) const
	{
		if (!PtInRect(&area,pt)) return -1;
		for (int slot=0;slot<count;slot++)
		{
			int last=slot;
			if (slot+1<count && row[slot+1]==row[slot]) last++;
			if (last+1==count || pt.y<Tile(area,last+1,dpi).top)
				return last!=slot && pt.x>=(area.left+area.right)/2+MulDiv(4,dpi,96)/2?last:slot;
			slot=last;
		}
		return -1;
	}

	int Hit(const RECT &area,int dpi,POINT pt) const
	{
		if (!PtInRect(&area,pt)) return -1;
		for (int slot=0;slot<count;slot++)
		{
			RECT tile=Tile(area,slot,dpi);
			if (PtInRect(&tile,pt)) return slot;
		}
		return -1;
	}
};

inline bool Verify()
{
	Order order;
	wchar_t value[Channels+1];
	order.Parse(L"0123456789AB"); // old saved order must acquire both new IDs
	order.Encode(value);
	if (wcscmp(value,L"0123456789ABCD") || !order.Move(0x3000,1,0) || order.ids[12]!=13) return false;
	if (StepSize(Compact,false)!=Compact || StepSize(Compact,true)!=Standard || StepSize(Standard,true)!=Wide ||
		StepSize(Wide,true)!=Large || StepSize(Large,true)!=Large || StepSize(Large,false)!=Wide ||
		StepSize(Wide,false)!=Standard || StepSize(Standard,false)!=Compact) return false;
	order.Parse(L"B!B420");
	order.Encode(value);
	if (wcscmp(value,L"B4201356789ACD")!=0) return false;
	order.Parse(L"");
	order.Encode(value);
	if (wcscmp(value,L"0123456789ABCD")!=0) return false;
	// Five readings with two disabled gaps. Moving to the wide row shifts
	// the visible items only. A cancelled or out-of-range move changes nothing.
	if (!order.Move(0x75,0,4) || order.Move(0x75,4,-1)) return false;
	order.Encode(value);
	if (wcscmp(value,L"2143560789ABCD")!=0 || !order.Move(0x75,4,0)) return false;
	order.Encode(value);
	if (wcscmp(value,L"0123456789ABCD")!=0) return false;
	// Stacked and left-hand displays use negative desktop coordinates.
	// Verify tile centres and gaps at mixed scaling with every size present.
	for (int dpi : {96,120,144,168,192,240})
	{
		Layout mixedSizes(15,order,Compact|(Wide<<4)|(Large<<6));
		RECT stacked={-610,-1350,-210,-1350+mixedSizes.Height(dpi,1800)};
		for (int slot=0;slot<mixedSizes.count;slot++)
		{
			RECT tile=mixedSizes.Tile(stacked,slot,dpi);
			POINT centre={(tile.left+tile.right)/2,(tile.top+tile.bottom)/2};
			if (mixedSizes.Drop(stacked,dpi,centre)!=slot || mixedSizes.Drop(stacked,dpi,POINT{centre.x,tile.bottom})!=slot ||
				mixedSizes.Drop(stacked,dpi,POINT{centre.x,stacked.bottom})!=-1 || mixedSizes.Hit(stacked,dpi,centre)!=slot ||
				mixedSizes.Hit(stacked,dpi,POINT{centre.x,tile.bottom})!=-1) return false;
		}
	}
	RECT area={10,10,222,166};
	Layout normal(31,order,0), single(1,order,0);
	if (normal.Hit(area,96,POINT{120,12})!=1 || normal.Hit(area,96,POINT{118,12})!=-1 ||
		normal.Hit(area,96,POINT{210,120})!=4 || normal.Hit(area,96,POINT{20,59})!=-1 ||
		single.Hit(area,96,POINT{20,12})!=0) return false;
	Layout left(3,order,Compact), right(3,order,Compact<<2);
	for (int dpi : {96,120,144,192})
	{
		RECT pair={0,0,240,left.Height(dpi,1200)};
		int compactBottom=MulDiv(36,dpi,96)-MulDiv(4,dpi,96), tall=pair.bottom-MulDiv(4,dpi,96);
		if (left.Tile(pair,0,dpi).bottom!=compactBottom || left.Tile(pair,1,dpi).bottom!=tall ||
			right.Tile(pair,0,dpi).bottom!=tall || right.Tile(pair,1,dpi).bottom!=compactBottom ||
			left.Hit(pair,dpi,POINT{20,compactBottom})!=-1 || right.Hit(pair,dpi,POINT{20,compactBottom})!=0) return false;
	}
	Layout hero(7,order,Large);
	if (hero.rows!=2 || hero.Height(96,900)!=132 || hero.Tile(area,0,96).right!=area.right ||
		hero.Hit(area,96,POINT{170,30})!=0) return false;
	Layout mixed(15,order,Compact|(Compact<<2)|(Wide<<4));
	if (mixed.rows!=3 || mixed.Height(96,900)!=140 || mixed.Tile(area,2,96).right!=222) return false;
	Frame current={};
	current.sequence=2; current.mask=3; current.tick=100;
	Frame next=current; next.sequence=4; next.tick=200; next.mask=7;
	next.lines[2].samples[23]=42; // invisible reading
	if (MergeSnapshot(current,&next,0)!=0 || current.tick!=200 || current.mask!=3) return false;
	next=current; next.sequence=6; next.lines[0].samples[0]=1;
	// Compact history is invisible. Standard history is visible.
	if (MergeSnapshot(current,&next,Compact)!=0) return false;
	next=current; next.sequence=8; next.lines[1].samples[0]=2;
	if (MergeSnapshot(current,&next,Compact)!=2) return false;
	next=current; next.sequence=10; next.lines[0].samples[23]=3;
	if (MergeSnapshot(current,&next,Compact)!=1 || MergeSnapshot(current,NULL,0)!=3 ||
		MergeSnapshot(current,NULL,0)!=0) return false;
	next.sequence=12;
	if (MergeSnapshot(current,&next,0)!=3) return false;
	Frame f={};
	f.sequence=2; f.version=3; f.mask=1; f.tick=100;
	if (!Valid(f,110) || Valid(f,66000)) return false;
	f.sequence=3;
	if (Valid(f,110)) return false;
	f.sequence=4; f.mask=0x3fff;
	if (!Valid(f,110)) return false;
	f.mask=16384;
	return !Valid(f,110) && Layout(0,order,0).Height(96,900)==0 && Layout(1,order,0).Height(96,900)==52 &&
		Layout(3,order,0).Height(144,1200)==78 && Layout(0xfff,order,0).Height(96,900)==300 &&
		Layout(0xfff,order,0).Height(192,600)==0;
}
}
