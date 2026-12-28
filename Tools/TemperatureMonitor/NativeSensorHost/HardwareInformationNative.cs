using System.Buffers.Binary;
using System.Globalization;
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

    internal static List<Entry> CollectNvidiaGraphicsMemory()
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
                framebuffer == null || initialize() != 0) return rows;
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
                        string group = "NVAPI:" + LuidKey(luid);
                        // No summing SLI nodes or guessing a match. Duplicate
                        // logical records make this LUID ambiguous.
                        if (!seen.Add(luid))
                        {
                            rows.RemoveAll(row => row.DeviceGroup == group);
                            continue;
                        }
                        if (data.PhysicalGpuCount != 1 || data.PhysicalGpuHandles[0] == IntPtr.Zero ||
                            framebuffer(data.PhysicalGpuHandles[0], out uint kib) != 0 || kib == 0)
                            continue;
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
            PciKey(@"ROOT\DISPLAY") != null) return false;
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
            Marshal.SizeOf<NvidiaLogicalGpuData>() == (IntPtr.Size == 8 ? 568 : 300) &&
            LuidKey(LuidValue(0x12345678, unchecked((int)0x89abcdef))) == "89ABCDEF12345678";
    }
}
