using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace CryoCore
{
    internal static partial class Win32
    {
        [DllImport("kernel32.dll")]
        internal static extern bool GetSystemPowerStatus(out PowerStatus status);
        [StructLayout(LayoutKind.Sequential)]
        internal struct PowerStatus
        {
            internal byte Ac, Flags, Percent, Saver;
            internal uint Seconds, Full;
        }
        [DllImport("kernel32.dll", SetLastError = true)]
        internal static extern bool GetSystemCpuSetInformation(IntPtr sets, uint length, out uint required, IntPtr process, uint flags);
    }

    // Use inbox Windows PowerShell for optional CIM providers on both legacy CLR and Native AOT.
    internal static class Cim
    {
        public static string Read(string script)
        {
            string exe = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
            string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(
                "$ErrorActionPreference='Stop'; $ProgressPreference='SilentlyContinue'; " + script));
            var options = new ProcessStartInfo(exe, "-NoLogo -NoProfile -NonInteractive -EncodedCommand " + encoded)
            {
                CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true
            };
            using (var p = Process.Start(options))
            {
                p.BeginErrorReadLine();
                if (!p.WaitForExit(7000))
                {
                    try { p.Kill(); } catch (InvalidOperationException) { }
                    return "";
                }
                return p.ExitCode == 0 ? p.StandardOutput.ReadToEnd().Trim() : "";
            }
        }
    }

    internal sealed class SiliconHal
    {
        public string Name = "CPU";
        public uint Base, Max;
        public bool Hybrid;

        public static uint Nominal(uint maximum, uint reported, uint fallback)
        {
            return reported != 0 ? reported : fallback != 0 ? fallback : maximum;
        }

        public static uint Nameplate(string name)
        {
            int start = name.LastIndexOf('@');
            int end = name.LastIndexOf("GHz", StringComparison.OrdinalIgnoreCase);
            double ghz;
            if (start < 0 || end <= start || !double.TryParse(name.Substring(start + 1, end - start - 1).Trim(),
                System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out ghz)) return 0;
            return ghz > 0 && ghz < 100 ? (uint)Math.Round(ghz * 1000) : 0;
        }

        public static SiliconHal Detect()
        {
            var cpu = new SiliconHal();
            foreach (var core in Cores()) cpu.Max = Math.Max(cpu.Max, core.MaxMhz);
            string[] parts = Cim.Read(@"$p=Get-CimInstance Win32_Processor | Select-Object -First 1;
                $r=Get-ItemProperty -LiteralPath 'HKLM:\HARDWARE\DESCRIPTION\System\CentralProcessor\0';
                '{0}|{1}|{2}' -f $p.Name,$p.MaxClockSpeed,$r.'~MHz'").Split('|');
            uint reported = 0, fallback = 0;
            if (parts.Length == 3)
            {
                cpu.Name = parts[0];
                uint.TryParse(parts[1], out fallback);
                uint.TryParse(parts[2], out reported);
            }
            cpu.Base = Nominal(cpu.Max, Nameplate(cpu.Name), reported != 0 ? reported : fallback);
            cpu.Max = Math.Max(cpu.Max, Math.Max(fallback, cpu.Base));
            cpu.Hybrid = HasClasses();
            return cpu;
        }

        private static bool HasClasses()
        {
            uint size;
            Win32.GetSystemCpuSetInformation(IntPtr.Zero, 0, out size, IntPtr.Zero, 0);
            if (size < 20 || size > 1024 * 1024) return false;
            IntPtr data = Marshal.AllocHGlobal((int)size);
            try
            {
                if (!Win32.GetSystemCpuSetInformation(data, size, out size, IntPtr.Zero, 0)) return false;
                int first = -1;
                for (int i = 0; i + 20 <= size;)
                {
                    int len = Marshal.ReadInt32(data, i);
                    if (len < 20 || len > size - i) break;
                    if (Marshal.ReadInt32(data, i + 4) == 0)
                    {
                        int efficiency = Marshal.ReadByte(data, i + 18);
                        if (first >= 0 && efficiency != first) return true;
                        first = efficiency;
                    }
                    i += len;
                }
                return false;
            }
            finally { Marshal.FreeHGlobal(data); }
        }

        public static Win32.PROCESSOR_POWER_INFORMATION[] Cores()
        {
            var data = new Win32.PROCESSOR_POWER_INFORMATION[Environment.ProcessorCount];
            return Win32.CallNtPowerInformation(11, IntPtr.Zero, 0, data, data.Length * 24) == 0
                ? data : new Win32.PROCESSOR_POWER_INFORMATION[0];
        }

        public static bool OnAC()
        {
            Win32.PowerStatus s;
            return !Win32.GetSystemPowerStatus(out s) || s.Ac != 0 || s.Flags == 128;
        }

        public static uint Idle(uint now, uint last) { return unchecked(now - last); }
        public static uint Idle()
        {
            var input = new Win32.LASTINPUTINFO { cbSize = 8 };
            return Win32.GetLastInputInfo(ref input) ? Idle(Win32.GetTickCount(), input.dwTime) : 0;
        }
    }
}
