using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace CryoCore
{
    internal static partial class Win32
    {
        [DllImport("kernel32.dll")] internal static extern bool GetProcessTimes(IntPtr handle, out long created, out long exit, out long kernel, out long user);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] internal static extern bool QueryFullProcessImageNameW(IntPtr handle, uint flags, StringBuilder name, ref int length);
        [DllImport("advapi32.dll")] internal static extern bool OpenProcessToken(IntPtr handle, uint access, out IntPtr token);
        [DllImport("advapi32.dll")] internal static extern bool GetTokenInformation(IntPtr token, int info, IntPtr data, int size, out int needed);
        [DllImport("advapi32.dll")] internal static extern bool EqualSid(IntPtr a, IntPtr b);

        static IntPtr User(IntPtr process)
        {
            IntPtr token;
            if (!OpenProcessToken(process, 8, out token)) return IntPtr.Zero;
            try
            {
                IntPtr data = Marshal.AllocHGlobal(256);
                int n;
                if (GetTokenInformation(token, 1, data, 256, out n)) return data;
                Marshal.FreeHGlobal(data);
                return IntPtr.Zero;
            }
            finally { CloseHandle(token); }
        }

        public static bool Owns(IntPtr process)
        {
            IntPtr a = User(new IntPtr(-1)), b = User(process);
            try { return a != IntPtr.Zero && b != IntPtr.Zero && EqualSid(Marshal.ReadIntPtr(a), Marshal.ReadIntPtr(b)); }
            finally { Marshal.FreeHGlobal(a); Marshal.FreeHGlobal(b); }
        }
    }

    // Only the opt-in daemon calls Suspend. A journal entry identifies the process instance.
    internal sealed class AppFreezer : IDisposable
    {
        readonly string file;
        readonly int session;
        readonly Dictionary<string,long> seen = new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> frozen = new HashSet<string>();
        long lastScan = -2000, lastPulse, resumeUntil;
        string foreground = "";
        static readonly HashSet<string> families = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "chrome", "msedge", "brave", "slack", "discord", "teams", "ms-teams" };

        public AppFreezer(string dir)
        {
            file = Path.Combine(dir, "frozen.state");
            using (var me = Process.GetCurrentProcess()) session = me.SessionId;
            if (File.Exists(file)) foreach (string s in File.ReadAllLines(file)) frozen.Add(s);
        }
        public static bool Eligible(string name) { return families.Contains(name); }
        public static bool Due(long now, long last, bool front, bool ac) { return !ac && !front && now - last > 60000; }
        public static bool Pulse(long elapsed) { return elapsed >= 30000 && elapsed < 30100; }
        static string Identity(int id, long start, string name) { return id + "|" + start + "|" + name.ToLowerInvariant(); }
        public static bool Matches(string row, int id, long start, string name)
        {
            return Eligible(name) && row == Identity(id, start, name);
        }

        void Save()
        {
            if (frozen.Count == 0) File.Delete(file);
            else Journal.Write(file, string.Join("\n", new List<string>(frozen).ToArray()));
        }

        static string Focus()
        {
            uint pid;
            Win32.GetWindowThreadProcessId(Win32.GetForegroundWindow(), out pid);
            if (pid == 0) return "";
            try { using (var p = Process.GetProcessById((int)pid)) return p.ProcessName; }
            catch (ArgumentException) { return ""; }
            catch (InvalidOperationException) { return ""; }
            catch (System.ComponentModel.Win32Exception) { return ""; }
        }

        // Validate creation time and image on the same handle used for the native operation.
        bool Change(int id, string expectedName, string recovery)
        {
            IntPtr h = Win32.OpenProcess(0x1000 | Win32.PROCESS_SUSPEND_RESUME, false, id);
            if (h == IntPtr.Zero) return false;
            try
            {
                long start, e, k, u;
                var path = new StringBuilder(1024);
                int size = path.Capacity;
                if (!Win32.GetProcessTimes(h, out start, out e, out k, out u) ||
                    !Win32.QueryFullProcessImageNameW(h, 0, path, ref size)) return false;
                string name = Path.GetFileNameWithoutExtension(path.ToString());
                if (!string.Equals(expectedName, name, StringComparison.OrdinalIgnoreCase) || !Eligible(name)) return recovery != null;
                if (recovery != null && !Matches(recovery, id, start, name)) return true;
                if (!Win32.Owns(h)) return false;
                if (recovery != null) return Win32.NtResumeProcess(h) == 0;
                string row = Identity(id, start, name);
                if (!frozen.Add(row)) return false;
                Save();
                if (Win32.NtSuspendProcess(h) == 0) return true;
                frozen.Remove(row);
                Save();
                return false;
            }
            finally { Win32.CloseHandle(h); }
        }

        void Thaw(string family)
        {
            if (frozen.Count == 0) return;
            foreach (string row in new List<string>(frozen))
            {
                string[] parts = row.Split('|');
                int id;
                if (parts.Length != 3 || !int.TryParse(parts[0], out id) || id <= 4 || !Eligible(parts[2]))
                    throw new InvalidDataException("Damaged recovery record");
                if (family != null && !string.Equals(parts[2], family, StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    using (var p = Process.GetProcessById(id))
                    {
                        if (p.SessionId == session && !Change(id, parts[2], row)) continue;
                    }
                }
                catch (ArgumentException) { }
                catch (InvalidOperationException) { }
                frozen.Remove(row);
                Save();
            }
        }

        public void Update(bool ac, long ms)
        {
            if (ac) { Thaw(null); seen.Clear(); return; }
            string front = Focus();
            if (front.Length == 0) { Thaw(null); return; }
            if (front != foreground || Eligible(front)) Thaw(front);
            foreground = front;
            if (Eligible(front)) seen[front] = ms;
            if (Pulse(ms - lastPulse) || ms - lastPulse > 30099)
            {
                Thaw(null);
                lastPulse = ms;
                resumeUntil = ms + 100;
                lastScan = ms - 2000;
            }
            if (ms < resumeUntil || ms - lastScan < 1000) return;
            lastScan = ms;
            foreach (var p in Process.GetProcesses())
            using (p)
            {
                try
                {
                    string name = p.ProcessName;
                    if (!Eligible(name) || p.SessionId != session) continue;
                    long last;
                    if (!seen.TryGetValue(name, out last)) seen[name] = ms;
                    else if (Due(ms, last, string.Equals(front, name, StringComparison.OrdinalIgnoreCase), ac))
                        Change(p.Id, name, null);
                }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
            }
        }

        public void Dispose()
        {
            Thaw(null);
            if (frozen.Count > 0) throw new IOException("Some applications still need --restore");
        }
    }
}
