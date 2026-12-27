using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Ashtro;

sealed class SystemStats
{
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhOpenQuery(string src, IntPtr user, out IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhAddEnglishCounter(IntPtr query, string path, IntPtr user, out IntPtr counter);
    [DllImport("pdh.dll")] static extern int PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhGetFormattedCounterArray(IntPtr counter, uint fmt, ref int size, ref int count, IntPtr buffer);

    [StructLayout(LayoutKind.Sequential)] struct Item { public IntPtr Name; public uint Status; public double Value; }

    IntPtr query, counter;
    long lastIdle, lastTotal;

    public SystemStats()
    {
        if (PdhOpenQuery(null, IntPtr.Zero, out query) == 0 &&
            PdhAddEnglishCounter(query, @"\GPU Engine(*)\Utilization Percentage", IntPtr.Zero, out counter) == 0)
            PdhCollectQueryData(query);
        else counter = IntPtr.Zero;
        Cpu();
    }

    public double Cpu()
    {
        Native.GetSystemTimes(out var idle, out var kernel, out var user);
        long total = kernel + user, dt = total - lastTotal, di = idle - lastIdle;
        lastTotal = total; lastIdle = idle;
        return dt <= 0 ? 0 : Math.Clamp(100.0 * (dt - di) / dt, 0, 100);
    }

    public static double Ram()
    {
        var m = new Native.MEMORYSTATUSEX();
        return Native.GlobalMemoryStatusEx(m) ? m.load : 0;
    }

    /// <summary>Busiest GPU engine type, summed over processes (matches Task Manager). -1 if unavailable.</summary>
    public double Gpu()
    {
        if (counter == IntPtr.Zero || PdhCollectQueryData(query) != 0) return -1;
        int size = 0, count = 0;
        PdhGetFormattedCounterArray(counter, 0x200, ref size, ref count, IntPtr.Zero);
        if (size <= 0) return -1;
        var buf = Marshal.AllocHGlobal(size);
        try
        {
            if (PdhGetFormattedCounterArray(counter, 0x200, ref size, ref count, buf) != 0) return -1;
            var sums = new Dictionary<string, double>();
            int step = Marshal.SizeOf<Item>();
            for (int i = 0; i < count; i++)
            {
                var it = Marshal.PtrToStructure<Item>(buf + i * step);
                if (it.Status > 1) continue;
                var name = Marshal.PtrToStringUni(it.Name);
                int a = name.IndexOf("_luid_", StringComparison.Ordinal);
                var key = a >= 0 ? name.Substring(a) : name; // adapter + engine, without pid
                sums[key] = sums.GetValueOrDefault(key) + it.Value;
            }
            double max = 0;
            foreach (var v in sums.Values) max = Math.Max(max, v);
            return Math.Min(max, 100);
        }
        finally { Marshal.FreeHGlobal(buf); }
    }
}
