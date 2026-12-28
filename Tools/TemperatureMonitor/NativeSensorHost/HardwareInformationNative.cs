using System.Buffers.Binary;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.X86;
using System.Text;
using System.Text.RegularExpressions;
using Entry = SystemInformationForm.Entry;

// Inventory only: no new kernel driver, D3D device, bundled vendor SDK or periodic timer.
// Run in the same isolated, deadline-bounded workers as the WMI queries.
internal static class HardwareInformationNative
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    private const int ProcessorCore = 0, Cache = 2, ProcessorPackage = 3;
    private const uint MaxTopologyBytes = 4 * 1024 * 1024;

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetLogicalProcessorInformationEx(int relationship,
        [Out] byte[]? buffer, ref uint length);

    internal static (int Family, int Model, int Stepping) DecodeSignature(uint eax)
    {
        int family = (int)((eax >> 8) & 15);
        int model = (int)((eax >> 4) & 15);
        if (family is 6 or 15) model |= (int)((eax >> 12) & 0xF0);
        if (family == 15) family += (int)((eax >> 20) & 255);
        return (family, model, (int)(eax & 15));
    }

    private static string CpuidString(params int[] registers)
    {
        var bytes = new byte[registers.Length * 4];
        for (int i = 0; i < registers.Length; i++)
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(i * 4, 4), registers[i]);
        return Encoding.ASCII.GetString(bytes).Trim('\0', ' ');
    }

    private static byte[]? ReadTopology(int relationship)
    {
        uint size = 0;
        GetLogicalProcessorInformationEx(relationship, null, ref size);
        for (int attempt = 0; attempt < 2 && size >= 8 && size <= MaxTopologyBytes; attempt++)
        {
            var bytes = new byte[(int)size];
            if (GetLogicalProcessorInformationEx(relationship, bytes, ref size) && size <= bytes.Length)
            {
                if (size != bytes.Length) Array.Resize(ref bytes, (int)size);
                return bytes;
            }
            // A processor hot-add can grow the required buffer between calls.
            if (Marshal.GetLastWin32Error() != 122) break;
        }
        return null;
    }

    private static bool ParseRecords(byte[]? bytes, int relationship, Action<int, int> read)
    {
        if (bytes == null || bytes.Length < 8) return false;
        int offset = 0;
        while (offset < bytes.Length)
        {
            if (bytes.Length - offset < 8) return false;
            int kind = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset, 4));
            uint size = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset + 4, 4));
            int minimum = relationship == Cache ? 20 : 10;
            if (kind != relationship || size < minimum || size > bytes.Length - offset) return false;
            read(offset, (int)size);
            offset += (int)size;
        }
        return true;
    }

    private static string SizeText(ulong bytes)
    {
        if (bytes >= 1UL << 30) return (bytes / (double)(1UL << 30)).ToString("0.##", Invariant) + " GiB";
        if (bytes >= 1UL << 20) return (bytes / (double)(1UL << 20)).ToString("0.##", Invariant) + " MiB";
        if (bytes >= 1UL << 10) return (bytes / (double)(1UL << 10)).ToString("0.##", Invariant) + " KiB";
        return bytes.ToString(Invariant) + " B";
    }


    // CPU-Z-style clock specification from CPUID, not a live clock estimate.
    private static (uint Base, uint Max, uint Bus) DecodeFrequency(uint eax, uint ebx, uint ecx) =>
        (eax & 0xffff, ebx & 0xffff, ecx & 0xffff);

    private static ulong? DecodeTscHz(uint denominator, uint numerator, uint crystalHz) =>
        denominator == 0 || numerator == 0 || crystalHz == 0 ? null :
            (ulong)crystalHz * numerator / denominator;

    private static int? CountCoreThreads(byte[] data, int offset, int recordSize, int pointerSize)
    {
        // SYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX -> PROCESSOR_RELATIONSHIP.
        // GroupCount is at byte 30; GROUP_AFFINITY records begin at byte 32.
        if (recordSize < 32 || offset < 0 || recordSize > data.Length - offset ||
            (pointerSize != 4 && pointerSize != 8)) return null;
        int count = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(offset + 30, 2));
        int stride = pointerSize + 8;
        if (count == 0 || count > (recordSize - 32) / stride) return null;
        int threads = 0;
        for (int i = 0; i < count; i++)
        {
            var mask = data.AsSpan(offset + 32 + i * stride, pointerSize);
            ulong bits = pointerSize == 8 ? BinaryPrimitives.ReadUInt64LittleEndian(mask) :
                BinaryPrimitives.ReadUInt32LittleEndian(mask);
            threads += BitOperations.PopCount(bits);
        }
        return threads > 0 ? threads : null;
    }

    [DllImport("kernel32.dll")]
    private static extern ushort GetActiveProcessorGroupCount();
    [DllImport("kernel32.dll")]
    private static extern uint GetActiveProcessorCount(ushort group);
    [DllImport("powrprof.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int CallNtPowerInformation(int level, IntPtr input, uint inputSize,
        IntPtr output, uint outputSize);

    // Windows power manager's MHz snapshot. Do not misrepresent this as
    // an APERF/MPERF measurement or as the processor's actual boost ceiling.
    private static (uint Min, uint Max, double Average)? ReadProcessorClockSnapshot()
    {
        // ProcessorPowerInformation has no processor-group argument. Avoid
        // ambiguous attribution on multi-group systems; WMI/CPUID still work.
        if (GetActiveProcessorGroupCount() != 1) return null;
        uint count = GetActiveProcessorCount(0);
        if (count is 0 or > 64) return null;
        const int stride = 24; // PROCESSOR_POWER_INFORMATION: six ULONGs
        int length = (int)count * stride;
        var buffer = Marshal.AllocHGlobal(length);
        try
        {
            if (CallNtPowerInformation(11, IntPtr.Zero, 0, buffer, (uint)length) != 0) return null;
            var values = new List<uint>();
            var processors = new HashSet<uint>();
            for (int i = 0; i < count; i++)
            {
                int offset = i * stride;
                uint number = unchecked((uint)Marshal.ReadInt32(buffer, offset));
                uint mhz = unchecked((uint)Marshal.ReadInt32(buffer, offset + 8));
                if (number >= count || !processors.Add(number)) return null;
                if (mhz is > 0 and <= 100000) values.Add(mhz);
            }
            if (values.Count != count) return null; // no partial/invalid range
            return (values.Min(), values.Max(), values.Average(v => (double)v));
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    internal static List<Entry> CollectProcessor()
    {
        var rows = new List<Entry>();
        void Add(string name, string value) { if (!string.IsNullOrWhiteSpace(value)) rows.Add(new("Processor", name, value)); }
        if (X86Base.IsSupported)
        {
            var leaf0 = X86Base.CpuId(0, 0);
            string vendor = CpuidString(leaf0.Ebx, leaf0.Edx, leaf0.Ecx);
            Add("CPUID vendor", vendor);
            uint maxBasic = (uint)leaf0.Eax;
            if (maxBasic >= 1)
            {
                var leaf1 = X86Base.CpuId(1, 0);
                var (family, model, stepping) = DecodeSignature((uint)leaf1.Eax);
                Add("CPUID signature", $"0x{(uint)leaf1.Eax:X8}");
                Add("CPU family", $"{family} (0x{family:X})");
                Add("CPU model ID", $"{model} (0x{model:X})");
                Add("CPU stepping", stepping.ToString(Invariant));
                if ((leaf1.Ecx & (1 << 31)) != 0)
                    Add("Hypervisor present (CPUID)", "Yes");
                if (vendor == "GenuineIntel")
                    Add("Intel VT-x (CPUID)", (leaf1.Ecx & (1 << 5)) != 0 ? "Supported" : "Not exposed");
                if ((leaf1.Edx & (1 << 19)) != 0)
                {
                    uint clflush = ((uint)leaf1.Ebx >> 8 & 0xff) * 8;
                    if (clflush > 0) Add("CLFLUSH line size", clflush.ToString(Invariant) + " B");
                }
            }
            if (vendor == "GenuineIntel" && maxBasic >= 7)
            {
                var leaf7 = X86Base.CpuId(7, 0);
                if ((leaf7.Edx & (1 << 15)) != 0)
                    Add("Hybrid CPU architecture (CPUID)", "Yes");
            }
            if (vendor == "GenuineIntel" && maxBasic >= 0x16)
            {
                var leaf16 = X86Base.CpuId(0x16, 0);
                var frequency = DecodeFrequency((uint)leaf16.Eax, (uint)leaf16.Ebx, (uint)leaf16.Ecx);
                if (frequency.Base != 0) Add("Base clock specification (CPUID)", frequency.Base.ToString(Invariant) + " MHz");
                if (frequency.Max != 0) Add("Maximum clock specification (CPUID)", frequency.Max.ToString(Invariant) + " MHz");
                if (frequency.Bus != 0) Add("Reference clock specification (CPUID)", frequency.Bus.ToString(Invariant) + " MHz");
            }
            if (vendor == "GenuineIntel" && maxBasic >= 0x15)
            {
                var leaf15 = X86Base.CpuId(0x15, 0);
                if (DecodeTscHz((uint)leaf15.Eax, (uint)leaf15.Ebx, (uint)leaf15.Ecx) is ulong tsc && tsc != 0)
                    Add("TSC frequency (CPUID)", (tsc / 1000000.0).ToString("0.##", Invariant) + " MHz");
            }
            var extended = X86Base.CpuId(unchecked((int)0x80000000), 0);
            uint maxExtended = (uint)extended.Eax;
            if (maxExtended >= 0x80000001)
            {
                var features = X86Base.CpuId(unchecked((int)0x80000001), 0);
                if (vendor == "AuthenticAMD")
                    Add("AMD-V (CPUID)", (features.Ecx & (1 << 2)) != 0 ? "Supported" : "Not exposed");
                Add("Execute-disable / NX (CPUID)", (features.Edx & (1 << 20)) != 0 ? "Supported" : "Not exposed");
            }
            if (maxExtended >= 0x80000007)
            {
                var power = X86Base.CpuId(unchecked((int)0x80000007), 0);
                Add("Invariant TSC (CPUID)", (power.Edx & (1 << 8)) != 0 ? "Supported" : "Not exposed");
            }
            if (maxExtended >= 0x80000008)
            {
                var address = X86Base.CpuId(unchecked((int)0x80000008), 0);
                uint physical = (uint)address.Eax & 0xff, linear = ((uint)address.Eax >> 8) & 0xff;
                if (physical is > 0 and <= 64) Add("Physical address width (CPUID)", physical.ToString(Invariant) + " bits");
                if (linear is > 0 and <= 64) Add("Virtual address width (CPUID)", linear.ToString(Invariant) + " bits");
            }
            if ((uint)extended.Eax >= 0x80000004)
            {
                var a = X86Base.CpuId(unchecked((int)0x80000002), 0);
                var b = X86Base.CpuId(unchecked((int)0x80000003), 0);
                var c = X86Base.CpuId(unchecked((int)0x80000004), 0);
                Add("Processor specification", CpuidString(a.Eax, a.Ebx, a.Ecx, a.Edx,
                    b.Eax, b.Ebx, b.Ecx, b.Edx, c.Eax, c.Ebx, c.Ecx, c.Edx));
            }
            var instructions = new List<string>();
            void Feature(bool enabled, string name) { if (enabled) instructions.Add(name); }
            Feature(Sse.IsSupported, "SSE"); Feature(Sse2.IsSupported, "SSE2");
            Feature(Sse3.IsSupported, "SSE3"); Feature(Ssse3.IsSupported, "SSSE3");
            Feature(Sse41.IsSupported, "SSE4.1"); Feature(Sse42.IsSupported, "SSE4.2");
            Feature(Avx.IsSupported, "AVX"); Feature(Avx2.IsSupported, "AVX2");
            Feature(Avx512F.IsSupported, "AVX-512F"); Feature(Fma.IsSupported, "FMA");
            Feature(Aes.IsSupported, "AES"); Feature(Pclmulqdq.IsSupported, "PCLMULQDQ");
            Feature(Bmi1.IsSupported, "BMI1"); Feature(Bmi2.IsSupported, "BMI2");
            Feature(Popcnt.IsSupported, "POPCNT"); Feature(Lzcnt.IsSupported, "LZCNT");
            if (instructions.Count != 0)
                Add("Instruction sets (OS enabled)", string.Join(", ", instructions));
        }

        var coreData = ReadTopology(ProcessorCore);
        var classes = new SortedDictionary<int, (int Cores, int Threads, bool Complete)>();
        int cores = 0, smt = 0;
        if (ParseRecords(coreData, ProcessorCore, (offset, length) =>
        {
            cores++;
            if ((coreData![offset + 8] & 1) != 0) smt++;
            int efficiency = coreData[offset + 9];
            var previous = classes.TryGetValue(efficiency, out var current) ? current : (Cores: 0, Threads: 0, Complete: true);
            int? threads = CountCoreThreads(coreData!, offset, length, IntPtr.Size);
            classes[efficiency] = (previous.Cores + 1, previous.Threads + (threads ?? 0),
                previous.Complete && threads.HasValue);
        }))
        {
            Add("Physical cores (system)", cores.ToString(Invariant));
            Add("SMT-enabled cores", smt.ToString(Invariant));
            if (classes.Values.All(v => v.Complete))
                Add("Logical threads (OS topology)", classes.Values.Sum(v => v.Threads).ToString(Invariant));
            if (classes.Count > 1)
                foreach (var item in classes.Reverse())
                    Add($"Core class {item.Key} (Windows)",
                        $"{item.Value.Cores} cores" + (item.Value.Complete ? $", {item.Value.Threads} threads" : "") +
                        (item.Key == classes.Keys.Max() ? " — highest performance class" : ""));
        }
        if (ReadProcessorClockSnapshot() is { } clocks)
        {
            Add("Operating clock range (Windows snapshot)", $"{clocks.Min}–{clocks.Max} MHz");
            Add("Mean logical CPU clock (Windows snapshot)", clocks.Average.ToString("0.##", Invariant) + " MHz");
        }
        int packages = 0;
        if (ParseRecords(ReadTopology(ProcessorPackage), ProcessorPackage, (_, _) => packages++))
            Add("Processor packages (system)", packages.ToString(Invariant));

        var cacheData = ReadTopology(Cache);
        var items = new List<(byte Level, uint Type, uint Size, ushort Line, byte Ways)>();
        if (ParseRecords(cacheData, Cache, (offset, _) =>
        {
            var span = cacheData!.AsSpan(offset + 8, 12);
            byte level = span[0], ways = span[1];
            ushort line = BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(2, 2));
            uint size = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(4, 4));
            uint type = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(8, 4));
            if (level is >= 1 and <= 4 && size > 0 && type <= 3)
                items.Add((level, type, size, line, ways));
        }))
        {
            foreach (var level in items.GroupBy(v => (v.Level, v.Type)).OrderBy(g => g.Key.Level).ThenBy(g => g.Key.Type))
            {
                string kind = level.Key.Type switch { 0 => "unified", 1 => "instruction", 2 => "data", _ => "trace" };
                string values = string.Join("; ", level.GroupBy(v => (v.Size, v.Line, v.Ways)).Select(g =>
                {
                    string way = g.Key.Ways == 255 ? ", fully associative" : g.Key.Ways == 0 ? "" : $", {g.Key.Ways}-way";
                    return $"{g.Count()} × {SizeText(g.Key.Size)} ({g.Key.Line} B line{way})";
                }));
                ulong total = level.Aggregate(0UL, (sum, item) => sum + item.Size);
                Add($"L{level.Key.Level} {kind} cache", $"{SizeText(total)} total — {values}");
            }
        }
        return rows;
    }


    [StructLayout(LayoutKind.Sequential)]
    private struct DevicePropertyKey { internal Guid FormatId; internal uint PropertyId; }

    [DllImport("cfgmgr32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int CM_Locate_DevNodeW(out uint node, string deviceId, uint flags);
    [DllImport("cfgmgr32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int CM_Get_DevNode_PropertyW(uint node, ref DevicePropertyKey key,
        out uint type, out uint value, ref uint size, uint flags);

    private static string? PciLinkText(uint? speed, uint? width)
    {
        string? rate = speed switch { 1 => "2.5", 2 => "5", 3 => "8", 4 => "16", 5 => "32", 6 => "64", _ => null };
        bool validWidth = width is 1 or 2 or 4 or 8 or 12 or 16 or 32;
        if (rate == null && !validWidth) return null;
        return rate == null ? $"×{width} (speed unavailable)" :
            $"PCIe {speed}.0" + (validWidth ? $" ×{width}" : "") + $" ({rate} GT/s)";
    }

    // The PCI devnode is located using the exact WMI PNP instance. Only the
    // decoded link values are exported, never the unique PNP instance suffix.
    internal static (string? Current, string? Maximum) ReadPciLink(string? instance)
    {
        if (PciKey(instance) == null || CM_Locate_DevNodeW(out uint node, instance!, 0) != 0) return default;
        var format = new Guid("3ab22e31-8264-4b4e-9af5-a8d2d8e33e62"); // pciprop.h
        uint? Read(uint property)
        {
            var key = new DevicePropertyKey { FormatId = format, PropertyId = property };
            uint size = 4;
            return CM_Get_DevNode_PropertyW(node, ref key, out uint type, out uint value, ref size, 0) == 0 &&
                type == 7 && size == 4 ? value : null; // DEVPROP_TYPE_UINT32
        }
        return (PciLinkText(Read(9), Read(10)), PciLinkText(Read(11), Read(12)));
    }

    // IDXGIFactory1 and IDXGIAdapter1 ABI: inherited IUnknown/IDXGIObject
    // slots precede the factory/adapter-specific methods. No D3D device is created.
    [DllImport("dxgi.dll", ExactSpelling = true)]
    private static extern int CreateDXGIFactory1(ref Guid iid, out IntPtr factory);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int EnumAdapters1(IntPtr self, uint index, out IntPtr adapter);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetDesc1(IntPtr self, out AdapterDescription description);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct AdapterDescription
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] internal string Description;
        internal uint VendorId, DeviceId, SubSysId, Revision;
        internal UIntPtr DedicatedVideoMemory, DedicatedSystemMemory, SharedSystemMemory;
        internal uint LuidLow;
        internal int LuidHigh;
        internal uint Flags;
    }

    private static T Method<T>(IntPtr instance, int slot) where T : Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance), slot * IntPtr.Size));

    internal static string? PciKey(uint vendor, uint device, uint subsystem, uint revision)
    {
        if (vendor == 0 || vendor > 0xffff || device == 0 || device > 0xffff || revision > 0xff) return null;
        return $"VEN_{vendor:X4}&DEV_{device:X4}&SUBSYS_{subsystem:X8}&REV_{revision:X2}";
    }

    // Do not use the PnP instance suffix, which can contain a unique device
    // identifier. The PCI hardware tuple is sufficient for a unique match.
    internal static string? PciKey(string? pnpId)
    {
        if (string.IsNullOrWhiteSpace(pnpId) || !pnpId.StartsWith(@"PCI\", StringComparison.OrdinalIgnoreCase)) return null;
        var match = Regex.Match(pnpId, @"VEN_([0-9A-F]{4})&DEV_([0-9A-F]{4})&SUBSYS_([0-9A-F]{8})&REV_([0-9A-F]{2})(?:\\|$|&)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return match.Success ? $"VEN_{match.Groups[1].Value.ToUpperInvariant()}&DEV_{match.Groups[2].Value.ToUpperInvariant()}&SUBSYS_{match.Groups[3].Value.ToUpperInvariant()}&REV_{match.Groups[4].Value.ToUpperInvariant()}" : null;
    }


    // DXCore is optional. Cross-check the same adapter by its Windows LUID,
    // never by the order of the cards or by an integrated GPU's shared RAM.
    [DllImport("dxcore.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int DXCoreCreateAdapterFactory(ref Guid iid, out IntPtr factory);

    [StructLayout(LayoutKind.Sequential)]
    private struct AdapterLuid { internal uint Low; internal int High; }
    private static ulong LuidValue(uint low, int high) => ((ulong)(uint)high << 32) | low;
    private static string LuidKey(ulong luid) => luid.ToString("X16", Invariant);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetAdapterByLuid(IntPtr self, ref AdapterLuid luid, ref Guid iid, out IntPtr adapter);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.I1)]
    private delegate bool IsPropertySupported(IntPtr self, uint property);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetPropertySize(IntPtr self, uint property, out UIntPtr size);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetProperty(IntPtr self, uint property, UIntPtr size, IntPtr data);

    private static IntPtr OpenDxCore()
    {
        var iid = new Guid("78ee5945-c36e-4b13-a669-005dd11c0f06");
        try { return DXCoreCreateAdapterFactory(ref iid, out var factory) >= 0 ? factory : IntPtr.Zero; }
        catch (DllNotFoundException) { return IntPtr.Zero; }
        catch (EntryPointNotFoundException) { return IntPtr.Zero; }
        catch (BadImageFormatException) { return IntPtr.Zero; }
    }

    private static (ulong? Dedicated, bool? Integrated) ReadDxCore(IntPtr factory, AdapterDescription desc)
    {
        if (factory == IntPtr.Zero) return default;
        var luid = new AdapterLuid { Low = desc.LuidLow, High = desc.LuidHigh };
        var iid = new Guid("f0db4c7f-fe5a-42a2-bd62-f2a6cf6fc83e");
        if (Method<GetAdapterByLuid>(factory, 4)(factory, ref luid, ref iid, out var adapter) < 0 ||
            adapter == IntPtr.Zero) return default;
        try
        {
            var supported = Method<IsPropertySupported>(adapter, 5);
            var size = Method<GetPropertySize>(adapter, 7);
            var get = Method<GetProperty>(adapter, 6);
            var buffer = Marshal.AllocHGlobal(8);
            try
            {
                ulong? Read(uint property, int bytes)
                {
                    if (!supported(adapter, property) || size(adapter, property, out var length) < 0 ||
                        length.ToUInt64() != (ulong)bytes || get(adapter, property, length, buffer) < 0)
                        return null;
                    return bytes == 8 ? unchecked((ulong)Marshal.ReadInt64(buffer)) : Marshal.ReadByte(buffer);
                }
                if (Read(0, 8) != LuidValue(desc.LuidLow, desc.LuidHigh)) return default;
                var integrated = Read(12, 1);
                return (Read(7, 8), integrated.HasValue ? integrated.Value != 0 : null);
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }
        finally { Marshal.Release(adapter); }
    }

    // Public NVIDIA driver API, loaded only from System32 in its own timed
    // inventory worker. No SDK redistribution, HAWK session or extra driver.
    private const int MaxNvidiaGpus = 64;
    [StructLayout(LayoutKind.Sequential, Pack = 8)]
    private struct NvidiaLogicalGpuData
    {
        internal uint Version;
        internal IntPtr OsAdapterId;
        internal uint PhysicalGpuCount;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = MaxNvidiaGpus)]
        internal IntPtr[] PhysicalGpuHandles;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)]
        internal uint[] Reserved;
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr NvidiaQueryInterface(uint id);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int NvidiaStatus();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int NvidiaEnumLogical([Out, MarshalAs(UnmanagedType.LPArray, SizeConst = MaxNvidiaGpus)] IntPtr[] handles, out uint count);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int NvidiaLogicalInfo(IntPtr handle, ref NvidiaLogicalGpuData data);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int NvidiaFramebuffer(IntPtr handle, out uint kib);


    // Public nvapi.h ABI: 32 clock domains, each a presence bitfield and kHz.
    [StructLayout(LayoutKind.Sequential)]
    private struct NvidiaClockDomain
    {
        internal uint Flags, FrequencyKHz;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct NvidiaClockFrequencies
    {
        internal uint Version, ClockType;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
        internal NvidiaClockDomain[] Domains;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct NvidiaArchInfo
    {
        internal uint Version, Architecture, Implementation, Revision;
    }
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int NvidiaClocks(IntPtr gpu, ref NvidiaClockFrequencies clocks);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int NvidiaArchitecture(IntPtr gpu, ref NvidiaArchInfo info);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int NvidiaString(IntPtr gpu, [Out, MarshalAs(UnmanagedType.LPArray, SizeConst = 64)] byte[] value);

    private static string? ClockText(NvidiaClockDomain domain) =>
        (domain.Flags & 1) != 0 && domain.FrequencyKHz is > 0 and <= 100000000 ?
            (domain.FrequencyKHz / 1000d).ToString("0.##", Invariant) + " MHz" : null;

    private static string? ArchitectureName(uint id) => id switch
    {
        0xC0 or 0xD0 => "Fermi",
        0xE0 or 0xF0 or 0x100 => "Kepler",
        0x110 or 0x120 => "Maxwell",
        0x130 => "Pascal",
        0x140 or 0x150 => "Volta",
        0x160 => "Turing",
        0x170 => "Ampere",
        0x190 => "Ada Lovelace",
        0x1B0 => "Blackwell",
        _ => null
    };

    // A separate optional worker performs these extra driver requests, so
    // a stalled clock query cannot discard the already independent VRAM probe.
    private static void ReadNvidiaDetails(NvidiaQueryInterface query, IntPtr gpu, Action<string, string> add)
    {
        T? Resolve<T>(uint id) where T : Delegate
        {
            var pointer = query(id);
            return pointer == IntPtr.Zero ? null : Marshal.GetDelegateForFunctionPointer<T>(pointer);
        }
        void Scalar(uint id, string label, uint maximum, string suffix)
        {
            var get = Resolve<NvidiaFramebuffer>(id); // same public (handle, uint*) ABI
            if (get != null && get(gpu, out uint value) == 0 && value > 0 && value <= maximum)
                add(label, value.ToString(Invariant) + suffix);
        }
        Scalar(0xc7026a87, "GPU cores (NVAPI)", 1000000, "");
        Scalar(0x7975c581, "Video memory bus width (NVAPI)", 8192, " bits");
        Scalar(0xd048c3b1, "PCIe lanes (NVAPI snapshot)", 32, "");
        var bus = Resolve<NvidiaFramebuffer>(0x1bb18724);
        if (bus != null && bus(gpu, out uint busType) == 0)
        {
            string? type = busType switch { 1 => "PCI", 2 => "AGP", 3 => "PCI Express", 4 => "FPCI", 5 => "AXI", _ => null };
            if (type != null) add("GPU bus interface (NVAPI)", type);
        }
        var getArch = Resolve<NvidiaArchitecture>(0xd8265d24);
        if (getArch != null)
        {
            var arch = new NvidiaArchInfo { Version = (uint)Marshal.SizeOf<NvidiaArchInfo>() | (2U << 16) };
            int result = getArch(gpu, ref arch);
            if (result == -9) // NVAPI_INCOMPATIBLE_STRUCT_VERSION
            {
                arch = new NvidiaArchInfo { Version = (uint)Marshal.SizeOf<NvidiaArchInfo>() | (1U << 16) };
                result = getArch(gpu, ref arch);
            }
            if (result == 0 && arch.Architecture != 0)
            {
                add("GPU architecture (NVAPI)", ArchitectureName(arch.Architecture) ?? $"ID 0x{arch.Architecture:X}");
                add("GPU chip IDs (NVAPI)", $"Architecture 0x{arch.Architecture:X}; implementation 0x{arch.Implementation:X}; revision 0x{arch.Revision:X}");
            }
        }
        var getBios = Resolve<NvidiaString>(0xa561fd7d);
        if (getBios != null)
        {
            var buffer = new byte[64];
            if (getBios(gpu, buffer) == 0)
            {
                string value = Encoding.ASCII.GetString(buffer).Split('\0')[0].Trim();
                if (value.Length != 0 && value.All(ch => ch is >= ' ' and <= '~')) add("Video BIOS (NVAPI)", value);
            }
        }

        var getClocks = Resolve<NvidiaClocks>(0xdcb616c3);
        if (getClocks == null) return;
        for (uint type = 0; type <= 2; type++)
        {
            NvidiaClockFrequencies NewClockData(uint version) => new()
            {
                Version = (uint)Marshal.SizeOf<NvidiaClockFrequencies>() | (version << 16),
                ClockType = type, Domains = new NvidiaClockDomain[32]
            };
            var data = NewClockData(3);
            int result = getClocks(gpu, ref data);
            if (result == -9)
            {
                data = NewClockData(2);
                result = getClocks(gpu, ref data);
            }
            if (result != 0) continue;
            string label = type switch { 0 => "GPU clock (snapshot)", 1 => "GPU base clock (driver)", _ => "GPU boost clock (driver)" };
            if (ClockText(data.Domains[0]) is string core) add(label, core);
            if (type == 0)
            {
                if (ClockText(data.Domains[4]) is string memory) add("Video memory clock (snapshot, driver)", memory);
                if (ClockText(data.Domains[8]) is string video) add("Video engine clock (snapshot)", video);
            }
        }
    }

    internal static List<Entry> CollectNvidiaGraphicsMemory(bool detailed = false)
    {
        var rows = new List<Entry>();
        if (!NativeLibrary.TryLoad(IntPtr.Size == 8 ? "nvapi64.dll" : "nvapi.dll",
            typeof(HardwareInformationNative).Assembly, DllImportSearchPath.System32, out var lib))
            return rows;
        try
        {
            if (!NativeLibrary.TryGetExport(lib, "nvapi_QueryInterface", out var address)) return rows;
            var query = Marshal.GetDelegateForFunctionPointer<NvidiaQueryInterface>(address);
            T? Resolve<T>(uint id) where T : Delegate
            {
                var pointer = query(id);
                return pointer == IntPtr.Zero ? null : Marshal.GetDelegateForFunctionPointer<T>(pointer);
            }
            // IDs from NVIDIA/nvapi nvapi_interface.h; structure from nvapi.h.
            var initialize = Resolve<NvidiaStatus>(0x0150e828);
            var unload = Resolve<NvidiaStatus>(0xd22bdd7e);
            var enumerate = Resolve<NvidiaEnumLogical>(0x48b3ea59);
            var logicalInfo = Resolve<NvidiaLogicalInfo>(0x842b066e);
            var framebuffer = Resolve<NvidiaFramebuffer>(0x46fbeb03);
            if (initialize == null || unload == null || enumerate == null || logicalInfo == null ||
                (!detailed && framebuffer == null) || initialize() != 0) return rows;
            try
            {
                var handles = new IntPtr[MaxNvidiaGpus];
                if (enumerate(handles, out uint count) != 0 || count > handles.Length) return rows;
                var seen = new HashSet<ulong>();
                var luidBuffer = Marshal.AllocHGlobal(8);
                try
                {
                    for (int i = 0; i < count; i++)
                    {
                        if (handles[i] == IntPtr.Zero) continue;
                        Marshal.WriteInt64(luidBuffer, 0);
                        var data = new NvidiaLogicalGpuData
                        {
                            Version = (uint)Marshal.SizeOf<NvidiaLogicalGpuData>() | (1U << 16),
                            OsAdapterId = luidBuffer,
                            PhysicalGpuHandles = new IntPtr[MaxNvidiaGpus],
                            Reserved = new uint[8]
                        };
                        if (logicalInfo(handles[i], ref data) != 0) continue;
                        ulong luid = unchecked((ulong)Marshal.ReadInt64(luidBuffer));
                        if (luid == 0) continue;
                        string group = (detailed ? "NVDETAIL:" : "NVAPI:") + LuidKey(luid);
                        // No summing SLI nodes or guessing a match. Duplicate
                        // logical records make this LUID ambiguous.
                        if (!seen.Add(luid))
                        {
                            rows.RemoveAll(row => row.DeviceGroup == group);
                            continue;
                        }
                        if (data.PhysicalGpuCount != 1 || data.PhysicalGpuHandles[0] == IntPtr.Zero) continue;
                        var gpu = data.PhysicalGpuHandles[0];
                        if (detailed)
                            ReadNvidiaDetails(query, gpu, (label, value) => rows.Add(new("Graphics", label, value, group)));
                        else if (framebuffer != null && framebuffer(gpu, out uint kib) == 0 && kib > 0)
                            rows.Add(new("Graphics", "Physical framebuffer (NVAPI)", SizeText((ulong)kib * 1024), group));
                    }
                }
                finally { Marshal.FreeHGlobal(luidBuffer); }
            }
            finally { unload(); }
        }
        finally { NativeLibrary.Free(lib); }
        return rows;
    }

    internal static List<Entry> CollectGraphics()
    {
        var rows = new List<Entry>();
        var software = new List<Entry>();
        var iid = new Guid("770AAE78-F26F-4DBA-A829-253C83D1B387"); // IDXGIFactory1
        if (CreateDXGIFactory1(ref iid, out var factory) < 0 || factory == IntPtr.Zero) return rows;
        IntPtr dxcore = IntPtr.Zero;
        try
        {
            dxcore = OpenDxCore();
            var enumerate = Method<EnumAdapters1>(factory, 12);
            for (uint i = 0; i < 32; i++)
            {
                int hr = enumerate(factory, i, out var adapter);
                if (hr < 0 || adapter == IntPtr.Zero) break;
                try
                {
                    if (Method<GetDesc1>(adapter, 10)(adapter, out var desc) < 0) continue;
                    string name = (desc.Description ?? "").Trim();
                    if (name.Length == 0) continue;
                    bool isSoftware = (desc.Flags & 2) != 0;
                    var target = isSoftware ? software : rows;
                    ulong luid = LuidValue(desc.LuidLow, desc.LuidHigh);
                    string group = "DXGI:" + (luid != 0 ? LuidKey(luid) : "index-" + (i + 1).ToString(Invariant));
                    string? key = PciKey(desc.VendorId, desc.DeviceId, desc.SubSysId, desc.Revision);
                    void Add(string label, string value) => target.Add(new("Graphics", label, value, group, key));
                    Add("Graphics adapter", name);
                    ulong dxgiMemory = desc.DedicatedVideoMemory.ToUInt64();
                    var core = !isSoftware && luid != 0 ? ReadDxCore(dxcore, desc) : default;
                    Add("Dedicated video memory", SizeText(core.Dedicated ?? dxgiMemory));
                    Add("VRAM source", core.Dedicated.HasValue ? "DXCore (matching adapter LUID)" : "DXGI (adapter description)");
                    if (core.Dedicated.HasValue && core.Dedicated.Value != dxgiMemory)
                        Add("Dedicated video memory (DXGI)", SizeText(dxgiMemory));
                    Add("Dedicated system memory", SizeText(desc.DedicatedSystemMemory.ToUInt64()));
                    Add("Shared system memory limit", SizeText(desc.SharedSystemMemory.ToUInt64()));
                    Add("Adapter type (DXGI)", isSoftware ? "Software renderer" : (desc.Flags & 1) != 0 ? "Remote adapter" : "Hardware adapter");
                    if (core.Integrated is bool integrated)
                        Add("GPU type", integrated ? "Integrated" : "Discrete");
                    if (key != null)
                    {
                        Add("PCI vendor / device ID", $"{desc.VendorId:X4}:{desc.DeviceId:X4}");
                        Add("PCI subsystem ID", $"{desc.SubSysId:X8}");
                        Add("PCI revision", $"{desc.Revision:X2}");
                    }
                }
                finally { Marshal.Release(adapter); }
            }
        }
        finally
        {
            if (dxcore != IntPtr.Zero) Marshal.Release(dxcore);
            Marshal.Release(factory);
        }
        // Basic Render Driver is not a second physical GPU. Retain it only
        // when Windows could not enumerate any hardware adapter.
        return rows.Count > 0 ? rows : software;
    }

    internal static bool Verify()
    {
        if (DecodeSignature(0x000B0671) != (6, 0xB7, 1) ||
            DecodeSignature(0x00A50F12) != (0x19, 0x51, 2) ||
            SizeText(16UL << 30) != "16 GiB" || SizeText(128UL << 20) != "128 MiB" ||
            PciKey(0x10de, 0x2c02, 0x123410de, 0xa1) != "VEN_10DE&DEV_2C02&SUBSYS_123410DE&REV_A1" ||
            PciKey(@"PCI\VEN_10de&DEV_2c02&SUBSYS_123410de&REV_A1\instance") != "VEN_10DE&DEV_2C02&SUBSYS_123410DE&REV_A1" ||
            PciKey(@"ROOT\DISPLAY") != null ||
            DecodeFrequency(0x100002bc, 0x170c, 100) != (700u, 5900u, 100u) ||
            DecodeTscHz(2, 3, 24000000) != 36000000UL || DecodeTscHz(0, 3, 24000000) != null ||
            PciLinkText(5, 16) != "PCIe 5.0 ×16 (32 GT/s)" ||
            PciLinkText(0, 8) != "×8 (speed unavailable)" || PciLinkText(0, 0) != null ||
            ClockText(new NvidiaClockDomain { Flags = 1, FrequencyKHz = 2617500 }) != "2617.5 MHz" ||
            ClockText(new NvidiaClockDomain { Flags = 0, FrequencyKHz = 2617500 }) != null ||
            ArchitectureName(0x1b0) != "Blackwell" || ArchitectureName(0xf00) != null) return false;
        var affinity = new byte[48];
        BinaryPrimitives.WriteUInt16LittleEndian(affinity.AsSpan(30), 1);
        BinaryPrimitives.WriteUInt64LittleEndian(affinity.AsSpan(32), 0b1011);
        if (CountCoreThreads(affinity, 0, 48, 8) != 3 ||
            CountCoreThreads(affinity, 0, 32, 8) != null) return false;
        var record = new byte[20];
        BinaryPrimitives.WriteInt32LittleEndian(record.AsSpan(), Cache);
        BinaryPrimitives.WriteInt32LittleEndian(record.AsSpan(4), 20);
        int records = 0;
        if (!ParseRecords(record, Cache, (_, _) => records++) || records != 1) return false;
        record[4] = 21;
        if (ParseRecords(record, Cache, (_, _) => { })) return false;
        // Check the interop ABI against the Windows header on x64/x86.
        return Marshal.SizeOf<AdapterDescription>() == (IntPtr.Size == 8 ? 312 : 296) &&
            Marshal.SizeOf<AdapterLuid>() == 8 &&
            Marshal.SizeOf<DevicePropertyKey>() == 20 &&
            Marshal.SizeOf<NvidiaClockFrequencies>() == 264 &&
            Marshal.SizeOf<NvidiaArchInfo>() == 16 &&
            Marshal.SizeOf<NvidiaLogicalGpuData>() == (IntPtr.Size == 8 ? 568 : 300) &&
            LuidKey(LuidValue(0x12345678, unchecked((int)0x89abcdef))) == "89ABCDEF12345678";
    }
}
