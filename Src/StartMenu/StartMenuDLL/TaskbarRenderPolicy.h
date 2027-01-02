#pragma once

// Pure rendering policy: keep the timer responsive during interaction, then
// back off on an inactive desktop. Unsigned tick subtraction handles wrap.
namespace TaskbarRenderPolicy
{
	const unsigned ActiveMs=120, QuietMs=250, IdleMs=1000, LegacyIdleMs=500;
	const unsigned EventIdleMs=2000;
	const unsigned ActiveScanMs=1500, IdleScanMs=6000;
	const unsigned GamingMs=2000, GamingScanMs=12000;

	// Client area (not the invisible resizing frame) must cover the monitor.
	// All coordinates are signed to support displays above/left of the primary.
	inline bool CoversMonitor(int left,int top,int right,int bottom,int ml,int mt,int mr,int mb)
	{
		return mr>ml && mb>mt && right>left && bottom>top &&
			left<=ml && top<=mt && right>=mr && bottom>=mb;
	}

	inline unsigned Interval( unsigned now, unsigned lastActivity, bool interactive, bool eventsReady=true, bool gaming=false, bool pointerReady=false )
	{
		const unsigned elapsed=now-lastActivity;
		if (interactive || elapsed<1500) return ActiveMs;
		if (elapsed<5000) return QuietMs;
		if (!eventsReady) return LegacyIdleMs;
		if (gaming) return GamingMs;
		// Only slow down when pointer entry can wake us immediately.
		return pointerReady?EventIdleMs:IdleMs;
	}

	inline unsigned ScanInterval(unsigned now, unsigned lastActivity, bool interactive, bool eventsReady, bool gaming=false)
	{
		return eventsReady && !interactive && now-lastActivity>=5000?(gaming?GamingScanMs:IdleScanMs):ActiveScanMs;
	}

	// Explorer can recreate a Windows 11 taskbar child or temporarily reject
	// a layered upload. Retry failed uploads on bounded scans, not every
	// active timer tick. A deliberately disabled overlay needs no work.
	inline bool RetryOverlay(bool scan, bool failed, bool valid, bool alive)
	{
		return (failed && scan) || (valid && !alive);
	}

	// Retain only a small key; the compositor owns the uploaded pixels.
	struct PixelKey
	{
		int width=0,height=0;
		unsigned color=0,alpha=0,imageRevision=0;
		bool valid=false;

		bool Matches( const PixelKey &other ) const
		{
			return valid && other.valid && width==other.width && height==other.height &&
				color==other.color && alpha==other.alpha && imageRevision==other.imageRevision;
		}
	};

	inline bool Verify( void )
	{
		if (RetryOverlay(false,true,false,false) || !RetryOverlay(true,true,false,false) ||
			RetryOverlay(true,false,false,false) || !RetryOverlay(false,false,true,false) ||
			RetryOverlay(true,false,true,true)) return false;
		if (Interval(6000,1000,false,true,false,true)!=2000 ||
			Interval(6000,1000,false,false,false,true)!=LegacyIdleMs ||
			Interval(6000,1000,true,true,false,true)!=ActiveMs ||
			Interval(5999,1000,false,true,false,true)!=QuietMs ||
			Interval(6000,1000,false,true,false,false)!=1000 ||
			IdleScanMs%EventIdleMs!=0) return false;
		if (Interval(1000,1000,false)!=ActiveMs || Interval(2499,1000,false)!=ActiveMs ||
			Interval(2500,1000,false)!=QuietMs || Interval(5999,1000,false)!=QuietMs ||
			Interval(6000,1000,false)!=IdleMs || Interval(6000,1000,true)!=ActiveMs ||
			Interval(30,0xfffffff0u,false)!=ActiveMs ||
			Interval(6000,1000,false,false)!=LegacyIdleMs ||
			ScanInterval(6000,1000,false,true)!=IdleScanMs ||
			ScanInterval(5999,1000,false,true)!=ActiveScanMs ||
			ScanInterval(6000,1000,true,true)!=ActiveScanMs ||
			ScanInterval(6000,1000,false,false)!=ActiveScanMs)
			return false;
		if (Interval(6000,1000,false,true,true)!=GamingMs ||
			Interval(6000,1000,true,true,true)!=ActiveMs || Interval(6000,1000,false,false,true)!=LegacyIdleMs ||
			Interval(5999,1000,false,true,true)!=QuietMs || ScanInterval(6000,1000,false,true,true)!=GamingScanMs ||
			ScanInterval(6000,1000,true,true,true)!=ActiveScanMs || ScanInterval(6000,1000,false,false,true)!=ActiveScanMs ||
			!CoversMonitor(-1920,-1080,0,0,-1920,-1080,0,0) ||
			!CoversMonitor(0,0,3840,2160,1920,0,3840,1080) ||
			CoversMonitor(0,0,1920,1040,0,0,1920,1080) || CoversMonitor(0,0,0,0,0,0,0,0)) return false;
		PixelKey key;
		key.width=3440; key.height=48; key.color=0xff; key.alpha=102; key.imageRevision=1;
		key.valid=true;
		PixelKey wanted=key;
		if (!key.Matches(wanted)) return false;
		wanted.width++; if (key.Matches(wanted)) return false; wanted=key;
		wanted.height++; if (key.Matches(wanted)) return false; wanted=key;
		wanted.color++; if (key.Matches(wanted)) return false; wanted=key;
		wanted.alpha++; if (key.Matches(wanted)) return false; wanted=key;
		wanted.imageRevision++; if (key.Matches(wanted)) return false; wanted=key;
		wanted.valid=false; return !key.Matches(wanted);
	}
}
