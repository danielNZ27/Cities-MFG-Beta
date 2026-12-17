using System;
using System.Diagnostics;
using System.IO;

namespace CitiesMFG
{
    internal sealed class ComponentSetup
    {
        private readonly string game, payload, state, legacy, helper;
        private readonly LaunchPlan launch;
        private bool queued;
        internal bool InstallationPending { get; private set; }
        internal bool SetupAvailable { get; private set; }
        internal string Status { get; private set; }

        internal ComponentSetup(string modDirectory, string userData)
        {
            game = Path.GetDirectoryName(Process.GetCurrentProcess().MainModule.FileName);
            launch = LaunchPlan.Detect(game, userData, Environment.GetEnvironmentVariable("SteamAppId"));
            payload = Path.Combine(modDirectory, "Components");
            helper = Path.Combine(payload, "CitiesMFGInstaller.exe");
            legacy = Path.Combine(modDirectory, "cities-mfg-install.json");
            state = Components.StateDirectory(game);
            Directory.CreateDirectory(state);
            string pending = Path.Combine(state, "pending.txt");
            if (File.Exists(pending))
            {
                string[] parts = File.ReadAllText(pending).Split('|');
                if ((parts.Length == 2 || parts.Length == 3) && int.TryParse(parts[0], out int pid) && long.TryParse(parts[1], out long started))
                {
                    try
                    {
                        using (var process = Process.GetProcessById(pid))
                            queued = process.StartTime.ToUniversalTime().Ticks == started && !process.HasExited;
                    }
                    catch (ArgumentException) { }
                }
                InstallationPending = queued && (parts.Length == 2 || parts[2] == "install");
                if (!queued) File.Delete(pending);
            }
            string result = Path.Combine(state, "result.txt");
            Status = queued ? (InstallationPending ? "Installation pending. Restart to finish." : "Removal pending. Restart to finish.") :
                File.Exists(result) ? File.ReadAllText(result) : "Checking components...";
        }

        internal void Initialize()
        {
            if (queued) { SetupAvailable = InstallationPending; return; }
            bool missing = Components.NeedsInstall(game, payload, state, legacy);
            SetupAvailable = missing;
            if (Status.StartsWith("Component operation failed:", StringComparison.Ordinal)) return;
            Status = missing ? "Not installed or needs repair" : "Installed";
        }

        internal bool Queue(bool install)
        {
            if (queued) { Status = "An operation is already pending."; return false; }
            if (!File.Exists(helper)) throw new FileNotFoundException("Installer missing from mod package", helper);
            string copiedHelper = Path.Combine(state, "CitiesMFGInstaller.exe");
            File.Copy(helper, copiedHelper, true);
            string disabled = Path.Combine(state, "disabled.txt");
            bool wasDisabled = File.Exists(disabled);
            if (!install) File.WriteAllText(disabled, "Automatic installation disabled by user.");
            try
            {
                using (var current = Process.GetCurrentProcess())
                {
                    string arguments = (install ? "install" : "remove") + " " + current.Id + " " + Quote(game) + " " +
                        Quote(payload) + " " + Quote(state) + " " + Quote(legacy) + " " + current.StartTime.ToUniversalTime().Ticks;
                    var start = new ProcessStartInfo(copiedHelper, arguments) { UseShellExecute = false, CreateNoWindow = true };
                    using (var process = Process.Start(start))
                    {
                        if (process == null) throw new InvalidOperationException("Could not start component installer");
                        File.WriteAllText(Path.Combine(state, "pending.txt"), process.Id + "|" + process.StartTime.ToUniversalTime().Ticks + "|" + (install ? "install" : "remove"));
                    }
                }
                if (install && wasDisabled) File.Delete(disabled);
                queued = true;
                InstallationPending = install;
                Status = install ? "Installation pending. Restart to finish." :
                    "Removal pending. Restart to finish.";
                return true;
            }
            catch
            {
                if (!install && !wasDisabled && File.Exists(disabled)) File.Delete(disabled);
                throw;
            }
        }

        internal void RestartWithOperation(bool install)
        {
            if (!queued && !Queue(install)) return;
            string disabled = Path.Combine(state, "disabled.txt");
            if (!install) File.WriteAllText(disabled, "Automatic installation disabled by user.");
            else if (File.Exists(disabled)) File.Delete(disabled);
            string request = Path.Combine(state, "restart.bin");
            string temp = request + ".tmp";
            using (var stream = File.Create(temp))
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(install ? "install" : "remove");
                writer.Write(launch.Method);
                writer.Write(launch.Target);
            }
            if (File.Exists(request)) File.Replace(temp, request, null);
            else File.Move(temp, request);
            InstallationPending = false;
            SetupAvailable = false;
            Status = "Restarting the game to change components.";
        }

        private static string Quote(string value) => "\"" + value.TrimEnd('\\') + "\"";
    }
}
