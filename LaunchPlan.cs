using System;
using System.IO;

namespace CitiesMFG
{
    internal sealed class LaunchPlan
    {
        internal string Method { get; private set; }
        internal string Target { get; private set; }

        internal static LaunchPlan Detect(string game, string userData, string steamAppId)
        {
            string record = Path.Combine(userData, "ModsSettings", "Skyve", "InstallPath");
            string skyveDirectory = File.Exists(record) ? File.ReadAllText(record).Trim() :
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Skyve CS-II");
            string skyve = Path.Combine(skyveDirectory, "Skyve.exe");
            bool installed = File.Exists(skyve);
            string parent = Path.GetDirectoryName(Path.GetFullPath(game));
            string common = parent == null ? null : Path.GetFileName(parent);
            string steamapps = parent == null ? null : Path.GetDirectoryName(parent);
            bool manifest = string.Equals(common, "common", StringComparison.OrdinalIgnoreCase) &&
                steamapps != null && File.Exists(Path.Combine(steamapps, "appmanifest_949230.acf"));
            return Choose(installed ? skyve : null, steamAppId == "949230" || manifest);
        }

        internal static LaunchPlan Choose(string skyve, bool steam)
        {
            if (!string.IsNullOrEmpty(skyve)) return new LaunchPlan { Method = "skyve", Target = skyve };
            if (steam) return new LaunchPlan { Method = "steam", Target = "steam://run/949230" };
            return new LaunchPlan { Method = "manual", Target = "" };
        }
    }
}
