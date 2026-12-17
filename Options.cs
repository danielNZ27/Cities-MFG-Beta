using System;
using System.Collections.Generic;
using Colossal;
using Colossal.IO.AssetDatabase;
using Game.Modding;
using Game.Settings;
using Game.UI;
using Game.UI.Localization;
using Game.UI.Widgets;

namespace CitiesMFG
{
    [FileLocation(nameof(CitiesMFG))]
    [SettingsUITabOrder("Display", "Advanced", "Diagnostics")]
    public sealed class Options : ModSetting
    {
        private readonly Mod state;
        private int multiplier;
        public Options(Mod mod) : base(mod) { state = mod; SetDefaults(); }

        public int Refresh() => UnityEngine.Time.frameCount / 15;
        public bool Unavailable() => state.Max < 2;
        public bool ControlsOff() => Unavailable() || !Enabled;
        public bool NoDynamic() => !state.DynamicAvailable;
        public bool HideTarget() => NoDynamic() || !Dynamic;
        public bool HideFixed() => !HideTarget() || state.Max <= 2;
        public bool HideBaseCap() => !HideTarget() || Unavailable();
        public bool NoWarning() => !state.DriverLayer && !state.DynamicRejected;
        private string ModeName(int code) => code < 0 ? $"Automatic · {-code} FPS target" : $"Fixed · {code}×";

        [SettingsUISection("Display", "MFG"), SettingsUIHideByCondition(typeof(Options), nameof(NoWarning))]
        [SettingsUIValueVersion(typeof(Options), nameof(Refresh))]
        public string Warning => state.DriverLayer ? "Check Smooth Motion in the NVIDIA app" : "Using a fixed multiplier";

        [SettingsUISection("Display", "MFG"), SettingsUIDisableByCondition(typeof(Options), nameof(Unavailable))]
        public bool Enabled { get; set; }

        [SettingsUISection("Display", "MFG"), SettingsUIHideByCondition(typeof(Options), nameof(NoDynamic))]
        [SettingsUIDisableByCondition(typeof(Options), nameof(ControlsOff))]
        public bool Dynamic { get; set; }

        [SettingsUISection("Display", "MFG"), SettingsUIHideByCondition(typeof(Options), nameof(HideTarget))]
        [SettingsUIDisableByCondition(typeof(Options), nameof(ControlsOff))]
        [SettingsUISlider(min = 30, max = 500, step = 1, scalarMultiplier = 1)]
        public int TargetFPS { get; set; }

        [SettingsUISection("Display", "MFG"), SettingsUIHideByCondition(typeof(Options), nameof(HideFixed))]
        [SettingsUIDisableByCondition(typeof(Options), nameof(ControlsOff))]
        [SettingsUIDropdown(typeof(Options), nameof(Multipliers))]
        public int Multiplier
        {
            get => state.Max >= 2 ? Math.Min(state.Max, multiplier) : multiplier;
            set => multiplier = Math.Max(2, Math.Min(6, value));
        }

        public DropdownItem<int>[] Multipliers()
        {
            var items = new DropdownItem<int>[Math.Max(0, state.Max - 1)];
            for (int i = 0; i < items.Length; i++)
            {
                int m = i + 2;
                items[i] = new DropdownItem<int> { value = m, displayName = LocalizedString.Value(m == 2
                    ? "2×  ·  One extra frame" : $"{m}×  ·  {m-1} extra frames") };
            }
            return items;
        }

        [SettingsUISection("Display", "MFG"), SettingsUIValueVersion(typeof(Options), nameof(Refresh))]
        public string Status => Unavailable() ? state.Reason : !Enabled ? "Off" :
            state.Mode == 0 ? state.Reason : ModeName(state.Mode);

        [SettingsUISection("Display", "MFG"), SettingsUIValueVersion(typeof(Options), nameof(Refresh))]
        public string Output => state.Mode == 0 ? "Paused" : state.Last.mode != state.Mode ? "Measuring…" :
            $"{state.Last.output:F0} FPS  ·  {state.Last.presents / 120f:F2}×";

