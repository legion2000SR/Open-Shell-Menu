// Classic Shell (c) 2009-2017, Ivo Beltchev
// Open-Shell (c) 2017-2018, The Open-Shell Team
// Confidential information of Ivo Beltchev. Not for disclosure or distribution without prior written consent from the author

#pragma once

#include <vector>
#include "ItemManager.h"

// Returns true if the given app has a non-empty jumplist
bool HasJumplist( const wchar_t *appid );

struct CJumpItem
{
	CJumpItem( void ) { type=TYPE_UNKNOWN; hash=0; bHidden=bHasArguments=false; }
	enum Type
	{
		TYPE_UNKNOWN,
		TYPE_ITEM, // IShellItem
		TYPE_LINK, // IShellLink
		TYPE_SEPARATOR,
	};
	Type type;
	unsigned int hash;
	bool bHidden;
	bool bHasArguments;
	CString name;
	CComPtr<IUnknown> pItem;
};

struct CJumpGroup
{
	CJumpGroup( void ) { type=TYPE_RECENT; bHidden=false; }
	enum Type
	{
		TYPE_RECENT,
		TYPE_FREQUENT,
		TYPE_TASKS,
		TYPE_CUSTOM,
		TYPE_PINNED,
	};
	
	Type type;
	bool bHidden;
	CString name;
	std::vector<CJumpItem> items;
};

struct CJumpList
{
	std::vector<CJumpGroup> groups;

	void Clear( void ) { groups.clear(); }

	// Keep shell indices intact for pin/unpin, drag and activation.
	std::vector<int> DisplayOrder( bool enhanced ) const
	{
		std::vector<int> order;
		order.reserve(groups.size());
		for (int pass=0;pass<(enhanced?3:1);++pass)
			for (int i=0;i<(int)groups.size();++i)
			{
				const CJumpGroup &g=groups[i];
				if (g.bHidden) continue;
				int priority=g.type==CJumpGroup::TYPE_PINNED?0:g.type==CJumpGroup::TYPE_TASKS?1:2;
				if (!enhanced || priority==pass) order.push_back(i);
			}
		return order;
	}

	static bool VerifyDisplayOrder()
	{
		CJumpList list;
		list.groups.resize(5);
		list.groups[1].type=CJumpGroup::TYPE_PINNED;
		list.groups[2].bHidden=true;
		list.groups[3].type=CJumpGroup::TYPE_TASKS;
		return list.DisplayOrder(false)==std::vector<int>({0,1,3,4}) &&
			list.DisplayOrder(true)==std::vector<int>({1,3,0,4}) &&
			list.groups[0].type==CJumpGroup::TYPE_RECENT;
	}
};

// Returns the jumplist for the given shortcut
bool GetJumplist( const wchar_t *appid, CJumpList &list, int maxCount, int maxHeight, int sepHeight, int itemHeight );

// Executes the given item using the correct application
bool ExecuteJumpItem( const CItemManager::ItemInfo *pAppInfo, const CJumpItem &item, HWND hwnd );

// Removes the given item from the jumplist
void RemoveJumpItem( const CItemManager::ItemInfo *pAppInfo, CJumpList &list, int groupIdx, int itemIdx );

// Pins or unpins the given item from the jumplist
void PinJumpItem( const CItemManager::ItemInfo *pAppInfo, const CJumpList &list, int groupIdx, int itemIdx, bool bPin, int pinIndex );
