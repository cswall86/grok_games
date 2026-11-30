using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Inkbound
{
    public static class CodexStore
    {
        public static List<LoreEntry> Load(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return new List<LoreEntry>();
                return Read(File.ReadAllText(path));
            }
            catch (Exception)
            {
                return new List<LoreEntry>();
            }
        }

        public static void Save(string path, IList<LoreEntry> entries)
        {
            try
            {
                if (string.IsNullOrEmpty(path)) return;
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(path, Write(entries));
            }
            catch (Exception)
            {
            }
        }

        public static List<LoreEntry> Read(string json)
        {
            var entries = new List<LoreEntry>();
            if (string.IsNullOrWhiteSpace(json)) return entries;
            object root;
            try { root = JsonLite.Parse(json); }
            catch (FormatException) { return entries; }
            List<object> list = root as List<object>;
            if (list == null) return entries;
            for (int i = 0; i < list.Count; i++)
            {
                Dictionary<string, object> obj = list[i] as Dictionary<string, object>;
                if (obj == null) continue;
                object text;
                object date;
                if (!obj.TryGetValue("text", out text) || !(text is string lore) || lore.Length == 0) continue;
                string when = "";
                if (obj.TryGetValue("date", out date) && date is string stamp) when = stamp;
                entries.Add(new LoreEntry { Text = lore, Date = when });
            }
            return entries;
        }

        public static string Write(IList<LoreEntry> entries)
        {
            var sb = new StringBuilder();
            sb.Append('[');
            if (entries != null)
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    LoreEntry entry = entries[i];
                    sb.Append("{\"text\":");
                    sb.Append(JsonLite.Quote(entry != null ? entry.Text : ""));
                    sb.Append(",\"date\":");
                    sb.Append(JsonLite.Quote(entry != null ? entry.Date : ""));
                    sb.Append('}');
                }
            }
            sb.Append(']');
            return sb.ToString();
        }
    }
}
