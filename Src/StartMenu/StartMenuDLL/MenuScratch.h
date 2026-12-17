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
