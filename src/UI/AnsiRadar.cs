using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace CryoCore
{
    internal sealed class AnsiRadar
    {
        [DllImport("kernel32.dll")] static extern IntPtr GetStdHandle(int code);
        [DllImport("kernel32.dll")] static extern bool GetConsoleMode(IntPtr handle, out uint mode);
        [DllImport("kernel32.dll")] static extern bool SetConsoleMode(IntPtr handle, uint mode);
        sealed class Row { public int Id; public string Name; public double Cpu; }
        Dictionary<string,double> history = new Dictionary<string,double>();
        readonly Stopwatch clock = Stopwatch.StartNew();
        double last;
        public static double? Share(int mw, double fraction)
        {
            if (mw <= 0) return null;
            return mw * Math.Max(0, Math.Min(fraction, 1));
        }
        public static string Format(double? number) { return number.HasValue ? number.Value.ToString("0.##") : "n/a"; }

        List<Row> Processes()
        {
            var next = new Dictionary<string,double>();
            var rows = new List<Row>();
            double now = clock.Elapsed.TotalSeconds;
            foreach (var p in Process.GetProcesses())
            using (p)
            {
                try
                {
                    if (p.Id == 0) continue;
                    string key = p.Id + "|" + p.StartTime.ToFileTimeUtc();
                    double seconds = p.TotalProcessorTime.TotalSeconds, was;
                    next[key] = seconds;
                    if (history.TryGetValue(key, out was) && now > last && seconds > was)
                        rows.Add(new Row { Id = p.Id, Name = p.ProcessName, Cpu = (seconds - was) / (now - last) / Environment.ProcessorCount });
                }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
                catch (NotSupportedException) { }
            }
            last = now;
            history = next;
            rows.Sort(delegate(Row a, Row b) { return b.Cpu.CompareTo(a.Cpu); });
            return rows;
        }

        public static int Bios()
        {
            string values = Cim.Read(@"$vendor=(Get-CimInstance Win32_ComputerSystem).Manufacturer;
                $vendor
                switch -Regex ($vendor) {
                  'HP|Hewlett' {$ns='root\HP\InstrumentedBIOS';$cls='HP_BIOSSetting'}
                  'Lenovo' {$ns='root\wmi';$cls='Lenovo_BiosSetting'}
                  'Dell' {$ns='root\dcim\sysman\biosattributes';$cls='EnumerationAttribute'}
                  default {return}
                }
                Get-CimInstance -Namespace $ns -ClassName $cls -ErrorAction SilentlyContinue |
                Where-Object {($_.Name,$_.AttributeName,$_.CurrentSetting -join ' ') -match 'Battery|Charge|Conservation'} |
                ForEach-Object {($_.Name,$_.AttributeName,$_.CurrentSetting,$_.CurrentValue,$_.Value -join ' ').Trim()}");
            Console.WriteLine(values.Length == 0 ? "OEM charge provider unavailable" : values);
            Console.WriteLine("Check the OEM utility or BIOS for an 80% charge limit if supported. Read only.");
            return 0;
        }

        public static int Show(Options o, string dir)
        {
            bool top = o.Command == "--top" && !Console.IsOutputRedirected && !Console.IsInputRedirected;
            var cpu = SiliconHal.Detect();
            var radar = new AnsiRadar();
            var electro = new ElectroEngine();
            var bridge = new WslBridge(dir);
            string live = Path.Combine(dir, "live");
            uint saved = 0;
            IntPtr output = GetStdHandle(-11);
            bool ansi = top && GetConsoleMode(output, out saved) && SetConsoleMode(output, saved | 4);
            double? thermal = null;
            double nextTemp = 0;
            radar.Processes();
            try
            {
                bool paused = false;
                do
                {
                    if (!paused)
                    {
                        double t = radar.clock.Elapsed.TotalSeconds;
                        if (t >= nextTemp)
                        {
                            double raw;
                            if (double.TryParse(Cim.Read(@"(Get-CimInstance -Namespace root\wmi -ClassName MSAcpi_ThermalZoneTemperature | Select-Object -First 1).CurrentTemperature"), out raw) && raw > 0)
                                thermal = raw / 10 - 273.15;
                            else thermal = null;
                            nextTemp = t + 30;
                        }
                        var b = Battery.Read();
                        string[] active = new string[0];
                        if ((DateTime.UtcNow - File.GetLastWriteTimeUtc(live)).TotalSeconds < 8)
                        {
                            try { active = File.ReadAllText(live).Split('|'); }
                            catch (IOException) { }
                        }
                        int cells = o.Cells;
                        if (active.Length == 3 && cells == 0) int.TryParse(active[1], out cells);
                        var e = electro.Observe(b.Millivolts, b.Milliwatts, cells, t);
                        uint idle = SiliconHal.Idle();
                        bool ac = SiliconHal.OnAC();
                        string mode = active.Length == 3 ? active[0] + " (daemon)" :
                            DynamicGovernor.Decide(ac, idle, bridge.Busy(), e.Shield) + " (preview)";
                        var view = new StringBuilder();
                        view.AppendLine("CryoLab  /  CryoCore Omni     " + mode + "    " + (ac ? "AC" : "DC") + "    idle " + idle + " ms");
                        view.AppendLine(cpu.Name + "    nominal " + cpu.Base + " MHz    reported max " + cpu.Max + " MHz");
                        view.Append("Logical MHz ");
                        foreach (var c in SiliconHal.Cores()) view.Append(" [" + c.Number + "] " + c.CurrentMhz);
                        view.AppendLine();
                        view.AppendLine("Thermal zone " + Format(thermal) + " C     NT " + Format(TimerNeutralizer.Resolution()) + " ms");
                        view.AppendLine("Pack " + (b.Millivolts == 0 ? "n/a" : b.Millivolts.ToString()) + " mV    mean cell " + Format(e.CellMv) +
                            " mV    DC " + (b.Milliwatts > 0 ? Format(b.Milliwatts / 1000.0) : "n/a") + " W");
                        view.AppendLine("Charge " + Format(b.Percent) + "%    full/design " + Format(b.Health) + "%    ETA " + Format(b.Hours) + " h");
                        view.AppendLine("R " + Format(e.Resistance) + " mOhm    Voc " + Format(e.OpenCircuitMv) + " mV    I^2 R " + Format(e.LossWatts) + " W");
                        view.AppendLine("Plan " + PowerPlan.Active());
                        if (top)
                        {
                            view.AppendLine("\n      PID    CPU %    est. mW    Process   (pack x CPU share)");
                            int n = 0;
                            foreach (var row in radar.Processes())
                            {
                                view.AppendFormat("{0,9} {1,8:0.00} {2,10}    {3}\n", row.Id, row.Cpu * 100, Format(Share(b.Milliwatts, row.Cpu)), row.Name);
                                if (++n == 10) break;
                            }
                            view.AppendLine("\n[space] pause/resume   [q] quit");
                            if (ansi) Console.Write("\x1b[H\x1b[2J");
                            else Console.Clear();
                        }
                        Console.Write(view.ToString());
                    }
                    if (!top) break;
                    for (int i = 0; i < 10; i++)
                    {
                        if (Console.KeyAvailable)
                        {
                            ConsoleKey key = Console.ReadKey(true).Key;
                            if (key == ConsoleKey.Q || key == ConsoleKey.Escape) return 0;
                            if (key == ConsoleKey.Spacebar) paused = !paused;
                        }
                        Thread.Sleep(100);
                    }
                } while (true);
            }
            finally { if (ansi) SetConsoleMode(output, saved); }
            return 0;
        }
    }
}
