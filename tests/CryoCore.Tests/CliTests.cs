using System;
using System.IO;
using CryoCore;
public static partial class Tests
{
    static void CliTests()
    {
        Check(Options.Parse(new string[0]).Command=="--status", "safe default");
        Check(Options.Parse(new[]{"--daemon","--cells","3","--freeze"}).Freeze, "explicit freezer");
        Check(!Options.Parse(new[]{"--daemon"}).Freeze, "calls and downloads unaffected by default");
        Check(Options.Parse(new[]{"--daemon","--cells","3"}).Cells==3, "explicit 3S lab pack");
        foreach (string[] args in new[]{new[]{"--daemon","--cells","0"},new[]{"--top","--daemon"},new[]{"--fake"},new[]{"--cells"},new[]{"--status","--freeze"}})
        {
            bool rejected = false;
            try { Options.Parse(args); } catch (ArgumentException) { rejected=true; }
            Check(rejected, "invalid CLI rejected " + string.Join(" ",args));
        }
        Check(AnsiRadar.Share(10000, .1) == 1000, "model 10 percent of 10 W");
        Check(AnsiRadar.Share(0, .1) == null, "no invented AC watts");
        Check(AnsiRadar.Format(null)=="n/a", "missing sensor");
        Check(Program.Main(new[]{"--invalid"})==2, "invalid input exits before hardware access");
        Check(Program.Main(new[]{"--help"})==0, "help without hardware");
    }
}
