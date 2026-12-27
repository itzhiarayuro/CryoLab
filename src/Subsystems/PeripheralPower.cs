using System;
using System.IO;
using System.Runtime.InteropServices;

namespace CryoCore
{
    internal sealed class PeripheralPower : IDisposable
    {
        // DEVMODEW, public fields only. No managed strings for Native AOT.
        [StructLayout(LayoutKind.Explicit, Size = 220)]
        struct Display
        {
            [FieldOffset(68)] public ushort Size;
            [FieldOffset(72)] public uint Fields;
            [FieldOffset(168)] public uint Bits;
            [FieldOffset(172)] public uint Width;
            [FieldOffset(176)] public uint Height;
            [FieldOffset(184)] public uint Hz;
        }
        [DllImport("user32.dll", ExactSpelling = true)]
        static extern bool EnumDisplaySettingsW(IntPtr name, int index, ref Display mode);
        [DllImport("user32.dll", ExactSpelling = true)]
        static extern int ChangeDisplaySettingsExW(IntPtr name, ref Display mode, IntPtr hwnd, uint flags, IntPtr param);
        readonly string light, refresh;
        bool checkedHz, checkedLight;
        uint retryAt;
        bool slow;
        DateTime restoreAfter;
        readonly Func<int> read;
        readonly Func<int, bool> write;
        readonly Func<bool> awake;
        readonly bool manageHz;

        public PeripheralPower(string dir) : this(dir, Brightness, Change,
            delegate { return SiliconHal.OnAC() || SiliconHal.Idle() < 40000; })
        {
            manageHz = true;
        }

        internal PeripheralPower(string dir, Func<int> sensor, Func<int, bool> setter, Func<bool> interrupted)
        {
            read = sensor;
            write = setter;
            awake = interrupted;
            light = Path.Combine(dir, "brightness.state");
            refresh = Path.Combine(dir, "refresh.state");
        }

        public static int Dim(int original, uint idle, bool ac)
        {
            return !ac && idle >= 40000 && original > 10 ? Math.Max(10, (int)Math.Round(original * .85)) : original;
        }
        public static bool CanLower(uint current, bool supported) { return current > 60 && supported; }

#if NET8_0_OR_GREATER
        internal static int Brightness()
        {
            int b;
            return int.TryParse(Cim.Read(@"(Get-CimInstance -Namespace root\wmi -ClassName WmiMonitorBrightness -Filter 'Active=True' | Select-Object -First 1).CurrentBrightness"), out b) ? b : -1;
        }
        internal static bool Change(int b)
        {
            if (b < 0 || b > 100) return false;
            return Cim.Read(@"$m=Get-CimInstance -Namespace root\wmi -ClassName WmiMonitorBrightnessMethods -Filter 'Active=True' | Select-Object -First 1;
                (Invoke-CimMethod -InputObject $m -MethodName WmiSetBrightness -Arguments @{Timeout=[uint32]0;Brightness=[byte]" + b + "}).ReturnValue") == "0";
        }
#else
        // Framework has a built-in WMI client, avoiding a PowerShell launch with the CPU in Deep.
        static int Panel(int target)
        {
            string query = target < 0 ? "SELECT CurrentBrightness FROM WmiMonitorBrightness WHERE Active=TRUE"
                                     : "SELECT * FROM WmiMonitorBrightnessMethods WHERE Active=TRUE";
            try
            {
                using (var search = new System.Management.ManagementObjectSearcher(@"root\WMI", query))
                using (var devices = search.Get())
                foreach (System.Management.ManagementObject device in devices)
                using (device)
                {
                    if (target < 0) return Convert.ToInt32(device["CurrentBrightness"]);
                    object result = device.InvokeMethod("WmiSetBrightness", new object[] { (uint)0, (byte)target });
                    // Some WMI providers expose no return field. Keep the journal until readback.
                    return result == null || Convert.ToInt32(result) == 0 ? target : -1;
                }
            }
            catch (System.Management.ManagementException) { }
            catch (UnauthorizedAccessException) { }
            catch (COMException) { }
            return -1;
        }
        internal static int Brightness() { return Panel(-1); }
        internal static bool Change(int b) { return b >= 0 && b <= 100 && Panel(b) == b; }
#endif

        void SetHz(bool restore)
        {
            Display cur = new Display { Size = 220 };
            if (!EnumDisplaySettingsW(IntPtr.Zero, -1, ref cur)) return;
            uint target = restore ? uint.Parse(File.ReadAllText(refresh)) : 60;
            if (restore && cur.Hz != 60) { File.Delete(refresh); return; }
            if (!restore && !CanLower(cur.Hz, true)) return;
            Display other = new Display { Size = 220 };
            for (int i = 0; EnumDisplaySettingsW(IntPtr.Zero, i, ref other); i++)
            {
                if (other.Width != cur.Width || other.Height != cur.Height || other.Bits != cur.Bits || other.Hz != target) continue;
                other.Fields = 0x400000;
                if (ChangeDisplaySettingsExW(IntPtr.Zero, ref other, IntPtr.Zero, 2, IntPtr.Zero) != 0) break;
                if (!restore) Journal.Write(refresh, cur.Hz.ToString());
                if (ChangeDisplaySettingsExW(IntPtr.Zero, ref other, IntPtr.Zero, 0, IntPtr.Zero) == 0 && restore)
                    File.Delete(refresh);
                break;
            }
        }

        public void Update(bool ac, uint idle)
        {
            if (manageHz && !ac && !checkedHz) { checkedHz = true; SetHz(false); }
            if (ac && checkedHz) { checkedHz = false; if (File.Exists(refresh)) SetHz(true); }
            if (!ac && idle >= 40000)
            {
                if (checkedLight || slow || idle < retryAt) return;
                var timer = System.Diagnostics.Stopwatch.StartNew();
                int b = read();
                if (timer.ElapsedMilliseconds >= 250)
                {
                    slow = true;
                    Console.Error.WriteLine("Automatic dim skipped: slow panel provider");
                    return;
                }
                if (b < 0) { retryAt = idle + 10000; return; }
                if (awake()) return;
                checkedLight = true;
                int target = Dim(b, idle, false);
                if (b != target && !File.Exists(light))
                {
                    Journal.Write(light, b.ToString());
                    if (!write(target)) Console.Error.WriteLine("Brightness unavailable");
                    if (timer.ElapsedMilliseconds >= 250) slow = true;
                    if (awake()) RestoreLight();
                }
            }
            else
            {
                retryAt = 0;
                if (checkedLight && DateTime.UtcNow >= restoreAfter) RestoreLight();
            }
        }

        void RestoreLight()
        {
            if (File.Exists(light))
            {
                int b = int.Parse(File.ReadAllText(light));
                int current = read();
                if (current < 0 || (current == Dim(b, 40000, false) && !write(b)))
                {
                    restoreAfter = DateTime.UtcNow.AddSeconds(3);
                    checkedLight = true;
                    return;
                }
                File.Delete(light);
            }
            checkedLight = false;
            restoreAfter = DateTime.MinValue;
        }
        public void Dispose()
        {
            RestoreLight();
            if (File.Exists(refresh)) SetHz(true);
        }
    }
}
