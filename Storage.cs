using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Logger = Rocket.Core.Logging.Logger;

namespace Teleportation2
{
    // Per-player set: owner → set of target SteamIDs.
    public interface IStorage
    {
        bool Add(ulong owner, ulong target);
        bool Remove(ulong owner, ulong target);
        bool Contains(ulong owner, ulong target);
        List<ulong> List(ulong owner);
    }

    // ---- JSON-backed implementation (default) -----------------------
    public class JsonStorage : IStorage
    {
        private readonly string _path;
        private readonly Dictionary<ulong, HashSet<ulong>> _data;

        public JsonStorage(string path)
        {
            _path = path;
            _data = new Dictionary<ulong, HashSet<ulong>>();
            Load();
        }

        public bool Add(ulong owner, ulong target)
        {
            HashSet<ulong> set;
            if (!_data.TryGetValue(owner, out set)) { set = new HashSet<ulong>(); _data[owner] = set; }
            if (!set.Add(target)) return false;
            Save();
            return true;
        }

        public bool Remove(ulong owner, ulong target)
        {
            HashSet<ulong> set;
            if (!_data.TryGetValue(owner, out set)) return false;
            if (!set.Remove(target)) return false;
            Save();
            return true;
        }

        public bool Contains(ulong owner, ulong target)
        {
            HashSet<ulong> set;
            if (!_data.TryGetValue(owner, out set)) return false;
            return set.Contains(target);
        }

        public List<ulong> List(ulong owner)
        {
            HashSet<ulong> set;
            if (!_data.TryGetValue(owner, out set)) return new List<ulong>();
            return new List<ulong>(set);
        }

        private void Load()
        {
            try
            {
                if (!File.Exists(_path)) return;
                ParseInto(File.ReadAllText(_path), _data);
            }
            catch (Exception ex) { Logger.LogException(ex, "[Teleportation2] Failed loading " + _path); }
        }

        private void Save()
        {
            try
            {
                string dir = Path.GetDirectoryName(_path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                StringBuilder sb = new StringBuilder();
                sb.Append("{");
                bool firstOwner = true;
                foreach (var kv in _data)
                {
                    if (!firstOwner) sb.Append(",");
                    firstOwner = false;
                    sb.Append("\"" + kv.Key + "\":[");
                    bool first = true;
                    foreach (ulong id in kv.Value)
                    {
                        if (!first) sb.Append(",");
                        first = false;
                        sb.Append(id);
                    }
                    sb.Append("]");
                }
                sb.Append("}");
                File.WriteAllText(_path, sb.ToString());
            }
            catch (Exception ex) { Logger.LogException(ex, "[Teleportation2] Failed saving " + _path); }
        }

        private static void ParseInto(string text, Dictionary<ulong, HashSet<ulong>> target)
        {
            target.Clear();
            int i = 0;
            SkipWs(text, ref i);
            if (i >= text.Length || text[i] != '{') return;
            i++;
            while (i < text.Length)
            {
                SkipWs(text, ref i);
                if (i < text.Length && text[i] == '}') break;
                if (text[i] != '"') return;
                int keyStart = ++i;
                while (i < text.Length && text[i] != '"') i++;
                ulong owner;
                if (!ulong.TryParse(text.Substring(keyStart, i - keyStart), out owner)) return;
                i++;
                SkipWs(text, ref i);
                if (i >= text.Length || text[i] != ':') return;
                i++;
                SkipWs(text, ref i);
                if (i >= text.Length || text[i] != '[') return;
                i++;
                HashSet<ulong> set = new HashSet<ulong>();
                while (i < text.Length)
                {
                    SkipWs(text, ref i);
                    if (text[i] == ']') { i++; break; }
                    int numStart = i;
                    while (i < text.Length && char.IsDigit(text[i])) i++;
                    ulong v;
                    if (ulong.TryParse(text.Substring(numStart, i - numStart), out v)) set.Add(v);
                    SkipWs(text, ref i);
                    if (i < text.Length && text[i] == ',') i++;
                }
                target[owner] = set;
                SkipWs(text, ref i);
                if (i < text.Length && text[i] == ',') i++;
            }
        }

        private static void SkipWs(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        }
    }
}
