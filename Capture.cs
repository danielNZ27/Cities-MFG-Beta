using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Game.Rendering;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace CitiesMFG
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct Metrics
    {
        internal int mode, status, presents;
        internal float rendered, output, median, p95, peak;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Frame
    {
        internal IntPtr depth, motion, color, token;
        internal int width, height, reset, flip;
        internal Matrix4x4 proj, inverse, toPrevious, toCurrent;
        internal Vector3 position, right, up, forward;
        internal float near, far, fov, aspect, jitterX, jitterY;
    }

    internal static class Native
    {
        [DllImport("dxgi.dll")] internal static extern int CitiesMaximum();
        [DllImport("dxgi.dll")] internal static extern IntPtr CitiesBeginV3(int mode, int baseLimit, int boost, int target);
        [DllImport("dxgi.dll")] internal static extern int CitiesDynamic();
        [DllImport("dxgi.dll")] internal static extern int CitiesDriverLayer();
        [DllImport("dxgi.dll")] internal static extern IntPtr CitiesIssue();
        [DllImport("dxgi.dll")] internal static extern void CitiesSubmit(IntPtr token);
        [DllImport("dxgi.dll")] internal static extern IntPtr CitiesCapture();
        [DllImport("dxgi.dll")] internal static extern IntPtr CitiesPacket();
        [DllImport("dxgi.dll")] internal static extern int CitiesMetrics(out Metrics metrics);
    }

    [Serializable]
    internal sealed class Capture : CustomPass
    {
        [NonSerialized] internal Mod owner;
        private int previousFrame = -2, previousWidth, previousHeight, cameraId;
        private Matrix4x4 previousVP;
        private Vector3 previousPosition;
        private Quaternion previousRotation;
        private bool logged;
        private bool previousFlip;
        private int previousNames;
        private readonly List<CustomPassVolume> volumes = new List<CustomPassVolume>();

        private void CheckOrder()
        {
            CustomPassVolume.GetActivePassVolumes(CustomPassInjectionPoint.AfterPostProcess, volumes);
            int names = -1, capture = -1, index = 0;
            foreach (var volume in volumes)
            {
                if (!volume) continue;
                foreach (var p in volume.customPasses)
                {
                    if (p == null || !p.enabled) continue;
                    if (p is OutlinesWorldUIPass) names = index;
                    if (ReferenceEquals(this, p)) capture = index;
                    ++index;
                }
            }
            volumes.Clear();
            owner.Roads.RecordOrder(names, capture);
        }

        protected override unsafe void Execute(CustomPassContext context)
        {
            if (owner == null || owner.Token == IntPtr.Zero || previousFrame == Time.frameCount) return;
            var hd = context.hdCamera;
            Camera cam = hd.camera;
            if (cam.cameraType != CameraType.Game || cam.orthographic || cam.targetTexture != null ||
                cam.pixelWidth != Screen.width || cam.pixelHeight != Screen.height) return;
            var z = context.cameraDepthBuffer?.rt;
            var mv = context.cameraMotionVectorsBuffer?.rt;
            var rgb = context.cameraColorBuffer?.rt;
            if (!z || !mv || !rgb || z.antiAliasing > 1 || mv.antiAliasing > 1 ||
                rgb.width < Screen.width || rgb.height < Screen.height)
            {
                owner.Reason = "Missing HDRP buffers or MSAA active";
                return;
            }
            IntPtr depth = z.GetNativeDepthBufferPtr();
            if (depth == IntPtr.Zero) depth = z.GetNativeTexturePtr();
            var motion = mv.GetNativeTexturePtr();
            var color = rgb.GetNativeTexturePtr();
            if (depth == IntPtr.Zero || motion == IntPtr.Zero || color == IntPtr.Zero) return;
            var transform = cam.transform;
            var position = transform.position;
            var rotation = transform.rotation;
            var proj = GL.GetGPUProjectionMatrix(cam.nonJitteredProjectionMatrix, !owner.Settings.Flip);
            // Match HDRP's camera-relative coordinate system. Avoid subtracting
            // large city coordinates inside the single-precision matrix inverse.
            var view = cam.worldToCameraMatrix;
            view.SetColumn(3, new Vector4(0, 0, 0, 1));
            var vp = proj * view;
            var delta = position - previousPosition;
            bool reset = previousFrame != Time.frameCount - 1 || cameraId != cam.GetInstanceID() ||
                previousWidth != hd.actualWidth || previousHeight != hd.actualHeight ||
                previousFlip != owner.Settings.Flip || previousNames != owner.Settings.RoadNameMode ||
                delta.sqrMagnitude > 500 * 500 || Quaternion.Angle(rotation, previousRotation) > 25;
            if (reset || Time.frameCount % 120 == 0) CheckOrder();
            var toPrevious = reset ? Matrix4x4.identity : previousVP * Matrix4x4.Translate(delta) * vp.inverse;
            var packet = Native.CitiesPacket();
            *(Frame*)packet = new Frame {
                depth = depth, motion = motion, color = color, token = owner.Token,
                width = hd.actualWidth, height = hd.actualHeight, reset = reset ? 1 : 0,
                flip = owner.Settings.Flip ? 1 : 0,
                proj = proj, inverse = proj.inverse, toPrevious = toPrevious, toCurrent = toPrevious.inverse,
                position = position, right = transform.right, up = transform.up, forward = transform.forward,
                near = cam.nearClipPlane, far = cam.farClipPlane, fov = cam.fieldOfView * Mathf.Deg2Rad,
                aspect = cam.aspect, jitterX = hd.taaJitter.x, jitterY = hd.taaJitter.y * (owner.Settings.Flip ? -1 : 1)
            };
            Native.CitiesSubmit(owner.Token);
            context.cmd.IssuePluginEventAndData(owner.Callback, 1, packet);
            previousVP = vp;
            previousPosition = position;
            previousRotation = rotation;
            previousFlip = owner.Settings.Flip;
            previousNames = owner.Settings.RoadNameMode;
            cameraId = cam.GetInstanceID();
            previousFrame = Time.frameCount;
            previousWidth = hd.actualWidth;
            previousHeight = hd.actualHeight;
            owner.LastCapture = previousFrame;
            if (!logged || reset) owner.InputSize = $"{previousWidth}×{previousHeight} to {Screen.width}×{Screen.height}";
            owner.Reason = "Waiting for presentation";
            if (!logged)
            {
                Mod.Log.Info($"Captured {cam.name}, {owner.InputSize}, depth {z.depthStencilFormat}, motion {mv.graphicsFormat}, color {rgb.graphicsFormat}");
                logged = true;
            }
        }
    }
}
