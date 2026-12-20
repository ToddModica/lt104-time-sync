using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

internal static class Program
{
    private const ushort Vid = 0x0C45;
    private const ushort Pid = 0x8009;
    private const ushort ControlUsagePage = 0xFF13;
    private const ushort ControlUsage = 0x0001;
    private const int FeatureLength = 65;
    private const int PayloadLength = 64;
    private const int DigcfPresent = 0x00000002;
    private const int DigcfDeviceInterface = 0x00000010;
    private const int ErrorNoMoreItems = 259;
    private const int FileShareRead = 1;
    private const int FileShareWrite = 2;
    private const int GenericRead = unchecked((int)0x80000000);
    private const int GenericWrite = 0x40000000;
    private const int OpenExisting = 3;
    private const int HidpStatusSuccess = 0x00110000;

    [StructLayout(LayoutKind.Sequential)] private struct GuidNative { public uint Data1; public ushort Data2; public ushort Data3; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)] public byte[] Data4; }
    [StructLayout(LayoutKind.Sequential)] private struct DeviceInterfaceData { public int CbSize; public GuidNative InterfaceClassGuid; public int Flags; public IntPtr Reserved; }
    [StructLayout(LayoutKind.Sequential)] private struct HidAttributes { public int Size; public ushort VendorId; public ushort ProductId; public ushort VersionNumber; }
    [StructLayout(LayoutKind.Sequential)] private struct HidpCaps
    {
        public ushort Usage, UsagePage, InputReportByteLength, OutputReportByteLength, FeatureReportByteLength;
        public ushort NumberLinkCollectionNodes, NumberInputButtonCaps, NumberInputValueCaps, NumberInputDataIndices;
        public ushort NumberOutputButtonCaps, NumberOutputValueCaps, NumberOutputDataIndices;
        public ushort NumberFeatureButtonCaps, NumberFeatureValueCaps, NumberFeatureDataIndices;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public uint[] Reserved;
    }

    [DllImport("hid.dll", SetLastError = true)] private static extern void HidD_GetHidGuid(out GuidNative hidGuid);
    [DllImport("hid.dll", SetLastError = true)] private static extern bool HidD_GetPreparsedData(SafeFileHandle handle, out IntPtr preparsedData);
    [DllImport("hid.dll", SetLastError = true)] private static extern bool HidD_FreePreparsedData(IntPtr preparsedData);
    [DllImport("hid.dll", SetLastError = true)] private static extern int HidP_GetCaps(IntPtr preparsedData, out HidpCaps caps);
    [DllImport("hid.dll", SetLastError = true)] private static extern bool HidD_SetFeature(SafeFileHandle handle, byte[] report, int reportLength);
    [DllImport("hid.dll", SetLastError = true)] private static extern bool HidD_GetFeature(SafeFileHandle handle, byte[] report, int reportLength);
    [DllImport("setupapi.dll", SetLastError = true)] private static extern IntPtr SetupDiGetClassDevs(ref GuidNative classGuid, string? enumerator, IntPtr hwndParent, int flags);
    [DllImport("setupapi.dll", SetLastError = true)] private static extern bool SetupDiEnumDeviceInterfaces(IntPtr infoSet, IntPtr devInfo, ref GuidNative interfaceClassGuid, int memberIndex, ref DeviceInterfaceData data);
    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr infoSet, ref DeviceInterfaceData data, IntPtr detail, int detailSize, out int requiredSize, IntPtr deviceInfo);
    [DllImport("setupapi.dll", SetLastError = true)] private static extern bool SetupDiDestroyDeviceInfoList(IntPtr infoSet);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern SafeFileHandle CreateFile(string name, int access, int share, IntPtr security, int creation, int flags, IntPtr template);

    public static int Main(string[] args)
    {
        try
        {
            var command = args.Length == 0 ? "help" : args[0].ToLowerInvariant();
            return command switch
            {
                "inspect" => Inspect(), "dry-run" => DryRun(), "sync" => Sync(),
                "help" or "--help" or "-h" => Help(), _ => Fail("Unknown command. Use inspect, dry-run, or sync.")
            };
        }
        catch (Exception ex) { Log($"ERROR {ex.Message}"); return 1; }
    }

    private static int Help()
    {
        Console.WriteLine("Lt104TimeSync inspect | dry-run | sync");
        Console.WriteLine("  inspect  Read-only HID enumeration");
        Console.WriteLine("  dry-run  Build and print verified clock packets without writing");
        Console.WriteLine("  sync     Write Windows local time to the LT104 clock and exit");
        return 0;
    }

    private static int Fail(string message) { Console.Error.WriteLine(message); return 2; }

    private static int Inspect()
    {
        var devices = Enumerate().ToList();
        if (devices.Count == 0) { Console.WriteLine("LT104 control interface not found."); return 1; }
        foreach (var device in devices)
        {
            Console.WriteLine($"PATH {device.Path}");
            Console.WriteLine($"USAGE_PAGE 0x{device.Caps.UsagePage:X4} USAGE 0x{device.Caps.Usage:X4} INPUT {device.Caps.InputReportByteLength} OUTPUT {device.Caps.OutputReportByteLength} FEATURE {device.Caps.FeatureReportByteLength}");
        }
        return 0;
    }

    private static int DryRun()
    {
        var now = DateTime.Now;
        Console.WriteLine($"LOCAL_TIME {now:yyyy-MM-dd HH:mm:ss.fff zzz}");
        foreach (var packet in BuildPackets(now)) Console.WriteLine($"{packet.Name} {Convert.ToHexString(packet.Payload)}");
        return 0;
    }

    private static int Sync()
    {
        var device = Enumerate().FirstOrDefault();
        if (device is null) { Log("LT104 control interface not found"); return 1; }
        using var handle = CreateFile(device.Path, GenericRead | GenericWrite, FileShareRead | FileShareWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
        if (handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error(), "Cannot open LT104 control interface");
        var now = DateTime.Now;
        Log($"SYNC_START local={now:yyyy-MM-dd HH:mm:ss.fff zzz} path={device.Path}");
        foreach (var packet in BuildPackets(now))
        {
            SendFeature(handle, packet.Payload);
            if (packet.RequiresAck) WaitForAck(handle, packet.Payload[0], packet.Payload[1], packet.Name);
            else Thread.Sleep(20);
        }
        Log("TRANSPORT_ACK success");
        Log("SCREEN_UPDATE visual verification required");
        return 0;
    }

    private static List<ClockPacket> BuildPackets(DateTime localTime)
    {
        var begin = new byte[PayloadLength]; begin[0] = 0x04; begin[1] = 0x18;
        var start = new byte[PayloadLength]; start[0] = 0x04; start[1] = 0x28; start[8] = 0x01;
        var time = new byte[PayloadLength];
        time[1] = 0x01; time[2] = 0x5A; time[3] = (byte)(localTime.Year % 100); time[4] = (byte)localTime.Month; time[5] = (byte)localTime.Day;
        time[6] = (byte)localTime.Hour; time[7] = (byte)localTime.Minute; time[8] = (byte)localTime.Second; time[62] = 0x55; time[63] = 0xAA;
        var apply = new byte[PayloadLength]; apply[0] = 0x04; apply[1] = 0x02;
        return new() { new("BEGIN", begin, true), new("CLOCK_BEGIN", start, true), new("CLOCK_PAYLOAD", time, false), new("APPLY", apply, true) };
    }

    private static void SendFeature(SafeFileHandle handle, byte[] payload)
    {
        var report = new byte[FeatureLength]; Buffer.BlockCopy(payload, 0, report, 1, PayloadLength);
        if (!HidD_SetFeature(handle, report, report.Length)) throw new Win32Exception(Marshal.GetLastWin32Error(), "HidD_SetFeature failed");
    }

    private static void WaitForAck(SafeFileHandle handle, byte first, byte second, string name)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(300);
        while (DateTime.UtcNow < deadline)
        {
            Thread.Sleep(5);
            var report = new byte[FeatureLength];
            if (!HidD_GetFeature(handle, report, report.Length)) continue;
            if (report[1] == first && report[2] == second) return;
        }
        throw new TimeoutException($"Timed out waiting for {name} ACK");
    }

    private static IEnumerable<HidDevice> Enumerate()
    {
        HidD_GetHidGuid(out var hidGuid);
        var infoSet = SetupDiGetClassDevs(ref hidGuid, null, IntPtr.Zero, DigcfPresent | DigcfDeviceInterface);
        if (infoSet == IntPtr.Zero || infoSet == new IntPtr(-1)) throw new Win32Exception(Marshal.GetLastWin32Error());
        try
        {
            for (var index = 0; ; index++)
            {
                var data = new DeviceInterfaceData { CbSize = Marshal.SizeOf<DeviceInterfaceData>() };
                if (!SetupDiEnumDeviceInterfaces(infoSet, IntPtr.Zero, ref hidGuid, index, ref data))
                {
                    if (Marshal.GetLastWin32Error() == ErrorNoMoreItems) yield break;
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                }
                SetupDiGetDeviceInterfaceDetail(infoSet, ref data, IntPtr.Zero, 0, out var required, IntPtr.Zero);
                var detail = Marshal.AllocHGlobal(required);
                try
                {
                    Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                    if (!SetupDiGetDeviceInterfaceDetail(infoSet, ref data, detail, required, out _, IntPtr.Zero)) continue;
                    var path = Marshal.PtrToStringUni(detail + 4) ?? string.Empty;
                    if (!path.Contains($"vid_{Vid:x4}&pid_{Pid:x4}", StringComparison.OrdinalIgnoreCase)) continue;
                    using var handle = CreateFile(path, 0, FileShareRead | FileShareWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
                    if (handle.IsInvalid || !HidD_GetPreparsedData(handle, out var preparsed)) continue;
                    try
                    {
                        if (HidP_GetCaps(preparsed, out var caps) == HidpStatusSuccess && caps.UsagePage == ControlUsagePage && caps.Usage == ControlUsage && caps.FeatureReportByteLength == FeatureLength)
                            yield return new HidDevice(path, caps);
                    }
                    finally { HidD_FreePreparsedData(preparsed); }
                }
                finally { Marshal.FreeHGlobal(detail); }
            }
        }
        finally { SetupDiDestroyDeviceInfoList(infoSet); }
    }

    private static void Log(string message)
    {
        var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {message}"; Console.WriteLine(line);
        try { var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LT104-TimeSync"); Directory.CreateDirectory(dir); File.AppendAllText(Path.Combine(dir, "sync.log"), line + Environment.NewLine); } catch { }
    }

    private sealed record HidDevice(string Path, HidpCaps Caps);
    private sealed record ClockPacket(string Name, byte[] Payload, bool RequiresAck);
}
