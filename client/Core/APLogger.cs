using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEngine;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Thread-safe file, console, and Unity/Memoria logger with per-seed log rotation.
    /// </summary>
    internal static class APLogger
    {
        private static readonly object _logLock = new object();
        private static string _logFilePath;
        private static string _activeSeedLogName;
        private static readonly HashSet<string> _initializedSeedLogs =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static string LogFilePath => _logFilePath;

        public static void SetDefaultPath(string logFilePath)
        {
            lock (_logLock)
            {
                _logFilePath = logFilePath;
            }
        }

        public static void ResetSessionLog()
        {
            lock (_logLock)
            {
                try
                {
                    if (!string.IsNullOrEmpty(_logFilePath))
                        File.WriteAllText(_logFilePath, string.Empty);
                }
                catch
                {
                }
            }
        }

        public static string SanitizeSeedForFilename(string seedName)
        {
            if (string.IsNullOrEmpty(seedName))
                return null;

            string trimmed = seedName.Trim();
            if (trimmed.Length == 0)
                return null;

            char[] invalidChars = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder(trimmed.Length);
            for (int i = 0; i < trimmed.Length; i++)
            {
                char c = trimmed[i];
                if (c == '/' || c == '\\' || Array.IndexOf(invalidChars, c) >= 0)
                    sb.Append('_');
                else
                    sb.Append(c);
            }

            string sanitized = sb.ToString().Trim().Trim('.');
            return sanitized.Length > 0 ? sanitized : null;
        }

        public static void ConfigureLogFileForTest(string logFilePath)
        {
            lock (_logLock)
            {
                _logFilePath = logFilePath;
                _activeSeedLogName = null;
                _initializedSeedLogs.Clear();
            }
        }

        public static void SetSeedLogName(string seedName, string logDirectoryOverride = null)
        {
            string sanitized = SanitizeSeedForFilename(seedName);
            if (string.IsNullOrEmpty(sanitized))
                return;

            lock (_logLock)
            {
                try
                {
                    if (string.IsNullOrEmpty(logDirectoryOverride) && string.IsNullOrEmpty(_logFilePath))
                    {
                        APBootstrap.SetupPaths();
                    }

                    string dir = !string.IsNullOrEmpty(logDirectoryOverride)
                        ? logDirectoryOverride
                        : Path.GetDirectoryName(_logFilePath);
                    if (string.IsNullOrEmpty(dir))
                        return;

                    if (!Directory.Exists(dir))
                        Directory.CreateDirectory(dir);

                    string targetPath = Path.Combine(dir, $"Archipelago_{sanitized}.log");
                    if (string.Equals(_logFilePath, targetPath, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(_activeSeedLogName, sanitized, StringComparison.OrdinalIgnoreCase))
                    {
                        return;
                    }

                    string preSeedContent = string.Empty;
                    bool migratingDefaultLog = !string.IsNullOrEmpty(_logFilePath)
                        && string.Equals(Path.GetDirectoryName(_logFilePath), dir, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(Path.GetFileName(_logFilePath), "Archipelago.log", StringComparison.OrdinalIgnoreCase)
                        && File.Exists(_logFilePath);
                    if (migratingDefaultLog)
                    {
                        preSeedContent = File.ReadAllText(_logFilePath);
                    }

                    _initializedSeedLogs.Add(targetPath);
                    if (!string.IsNullOrEmpty(preSeedContent))
                    {
                        File.AppendAllText(targetPath, preSeedContent);
                    }
                    else if (!File.Exists(targetPath))
                    {
                        File.WriteAllText(targetPath, string.Empty);
                    }

                    if (migratingDefaultLog && !string.Equals(_logFilePath, targetPath, StringComparison.OrdinalIgnoreCase))
                    {
                        try { File.Delete(_logFilePath); } catch { }
                    }

                    _logFilePath = targetPath;
                    _activeSeedLogName = sanitized;
                }
                catch
                {
                    // Ignore disk logging errors
                }
            }
        }

        public static void Log(string message)
        {
            string timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
            string formatted = $"[{timestamp}] {message}";

            try
            {
                Memoria.Prime.Log.Message($"[Archipelago] {message}");
            }
            catch
            {
            }

            if (!TryUnityLog(formatted))
            {
                Console.WriteLine(formatted);
            }

            lock (_logLock)
            {
                try
                {
                    if (string.IsNullOrEmpty(_logFilePath))
                    {
                        APBootstrap.SetupPaths();
                    }

                    if (File.Exists(_logFilePath) && new FileInfo(_logFilePath).Length > 2 * 1024 * 1024)
                    {
                        File.WriteAllText(_logFilePath, $"[Log truncated: exceeded 2MB]{Environment.NewLine}");
                    }

                    File.AppendAllText(_logFilePath, formatted + Environment.NewLine);
                }
                catch
                {
                    // Ignore disk logging errors
                }
            }
        }

        private static bool TryUnityLog(string formatted)
        {
            try
            {
                UnityLogInternal(formatted);
                return true;
            }
            catch
            {
                return false;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void UnityLogInternal(string formatted)
        {
            Debug.Log(formatted);
        }
    }
}
