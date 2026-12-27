using System;
using System.Diagnostics;
using System.IO;
using System.Globalization;
using System.Threading;

namespace CryoCore
{
    internal sealed class Options
    {
        public string Command;
        public bool Freeze, Jail;
        public int Cells;
        public const string Usage = "CryoCore --status | --top | --forensics | --bios-care | --restore | --check-plan | --daemon [--freeze] [--jail]  (optional --cells 2..8)";
        public static Options Parse(string[] args)
        {
            var o = new Options { Command = args.Length == 0 ? "--status" : args[0] };
            switch (o.Command)
            {
                case "--help": case "--daemon": case "--top": case "--status": case "--forensics":
                case "--restore": case "--bios-care": case "--check-plan": break;
                default: throw new ArgumentException(Usage);
            }
            for (int i = 1; i < args.Length; i++)
            {
                if (args[i] == "--cells" && ++i < args.Length)
                {
                    if (!int.TryParse(args[i], out o.Cells) || o.Cells < 2 || o.Cells > 8) throw new ArgumentException(Usage);
                }
                else if (i < args.Length && o.Command == "--daemon" && args[i] == "--freeze") o.Freeze = true;
                else if (i < args.Length && o.Command == "--daemon" && args[i] == "--jail") o.Jail = true;
                else throw new ArgumentException(Usage);
            }
            return o;
        }
    }

    internal static class Program
    {
        static volatile bool stop;
        internal static string DirectoryPath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CryoLab", "Omni"); }
        }
        public static int Main(string[] args)
        {
            Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            try
            {
                Options o = Options.Parse(args);
                if (o.Command == "--help") { Console.WriteLine(Options.Usage); return 0; }
                if (Environment.OSVersion.Platform != PlatformID.Win32NT)
                { Console.Error.WriteLine("Requires Windows. In WSL run cryowsl-agent.sh."); return 3; }
                string dir = DirectoryPath;
                if (o.Command == "--top" || o.Command == "--status") return AnsiRadar.Show(o, dir);
                if (o.Command == "--bios-care") return AnsiRadar.Bios();
                if (o.Command == "--forensics") return TimerNeutralizer.Report();

                Directory.CreateDirectory(dir);
                using (var lease = new Mutex(false, @"Local\CryoLab.Omni.Session"))
                {
                    bool acquired;
                    try { acquired = lease.WaitOne(0); }
                    catch (AbandonedMutexException) { acquired = true; }
                    if (!acquired && o.Command == "--restore")
                    {
                        File.WriteAllText(Path.Combine(dir, "stop"), "stop");
                        try { acquired = lease.WaitOne(30000); }
                        catch (AbandonedMutexException) { acquired = true; }
                    }
                    if (!acquired) throw new InvalidOperationException("Omni is already active");
                    try
                    {
                        File.Delete(Path.Combine(dir, "stop"));
                        using (var plan = new PowerPlan(dir))
                        using (var screen = new PeripheralPower(dir))
                        using (var apps = new AppFreezer(dir)) { }
                        if (o.Command == "--restore") { File.Delete(Path.Combine(dir, "live")); return 0; }
                        if (o.Command == "--check-plan")
                        {
                            using (var plan = new PowerPlan(dir)) plan.Check(SiliconHal.Detect());
                            Console.WriteLine("DC settings validated in a disposable copy.");
                            return 0;
                        }
                        if (Process.GetProcessesByName("CryoCoreDaemon").Length != 0)
                            throw new InvalidOperationException("Another CryoLab governor is active");
                        Console.CancelKeyPress += delegate(object sender, ConsoleCancelEventArgs e) { e.Cancel = true; stop = true; };
                        Run(o, dir);
                    }
                    finally { lease.ReleaseMutex(); }
                }
                return 0;
            }
            catch (ArgumentException e) { Console.Error.WriteLine(e.Message); return 2; }
            catch (Exception e)
            {
                Console.Error.WriteLine(e.Message);
                if (args.Length > 0 && args[0] == "--daemon")
                {
                    try { File.WriteAllText(Path.Combine(DirectoryPath, "error.log"), DateTime.UtcNow.ToString("s") + " " + e); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
                return 1;
            }
        }

        sealed class Workers
        {
            public volatile bool Exit, Ac = true, Compiling, Sag;
            public volatile uint Idle;
            public volatile Exception Failure;
            public int Cells;
            public string Dir;
            public void Sample()
            {
                try
                {
                    var electro = new ElectroEngine();
                    var clock = Stopwatch.StartNew();
                    while (!Exit)
                    {
                        var b = Battery.Read();
                        Sag = !Ac && electro.Observe(b.Millivolts, b.Milliwatts, Cells, clock.Elapsed.TotalSeconds).Shield;
                        Compiling = false;
                        foreach (var p in Process.GetProcesses())
                        using (p)
                        {
                            try
                            {
                                switch (p.ProcessName.ToLowerInvariant())
                                {
                                    case "cl": case "gcc": case "g++": case "clang": case "rustc": case "cargo":
                                    case "csc": case "msbuild": case "make": case "pytest": case "go": Compiling = true; break;
                                }
                            }
                            catch (InvalidOperationException) { }
                            catch (System.ComponentModel.Win32Exception) { }
                        }
                        Thread.Sleep(1000);
                    }
                }
                catch (Exception e) { Failure = e; }
            }
            public void Monitor()
            {
                try
                {
                    using (var panel = new PeripheralPower(Dir))
                    {
                        while (!Exit) { panel.Update(Ac, Idle); Thread.Sleep(100); }
                    }
                }
                catch (Exception e) { Failure = e; }
            }
        }

        static void Run(Options o, string dir)
        {
            var cpu = SiliconHal.Detect();
            var clock = Stopwatch.StartNew();
            var wsl = new WslBridge(dir);
            var w = new Workers { Dir = dir, Cells = o.Cells };
            var sensors = new Thread(w.Sample) { IsBackground = true };
            var monitor = new Thread(w.Monitor) { IsBackground = true };
            string live = Path.Combine(dir, "live");
            long next = 0;
            Mode? previous = null;
            using (var plan = new PowerPlan(dir))
            using (var jail = new VampireJail())
            using (var apps = new AppFreezer(dir))
            try
            {
                sensors.Start();
                monitor.Start();
                while (!stop && !File.Exists(Path.Combine(dir,"stop")))
                {
                    if (w.Failure != null) throw new InvalidOperationException("Worker failed", w.Failure);
                    long ms = clock.ElapsedMilliseconds;
                    w.Idle = SiliconHal.Idle();
                    w.Ac = SiliconHal.OnAC();
                    Mode mode = DynamicGovernor.Decide(w.Ac, w.Idle, w.Compiling || wsl.Busy(), w.Sag);
                    if (o.Freeze) apps.Update(w.Ac, ms);
                    if (mode != previous || ms >= next)
                    {
                        plan.Apply(mode, cpu);
                        if (previous == null || (previous == Mode.AC) != w.Ac) TimerNeutralizer.Eco(!w.Ac);
                        if (o.Jail) jail.Update(w.Ac);
                        wsl.Notify(mode);
                        Journal.Write(live, mode + "|" + o.Cells + "|" + PowerPlan.Active());
                        next = ms + 2000;
                        previous = mode;
                    }
                    Thread.Sleep(o.Freeze ? 25 : 80);
                }
            }
            finally
            {
                w.Exit = true;
                monitor.Join();
                sensors.Join(2000);
                File.Delete(live);
                File.Delete(Path.Combine(dir,"host"));
                if (w.Failure != null) Console.Error.WriteLine(w.Failure.Message);
            }
        }
    }
}
