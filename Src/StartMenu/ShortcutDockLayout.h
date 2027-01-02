#pragma once

#include <algorithm>
#include <cstdlib>
#include <vector>

namespace ShortcutDock
{
	enum Edge { Top, Bottom, Left, Right };
	enum class PinKind { Shortcut, Divider, Spacer };
	enum Action { None=-1, Add=-2, Previous=-3, Next=-4, Grip=-5 };

	// Size preferences are logical pixels. Keep the standard 32 px icon in
	// its original 46 px cell, and reduce the gaps for compact icons.
	constexpr int MinIcon=16, CompactIcon=20, StandardIcon=32, LargeIcon=48, MaxIcon=64;
	constexpr int MinOpacity=20, DefaultOpacity=100;
	inline int ClampOpacity(int percent) { return std::clamp(percent,MinOpacity,DefaultOpacity); }
	// The high byte of the packed accent carries the opacity percentage.
	// A zero high byte preserves the solid appearance of older controllers.
	inline unsigned int PackAppearance(unsigned int accent,int percent)
	{
		return (accent&0xffffffu)|(static_cast<unsigned int>(ClampOpacity(percent))<<24);
	}
	inline int ReadOpacity(unsigned int appearance)
	{
		const int percent=appearance>>24;
		return percent?ClampOpacity(percent):DefaultOpacity;
	}
	inline int OpacityAlpha(int percent,bool highContrast)
	{
		return highContrast?255:(ClampOpacity(percent)*255+50)/100;
	}
	inline int Scale(int value,int dpi) { return (value*dpi+48)/96; }
	// Rectangles with the same centre and length form a crisp plus at
	// fractional display scales, including even-pixel stroke widths.
	struct PlusMetrics
	{
		int before,after,arm;
	};
	inline PlusMetrics PlusGlyph(int icon,int dpi)
	{
		const int stroke=std::clamp(Scale(2,dpi),1,(std::max)(1,icon/3));
		return {stroke/2,stroke-stroke/2,(std::max)(0,(icon*3/5-stroke)/2)};
	}
	// Translate a boundary in the old list into an index after erasing
	// the source. A no-op must never be sent to the removal operation.
	inline int MoveDestination(int source,int boundary,int count)
	{
		if (source<0 || source>=count || boundary<0 || boundary>count) return None;
		const int destination=boundary-(boundary>source?1:0);
		return destination==source?None:destination;
	}
	inline int Cell(int icon,int dpi)
	{
		return Scale(icon+std::clamp((icon*7+8)/16,8,14),dpi);
	}

	// The grip gets the same seven logical pixels at every icon size.
	// Spacing between shortcuts only affects the long axis of the dock.
	inline int GripDepth(int dpi) { return Scale(7,dpi); }
	inline int DragSize(int initial,int dpi,int edge,int dx,int dy)
	{
		const int delta=edge==Top?dy:edge==Bottom?-dy:edge==Left?dx:-dx;
		const int target=Scale(initial,dpi)+delta;
		int best=initial;
		for (int i=MinIcon;i<=MaxIcon;++i)
			if (std::abs(Scale(i,dpi)-target)<std::abs(Scale(best,dpi)-target)) best=i;
		return best;
	}

	// All coordinates are physical pixels, including negative desktop origins.
	struct Layout
	{
		int x, y, width, height, step, pad, icon, dpi, edge;
		int first, previous, visible, count;
		bool vertical, paged;
		// Exclusive ends of visible slots, shared by painting, tooltips and hit testing.
		std::vector<int> ends;

		int Begin(int slot) const { return slot?ends[slot-1]:0; }

		int Thickness() const { return vertical?width:height; }
		int Slots() const { return visible+(paged?3:1); }
		int Item(int slot) const
		{
			if (slot<0 || slot>=Slots()) return None;
			if (slot==Slots()-1) return Add;
			if (paged && slot==0) return Previous;
			if (paged && slot==Slots()-2) return Next;
			return first+slot-(paged?1:0);
		}
		// Only the edge facing the workspace resizes. Keep the hit area
		// outside the resting icon, including on small work areas.
		bool OnGrip(int px,int py) const
		{
			if (px<0 || py<0 || px>=width || py>=height) return false;
			int distance=edge==Top?height-1-py:edge==Bottom?py:edge==Left?width-1-px:px;
			return distance<(std::min)(GripDepth(dpi),(Thickness()-icon)/2);
		}
		int Hit(int px,int py) const
		{
			if (px<pad || py<pad || px>=width-pad || py>=height-pad) return None;
			const int position=(vertical?py:px)-pad;
			return Item((int)(std::upper_bound(ends.begin(),ends.end(),position)-ends.begin()));
		}

