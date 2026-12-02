using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json.Linq;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Shared helpers for parsing weakly-typed Archipelago <c>slot_data</c> values
    /// (native dictionaries, boxed primitives, and JSON-stringified payloads from the Launcher Bridge).
    /// </summary>
    internal static class SlotDataParser
    {
        public static bool TryGetBoolOrInt(Dictionary<string, object> dict, string key, out int value)
        {
            value = 0;
            if (dict == null || !dict.TryGetValue(key, out object raw) || raw == null)
                return false;

            if (raw is bool b)
            {
                value = b ? 1 : 0;
                return true;
            }
            if (raw is int i)
            {
                value = i;
                return true;
            }
            if (raw is long l)
            {
                value = (int)l;
                return true;
            }

            string s = raw.ToString().Trim();
            if (string.Equals(s, "true", StringComparison.OrdinalIgnoreCase))
            {
                value = 1;
                return true;
            }
            if (string.Equals(s, "false", StringComparison.OrdinalIgnoreCase))
            {
                value = 0;
                return true;
            }

            if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
                return true;

            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
            {
                value = (int)Math.Round(d);
                return true;
            }

            return false;
        }

        public static void ParseIntMap(object raw, Dictionary<string, int> target, string callerTag)
        {
            if (raw is IDictionary dict)
            {
                foreach (DictionaryEntry entry in dict)
                {
                    if (entry.Key == null || entry.Value == null) continue;
                    string strVal = Convert.ToString(entry.Value, CultureInfo.InvariantCulture);
                    if (int.TryParse(strVal, NumberStyles.Integer, CultureInfo.InvariantCulture, out int val))
                    {
                        target[entry.Key.ToString()] = val;
                    }
                    else if (double.TryParse(strVal, NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                    {
                        target[entry.Key.ToString()] = (int)Math.Round(d);
                    }
                }
                return;
            }

            if (raw is JObject jobj)
            {
                foreach (var prop in jobj.Properties())
                {
                    if (prop.Value != null)
                        target[prop.Name] = (int)Math.Round((double)prop.Value);
                }
                return;
            }

            string json = raw.ToString();
            if (!string.IsNullOrEmpty(json) && json.TrimStart().StartsWith("{"))
            {
                try
                {
                    JObject parsed = JObject.Parse(json);
                    foreach (var prop in parsed.Properties())
                    {
                        if (prop.Value != null)
                            target[prop.Name] = (int)Math.Round((double)prop.Value);
                    }
                }
                catch (Exception ex)
                {
                    APBootstrap.Log($"[{callerTag}] Failed parsing int map JSON: {ex.Message}");
                }
            }
        }

        public static void ParseDoubleMap(object raw, Dictionary<string, double> target, string callerTag)
        {
            if (raw is IDictionary dict)
            {
                foreach (DictionaryEntry entry in dict)
                {
                    if (entry.Key == null || entry.Value == null) continue;
                    string strVal = Convert.ToString(entry.Value, CultureInfo.InvariantCulture);
                    if (double.TryParse(strVal, NumberStyles.Float, CultureInfo.InvariantCulture, out double val))
                        target[entry.Key.ToString()] = val;
                }
                return;
            }

            if (raw is JObject jobj)
            {
                foreach (var prop in jobj.Properties())
                {
                    if (prop.Value != null)
                        target[prop.Name] = (double)prop.Value;
                }
                return;
            }

            string json = raw.ToString();
            if (!string.IsNullOrEmpty(json) && json.TrimStart().StartsWith("{"))
            {
                try
                {
                    JObject parsed = JObject.Parse(json);
                    foreach (var prop in parsed.Properties())
                    {
                        if (prop.Value != null)
                            target[prop.Name] = (double)prop.Value;
                    }
                }
                catch (Exception ex)
                {
                    APBootstrap.Log($"[{callerTag}] Failed parsing double map JSON: {ex.Message}");
                }
            }
        }
    }
}
