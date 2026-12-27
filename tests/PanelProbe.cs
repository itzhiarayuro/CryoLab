using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using CryoCore;

// Explicit hardware test. Keep the original value even on an assertion failure.
public static class PanelProbe
{
    public static int Main()
    {
        int start = PeripheralPower.Brightness();
        if (start <= 10 || start > 100) throw new InvalidOperationException("Panel unavailable or too dim");
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString()));
        var watch = Stopwatch.StartNew();
        int dim, final;
        try
        {
            using (var panel = new PeripheralPower(dir.FullName, PeripheralPower.Brightness, PeripheralPower.Change, delegate { return false; }))
            {
                panel.Update(false, 40000);
                Thread.Sleep(500);
                dim = PeripheralPower.Brightness();
                watch.Restart();
                panel.Update(false, 0);
                watch.Stop();
                Thread.Sleep(500);
                final = PeripheralPower.Brightness();
            }
        }
        finally
        {
            if (PeripheralPower.Brightness() != start) PeripheralPower.Change(start);
            if (dir.GetFiles().Length == 0) dir.Delete();
        }
        Console.WriteLine("Panel {0} -> {1} -> {2}. Recovery call {3} ms", start, dim, final, watch.ElapsedMilliseconds);
        if (dim == start && final == start)
        {
            Console.WriteLine("Dim skipped or unavailable. No automatic brightness change verified.");
            return 2;
        }
        return dim == PeripheralPower.Dim(start, 40000, false) && final == start ? 0 : 1;
    }
}
