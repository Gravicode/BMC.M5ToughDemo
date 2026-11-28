#define DEBUG
using System.Diagnostics;

namespace BMC.M5ToughDemo.Core
{
    /// <summary>Debug output that also works in optimized Release builds.</summary>
    public static class Log
    {
        public static bool Enabled = true;

        public static void W(string s)
        {
            if (Enabled) Debug.WriteLine(s);
        }
    }
}
