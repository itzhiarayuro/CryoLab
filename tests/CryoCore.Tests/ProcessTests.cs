using System;
using System.IO;
using CryoCore;
public static partial class Tests
{
    static void ProcessTests()
    {
        Check(!AppFreezer.Eligible("explorer") && AppFreezer.Eligible("msedge"), "only explicit families");
        Check(!AppFreezer.Due(60000, 0, false, false), "minute boundary");
        Check(AppFreezer.Due(60001, 0, false, false), "background over a minute");
        Check(!AppFreezer.Due(80000, 0, true, false), "foreground is never frozen");
        Check(!AppFreezer.Due(80000, 0, false, true), "AC resumes");
        Check(AppFreezer.Pulse(30000) && AppFreezer.Pulse(30099) && !AppFreezer.Pulse(30100), "100ms heartbeat");
        Check(!AppFreezer.Matches("123|456|chrome",123,457,"chrome"), "reused PID");
        Check(!AppFreezer.Matches("123|456|chrome",123,456,"msedge"), "wrong process");
        Check(AppFreezer.Matches("123|456|chrome",123,456,"chrome"), "exact recovery");
        Check(!AppFreezer.Matches("broken",123,456,"chrome"), "corrupt ledger");
        Check(!VampireJail.Allowed("TrustedInstaller") && !VampireJail.Allowed("TiWorker") && VampireJail.Allowed("SearchFilterHost"), "skip servicing");
        Check(TimerNeutralizer.Milliseconds(10000) == 1.0, "NT timer units");
        Check(TimerNeutralizer.Requests("<Report><Entry><Data Name='RequestingProcessID'>123</Data><Data Name='RequestedPeriod'>10000</Data><Data Name='RequestingProcessPath'>test.exe</Data></Entry></Report>").Contains("test.exe"), "energy XML PID and path");
    }
}
