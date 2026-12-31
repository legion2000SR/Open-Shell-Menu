using System.Globalization;
using BlackSharp.Hardware.Memory.Enums;
using BlackSharp.Hardware.Memory.Models;
using LibreHardwareMonitor.Hardware;
using Entry = SystemInformationForm.Entry;
using RamType = LibreHardwareMonitor.Hardware.MemoryType;

internal static partial class HardwareReadings
{
    private readonly record struct Slot(uint Controller, ushort Address);
    private sealed record Dimm(Slot? Location, List<Entry> Timings);

    private static Slot? Location(IHardware device)
    {
        // Match bus identities only. SMBIOS slot names and enumeration order
        // may differ from the order in which the hardware provider found DIMMs.
        IDictionary<string, string> fields;
        try { fields = device.Properties; }
        catch (Exception e)
        {
            TemperatureDiagnostics.Log("DIMM location unavailable: " + e.GetType().Name);
            return null;
        }
        if (fields.TryGetValue("SMBus Controller", out var bus) && uint.TryParse(bus, out uint controller) &&
            fields.TryGetValue("SPD Address", out var address) && address.StartsWith("0x", StringComparison.OrdinalIgnoreCase) &&
            ushort.TryParse(address.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ushort id) &&
            id is >= 0x50 and <= 0x57) return new(controller, id);
        return null;
    }

    private static void AddDimm(IHardware device, List<Dimm> modules, int depth)
    {
        if (depth > 4) return;
        var sensors = device.Sensors;
        if (device.Identifier.ToString().StartsWith("/memory/dimm/", StringComparison.Ordinal) ||
            sensors.Any(s => s.SensorType == SensorType.Timing))
        {
            var values = new List<Entry>();
            int number = modules.Count + 1;
            modules.Add(new(Location(device), values));
            foreach (var s in sensors.Where(s => s.SensorType == SensorType.Timing).OrderBy(s => s.Index))
                if (s.Value is float v && Format(true, number, s.SensorType, s.Name, s.Index, v) is Entry entry)
                    values.Add(entry);
            if (values.Count == 0)
            {
                try { AddReportedTimings(device.GetReport(), number, values); }
                catch (Exception e) { TemperatureDiagnostics.Log("DIMM report unavailable: " + e.GetType().Name); }
            }
        }
        foreach (var child in device.SubHardware) AddDimm(child, modules, depth + 1);
    }

    private static void ReadModules(Computer computer, List<Entry> rows, long deadline)
    {
        var modules = new List<Dimm>();
        foreach (var device in computer.Hardware.Where(d => d.HardwareType == HardwareType.Memory))
        {
            try { AddDimm(device, modules, 0); }
            catch (Exception e) { TemperatureDiagnostics.Log("DIMM inventory: " + e.GetType().Name); }
        }

        var installed = computer.SMBios.MemoryDevices?.Where(d => d.Size != 0).ToArray() ?? [];
        var types = installed.Select(d => d.Type).Distinct().ToArray();
        string? status = null;
        if (modules.Count < installed.Length || modules.Any(m => m.Timings.Count == 0))
        {
            // Only attempt a base-page read when firmware positively identifies
            // a single supported DDR generation and every existing DIMM is keyed.
            if (types.Length == 1 && types[0] is (RamType.DDR3 or RamType.DDR4 or RamType.DDR5) &&
                modules.All(m => m.Location != null))
            {
                try
                {
                    status = RecoverSpd(computer, types[0], modules, installed.Length,
                        Math.Min(deadline, Environment.TickCount64 + 1500));
                }
                catch (TimeoutException) { status = "Memory bus busy"; }
                catch (Exception e)
                {
                    TemperatureDiagnostics.Log("SPD access: " + e.GetType().Name);
                    status = "HAWK memory access unavailable";
                }
            }
            else status = "No matching SPD interface";
        }
        AppendModules(rows, modules, installed.Length, status);
    }