        [SettingsUISection("Display", "MFG"), SettingsUIDisableByCondition(typeof(Options), nameof(ControlsOff))]
        [SettingsUIDropdown(typeof(Options), nameof(NameChoices))]
        public int RoadNameMode { get; set; }

        public DropdownItem<int>[] NameChoices() => new[]
        {
            new DropdownItem<int> { value = RoadNames.Visible, displayName = LocalizedString.Value("Always visible") },
            new DropdownItem<int> { value = RoadNames.Fade, displayName = LocalizedString.Value("Fade while moving") },
            new DropdownItem<int> { value = RoadNames.Hidden, displayName = LocalizedString.Value("Hide") }
        };

        [SettingsUISection("Display", "MFG"), SettingsUIHideByCondition(typeof(Options), nameof(HideBaseCap))]
        [SettingsUIDisableByCondition(typeof(Options), nameof(ControlsOff))]
        public bool Steady { get; set; }

        [SettingsUISection("Advanced", "Tuning"), SettingsUIDisableByCondition(typeof(Options), nameof(ControlsOff))]
        public bool Boost { get; set; }

        [SettingsUISection("Advanced", "Tuning"), SettingsUIHideByCondition(typeof(Options), nameof(HideBaseCap))]
        [SettingsUIDisableByCondition(typeof(Options), nameof(ControlsOff))]
        [SettingsUISlider(min = 0, max = 144, step = 1, scalarMultiplier = 1)]
        public int BaseCap { get; set; }

        [SettingsUISection("Advanced", "Tuning"), SettingsUIDisableByCondition(typeof(Options), nameof(ControlsOff))]
        public bool Flip { get; set; }

        [SettingsUISection("Display", "MFG"), SettingsUIValueVersion(typeof(Options), nameof(Refresh))]
        public string ComponentStatus => state.ComponentStatus;

        [SettingsUISection("Advanced", "Components"), SettingsUIButton, SettingsUIConfirmation]
        public bool InstallComponents { set { state.ChangeComponents(true); } }

        [SettingsUISection("Advanced", "Components"), SettingsUIButton, SettingsUIConfirmation]
        public bool RemoveComponents { set { state.ChangeComponents(false); } }

        [SettingsUISection("Diagnostics", "Status"), SettingsUIValueVersion(typeof(Options), nameof(Refresh))]
        public string Device => UnityEngine.SystemInfo.graphicsDeviceName;

        [SettingsUISection("Diagnostics", "Status"), SettingsUIValueVersion(typeof(Options), nameof(Refresh))]
        public string Bridge => Unavailable() ? state.Reason : state.Max == 2 ? "2× frame generation" :
            $"Up to {state.Max}×  ·  " + (state.DynamicAvailable ? "Automatic or fixed" : "Fixed only");

        [SettingsUISection("Diagnostics", "Status"), SettingsUIValueVersion(typeof(Options), nameof(Refresh))]
        public string Generation => state.Mode == 0 ? Status : state.Last.mode != state.Mode ? "Measuring…" :
            $"{ModeName(state.Mode)}  ·  {state.Last.presents / 120f:F2}× measured";

        [SettingsUISection("Diagnostics", "Status"), SettingsUIValueVersion(typeof(Options), nameof(Refresh))]
        public string Reflex => state.Token == IntPtr.Zero ? "Off" : (Boost ? "Low latency + Boost" : "Low latency") +
            (state.UseTarget ? $"  ·  {state.Target} FPS target" : $"  ·  {state.Cap} FPS base cap");

        [SettingsUISection("Diagnostics", "Status"), SettingsUIValueVersion(typeof(Options), nameof(Refresh))]
        public string Input => state.InputSize;

        [SettingsUISection("Diagnostics", "Status"), SettingsUIValueVersion(typeof(Options), nameof(Refresh))]
        public string Rate => state.Last.mode == 0 ? "No sample yet" : $"{state.Last.rendered:F1}  /  {state.Last.output:F1} FPS";

