using System;
namespace CryoCore
{
    internal enum Mode { AC, Burst, Flow, CryoDeep, Shield }

    internal static class DynamicGovernor
    {
        public static Mode Decide(bool ac, uint idleMs, bool compiling, bool sag)
        {
            if (ac) return Mode.AC;
            if (sag) return Mode.Shield;
            if (compiling || idleMs < 4000) return Mode.Burst;
            return idleMs <= 22000 ? Mode.Flow : Mode.CryoDeep;
        }

        public static uint Target(Mode mode, uint nominal, uint maximum)
        {
            if (mode == Mode.AC) return 0;
            if (mode == Mode.Burst) return maximum;
            return (uint)Math.Round(nominal * (mode == Mode.Flow ? .68 : mode == Mode.Shield ? .50 : .38));
        }
    }
}
