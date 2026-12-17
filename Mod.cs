using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Colossal.IO.AssetDatabase;
using Colossal.Logging;
using Game;
using Game.Modding;
using Game.SceneFlow;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace CitiesMFG
{
    public sealed class Mod : IMod
    {
        internal static ILog Log { get; private set; }
        internal Options Settings;
        internal ComponentSetup Components;
        internal string ComponentStatus, Reason, InputSize;
        internal IntPtr Token, Callback;
        internal int Max, Mode, Cap, LastCapture;
        internal bool DynamicAvailable, DriverLayer, DynamicRejected, ComponentsStopping;
        internal bool UseTarget => DynamicAvailable && Settings.Dynamic;
        internal int Target => Mathf.Clamp(Settings.TargetFPS, 30, 500);
        internal Metrics Last;
        internal Pacing Pacing;
        internal RoadNames Roads;
        private SettledValue fixedLimit, autoTarget;
        private int previousMode, displayCap, refreshAt;
        private static double Seconds => (double)System.Diagnostics.Stopwatch.GetTimestamp() / System.Diagnostics.Stopwatch.Frequency;
        private GameObject volume;
        private Capture pass;
        private Labels labels;
        private bool installed;
        private int nextRead;
        private sealed class BeginFrame { }

        // CS II creates IMod via FormatterServices.GetUninitializedObject.
        // Field initializers and constructors on this class do not run.
        internal void InitializeState()
        {
            ComponentStatus = "Component setup unavailable";
            Reason = "Bridge unavailable";
            InputSize = "Waiting for camera";
            LastCapture = -1;
            Pacing = new Pacing();
            Roads = new RoadNames();
            fixedLimit = new SettledValue();
            autoTarget = new SettledValue();
        }

        public void OnLoad(UpdateSystem updateSystem)
        {
            InitializeState();
            Log = LogManager.GetLogger("CitiesMFG").SetShowsErrorsInUI(false);
            Log.Info($"Cities MFG 0.4 | {SystemInfo.graphicsDeviceName} | {SystemInfo.graphicsDeviceType}");
            try
            {
                if (!GameManager.instance.modManager.TryGetExecutableAsset(this, out var asset))
                    throw new InvalidOperationException("Could not locate the mod files");
                Components = new ComponentSetup(Path.GetDirectoryName(asset.path), Application.persistentDataPath);
                Components.Initialize();
                ComponentStatus = Components.Status;
            }
            catch (Exception e) { ComponentStatus = "Component setup failed: " + e.Message; Log.Warn(ComponentStatus); }
            try
            {
                if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 &&
                    Marshal.SizeOf<Frame>() == 376 && Marshal.SizeOf<Metrics>() == 32)
                {
                    DynamicAvailable = Native.CitiesDynamic() != 0;
                    DriverLayer = Native.CitiesDriverLayer() != 0;
                    Callback = Native.CitiesCapture();
                    Max = Native.CitiesMaximum();
                    if (Max < 2) Reason = Marshal.PtrToStringAnsi(Native.CitiesIssue()) ?? Reason;
                    else Reason = "Load a city to start";
                }
                else Reason = "Use DirectX 11 in windowed or borderless mode";
            }
            catch (Exception e) { Max = 0; Reason = "Reinstall the native bridge and restart"; Log.Warn(Reason + ". " + e.Message); }
            Settings = new Options(this);
            Settings.RegisterInOptionsUI();
            labels = new Labels(Settings, Max);
            GameManager.instance.localizationManager.AddSource("en-US", labels);
            AssetDatabase.global.LoadSettings(nameof(CitiesMFG), Settings, new Options(this));
            SetupMenuSystem.Owner = this;
            updateSystem.UpdateAt<SetupMenuSystem>(SystemUpdatePhase.UIUpdate);
            if (Max < 2) { Log.Warn(Reason); return; }
            volume = new GameObject("Cities MFG capture");
            UnityEngine.Object.DontDestroyOnLoad(volume);
            var v = volume.AddComponent<CustomPassVolume>();
            v.isGlobal = true;
            v.injectionPoint = CustomPassInjectionPoint.AfterPostProcess;
            // HDRP runs higher priorities first. The game's OutlinesWorldUIPass
            // draws street names in queue 3900. Capture that world-space color
            // before the screen UI, instead of relying on equal-priority order.
            v.priority = -10000f;
            pass = new Capture {
                name = "Cities MFG capture", owner = this,
                targetColorBuffer = CustomPass.TargetBuffer.None,
                targetDepthBuffer = CustomPass.TargetBuffer.None
            };
            v.customPasses.Add(pass);
            Roads.Attach(this);
            InstallLoop(true);
            installed = true;
            Log.Info($"Ready. NVIDIA reports up to {Max}x. Dynamic mode available: {DynamicAvailable}.");
            if (DriverLayer) Log.Warn("Check NVIDIA Smooth Motion. Turn it off before using DLSS Frame Generation.");
        }

        internal void ChangeComponents(bool install)
        {
            try
            {
                if (Components == null) throw new InvalidOperationException("Component setup is unavailable; see the log");
                Components.RestartWithOperation(install);
                ComponentStatus = Components.Status;
                if (!install) ComponentsStopping = true;
                Application.Quit();
            }
            catch (Exception e) { ComponentStatus = "Component operation failed: " + e.Message; Log.Warn(ComponentStatus); }
        }

        private void InstallLoop(bool enable)
        {
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            var stages = new List<PlayerLoopSystem>(loop.subSystemList);
            stages.RemoveAll(x => x.type == typeof(BeginFrame));
            int i = stages.FindIndex(x => x.type == typeof(UnityEngine.PlayerLoop.EarlyUpdate));
            if (enable) stages.Insert(Math.Max(0, i), new PlayerLoopSystem { type = typeof(BeginFrame), updateDelegate = Begin });
            loop.subSystemList = stages.ToArray();
            PlayerLoop.SetPlayerLoop(loop);
        }

        private void Begin()
        {
            Token = IntPtr.Zero;
            if (Time.frameCount >= nextRead)
            {
                Max = Native.CitiesMaximum();
                Mode = Native.CitiesMetrics(out Last);
                if (DynamicAvailable && Native.CitiesDynamic() == 0)
                {
                    DynamicAvailable = false;
                    DynamicRejected = Max >= 2;
                    if (DynamicRejected) Log.Warn("Dynamic mode unavailable. Using fixed frame generation.");
                }
                nextRead = Time.frameCount + 8;
            }
            var gm = GameManager.instance;
            if (Max < 2)
            {
                PauseTiming();
                Reason = "Frame generation stopped. Restart the game";
                Mode = 0;
                Native.CitiesBeginV3(0, 0, 0, 0);
                return;
            }
            if (!Settings.Enabled || ComponentsStopping) Reason = "Off";
            else if (!Application.isFocused) Reason = "Window in background";
            else if (gm == null || gm.isGameLoading || gm.gameMode != GameMode.Game) Reason = "Load a city to start";
            else
            {
                int m = Mathf.Clamp(Settings.Multiplier, 2, Max);
                int mode = UseTarget ? -1 : m;
                bool reset = previousMode != mode;
                double now = Seconds;
                if (reset || Time.frameCount >= refreshAt)
                {
                    double hz = Screen.currentResolution.refreshRateRatio.value;
                    if (double.IsNaN(hz) || hz < 24 || hz > 1000) hz = 60;
                    displayCap = Mathf.Clamp((int)((hz - 4) / m), 15, 144);
                    refreshAt = Time.frameCount + 120;
                }
                int limit = fixedLimit.Read(Settings.BaseCap > 0 ? Mathf.Clamp(Settings.BaseCap, 15, 144) : displayCap, now, reset);
                int target = UseTarget ? autoTarget.Read(Target, now, reset) : 0;
                int ceiling = limit;
                bool steady = Settings.Steady && !UseTarget;
                if (!reset && steady && Pacing.Cap > 0) limit = Math.Min(limit, Pacing.Cap);
                Cap = limit;
                Token = Native.CitiesBeginV3(m, Cap, Settings.Boost ? 1 : 0, target);
                if (Token != IntPtr.Zero)
                {
                    if (LastCapture != Time.frameCount - 1) Pacing.Pause();
                    Pacing.Tick(Seconds, target > 0 ? -target : m, ceiling, steady);
                    previousMode = mode;
                }
                if (Token == IntPtr.Zero) { PauseTiming(); Reason = "Reflex unavailable"; }
                else if (LastCapture >= 0 && Time.frameCount - LastCapture <= 5) Reason = "Camera ready, waiting for presentation";
                else if (LastCapture < 0) Reason = "Waiting for first HDRP capture";
                else Reason = "Camera capture interrupted";
                return;
            }
            PauseTiming();
            Native.CitiesBeginV3(0, 0, 0, 0);
        }

        private void PauseTiming()
        {
            previousMode = 0;
            Pacing.Pause();
        }

        public void OnDispose()
        {
            if (SetupMenuSystem.Owner == this) SetupMenuSystem.Owner = null;
            if (installed)
            {
                Roads.Detach();
                InstallLoop(false);
                Token = IntPtr.Zero;
                Native.CitiesBeginV3(0, 0, 0, 0);
                pass.owner = null;
                UnityEngine.Object.Destroy(volume);
                installed = false;
            }
            Settings?.UnregisterInOptionsUI();
            if (labels != null) GameManager.instance.localizationManager.RemoveSource("en-US", labels);
        }
    }
}
