// Classic Shell (c) 2009-2017, Ivo Beltchev
// Open-Shell (c) 2017-2018, The Open-Shell Team
// Confidential information of Ivo Beltchev. Not for disclosure or distribution without prior written consent from the author

#pragma once

#include <vector>

// Update periods are stored as hours, with a one-hour minimum retry delay.
constexpr int DEFAULT_UPDATE_CHECK_HOURS=24;
constexpr int NormalizeUpdateCheckHours(int hours)
{
	return hours==1 || hours==6 || hours==12 || hours==24 || hours==48 || hours==168 ?
		hours : DEFAULT_UPDATE_CHECK_HOURS;
}
constexpr bool IsUpdateCheckDue(DWORD now, DWORD lastSuccess, DWORD lastAttempt, int hours)
{
	return (!lastSuccess || now<lastSuccess || now-lastSuccess>=DWORD(NormalizeUpdateCheckHours(hours)*100)) &&
		(!lastAttempt || now<lastAttempt || now-lastAttempt>=100);
}
static_assert(IsUpdateCheckDue(2400,0,0,24), "First check must be due");
static_assert(!IsUpdateCheckDue(2399,100,100,24), "Daily interval must be respected");
static_assert(IsUpdateCheckDue(2500,100,100,24), "Daily interval must expire");
static_assert(!IsUpdateCheckDue(199,0,100,1), "Do not retry a failure immediately");
static_assert(IsUpdateCheckDue(200,0,100,1), "Retry after one hour");
static_assert(NormalizeUpdateCheckHours(-1)==24, "Invalid periods use daily default");

enum TVersionCheck
{
	CHECK_AUTO,
	CHECK_AUTO_WAIT,
	CHECK_UPDATE,
};

enum TSettingsComponent;

struct VersionData
{
	bool bValid = false;
	DWORD newVersion = 0;
	CString downloadUrl;
	CString downloadSigner;
	CString assetDigest;
	DWORD assetBytes = 0;
	CString news;
	CString updateLink;
	bool bNewVersion = false;
	bool bIgnoreVersion = false;

	~VersionData( void ) { Clear(); }
	void Clear( void );
	void Swap( VersionData &data );

	enum TLoadResult
	{
		LOAD_OK,
		LOAD_ERROR, // the file is missing some data
		LOAD_BAD_VERSION, // the version is wrong
		LOAD_BAD_FILE, // the file is corrupted
	};

	TLoadResult Load(bool official);
	static bool VerifyReleaseMetadata();
private:
	TLoadResult ParseReleases(const std::vector<char> &buf, bool official);
	void operator=( const VersionData& );
};

// Shared downloader keeps the metadata and setup transport policy identical.
std::vector<char> DownloadUrl(const wchar_t *url, DWORD limit = 16*1024*1024);

typedef void (*tNewVersionCallback)( VersionData &data );

// 0 - fail, 1 - success, 2 - cancel
DWORD CheckForNewVersion( HWND owner, TSettingsComponent component, TVersionCheck check, tNewVersionCallback callback );
DWORD DownloadNewVersion( HWND owner, TSettingsComponent component, const wchar_t *url, const wchar_t *signer, CString &fname, CString &error );