        [SettingsUISection("Diagnostics", "Status"), SettingsUIValueVersion(typeof(Options), nameof(Refresh))]
        public string Timing => state.Last.mode == 0 ? "No sample yet" : $"{state.Last.median:F1}  /  {state.Last.p95:F1}  /  {state.Last.peak:F1} ms";

        [SettingsUISection("Diagnostics", "Status"), SettingsUIValueVersion(typeof(Options), nameof(Refresh))]
        public string Low => state.Token == IntPtr.Zero ? "Paused" : state.Pacing.Low <= 0 ?
            $"Measuring…  {state.Pacing.Progress} / 500" : $"{state.Pacing.Low:F1} FPS";

        [SettingsUISection("Diagnostics", "Status"), SettingsUIValueVersion(typeof(Options), nameof(Refresh))]
        public string Hitches => state.Token == IntPtr.Zero ? "Paused" : state.Pacing.Low <= 0 ?
            "Measuring…" : $"{state.Pacing.Hitches} of 500  ·  Worst {state.Pacing.Worst:F0} ms";

        [SettingsUISection("Diagnostics", "Status"), SettingsUIValueVersion(typeof(Options), nameof(Refresh))]
        public string Names => state.Token == IntPtr.Zero ? "Paused" : state.Roads.Status;

        [SettingsUISection("Diagnostics", "Status"), SettingsUIValueVersion(typeof(Options), nameof(Refresh))]
        public string Result => state.Last.mode == 0 ? "No sample yet" :
            (state.Last.status == 0 ? "OK" : $"Error 0x{state.Last.status:X}") + $"  ·  {state.Last.presents} presents per 120";

        public override void SetDefaults()
        {
            Enabled = true;
            Dynamic = false;
            TargetFPS = 120;
            Multiplier = 3;
            BaseCap = 0;
            Boost = false;
            Flip = true;
            RoadNameMode = RoadNames.Visible;
            Steady = false;
        }
    }