    private static void AppendModules(List<Entry> rows, List<Dimm> modules, int installed, string? status)
    {
        int readable = modules.Count(m => m.Timings.Count != 0);
        rows.Add(new("Memory", "SPD timings", installed == 0 && modules.Count == 0 ? "No SPD devices reported" :
            readable == 1 ? "1 module readable" : $"{readable} modules readable"));
        if (status != null) rows.Add(new("Memory", "SPD access", status));
        // The service has a 64-row limit for memory. Reserve a fair share for
        // every module instead of letting the first DIMMs consume the packet.
        if (modules.Count == 0) return;
        int share = Math.Max(1, (64 - rows.Count) / modules.Count);
        for (int i = 0; i < modules.Count && rows.Count < 64; ++i)
        {
            var timings = modules[i].Timings;
            if (timings.Count == 0) rows.Add(new("Memory", $"SPD module {i + 1}", "Timings unavailable"));
            else rows.AddRange(timings.Take(share));
        }
    }

    // Same non-experimental controller families supported by the bundled
    // BlackSharp memory reader. No motherboard or CPU model list.
    private static bool Supported(MemorySMBusController c, RamType type) =>
        c.IsEnabled && !c.IsExperimental &&
        (c.Type is MemorySMBusControllerType.IntelI801 or MemorySMBusControllerType.AmdPiix4 or
            MemorySMBusControllerType.NuvotonNct679x ||
         (c.Type == MemorySMBusControllerType.IntelSkylakeIMC && type == RamType.DDR4));

    private static string RecoverSpd(Computer computer, RamType type, List<Dimm> modules, int expected, long deadline)
    {
        if (Environment.TickCount64 >= deadline) return "Discovery time limit reached";
        var bus = HawkSensorBackend.MemoryBus(computer);
        if (bus == null) return "HAWK memory transport unavailable";
        if (!bus.TryGetSMBusControllers(out var devices, out _)) return "Controller enumeration failed";
        var controllers = devices.Where(c => Supported(c, type)).ToArray();
        if (controllers.Length == 0) return "No supported active memory controller";
        int recovered = 0;
        string reason = $"No {type} SPD response";
        foreach (var controller in controllers)
        {
            for (ushort address = 0x50; address <= 0x57; ++address)
            {
                if (modules.Count >= expected && modules.All(m => m.Timings.Count != 0)) break;
                if (Environment.TickCount64 >= deadline) return "SPD scan time limit reached";
                var location = new Slot(controller.Index, address);
                int slot = modules.FindIndex(m => m.Location == location);
                if (slot >= 0 && modules[slot].Timings.Count != 0) continue;
                // No page changes, writes, driver setup or untrusted addresses.
                int Read(int register)
                {
                    if (Environment.TickCount64 >= deadline) return -1;
                    return bus.TryRead(location.Controller, location.Address, (ushort)register, 1,
                        MemorySMBusTransferFlags.None, out var data, out _) && data is { Length: 1 } ? data[0] : -1;
                }
                int number = slot < 0 ? modules.Count + 1 : slot + 1;
                List<Entry>? values;
                using (bus.AcquireExclusiveAccess())
                    values = ReadBasePage(type, number, Read, ref reason);
                if (values == null) continue;
                if (slot < 0) modules.Add(new(location, values));
                else modules[slot].Timings.AddRange(values);
                ++recovered;
            }
        }
        return recovered > 0 ? type == RamType.DDR5 ? "DDR5 base timings read twice" : $"{type} base CRC verified" : reason;
    }

