using System;
using System.Runtime.InteropServices;

namespace CryoCore
{
    internal sealed class Battery
    {
        public uint Millivolts;
        public int Milliwatts;
        public double? Hours, Health, Percent;

        public static Battery Decode(uint capabilities, uint flags, uint voltage, int rate,
                                     uint remaining, uint full, uint design)
        {
            var b = new Battery();
            if (voltage != uint.MaxValue) b.Millivolts = voltage;
            if (full > 0 && full != uint.MaxValue)
            {
                if (design > 0 && design != uint.MaxValue) b.Health = full * 100.0 / design;
                if (remaining != uint.MaxValue) b.Percent = remaining * 100.0 / full;
            }
            if ((capabilities & 0x40000000) == 0 && (flags & Win32.BAT_DISCHARGING) != 0 &&
                rate != int.MinValue && rate < 0)
            {
                b.Milliwatts = -rate;
                if (remaining != uint.MaxValue) b.Hours = (double)remaining / b.Milliwatts;
            }
            return b;
        }

        public static Battery Read()
        {
            Guid g = PowerGuids.BATTERY_CLASS;
            IntPtr set = Win32.SetupDiGetClassDevsW(ref g, IntPtr.Zero, IntPtr.Zero, 18);
            if (set == Win32.INVALID_HANDLE) return new Battery();
            try
            {
                var data = new Win32.SP_DEVICE_INTERFACE_DATA();
                data.cbSize = (uint)Marshal.SizeOf(typeof(Win32.SP_DEVICE_INTERFACE_DATA));
                for (uint i = 0; Win32.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref data); i++)
                {
                    uint length;
                    Win32.SetupDiGetDeviceInterfaceDetailW(set, ref data, IntPtr.Zero, 0, out length, IntPtr.Zero);
                    if (length < 8 || length > 65536) continue;
                    IntPtr buf = Marshal.AllocHGlobal((int)length);
                    try
                    {
                        Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                        if (!Win32.SetupDiGetDeviceInterfaceDetailW(set, ref data, buf, length, out length, IntPtr.Zero)) continue;
                        string path = Marshal.PtrToStringUni(IntPtr.Add(buf, 4));
                        IntPtr h = Win32.CreateFileW(path, Win32.GENERIC_READ, 3, IntPtr.Zero, Win32.OPEN_EXISTING, 0, IntPtr.Zero);
                        if (h == Win32.INVALID_HANDLE) continue;
                        try
                        {
                            uint wait = 0, tag, n;
                            if (!Win32.DeviceIoControlTag(h, Win32.IOCTL_BAT_QUERY_TAG, ref wait, 4, out tag, 4, out n, IntPtr.Zero) || tag == 0) continue;
                            var query = new Win32.BATTERY_QUERY_INFORMATION { BatteryTag = tag };
                            Win32.BATTERY_INFORMATION info;
                            if (!Win32.DeviceIoControlInfo(h, Win32.IOCTL_BAT_QUERY_INFO, ref query, 12, out info, 36, out n, IntPtr.Zero)
                                || (info.Capabilities & 0x80000000) == 0) continue;
                            var request = new Win32.BATTERY_WAIT_STATUS { BatteryTag = tag };
                            Win32.BATTERY_STATUS status;
                            if (Win32.DeviceIoControlStatus(h, Win32.IOCTL_BAT_QUERY_STATUS, ref request, 20, out status, 16, out n, IntPtr.Zero))
                                return Decode(info.Capabilities, status.PowerState, status.Voltage, status.Rate,
                                              status.Capacity, info.FullChargedCapacity, info.DesignedCapacity);
                        }
                        finally { Win32.CloseHandle(h); }
                    }
                    finally { Marshal.FreeHGlobal(buf); }
                }
            }
            finally { Win32.SetupDiDestroyDeviceInfoList(set); }
            return new Battery();
        }
    }

    internal sealed class Estimate
    {
        public double? Resistance, OpenCircuitMv, LossWatts, CellMv;
        public bool Shield;
    }

    internal sealed class ElectroEngine
    {
        double lastMv, lastA, lastTime, validAt;
        double? resistance;
        bool shield;

        public Estimate Observe(uint mv, int mw, int cells, double seconds)
        {
            var result = new Estimate();
            if (cells > 0 && mv > 0) result.CellMv = (double)mv / cells;
            if (mv == 0 || mw <= 0 || seconds <= lastTime || seconds - lastTime > 10)
            {
                resistance = null;
                lastA = 0;
                shield = false;
            }
            if (mv == 0 || mw <= 0) return result;

            double amps = (double)mw / mv;
            double di = amps - lastA, dv = lastMv - mv;
            // mV / A = milliohms. Charging and uncorrelated voltage movement are excluded.
            if (lastA > 0 && Math.Abs(di) >= .12 && Math.Abs(dv) >= 10 && di * dv > 0)
            {
                resistance = dv / di;
                validAt = seconds;
            }
            if (seconds - validAt > 30) resistance = null;
            lastMv = mv;
            lastA = amps;
            lastTime = seconds;
            result.Resistance = resistance;
            result.OpenCircuitMv = mv + amps * resistance;
            result.LossWatts = amps * amps * resistance / 1000;
            shield = resistance.HasValue && result.CellMv.HasValue &&
                (shield ? result.CellMv < 3430 : result.CellMv < 3350 && result.OpenCircuitMv / cells >= 3350);
            result.Shield = shield;
            return result;
        }
    }
}
