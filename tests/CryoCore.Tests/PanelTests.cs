using System;
using System.IO;
using CryoCore;
public static partial class Tests
{
    static void PanelTests()
    {
        string dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(dir);
        try
        {
            int level = 80, tries = 0;
            using (var slow = new PeripheralPower(dir, delegate { System.Threading.Thread.Sleep(300); return level; },
                delegate(int target) { level = target; return true; }, delegate { return false; }))
            {
                slow.Update(false, 45000);
                Check(level == 80, "slow sensor must not strand dimmed display");
            }
            bool stale = false;
            using (var panel = new PeripheralPower(dir, delegate { return ++tries == 1 ? -1 : level; },
                delegate(int target) { level = target; return true; }, delegate { return stale; }))
            {
                panel.Update(false, 40000);
                Check(level == 80, "unavailable brightness does not dim");
                panel.Update(false, 51000);
                Check(level == 68, "retry transient sensor");
                panel.Update(false, 10);
                Check(level == 80, "keystroke restores brightness");
                stale = true;
                panel.Update(false, 45000);
                Check(level == 80, "no late dim after slow read and wake");
                stale = false;
                panel.Update(false, 10);
                panel.Update(false, 42000);
                level = 55;
                panel.Update(true, 42001);
                Check(level == 55, "manual override preserved");
                panel.Update(false, 45000);
                Check(level == 47, "second cycle uses new level");
            }
            Check(level == 55, "exit restores original brightness");
        }
        finally { Directory.Delete(dir,true); }
    }
}
