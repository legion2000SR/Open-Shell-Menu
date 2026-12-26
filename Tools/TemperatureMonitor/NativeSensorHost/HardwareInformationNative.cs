using System.Buffers.Binary;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.X86;
using System.Text;
using System.Text.RegularExpressions;
using Entry = SystemInformationForm.Entry;

// Inventory only: no kernel driver, D3D device, vendor SDK or periodic timer.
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

    internal static List<Entry> CollectProcessor()
    {
        var rows = new List<Entry>();
        void Add(string name, string value) { if (!string.IsNullOrWhiteSpace(value)) rows.Add(new("Processor", name, value)); }
        if (X86Base.IsSupported)
        {
            var leaf0 = X86Base.CpuId(0, 0);
            Add("CPUID vendor", CpuidString(leaf0.Ebx, leaf0.Edx, leaf0.Ecx));
            if ((uint)leaf0.Eax >= 1)
            {
                var leaf1 = X86Base.CpuId(1, 0);
                var (family, model, stepping) = DecodeSignature((uint)leaf1.Eax);
                Add("CPUID signature", $"0x{(uint)leaf1.Eax:X8}");
                Add("CPU family", $"{family} (0x{family:X})");
                Add("CPU model ID", $"{model} (0x{model:X})");
                Add("CPU stepping", stepping.ToString(Invariant));
                if ((leaf1.Ecx & (1 << 31)) != 0)
                    Add("Hypervisor present (CPUID)", "Yes");
            }
            var extended = X86Base.CpuId(unchecked((int)0x80000000), 0);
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
        var classes = new SortedDictionary<int, int>();
        int cores = 0, smt = 0;
        if (ParseRecords(coreData, ProcessorCore, (offset, _) =>
        {
            cores++;
            if ((coreData![offset + 8] & 1) != 0) smt++;
            int efficiency = coreData[offset + 9];
            classes[efficiency] = classes.GetValueOrDefault(efficiency) + 1;
        }))
        {
            Add("Physical cores (system)", cores.ToString(Invariant));
            Add("SMT-enabled cores", smt.ToString(Invariant));
            if (classes.Count > 1)
                Add("Core efficiency/performance classes", string.Join("; ",
                    classes.Select(p => $"Class {p.Key}: {p.Value} cores")));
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

    internal static List<Entry> CollectGraphics()
    {
        var rows = new List<Entry>();
        var software = new List<Entry>();
        var iid = new Guid("770AAE78-F26F-4DBA-A829-253C83D1B387"); // IDXGIFactory1
        if (CreateDXGIFactory1(ref iid, out var factory) < 0 || factory == IntPtr.Zero) return rows;
        try
        {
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
                    string group = "DXGI:" + (i + 1).ToString(Invariant);
                    string? key = PciKey(desc.VendorId, desc.DeviceId, desc.SubSysId, desc.Revision);
                    void Add(string label, string value) => target.Add(new("Graphics", label, value, group, key));
                    Add("Graphics adapter", name);
                    Add("Adapter type (DXGI)", isSoftware ? "Software renderer" : (desc.Flags & 1) != 0 ? "Remote adapter" : "Hardware adapter");
                    if (key != null)
                    {
                        Add("PCI vendor / device ID", $"{desc.VendorId:X4}:{desc.DeviceId:X4}");
                        Add("PCI subsystem ID", $"{desc.SubSysId:X8}");
                        Add("PCI revision", $"{desc.Revision:X2}");
                    }
                    Add("Dedicated video memory", SizeText(desc.DedicatedVideoMemory.ToUInt64()));
                    Add("Dedicated system memory", SizeText(desc.DedicatedSystemMemory.ToUInt64()));
                    Add("Shared system memory limit", SizeText(desc.SharedSystemMemory.ToUInt64()));
                }
                finally { Marshal.Release(adapter); }
            }
        }
        finally { Marshal.Release(factory); }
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
            PciKey(@"ROOT\DISPLAY") != null) return false;
        var record = new byte[20];
        BinaryPrimitives.WriteInt32LittleEndian(record.AsSpan(), Cache);
        BinaryPrimitives.WriteInt32LittleEndian(record.AsSpan(4), 20);
        int records = 0;
        if (!ParseRecords(record, Cache, (_, _) => records++) || records != 1) return false;
        record[4] = 21;
        if (ParseRecords(record, Cache, (_, _) => { })) return false;
        // Check the interop ABI against the Windows header on x64/x86.
        return Marshal.SizeOf<AdapterDescription>() == (IntPtr.Size == 8 ? 312 : 296);
    }
}
