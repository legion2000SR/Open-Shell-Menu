#pragma once
#include <bcrypt.h>
#include <shobjidl.h>
#pragma comment(lib,"bcrypt.lib")
#pragma comment(lib,"version.lib")

// Only scheduled checks use this path. Explicit downloads keep their existing UI.
namespace AutomaticUpdate
{
	static bool Eligible(const VersionData &data)
	{
		if (!data.bValid || !data.bNewVersion || data.bIgnoreVersion || !data.newVersion ||
			!data.assetBytes || data.assetBytes>256*1024*1024 || data.assetDigest.GetLength()!=64 ||
			data.assetDigest.SpanIncluding(L"0123456789abcdefABCDEF").GetLength()!=64)
			return false;
		CString tag, expected;
		tag.Format(L"v%u.%u.%u",data.newVersion>>24,(data.newVersion>>16)&255,data.newVersion&65535);
		expected.Format(L"https://github.com/legion2000SR/Open-Shell-Menu/releases/download/%s/LegionShell-%s-Windows-x64.exe",
			tag.GetString(),tag.GetString());
		return data.downloadUrl==expected;
	}

	static bool Matches(const std::vector<char> &payload, const VersionData &data)
	{
		if (payload.empty() || payload.size()!=data.assetBytes) return false;
		BCRYPT_ALG_HANDLE algorithm=NULL;
		BCRYPT_HASH_HANDLE hash=NULL;
		BYTE result[32]={};
		bool ok=BCryptOpenAlgorithmProvider(&algorithm,BCRYPT_SHA256_ALGORITHM,NULL,0)>=0 &&
			BCryptCreateHash(algorithm,&hash,NULL,0,NULL,0,0)>=0 &&
			BCryptHashData(hash,(PUCHAR)payload.data(),(ULONG)payload.size(),0)>=0 &&
			BCryptFinishHash(hash,result,sizeof(result),0)>=0;
		if (hash) BCryptDestroyHash(hash);
		if (algorithm) BCryptCloseAlgorithmProvider(algorithm,0);
		if (!ok) return false;
		CString digest;
		for (BYTE b:result) digest.AppendFormat(L"%02x",(unsigned)b);
		return digest.CompareNoCase(data.assetDigest)==0;
	}

	static ULONGLONG Build(const wchar_t *path)
	{
		DWORD unused=0;
		DWORD size=GetFileVersionInfoSizeW(path,&unused);
		if (!size || size>1024*1024) return 0;
		std::vector<BYTE> block(size);
		VS_FIXEDFILEINFO *info=NULL;
		UINT length=0;
		if (!GetFileVersionInfoW(path,0,size,block.data()) ||
			!VerQueryValueW(block.data(),L"\\",(void**)&info,&length) ||
			length<sizeof(*info) || info->dwSignature!=VS_FFI_SIGNATURE) return 0;
		return ((ULONGLONG)info->dwProductVersionMS<<32)|info->dwProductVersionLS;
	}

	static bool SaveAndStart(const VersionData &data, const CString &path, ULONGLONG installed)
	{
		auto payload=DownloadUrl(data.downloadUrl,data.assetBytes);
		if (!Matches(payload,data)) return false;
		HANDLE file=CreateFileW(path,GENERIC_WRITE,0,NULL,CREATE_NEW,FILE_ATTRIBUTE_NORMAL,NULL);
		if (file==INVALID_HANDLE_VALUE) return false;
		DWORD written=0;
		bool saved=WriteFile(file,payload.data(),data.assetBytes,&written,NULL) && written==data.assetBytes;
		CloseHandle(file);
		if (!saved) return false;

		// Apply the Windows attachment policy before rechecking the saved bytes.
		CComPtr<IAttachmentExecute> attachment;
		if (FAILED(attachment.CoCreateInstance(CLSID_AttachmentServices)) ||
			FAILED(attachment->SetSource(data.downloadUrl)) ||
			FAILED(attachment->SetLocalPath(path)) || attachment->Save()!=S_OK) return false;

		file=CreateFileW(path,GENERIC_READ,FILE_SHARE_READ,NULL,OPEN_EXISTING,FILE_FLAG_OPEN_REPARSE_POINT,NULL);
		if (file==INVALID_HANDLE_VALUE) return false;
		CHandle lock(file);
		BY_HANDLE_FILE_INFORMATION info={};
		DWORD read=0;
		if (!GetFileInformationByHandle(file,&info) || (info.dwFileAttributes&FILE_ATTRIBUTE_REPARSE_POINT) ||
			info.nNumberOfLinks!=1 || info.nFileSizeHigh || info.nFileSizeLow!=data.assetBytes ||
			!ReadFile(file,payload.data(),data.assetBytes,&read,NULL) || read!=data.assetBytes ||
			!Matches(payload,data) || Build(path)<=installed) return false;

		SHELLEXECUTEINFOW launch={sizeof(launch)};
		launch.fMask=SEE_MASK_NOASYNC|SEE_MASK_NOCLOSEPROCESS;
		launch.lpFile=path;
		launch.lpParameters=L"--auto-update";
		launch.nShow=SW_SHOWNORMAL;
		if (!ShellExecuteExW(&launch)) return false;
		if (launch.hProcess) CloseHandle(launch.hProcess);
		return true;
	}

	static bool TryStart(const VersionData &data)
	{
		// Never inherit an elevated token or issue a runas request.
		if (!Eligible(data) || IsUserAnAdmin()) return false;
		wchar_t current[MAX_PATH]={}, temp[MAX_PATH]={}, name[64]={};
		DWORD length=GetModuleFileNameW(NULL,current,MAX_PATH);
		if (!length || length>=MAX_PATH) return false;
		ULONGLONG installed=Build(current);
		length=GetTempPathW(MAX_PATH,temp);
		GUID id={};
		if (!installed || !length || length>=MAX_PATH || FAILED(CoCreateGuid(&id)) ||
			!StringFromGUID2(id,name,_countof(name))) return false;
		CString dir(temp);
		dir+=L"LegionShell-";
		dir+=name;
		CString path=dir+L"\\LegionShellSetup.exe";
		if (path.GetLength()>=MAX_PATH || !CreateDirectoryW(dir,NULL)) return false;
		bool started=false;
		try { started=SaveAndStart(data,path,installed); }
		catch (...) { started=false; }
		if (!started)
		{
			DeleteFileW(path);
			RemoveDirectoryW(dir);
		}
		return started;
	}

	// Offline regression. No download, launch, settings change or elevation.
	static bool Verify()
	{
		if (!VersionData::VerifyReleaseMetadata()) return false;
		VersionData data;
		data.bValid=data.bNewVersion=true;
		data.newVersion=21;
		data.downloadUrl=L"https://github.com/legion2000SR/Open-Shell-Menu/releases/download/v0.0.21/LegionShell-v0.0.21-Windows-x64.exe";
		if (Eligible(data)) return false;
		data.assetBytes=3;
		data.assetDigest=L"ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";
		std::vector<char> bytes={'a','b','c'};
		if (!Eligible(data) || !Matches(bytes,data)) return false;
		bytes[0]='d';
		if (Matches(bytes,data)) return false;
		data.bIgnoreVersion=true;
		if (Eligible(data)) return false;
		data.bIgnoreVersion=false;
		data.newVersion=22;
		if (Eligible(data)) return false;
		data.newVersion=21;
		data.downloadUrl+=L"?redirect=1";
		wchar_t path[MAX_PATH]={};
		return !Eligible(data) && GetModuleFileNameW(NULL,path,MAX_PATH)>0 && Build(path)>0;
	}
}
