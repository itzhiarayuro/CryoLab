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

        public PeripheralPower(string dir)
        {
            light = Path.Combine(dir, "brightness.state");
            refresh = Path.Combine(dir, "refresh.state");
        }

        public static int Dim(int original, uint idle, bool ac)
        {
            return !ac && idle >= 40000 && original > 10 ? Math.Max(10, (int)Math.Round(original * .85)) : original;
        }
        public static bool CanLower(uint current, bool supported) { return current > 60 && supported; }

        static int Brightness()
        {
            int b;
            return int.TryParse(Cim.Read(@"(Get-CimInstance -Namespace root\wmi -ClassName WmiMonitorBrightness -Filter 'Active=True' | Select-Object -First 1).CurrentBrightness"), out b) ? b : -1;
        }
        static bool Change(int b)
        {
            if (b < 0 || b > 100) return false;
            return Cim.Read(@"$m=Get-CimInstance -Namespace root\wmi -ClassName WmiMonitorBrightnessMethods -Filter 'Active=True' | Select-Object -First 1;
                (Invoke-CimMethod -InputObject $m -MethodName WmiSetBrightness -Arguments @{Timeout=[uint32]0;Brightness=[byte]" + b + "}).ReturnValue") == "0";
        }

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
            if (!ac && !checkedHz) { checkedHz = true; SetHz(false); }
            if (ac && checkedHz) { checkedHz = false; if (File.Exists(refresh)) SetHz(true); }
            if (!ac && idle >= 40000)
            {
                if (checkedLight) return;
                checkedLight = true;
                int b = Brightness(), target = Dim(b, idle, false);
                if (b != target && !File.Exists(light))
                {
                    Journal.Write(light, b.ToString());
                    if (!Change(target)) Console.Error.WriteLine("Brightness unavailable");
                }
            }
            else if (checkedLight) RestoreLight();
        }

        void RestoreLight()
        {
            if (File.Exists(light))
            {
                int b = int.Parse(File.ReadAllText(light));
                int current = Brightness();
                if (current < 0 || (current == Dim(b, 40000, false) && !Change(b))) return;
                File.Delete(light);
            }
            checkedLight = false;
        }
        public void Dispose()
        {
            RestoreLight();
            if (File.Exists(refresh)) SetHz(true);
        }
    }
}