    private static List<Entry>? ReadBasePage(RamType type, int module, Func<int, int> read, ref string reason)
    {
        int code = type switch { RamType.DDR3 => 0x0b, RamType.DDR4 => 0x0c, RamType.DDR5 => 0x12, _ => -1 };
        if (code < 0) return null;
        bool ddr5 = type == RamType.DDR5;
        int start = ddr5 ? 0x80 : 0;
        if (ddr5)
        {
            // Require the SPD5118 signature and page zero already visible.
            // Never try to select a page or change the hub's addressing mode.
            if (read(0) != 0x51 || read(1) != 0x18) return null;
            reason = "DDR5 hub found, base page unavailable";
            if (read(11) != 0) return null;
        }
        if (read(start + 2) != code) return null;
        int header = read(start);
        if (header is < 0 or > 255 ||
            (type == RamType.DDR3 && (header & 0x7f) is not (>= 0x11 and <= 0x13)) ||
            (type == RamType.DDR4 && header is not (0x11 or 0x12 or >= 0x21 and <= 0x24)) ||
            (ddr5 && ((header >> 4) & 7) is not (3 or 4))) return null;
        reason = $"{type} base data incomplete or invalid";
        byte[] data = new byte[ddr5 ? 40 : 128];
        // The DDR5 checksum spans multiple pages. Read the base timing
        // fields twice instead and never describe them as CRC verified.
        for (int pass = 0; pass < (ddr5 ? 2 : 1); pass++)
        {
            for (int i = 0; i < data.Length; i++)
            {
                if (ddr5 && (i is >= 3 and < 20 or >= 24 and < 30)) continue;
                int value = read(start + i);
                if (value is < 0 or > 255 || (pass != 0 && data[i] != value)) return null;
                data[i] = (byte)value;
            }
            if (data[0] != header || data[2] != code || data[1] is 0 or 255 || (ddr5 && read(11) != 0)) return null;
        }

        int Word(int offset) => data[offset] | (data[offset + 1] << 8);
        if (!ddr5)
        {
            int count = type == RamType.DDR3 && (data[0] & 0x80) != 0 ? 117 : 126;
            int crc = 0;
            foreach (byte value in data.AsSpan(0, count))
            {
                crc ^= value << 8;
                for (int bit = 0; bit < 8; bit++)
                    crc = ((crc << 1) ^ ((crc & 0x8000) == 0 ? 0 : 0x1021)) & 0xffff;
            }
            if (crc != Word(126)) return null;
        }

        // JEDEC base timing fields in nanoseconds. The two older generations
        // have signed fine corrections and pack tRAS/tRC into shared nibbles.
        float[] ns;
        if (ddr5)
        {
            int[] offsets = { 20, 22, 30, 32, 34, 36, 38 };
            if (offsets.Any(i => Word(i) is 0 or 65535)) return null;
            ns = offsets.Select(i => Word(i) / 1000f).ToArray();
        }
        else
        {
            bool d3 = type == RamType.DDR3;
            if (d3 && (data[11] == 0 || (data[9] & 15) == 0)) return null;
            if (!d3 && (data[17] & 15) != 0) return null;
            float medium = d3 ? (float)data[10] / data[11] : 0.125f;
            float fine = d3 ? (data[9] >> 4) / (1000f * (data[9] & 15)) : 0.001f;
            float Fine(int i) => unchecked((sbyte)data[i]) * fine;
            float Value(int i, int f) => data[i] * medium + Fine(f);
            int shared = d3 ? 21 : 27;
            ns = new[] {
                d3 ? Value(12, 34) : Value(18, 125), d3 ? 0 : Value(19, 124),
                d3 ? Value(16, 35) : Value(24, 123), d3 ? Value(18, 36) : Value(25, 122),
                d3 ? Value(20, 37) : Value(26, 121),
                (((data[shared] & 15) << 8) | data[shared + 1]) * medium,
                (((data[shared] & 240) << 4) | data[shared + 2]) * medium + Fine(d3 ? 38 : 120)
            };
        }
        if (ns[0] is < 0.1f or > 5 || (type != RamType.DDR3 && ns[1] < ns[0]) ||
            ns.Skip(2).Any(n => n is < 1 or > 200) || ns[6] < ns[5]) return null;
        var values = new List<Entry>();
        for (int i = 0; i < ns.Length; ++i)
            if (Format(true, module, SensorType.Timing, "SPD", 20 + i, ns[i]) is Entry entry) values.Add(entry);
        return values;
    }

