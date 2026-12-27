using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace CryoCore
{
    internal sealed class VampireJail : IDisposable
    {
        IntPtr job;
        readonly HashSet<string> assigned = new HashSet<string>();
        public static bool Allowed(string name)
        {
            return string.Equals(name,"SearchFilterHost",StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(name,"SearchProtocolHost",StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(name,"CompatTelRunner",StringComparison.OrdinalIgnoreCase);
        }
        public void Update(bool ac)
        {
            if (ac) { Dispose(); return; }
            if (job == IntPtr.Zero)
            {
                job = Win32.CreateJobObjectW(IntPtr.Zero, null);
                var info = new Win32.JOBOBJECT_CPU_RATE_CONTROL_INFORMATION { ControlFlags = 5, CpuRate = 200 };
                if (job == IntPtr.Zero || !Win32.SetInformationJobObject(job, 15, ref info, 8))
                { Dispose(); return; }
            }
            foreach (var p in Process.GetProcesses())
            using (p)
            {
                try
                {
                    if (!Allowed(p.ProcessName)) continue;
                    string key = p.Id + "|" + p.StartTime.ToFileTimeUtc();
                    if (assigned.Contains(key)) continue;
                    IntPtr h = Win32.OpenProcess(0x1000 | Win32.PROCESS_SET_QUOTA | Win32.PROCESS_TERMINATE, false, p.Id);
                    if (h == IntPtr.Zero) continue;
                    try
                    {
                        long born, exit, kernel, user;
                        if (Win32.GetProcessTimes(h, out born, out exit, out kernel, out user) &&
                            key == p.Id + "|" + born && Win32.Owns(h) &&
                            Win32.AssignProcessToJobObject(job, h)) assigned.Add(key);
                    }
                    finally { Win32.CloseHandle(h); }
                }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
            }
        }

        public void Dispose()
        {
            if (job == IntPtr.Zero) return;
            var release = new Win32.JOBOBJECT_CPU_RATE_CONTROL_INFORMATION();
            if (!Win32.SetInformationJobObject(job, 15, ref release, 8))
                Console.Error.WriteLine("Job CPU cap release failed");
            Win32.CloseHandle(job);
            job = IntPtr.Zero;
            assigned.Clear();
        }
    }
}