    public sealed class Labels : IDictionarySource
    {
        private readonly Options settings;
        private readonly int maximum;
        public Labels(Options settings, int maximum) { this.settings = settings; this.maximum = maximum; }
        public IEnumerable<KeyValuePair<string,string>> ReadEntries(IList<IDictionaryEntryError> errors, Dictionary<string,int> indexCounts)
        {
            var text = new Dictionary<string,string>();
            text[settings.GetSettingsLocaleID()] = "Cities MFG";
            text[settings.GetOptionTabLocaleID("Display")] = "General";
            text[settings.GetOptionTabLocaleID("Advanced")] = "Advanced";
            text[settings.GetOptionTabLocaleID("Diagnostics")] = "Diagnostics";
            text[settings.GetOptionGroupLocaleID("MFG")] = "Frame generation";
            text[settings.GetOptionGroupLocaleID("Tuning")] = "Fine tuning";
            text[settings.GetOptionGroupLocaleID("Components")] = "Installation and removal";
            text[settings.GetOptionGroupLocaleID("Status")] = "Last measurement";
            void Option(string key, string label, string description)
            {
                text[settings.GetOptionLabelLocaleID(key)] = label;
                text[settings.GetOptionDescLocaleID(key)] = description;
            }
            Option(nameof(Options.Warning), "Check settings", "If Smooth Motion is on, switch it off for Cities II in the NVIDIA app and restart. If automatic mode is unavailable, the mod uses your fixed setting.");
            Option(nameof(Options.Enabled), maximum == 2 ? "DLSS Frame Generation (2×)" : "DLSS Frame Generation",
                "Adds extra frames for smoother camera movement in a city. It does not speed up the simulation. Keep NVIDIA Smooth Motion off.");
            Option(nameof(Options.Dynamic), "Automatically adjust frame generation",
                "NVIDIA changes how many frames it adds as your city gets busier. Turn this off to choose a fixed multiplier.");
            Option(nameof(Options.TargetFPS), "Target frame rate (FPS)",
                "Try 120 for a 120 Hz or faster display. Pick a target at or below the screen refresh rate. Busy scenes may run below your target.");
            Option(nameof(Options.Multiplier), "Frame multiplier",
                "Start with 2× for quicker controls or 3× for smoother motion. Higher settings may add visual artifacts. Only supported choices are shown.");
            Option(nameof(Options.Status), "Current mode", "Frame generation starts when you load a city and pauses when you switch windows.");
            Option(nameof(Options.Output), "Frame rate with DLSS", "Includes generated frames. Wait a few seconds for the first reading. The number after FPS is the measured multiplier.");
            Option(nameof(Options.RoadNameMode), "Road names", "Choose how much text you see while exploring your city. Always visible keeps street names with the roads. Fade while moving brings them back when you stop. Hide gives you a clear view while frame generation is on.");
            Option(nameof(Options.Steady), "Prefer steadier motion", "If movement feels uneven, try this with a fixed multiplier. It adjusts the base FPS limit to leave a little room for busy scenes. Peak FPS may drop. Long pauses while saving can still happen.");
            Option(nameof(Options.Boost), "NVIDIA Reflex Boost", "Reflex Low Latency is already on with frame generation. Boost keeps GPU clocks higher and may increase heat and battery use.");
            Option(nameof(Options.BaseCap), "Base FPS limit (0 = auto)", "Leave at zero to match your screen. This limits frames before multiplication. For example, 60 FPS at 2× targets 120 FPS. Values from 1 to 14 use 15.");
            Option(nameof(Options.Flip), "Flip motion and depth vertically", "Leave this on unless you notice shimmering edges or ghosting around menus while panning.");
            Option(nameof(Options.ComponentStatus), "Component status", "Shows whether the required files are installed, missing or awaiting a restart. Modified or unrecognized files are never overwritten or removed.");
            Option(nameof(Options.InstallComponents), "Install or repair components", "Closes the game to install the bridge. Save your city first.");
            Option(nameof(Options.RemoveComponents), "Remove components", "Closes the game to remove unchanged bridge files. Save your city first; logs and settings remain.");
            text[settings.GetOptionWarningLocaleID(nameof(Options.InstallComponents))] = "The game will close immediately. Save first. The mod will try to reopen it using Skyve or Steam; otherwise reopen it manually after installation. Continue?";
            text[settings.GetOptionWarningLocaleID(nameof(Options.RemoveComponents))] = "The game will close immediately. Save first. The mod will try to reopen it using Skyve or Steam; otherwise reopen it manually after removal. Continue?";
            Option(nameof(Options.Device), "Graphics card", "The graphics card used by the game.");
            Option(nameof(Options.Bridge), "Supported modes", "The modes your graphics card and driver report as available.");
            Option(nameof(Options.Generation), "Frame generation", "A measured multiplier near 1× means few or no extra frames were presented.");
            Option(nameof(Options.Reflex), "Reflex and pacing", "The current latency setting and frame rate target.");
            Option(nameof(Options.Input), "Render and display size", "The size of the original scene and the final picture.");
            Option(nameof(Options.Rate), "Base / presented FPS", "The last 120 frames, before and after frame generation. This reading remains available when paused.");
            Option(nameof(Options.Timing), "Median / P95 / worst", "Base frame times in milliseconds. A high second or third number compared to the first can indicate stuttering.");
            Option(nameof(Options.Low), "1% low before DLSS", "Based on the average time of the five slowest game frames out of the last 500. Higher is better. Measurement starts one second after activation or returning to the game.");
            Option(nameof(Options.Hitches), "Slow frames (50 ms or more)", "Counts slow game frames over the same 500 frames, including pauses during saves. The worst time is the longest delay between game frames.");
            Option(nameof(Options.Names), "Road name display", "Captured with scene means the game draws world labels before the frame generation snapshot. To check fading, move the camera over a named road.");
            Option(nameof(Options.Result), "NVIDIA status", "NVIDIA's status and total frames presented for every 120 rendered frames.");
            return text;
        }
        public void Unload() { }
    }
}
