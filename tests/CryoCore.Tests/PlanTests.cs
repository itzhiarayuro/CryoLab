using System;
using System.IO;
using CryoCore;
public static partial class Tests
{
    static void PlanTests()
    {
        Check(SiliconHal.Nameplate("Intel(R) Core(TM) i7-6600U CPU @ 2.60GHz") == 2600, "nameplate before transient registry rate");
        Check(SiliconHal.Nameplate("AMD Ryzen 7 7840U") == 0, "model number is not a clock");
        Check(SiliconHal.Nominal(2808, 2600, 0) == 2600, "use nominal rate if available");
        Check(SiliconHal.Nominal(2808, 0, 0) == 2808, "fallback uses OS report");
        Check(PeripheralPower.Dim(80, 39999, false) == 80, "hold brightness");
        Check(PeripheralPower.Dim(80, 40000, false) == 68, "dim 15 percent");
        Check(PeripheralPower.Dim(80, 42000, true) == 80, "no dim on AC");
        Check(PeripheralPower.Dim(0, 42000, false) == 0, "never brighten dark panel");
        Check(PeripheralPower.CanLower(144, true) && !PeripheralPower.CanLower(59, true) && !PeripheralPower.CanLower(120, false), "only supported 60 Hz mode");
        var source = Guid.NewGuid();
        var copy = Guid.NewGuid();
        Check(PowerPlan.ShouldRestore(source,copy,copy), "restore active copy");
        Check(!PowerPlan.ShouldRestore(source,copy,Guid.NewGuid()), "preserve user plan");
        Check(!PowerPlan.ShouldRestore(copy,copy,copy), "never delete original");
        Check(PowerPlan.Ceiling(Mode.Burst, 2808) == 0, "no artificial turbo ceiling");
        Check(PowerPlan.Ceiling(Mode.Flow, 1768) == 1768, "calibrated DC ceiling");
        Check(SiliconHal.Idle(5,uint.MaxValue - 4) == 10, "tick rollover");
    }
}
