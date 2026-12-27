using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Xml.Linq;
namespace CryoCore
{
    internal static class TimerNeutralizer
    {
        public static double Milliseconds(uint ticks) { return ticks / 10000.0; }
        public static double? Resolution()
        {
            uint max, min, current;
            if (Win32.NtQueryTimerResolution(out max, out min, out current) != 0) return null;
            return Milliseconds(current);
        }
        public static void Eco(bool battery)
        {
            // Only the governor owns this policy. Never override another task's timer requests.
            var state = new Win32.PROCESS_POWER_THROTTLING_STATE {
                Version = 1, ControlMask = battery ? 5u : 0u, StateMask = battery ? 5u : 0u
            };
            if (!Win32.SetProcessInformation(new IntPtr(-1), Win32.ProcessPowerThrottling, ref state, 12))
                Console.Error.WriteLine("EcoQoS or timer opt-out unavailable");
        }
        public static string Requests(string xml)
        {
            var doc = XDocument.Parse(xml);
            var output = new StringBuilder();
            foreach (XElement item in doc.Descendants())
            {
                string period = "", pid = "", path = "";
                foreach (XElement child in item.Elements())
                {
                    string key = (string)child.Attribute("Name") ?? (string)child.Attribute("name") ?? child.Name.LocalName;
                    string val = (string)child.Attribute("Value") ?? child.Value;
                    switch (key.ToLowerInvariant())
                    {
                        case "requestedperiod": case "requestedresolution": period = val; break;
                        case "requestingprocessid": case "processid": pid = val; break;
                        case "requestingprocesspath": case "processpath": path = val; break;
                    }
                }
                if ((period == "10000" || period == "0x00002710") && (pid.Length + path.Length > 0))
                    output.AppendLine("1.000 ms   PID " + pid + "   " + path);
            }
            return output.Length == 0 ? "No attributable 1 ms request in this sample." : output.ToString();
        }
        public static int Report()
        {
            Console.WriteLine("NT timer (ms) " + Resolution());
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".xml");
            try
            {
                var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"powercfg.exe"),
                    "/energy /duration 5 /xml /output \"" + path + "\"") { UseShellExecute = false };
                using (var p = Process.Start(start))
                {
                    if (!p.WaitForExit(30000)) { p.Kill(); return 1; }
                    if (p.ExitCode != 0 || !File.Exists(path))
                    { Console.Error.WriteLine("Run --forensics as administrator."); return 1; }
                }
                Console.WriteLine(Requests(File.ReadAllText(path)));
                return 0;
            }
            finally { File.Delete(path); }
        }
    }
}
