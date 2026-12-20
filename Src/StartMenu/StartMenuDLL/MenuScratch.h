#pragma once

#include <cstddef>
#include <vector>

namespace MenuScratch
{
	// Keep small allocations warm. Release surge capacity only at menu close,
	// never while typing or between animation frames.
	template<class T>
	void ClearForIdle( std::vector<T> &items )
	{
		const std::size_t retainedBytes=16*1024;
		if (items.capacity()>retainedBytes/sizeof(T))
			std::vector<T>().swap(items);
		else
			items.clear();
	}
}

namespace MenuPaintRange
{
	// Rows may overlap or share a baseline. Both edges must be monotone
	// for the binary searches. Check once per layout, never per frame.
	template<class Rows>
	bool Ordered( const Rows &rows, int count )
	{
		if (count<=0 || (std::size_t)count>rows.size()) return false;
		for (int i=1;i<count;i++)
		{
			const auto &prev=rows[i-1].itemRect;
			const auto &next=rows[i].itemRect;
			if (prev.top>next.top || prev.bottom>next.bottom) return false;
		}
		return true;
	}

	struct Range { int first, end; };

	template<class Rows>
	Range Visible( const Rows &rows, int count, int top, int bottom )
	{
		if (bottom<=top) return {count,count};
		int lo=0,hi=count;
		while (lo<hi)
		{
			int mid=lo+(hi-lo)/2;
			if (rows[mid].itemRect.bottom<=top) lo=mid+1;
			else hi=mid;
		}
		const int first=lo;
		hi=count;
		while (lo<hi)
		{
			int mid=lo+(hi-lo)/2;
			if (rows[mid].itemRect.top<bottom) lo=mid+1;
			else hi=mid;
		}
		return {first,lo};
	}

	inline bool Verify()
	{
		struct Row { struct { int top,bottom; } itemRect; };
		std::vector<Row> rows(4096);
		for (int i=0;i<(int)rows.size();i++)
			rows[i].itemRect={i*24,i*24+24};
		int count=(int)rows.size();
		if (!Ordered(rows,count) || Ordered(rows,count+1)) return false;
		Range page=Visible(rows,count,3000*24,3010*24);
		if (page.first!=3000 || page.end!=3010) return false;
		rows[1]=rows[0];
		rows[2].itemRect.bottom=rows[2].itemRect.top;
		if (!Ordered(rows,count)) return false;
		for (int top : {-20,0,1,23,24,48,49,72,35149,98299,98304})
		{
			int bottom=top+53;
			Range range=Visible(rows,count,top,bottom);
			for (int i=0;i<count;i++)
			{
				const auto &r=rows[i].itemRect;
				if ((r.bottom>top && r.top<bottom)!=(i>=range.first && i<range.end)) return false;
			}
		}
		rows[3].itemRect.top=0;
		return !Ordered(rows,count) && Visible(rows,count,20,20).first==count;
	}
}
