using System.Diagnostics;
using System.Runtime.InteropServices;
using WinForms = System.Windows.Forms;

namespace DesktopDog;

/// <summary>Reads how the PC is doing. Call Sample about once a second. Nothing leaves the machine.</summary>
public sealed class PcMonitor
{
    ulong _lastIdle, _lastTotal;

    /// <summary>CPU load from 0 to 100, smoothed over a few seconds.</summary>
    public double Cpu { get; private set; }
    public double Memory { get; private set; }
    public bool HasBattery { get; private set; }
    public double Battery { get; private set; } = 100;
    public bool PluggedIn { get; private set; } = true;
    public TimeSpan Idle { get; private set; }

    /// <summary>True while a full-screen game, video or presentation is running.</summary>
    public bool FullScreenApp { get; private set; }

    public void Sample()
    {
        if (GetSystemTimes(out ulong idle, out ulong kernel, out ulong user))
        {
            ulong total = kernel + user; // kernel time already includes idle time
            if (_lastTotal != 0 && total > _lastTotal)
            {
                double load = 100.0 * (1 - (double)(idle - _lastIdle) / (total - _lastTotal));
                Cpu += (Math.Clamp(load, 0, 100) - Cpu) * 0.2;
            }
            _lastIdle = idle;
            _lastTotal = total;
        }

        var memory = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        if (GlobalMemoryStatusEx(ref memory)) Memory = memory.Load;

        var power = WinForms.SystemInformation.PowerStatus;
        HasBattery = (power.BatteryChargeStatus & WinForms.BatteryChargeStatus.NoSystemBattery) == 0
                     && power.BatteryLifePercent is >= 0 and <= 1;
        Battery = HasBattery ? power.BatteryLifePercent * 100 : 100;
        PluggedIn = power.PowerLineStatus != WinForms.PowerLineStatus.Offline;

        var input = new LastInput { Size = (uint)Marshal.SizeOf<LastInput>() };
        if (GetLastInputInfo(ref input))
            Idle = TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - input.Time));

        // 2 = full-screen app, 3 = full-screen game, 4 = presentation mode
        FullScreenApp = SHQueryUserNotificationState(out int state) == 0 && state is 2 or 3 or 4;
    }

    /// <summary>Finds the app using the most CPU by comparing two snapshots a second apart.</summary>
    public static async Task<string?> FindBusiestAppAsync()
    {
        var before = await Task.Run(CpuTimes);
        await Task.Delay(1000);
        var after = await Task.Run(CpuTimes);

        return after
            .Where(p => before.TryGetValue(p.Key, out var old) && old.Name == p.Value.Name)
            .Select(p => (p.Value.Name, Used: p.Value.Time - before[p.Key].Time))
            .GroupBy(p => p.Name)
            .Select(g => (Name: g.Key, Used: g.Sum(p => p.Used.TotalMilliseconds)))
            .Where(p => p.Used > 100)
            .OrderByDescending(p => p.Used)
            .Select(p => p.Name)
            .FirstOrDefault();
    }

    static Dictionary<int, (string Name, TimeSpan Time)> CpuTimes()
    {
        var times = new Dictionary<int, (string, TimeSpan)>();
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    if (process.Id != 0) times[process.Id] = (process.ProcessName, process.TotalProcessorTime);
                }
                catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
                {
                    // Protected by Windows, or it closed while we were looking.
                }
            }
        }
        return times;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MemoryStatus
    {
        public uint Length;
        public uint Load;
        public ulong TotalPhys, AvailPhys, TotalPageFile, AvailPageFile, TotalVirtual, AvailVirtual, AvailExtended;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct LastInput
    {
        public uint Size;
        public uint Time;
    }

    [DllImport("kernel32.dll")]
    static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);

    [DllImport("kernel32.dll")]
    static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

    [DllImport("user32.dll")]
    static extern bool GetLastInputInfo(ref LastInput info);

    [DllImport("shell32.dll")]
    static extern int SHQueryUserNotificationState(out int state);
}
