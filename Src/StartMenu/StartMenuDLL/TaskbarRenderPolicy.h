#pragma once

// Pure rendering policy: keep the timer responsive during interaction, then
// back off on an inactive desktop. Unsigned tick subtraction handles wrap.
namespace TaskbarRenderPolicy
{
	const unsigned ActiveMs=120, QuietMs=250, IdleMs=1000, LegacyIdleMs=500;
	const unsigned ActiveScanMs=1500, IdleScanMs=6000;

	inline unsigned Interval( unsigned now, unsigned lastActivity, bool interactive, bool eventsReady=true )
	{
		const unsigned elapsed=now-lastActivity;
		return interactive || elapsed<1500?ActiveMs:elapsed<5000?QuietMs:eventsReady?IdleMs:LegacyIdleMs;
	}

	inline unsigned ScanInterval(unsigned now, unsigned lastActivity, bool interactive, bool eventsReady)
	{
		return eventsReady && !interactive && now-lastActivity>=5000?IdleScanMs:ActiveScanMs;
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
