using System;
using System.IO;
using CryoCore;
public static partial class Tests
{
    static void BatteryTests()
    {
        var engine = new ElectroEngine();
        Check(!engine.Observe(12000, 12000, 3, 0).Resistance.HasValue, "no invented resistance");
        var b = engine.Observe(11800, 23600, 3, 1);
        Check(b.Resistance == 200 && b.OpenCircuitMv == 12200 && b.LossWatts == .8, "delta 200 mV / 1 A");
        Check(!engine.Observe(0, 4000, 3, 2).Resistance.HasValue, "invalid voltage resets pair");
        Check(!engine.Observe(12000, 12000, 3, 3).Resistance.HasValue, "invalid gap");
        Check(!engine.Observe(11900, 11900, 3, 4).Resistance.HasValue, "zero delta current");
        Check(!engine.Observe(12200, 24400, 3, 5).Resistance.HasValue, "wrong slope");
        engine.Observe(10300, 10300, 3, 50);
        Check(engine.Observe(9900, 29700, 3, 51).Shield, "low voltage plus observed droop");
        Check(!engine.Observe(10800, 10800, 3, 52).Shield, "voltage recovered");
        Check(!engine.Observe(9900, 29700, 0, 53).Shield, "unknown cell count");
        Check(!engine.Observe(10000, 20000, 3, 180).Resistance.HasValue, "stale samples");
        Check(Battery.Decode(0x40000000, 2, 10200, -6000, 1, 2, 2).Milliwatts == 0, "relative units are not watts");
        Check(Battery.Decode(0, 2, 10200, int.MinValue, 1, 2, 2).Milliwatts == 0, "unknown discharge");
        Check(Battery.Decode(0, 2, 10200, -6000, 12000, 18000, 24000).Hours == 2, "remaining Wh / W");
    }
}
