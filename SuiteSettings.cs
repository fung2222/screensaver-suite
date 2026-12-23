using System;
using System.Collections.Generic;
using System.IO;
using System.Xml.Serialization;

namespace SaverSuite
{
    [XmlRoot("ScreensaverSettings")]
    public class SettingsDocument
    {
        [XmlAttribute("schemaVersion")]
        public int SchemaVersion = 1;

        [XmlArray("Themes"), XmlArrayItem("Theme")]
        public List<ThemeBlock> Themes = new List<ThemeBlock>();
    }

    public class ThemeBlock
    {
        [XmlAttribute("id")]
        public string Id;

        [XmlArray("Items"), XmlArrayItem("Item")]
        public List<ThemeItem> Items = new List<ThemeItem>();
    }

    public class ThemeItem
    {
        [XmlAttribute("name")]
        public string Name;

        [XmlAttribute("value")]
        public string Value;
    }

    /// <summary>
    /// One XML file shared by the launcher and every saver:
    /// %LOCALAPPDATA%\ScreensaverSuite\settings.xml
    /// Missing file = defaults. A corrupt file is moved to settings.xml.bak and
    /// defaults are used, never a crash.
    /// </summary>
    public static class SuiteSettings
    {
        public const int CurrentSchema = 1;

        public static string SettingsDirectory
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "ScreensaverSuite");
            }
        }

        public static string SettingsPath
        {
            get { return Path.Combine(SettingsDirectory, "settings.xml"); }
        }

        public static string BackupPath
        {
            get { return Path.Combine(SettingsDirectory, "settings.xml.bak"); }
        }

        public static SettingsDocument LoadDocument()
        {
            string path = SettingsPath;
            try
            {
                if (!File.Exists(path))
                {
                    return new SettingsDocument();
                }
                using (FileStream fs = File.OpenRead(path))
                {
                    XmlSerializer ser = new XmlSerializer(typeof(SettingsDocument));
                    SettingsDocument doc = (SettingsDocument)ser.Deserialize(fs);
                    if (doc == null) return new SettingsDocument();
                    if (doc.Themes == null) doc.Themes = new List<ThemeBlock>();
                    return doc;
                }
            }
            catch
            {
                // keep the broken file for inspection, then start from defaults
                try
                {
                    if (File.Exists(path))
                    {
                        if (File.Exists(BackupPath)) File.Delete(BackupPath);
                        File.Move(path, BackupPath);
                    }
                }
                catch { }
                return new SettingsDocument();
            }
        }

        public static Dictionary<string, string> GetThemeValues(string id)
        {
            Dictionary<string, string> result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            SettingsDocument doc = LoadDocument();
            foreach (ThemeBlock block in doc.Themes)
            {
                if (block == null || block.Id == null) continue;
                if (!string.Equals(block.Id, id, StringComparison.OrdinalIgnoreCase)) continue;
                if (block.Items != null)
                {
                    foreach (ThemeItem item in block.Items)
                    {
                        if (item != null && item.Name != null) result[item.Name] = item.Value ?? string.Empty;
                    }
                }
            }
            return result;
        }

        public static void SetThemeValues(string id, IDictionary<string, string> values)
        {
            if (id == null) return;
            SettingsDocument doc = LoadDocument();
            ThemeBlock block = null;
            foreach (ThemeBlock b in doc.Themes)
            {
                if (b != null && string.Equals(b.Id, id, StringComparison.OrdinalIgnoreCase)) { block = b; break; }
            }
            if (block == null)
            {
                block = new ThemeBlock();
                block.Id = id;
                doc.Themes.Add(block);
            }
            block.Items = new List<ThemeItem>();
            if (values != null)
            {
                foreach (KeyValuePair<string, string> kv in values)
                {
                    ThemeItem it = new ThemeItem();
                    it.Name = kv.Key;
                    it.Value = kv.Value ?? string.Empty;
                    block.Items.Add(it);
                }
            }
            Save(doc);
        }

        public static void SaveThemeValues(string id, IDictionary<string, string> values)
        {
            SetThemeValues(id, values);
        }

        public static void ResetTheme(string id)
        {
            SettingsDocument doc = LoadDocument();
            for (int i = doc.Themes.Count - 1; i >= 0; i--)
            {
                if (doc.Themes[i] != null && string.Equals(doc.Themes[i].Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    doc.Themes.RemoveAt(i);
                }
            }
            Save(doc);
        }

        public static void Save(SettingsDocument doc)
        {
            if (doc == null) return;
            doc.SchemaVersion = CurrentSchema;
            try
            {
                if (!Directory.Exists(SettingsDirectory)) Directory.CreateDirectory(SettingsDirectory);
                string path = SettingsPath;
                string temp = path + ".tmp";
                XmlSerializer ser = new XmlSerializer(typeof(SettingsDocument));
                using (FileStream fs = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    ser.Serialize(fs, doc);
                }
                if (File.Exists(path))
                {
                    try
                    {
                        if (File.Exists(BackupPath)) File.Delete(BackupPath);
                        File.Copy(path, BackupPath, true);
                    }
                    catch { }
                    File.Delete(path);
                }
                File.Move(temp, path);
            }
            catch { }
        }

        // ---- typed readers with clamping ----

        public static bool TryGet(IDictionary<string, string> values, string key, out string raw)
        {
            raw = null;
            if (values == null || key == null) return false;
            if (values.TryGetValue(key, out raw) && raw != null) return true;
            foreach (KeyValuePair<string, string> kv in values)
            {
                if (string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase)) { raw = kv.Value; return true; }
            }
            return false;
        }

        public static double Clamp(double v, double min, double max)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return min;
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        public static int ClampInt(int v, int min, int max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        public static int GetInt(IDictionary<string, string> values, string key, int def, int min, int max)
        {
            string raw;
            int v;
            if (TryGet(values, key, out raw) && int.TryParse(raw, out v)) return ClampInt(v, min, max);
            double dv;
            if (raw != null && double.TryParse(raw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out dv))
                return ClampInt((int)Math.Round(dv), min, max);
            return ClampInt(def, min, max);
        }

        public static double GetDouble(IDictionary<string, string> values, string key, double def, double min, double max)
        {
            string raw;
            double v;
            if (TryGet(values, key, out raw))
            {
                if (double.TryParse(raw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v))
                    return Clamp(v, min, max);
                if (double.TryParse(raw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.CurrentCulture, out v))
                    return Clamp(v, min, max);
            }
            return Clamp(def, min, max);
        }

        public static bool GetBool(IDictionary<string, string> values, string key, bool def)
        {
            string raw;
            if (TryGet(values, key, out raw) && raw != null)
            {
                string s = raw.Trim().ToLowerInvariant();
                if (s == "1" || s == "true" || s == "yes" || s == "on") return true;
                if (s == "0" || s == "false" || s == "no" || s == "off") return false;
            }
            return def;
        }

        public static string GetString(IDictionary<string, string> values, string key, string def)
        {
            string raw;
            if (TryGet(values, key, out raw) && raw != null) return raw;
            return def;
        }
    }
}
