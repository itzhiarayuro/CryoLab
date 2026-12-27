using System;
using System.IO;
using CryoCore;
public static partial class Tests
{
    static void WslTests()
    {
        string dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(dir);
        try
        {
            var agent = new WslBridge(dir);
            string flag = Path.Combine(dir, "build");
            Check(!agent.Busy(), "no Linux signal");
            File.WriteAllText(flag, "busy");
            Check(agent.Busy(), "recent WSL compilation");
            File.SetLastWriteTimeUtc(flag, DateTime.UtcNow.AddSeconds(-5));
            Check(!agent.Busy(), "orphan signal expires");
            File.SetLastWriteTimeUtc(flag, DateTime.UtcNow.AddSeconds(10));
            Check(!agent.Busy(), "future signal ignored");
            agent.Notify(Mode.CryoDeep);
            Check(File.ReadAllText(Path.Combine(dir,"host")) == "CryoDeep", "host response");
        }
        finally { Directory.Delete(dir,true); }
    }
}
