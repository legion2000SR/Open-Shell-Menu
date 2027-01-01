#pragma once

#include <algorithm>

namespace ShortcutDock
{
	enum Edge { Top, Bottom, Left, Right };
	enum Action { None=-1, Add=-2, Previous=-3, Next=-4 };

	// All coordinates are physical pixels, including negative desktop origins.
	struct Layout
	{
		int x, y, width, height, step, pad;
		int first, visible, count;
		bool vertical, paged;

		int Slots() const { return visible+(paged?3:1); }
		int Item(int slot) const
		{
			if (slot<0 || slot>=Slots()) return None;
			if (slot==Slots()-1) return Add;
			if (paged && slot==0) return Previous;
			if (paged && slot==Slots()-2) return Next;
			return first+slot-(paged?1:0);
		}
		int Hit(int px,int py) const
		{
			if (px<pad || py<pad || px>=width-pad || py>=height-pad) return None;
			return Item(((vertical?py:px)-pad)/step);
		}
	};

	inline Layout Arrange(int left,int top,int right,int bottom,int dpi,int edge,int count,int offset)
	{
		Layout out={};
		out.vertical=edge==Left || edge==Right;
		out.count=count;
		auto scale=[dpi](int value) { return (value*dpi+48)/96; };
		const int across=out.vertical?right-left:bottom-top;
		const int along=out.vertical?bottom-top:right-left;
		const int margin=(std::min)({scale(8),along/16,across/8});
		out.pad=margin/2;
		const int space=along-2*(margin+out.pad);
		// Leave room for one pin, both navigation arrows and the add button.
		out.step=(std::max)(1,(std::min)({scale(46),space/4,across-2*(margin+out.pad)}));
		const int capacity=space/out.step;
		out.paged=count+1>capacity;
		out.visible=out.paged?(std::max)(1,capacity-3):count;
		out.first=std::clamp(offset,0,count-out.visible);
		const int length=out.Slots()*out.step+2*out.pad;
		const int thickness=out.step+2*out.pad;
		out.width=out.vertical?thickness:length;
		out.height=out.vertical?length:thickness;
		out.x=edge==Left?left+margin:edge==Right?right-margin-out.width:left+(right-left-out.width)/2;
		out.y=edge==Top?top+margin:edge==Bottom?bottom-margin-out.height:top+(bottom-top-out.height)/2;
		return out;
	}
}
