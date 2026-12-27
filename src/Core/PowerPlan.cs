using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace CryoCore
{
    internal static partial class Win32
    {
        [DllImport("powrprof.dll")] internal static extern uint PowerDuplicateScheme(IntPtr root, ref Guid source, out IntPtr copy);
        [DllImport("powrprof.dll")] internal static extern uint PowerDeleteScheme(IntPtr root, ref Guid scheme);
        [DllImport("powrprof.dll")] internal static extern uint PowerReadDCValueIndex(IntPtr root, ref Guid scheme, ref Guid group, ref Guid value, out uint index);
        [DllImport("powrprof.dll")] internal static extern uint PowerWriteFriendlyName(IntPtr root, ref Guid scheme, IntPtr group, IntPtr item, byte[] name, uint length);
    }

    internal static class Journal
    {
        public static void Write(string path, string text)
        {
            string temp = path + ".new";
            File.WriteAllText(temp, text);
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }
    }

    internal sealed class PowerPlan : IDisposable
    {
        readonly string file;
        Guid source, copy;
        Mode? last;
        static readonly IntPtr zero = IntPtr.Zero;
        public PowerPlan(string dir) { file = Path.Combine(dir, "plan.state"); }
        static void Require(uint code)
        {
            if (code != 0) throw new InvalidOperationException("Windows power API error " + code);
        }
        static Guid Take(IntPtr ptr)
        {
            try { return (Guid)Marshal.PtrToStructure(ptr, typeof(Guid)); }
            finally { Win32.LocalFree(ptr); }
        }
        public static Guid Active()
        {
            IntPtr p;
            Require(Win32.PowerGetActiveScheme(zero, out p));
            return Take(p);
        }
        public static bool ShouldRestore(Guid original, Guid owned, Guid active)
        {
            return original != owned && owned == active && original != Guid.Empty;
        }
        public static uint Ceiling(Mode mode, uint target) { return mode == Mode.Burst ? 0 : target; }

        void Begin()
        {
            source = Active();
            IntPtr p;
            Require(Win32.PowerDuplicateScheme(zero, ref source, out p));
            copy = Take(p);
            Journal.Write(file, source + "\n" + copy);
            byte[] name = Encoding.Unicode.GetBytes("CryoLab Omni\0");
            Require(Win32.PowerWriteFriendlyName(zero, ref copy, zero, zero, name, (uint)name.Length));
            Set(PowerGuids.SUB_DISK, PowerGuids.AHCI_LPM, 2, false);
            Set(PowerGuids.SUB_DISK, new Guid("d639518a-e56d-4345-8af2-b9f32fb26109"), 100, false);
            Set(PowerGuids.SUB_DISK, new Guid("d3d55efd-c1ff-424e-9dc3-441be7833010"), 1000, false);
            Set(PowerGuids.SUB_DISK, new Guid("fc95af4d-40e7-4b6d-835a-56d131dbc80e"), 15, false);
            Set(PowerGuids.SUB_DISK, new Guid("dbc9e238-6de9-49e3-92cd-8c2b4946b472"), 100, false);
        }
        void Set(Guid group, Guid setting, uint value, bool required)
        {
            uint previous;
            uint error = Win32.PowerReadDCValueIndex(zero, ref copy, ref group, ref setting, out previous);
            if (error == 0 && previous != value)
                error = Win32.PowerWriteDCValueIndex(zero, ref copy, ref group, ref setting, value);
            if (required) Require(error);
            else if (error != 0) Console.Error.WriteLine("Optional setting unavailable " + setting + " (" + error + ")");
        }

        public void Check(SiliconHal cpu)
        {
            Guid original = Active();
            foreach (Mode mode in new[] { Mode.Burst, Mode.Flow, Mode.CryoDeep, Mode.Shield })
                Configure(mode, cpu, false);
            if (Active() != original) throw new InvalidOperationException("Active scheme changed");
        }

        public void Apply(Mode next, SiliconHal cpu) { Configure(next, cpu, true); }

        void Configure(Mode next, SiliconHal cpu, bool activate)
        {
            if (last == next) return;
            if (next == Mode.AC) { Dispose(); last = next; return; }
            if (copy == Guid.Empty) Begin();
            else if (activate && Active() != copy) throw new InvalidOperationException("Manual change of power plan");
            uint target = Ceiling(next, DynamicGovernor.Target(next, cpu.Base, cpu.Max));
            Guid group = PowerGuids.SUB_PROCESSOR;
            uint epp = next == Mode.Burst ? 25u : next == Mode.Flow ? 65u : 90u;
            Set(group, PowerGuids.PROCTHROTTLEMAX, 100, true);
            Set(group, PowerGuids.PROCFREQMAX, target, true);
            Set(group, PowerGuids.PERFAUTONOMOUS, 1, false);
            Set(group, PowerGuids.PERFBOOSTMODE, next == Mode.Burst ? 2u : 0u, false);
            Set(group, PowerGuids.PERFEPP, epp, false);
            if (cpu.Hybrid)
            {
                Set(group, PowerGuids.PROCFREQMAX1, target, false);
                Set(group, PowerGuids.PERFEPP1, epp, false);
                Set(group, new Guid("93b8b6dc-0698-4d1c-9ee4-0644e900c85d"), next == Mode.Burst ? 5u : 4u, false);
            }
            if (activate) Require(Win32.PowerSetActiveScheme(zero, ref copy));
            last = next;
        }

        public void Dispose()
        {
            if (File.Exists(file))
            {
                string[] ids = File.ReadAllLines(file);
                source = Guid.Parse(ids[0]);
                copy = Guid.Parse(ids[1]);
            }
            if (copy == Guid.Empty) return;
            if (source == Guid.Empty || source == copy) throw new InvalidDataException("Invalid plan recovery file");
            if (ShouldRestore(source, copy, Active())) Require(Win32.PowerSetActiveScheme(zero, ref source));
            uint error = Win32.PowerDeleteScheme(zero, ref copy);
            if (error != 2) Require(error);
            File.Delete(file);
            copy = Guid.Empty;
            last = null;
        }
    }
}
