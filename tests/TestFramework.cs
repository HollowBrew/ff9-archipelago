using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Memoria.Archipelago.Tests
{
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class TestSuiteAttribute : Attribute
    {
        public int Order { get; }
        public string Name { get; }

        public TestSuiteAttribute(int order, string name)
        {
            Order = order;
            Name = name;
        }
    }

    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class TestCaseAttribute : Attribute
    {
        public int Order { get; }
        public string Name { get; }

        public TestCaseAttribute(int order, string name)
        {
            Order = order;
            Name = name;
        }
    }

    public static class TestPaths
    {
        public const string DefaultSteamGameDir = @"C:\Program Files (x86)\Steam\steamapps\common\Final Fantasy IX";

        public static string GetGameDirectory()
        {
            string envDir = Environment.GetEnvironmentVariable("FF9_GAME_DIR");
            if (!string.IsNullOrEmpty(envDir) && Directory.Exists(envDir))
                return envDir;

            return DefaultSteamGameDir;
        }

        public static string GetManagedAssemblyPath(string dllName = "Assembly-CSharp.dll")
        {
            return Path.Combine(GetGameDirectory(), "x64", "FF9_Data", "Managed", dllName);
        }
    }

    public static class TestRunner
    {
        public static int RunAll(string[] args)
        {
            string filter = null;
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (args[i] == "--filter" && i + 1 < args.Length)
                    {
                        filter = args[i + 1];
                        break;
                    }
                }
            }

            var suites = Assembly.GetExecutingAssembly()
                .GetTypes()
                .Select(t => new { Type = t, Attr = t.GetCustomAttribute<TestSuiteAttribute>() })
                .Where(x => x.Attr != null)
                .OrderBy(x => x.Attr.Order)
                .ThenBy(x => x.Attr.Name, StringComparer.Ordinal)
                .ToList();

            int passed = 0;
            int failed = 0;

            foreach (var suite in suites)
            {
                var methods = suite.Type
                    .GetMethods(BindingFlags.Public | BindingFlags.Static)
                    .Select(m => new { Method = m, Attr = m.GetCustomAttribute<TestCaseAttribute>() })
                    .Where(x => x.Attr != null)
                    .Where(x => string.IsNullOrEmpty(filter)
                        || suite.Attr.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0
                        || x.Attr.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                    .OrderBy(x => x.Attr.Order)
                    .ThenBy(x => x.Method.MetadataToken)
                    .ToList();

                if (methods.Count == 0)
                    continue;

                Console.WriteLine($"--- {suite.Attr.Name} ---");
                foreach (var item in methods)
                {
                    Console.Write($"{item.Attr.Name}... ");
                    try
                    {
                        item.Method.Invoke(null, null);
                        Console.WriteLine("PASSED");
                        passed++;
                    }
                    catch (TargetInvocationException tie)
                    {
                        Console.WriteLine($"FAILED: {tie.InnerException ?? tie}");
                        failed++;
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"FAILED: {ex}");
                        failed++;
                    }
                }
            }

            Console.WriteLine("==================================================");
            Console.WriteLine($"Summary: {passed} passed, {failed} failed");
            Console.WriteLine("==================================================");

            return failed > 0 ? 1 : 0;
        }
    }
}
