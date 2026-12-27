using System;
using System.IO;

namespace CryoCore
{
    internal sealed class WslBridge
    {
        readonly string signal, response;
        Mode? last;
        public WslBridge(string dir)
        {
            signal = Path.Combine(dir, "build");
            response = Path.Combine(dir, "host");
        }
        public bool Busy()
        {
            double seconds = (DateTime.UtcNow - File.GetLastWriteTimeUtc(signal)).TotalSeconds;
            return seconds >= 0 && seconds < 3;
        }
        public void Notify(Mode mode)
        {
            if (mode != last || (DateTime.UtcNow - File.GetLastWriteTimeUtc(response)).TotalSeconds > 5)
            {
                Journal.Write(response, mode.ToString());
                last = mode;
            }
        }
    }
}
