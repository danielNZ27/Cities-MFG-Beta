using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;

namespace CitiesMFG
{
    [DataContract]
    internal sealed class ComponentRecord
    {
        [DataMember(Name = "file")] public string File;
        [DataMember(Name = "hash")] public string Hash;
    }

    internal static class Components
    {
        internal static readonly string[] Files = {
            "dxgi.dll", "CitiesMFG\\sl.interposer.dll", "CitiesMFG\\sl.common.dll",
            "CitiesMFG\\sl.reflex.dll", "CitiesMFG\\sl.pcl.dll", "CitiesMFG\\sl.dlss_g.dll",
            "CitiesMFG\\nvngx_dlssg.dll", "CitiesMFG\\license.txt",
            "CitiesMFG\\3rd-party-licenses.md", "CitiesMFG\\nvngx_dlss.license.txt",
            "CitiesMFG\\reflex.license.txt"
        };

        internal static string Hash(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
        }

        internal static string StateDirectory(string game)
        {
            using (var sha = SHA256.Create())
            {
                var bytes = System.Text.Encoding.UTF8.GetBytes(Path.GetFullPath(game).ToUpperInvariant());
                string key = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CitiesMFG", key);
            }
        }

        internal static Dictionary<string, string> ReadRecords(string path, string game)
        {
            var records = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(path)) return records;
            ComponentRecord[] entries;
            using (var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(File.ReadAllText(path))))
                entries = (ComponentRecord[])new DataContractJsonSerializer(typeof(ComponentRecord[])).ReadObject(stream);
            if (entries == null) throw new InvalidDataException("Invalid component installation record: " + path);
            foreach (var entry in entries)
            {
                if (entry == null || string.IsNullOrEmpty(entry.File) || string.IsNullOrEmpty(entry.Hash))
                    throw new InvalidDataException("Invalid component installation record: " + path);
                foreach (string file in Files)
                {
                    string destination = Path.GetFullPath(Path.Combine(game, file));
                    if (string.Equals(destination, Path.GetFullPath(entry.File), StringComparison.OrdinalIgnoreCase))
                        records[destination] = entry.Hash;
                }
            }
            return records;
        }

        internal static Dictionary<string, string> Records(string state, string legacy, string game)
        {
            string current = Path.Combine(state, "installed.json");
            return ReadRecords(File.Exists(current) ? current : legacy, game);
        }

        internal static void SaveRecords(string state, Dictionary<string, string> records)
        {
            var entries = new List<ComponentRecord>();
            foreach (var entry in records) entries.Add(new ComponentRecord { File = entry.Key, Hash = entry.Value });
            string path = Path.Combine(state, "installed.json");
            string temp = path + ".tmp";
            using (var stream = File.Create(temp))
                new DataContractJsonSerializer(typeof(ComponentRecord[])).WriteObject(stream, entries.ToArray());
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }

        internal static bool NeedsInstall(string game, string payload, string state, string legacy)
        {
            var records = Records(state, legacy, game);
            foreach (string file in Files)
            {
                string source = Path.Combine(payload, file);
                string destination = Path.GetFullPath(Path.Combine(game, file));
                if (!File.Exists(source)) throw new FileNotFoundException("Mod component missing from package", source);
                if (!File.Exists(destination) || !records.TryGetValue(destination, out string installed) ||
                    !string.Equals(Hash(destination), installed, StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(Hash(source), installed, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }
    }
}