    private static bool VerifySpd()
    {
        // Exercise the same reader as production, with no device or driver.
        string status = "";
        var registers = new byte[256];
        int Read(int register) => registers[register];
        registers[0] = 0x51; registers[1] = 0x18;
        registers[128] = 0x30; registers[129] = 0x11; registers[130] = 0x12;
        int[] offsets = { 20, 22, 30, 32, 34, 36, 38 };
        int[] ps = { 416, 1010, 14000, 14000, 14000, 32000, 46000 };
        for (int i = 0; i < offsets.Length; ++i)
        {
            registers[128 + offsets[i]] = (byte)(ps[i] & 255);
            registers[129 + offsets[i]] = (byte)(ps[i] >> 8);
        }
        var ddr5 = ReadBasePage(RamType.DDR5, 2, Read, ref status);
        if (ddr5?.Count != 7 || ddr5[0].Value != $"Module 2 · {0.416f:0.####} ns" ||
            ddr5[2].Value != "Module 2 · 14 ns" || ddr5[6].Value != "Module 2 · 46 ns") return false;
        int reads = 0;
        int Unstable(int r) => r == 148 && ++reads == 2 ? Read(r) + 1 : Read(r);
        if (ReadBasePage(RamType.DDR5, 1, Unstable, ref status) != null ||
            ReadBasePage(RamType.DDR5, 1, r => r == 11 ? 1 : Read(r), ref status) != null ||
            ReadBasePage(RamType.DDR5, 1, r => r == 160 ? -1 : Read(r), ref status) != null ||
            ReadBasePage(RamType.LPDDR5, 1, _ => throw new InvalidOperationException(), ref status) != null) return false;

        // Known base-page check bytes cover 117 bytes for this DDR3 example
        // and 126 bytes for DDR4. Both include a negative fine adjustment.
        Array.Clear(registers);
        registers[0] = 0x92; registers[1] = 0x11; registers[2] = 11; registers[9] = 0x11;
        registers[10] = 1; registers[11] = 8; registers[12] = 10;
        registers[16] = registers[18] = registers[20] = 110;
        registers[21] = 0x11; registers[22] = 24; registers[23] = 134; registers[34] = 246;
        registers[126] = 0x6d; registers[127] = 0x85;
        var ddr3 = ReadBasePage(RamType.DDR3, 1, Read, ref status);
        if (ddr3?.Count != 6 || ddr3[0].Value != $"Module 1 · {1.24f:0.####} ns") return false;
        Array.Clear(registers);
        registers[0] = 0x23; registers[1] = 0x11; registers[2] = 12;
        registers[18] = 5; registers[19] = 12; registers[24] = registers[25] = registers[26] = 110;
        registers[27] = 0x11; registers[28] = 24; registers[29] = 134; registers[125] = 246;
        registers[126] = 0x0e; registers[127] = 0x30;
        var ddr4 = ReadBasePage(RamType.DDR4, 1, Read, ref status);
        registers[26]++;
        if (ddr4?.Count != 7 || ddr4[0].Value != $"Module 1 · {0.615f:0.####} ns" ||
            ReadBasePage(RamType.DDR4, 1, Read, ref status) != null) return false;

        var controller = new MemorySMBusController { Type = MemorySMBusControllerType.AmdPiix4, IsEnabled = true };
        if (!Supported(controller, RamType.DDR4)) return false;
        controller.Type = MemorySMBusControllerType.IntelI801;
        if (!Supported(controller, RamType.DDR5)) return false;
        controller.IsExperimental = true;
        if (Supported(controller, RamType.DDR5)) return false;
        var rows = new List<Entry>();
        var modules = Enumerable.Range(1, 8).Select(i => new Dimm(null,
            Enumerable.Repeat(new Entry("Memory", "SPD tCK min", $"Module {i}"), 24).ToList())).ToList();
        AppendModules(rows, modules, 8, null);
        if (rows.Count > 64 || !rows.Any(r => r.Value == "Module 8")) return false;
        rows.Clear();
        modules[0].Timings.Clear();
        AppendModules(rows, modules, 8, "Memory bus busy");
        var packet = Decode(Encode(rows));
        return packet.Count <= 64 && packet[0].Value == "7 modules readable" &&
            packet.Any(r => r.Property == "SPD module 1" && r.Value == "Timings unavailable") &&
            packet.Any(r => r.Value == "Module 8");
    }
}