		// Insertion boundaries include narrow divider/spacer cells and the
		// add area on the last page. Accept a small overrun along the long
		// axis at the ends, while dropping away from the dock cancels.
		int InsertionBoundary(int px,int py,int source) const
		{
			const int across=vertical?px:py;
			if (ends.empty() || across<pad || across>=Thickness()-pad) return None;
			const int pos=(vertical?py:px)-pad;
			const int tolerance=pad+Scale(8,dpi);
			if (pos<0) return first==0 && pos>=-tolerance?0:None;
			if (pos>=ends.back())
				return first+visible==count && pos<ends.back()+tolerance?count:None;
			const int slot=(int)(std::upper_bound(ends.begin(),ends.end(),pos)-ends.begin());
			const int id=Item(slot);
			if (id==Add && first+visible==count) return count;
			if (id<0) return None;
			// On the exact centre, favour the direction a dragged icon
			// travels. Otherwise the nearest boundary wins.
			const int centre=Begin(slot)+(ends[slot]-Begin(slot))/2;
			return id+(pos>centre || (pos==centre && id>source)?1:0);
		}
		// External copies use the same before/after boundaries, including
		// separators. Unlike a captured reorder, the whole drop surface
		// (including padding and grip) is valid. The + always appends;
		// navigation cells insert at the visible page's adjacent boundary.
		int DropBoundary(int px,int py) const
		{
			if (ends.empty() || px<0 || py<0 || px>=width || py>=height) return None;
			const int pos=std::clamp((vertical?py:px)-pad,0,ends.back()-1);
			const int slot=(int)(std::upper_bound(ends.begin(),ends.end(),pos)-ends.begin());
			const int id=Item(slot);
			if (id==Add) return count;
			if (id==Previous) return first;
			if (id==Next) return first+visible;
			if (id<0) return None;
			return id+(pos>=Begin(slot)+(ends[slot]-Begin(slot))/2?1:0);
		}
		int InsertionPixel(int boundary) const
		{
			if (ends.empty() || boundary<first || boundary>first+visible) return None;
			return pad+Begin(boundary-first+(paged?1:0));
		}
	};

	template<typename KindAt>
	inline Layout Arrange(int left,int top,int right,int bottom,int dpi,int edge,int count,int offset,int size,KindAt kindAt)
	{
		Layout out={};
		out.vertical=edge==Left || edge==Right;
		out.count=count;
		out.dpi=dpi;
		out.edge=edge;
		size=std::clamp(size,MinIcon,MaxIcon);
		const int across=out.vertical?right-left:bottom-top;
		const int along=out.vertical?bottom-top:right-left;
		const int margin=(std::min)({Scale(8,dpi),along/16,across/8});
		out.pad=margin/2;
		const int space=along-2*(margin+out.pad);
		// Leave room for one pin, both navigation arrows and the add button.
		out.step=(std::max)(1,(std::min)({Cell(size,dpi),space/4,across-2*(margin+out.pad)}));
		out.icon=(std::max)(1,(std::min)(Scale(size,dpi),out.step*5/6));
		auto span=[&](int index)
		{
			const auto kind=kindAt(index);
			if (kind==PinKind::Shortcut) return out.step;
			return (std::min)(out.step,Scale(kind==PinKind::Divider?12:18,dpi));
		};

		// A line takes less room than a shortcut. Fit by actual span and
		// reserve both arrows only if the pins plus the add button overflow.
		int room=space-out.step;
		for (int i=0;i<count;++i)
			if ((room-=span(i))<0) { out.paged=true; break; }
		int end=count;
		if (out.paged)
		{
			const int capacity=space-3*out.step;
			out.first=std::clamp(offset,0,count-1);
			end=out.first;
			room=capacity;
			while (end<count && span(end)<=room) room-=span(end++);
			if (end==count)
				while (out.first && span(out.first-1)<=room) room-=span(--out.first);
			// Count backwards in pixels, so the previous page cannot skip
			// a shortcut when the current page contains several narrow spacers.
			out.previous=out.first;
			room=capacity;
			while (out.previous && span(out.previous-1)<=room) room-=span(--out.previous);
		}
		out.visible=end-out.first;
		out.ends.reserve(out.Slots());
		int used=0;
		for (int slot=0;slot<out.Slots();++slot)
		{
			const int id=out.Item(slot);
			used+=id<0?out.step:span(id);
			out.ends.push_back(used);
		}
		const int length=used+2*out.pad;
		const int thickness=(std::min)(out.step+2*out.pad,out.icon+2*GripDepth(dpi));
		out.width=out.vertical?thickness:length;
		out.height=out.vertical?length:thickness;
		out.x=edge==Left?left+margin:edge==Right?right-margin-out.width:left+(right-left-out.width)/2;
		out.y=edge==Top?top+margin:edge==Bottom?bottom-margin-out.height:top+(bottom-top-out.height)/2;
		return out;
	}

	inline Layout Arrange(int left,int top,int right,int bottom,int dpi,int edge,int count,int offset,int size=StandardIcon)
	{
		return Arrange(left,top,right,bottom,dpi,edge,count,offset,size,[](int){return PinKind::Shortcut;});
	}
}
