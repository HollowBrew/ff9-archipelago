using System;
using System.IO;

namespace Memoria.Archipelago.Tests
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            Console.WriteLine("==================================================");
            Console.WriteLine("Running Memoria.Archipelago Test Suite");
            Console.WriteLine("==================================================");

            if (args != null && args.Length > 0 && args[0] == "patch")
            {
                string gameDir = TestPaths.GetGameDirectory();
                string managedDir = Path.Combine(gameDir, @"x64\FF9_Data\Managed");
                bool ok = APAutoPatcher.EnsurePatched(gameDir, managedDir);
                Console.WriteLine("Offline Assembly-CSharp.dll patch result: " + ok);
                return 0;
            }

            return TestRunner.RunAll(args);
        }
    }
}
