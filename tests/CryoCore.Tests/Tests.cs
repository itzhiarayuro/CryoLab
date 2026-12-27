using System;
using System.IO;
using CryoCore;

public static partial class Tests
{
    static int count;
    static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception(name);
        Console.WriteLine("ok " + ++count + " " + name);
    }

    static void Main()
    {
        PanelTests();
        CliTests();
        ProcessTests();
        WslTests();
        PlanTests();
        BatteryTests();
        Check(DynamicGovernor.Decide(false, 3999, false, false) == Mode.Burst, "last instant of Burst");
        Check(DynamicGovernor.Decide(false, 4000, false, false) == Mode.Flow, "start of Flow");
        Check(DynamicGovernor.Decide(false, 22000, false, false) == Mode.Flow, "end of Flow");
        Check(DynamicGovernor.Decide(false, 22001, false, false) == Mode.CryoDeep, "start of Deep");
        Check(DynamicGovernor.Decide(false, 90000, true, false) == Mode.Burst, "WSL overrides idle");
        Check(DynamicGovernor.Decide(false, 0, true, true) == Mode.Shield, "measured sag takes priority");
        Check(DynamicGovernor.Decide(true, 90000, true, true) == Mode.AC, "AC disengages");
        Check(DynamicGovernor.Target(Mode.Flow, 1800, 2150) == 1224, "low base without artificial floor");
        Check(DynamicGovernor.Target(Mode.CryoDeep, 2600, 2808) == 988, "deep proportional");
        Check(DynamicGovernor.Target(Mode.Burst, 2600, 2808) == 2808, "native burst");
        Check(DynamicGovernor.Target(Mode.Flow, 0, 0) == 0, "unknown never pins CPU");
    }
}
