using System;
using System.Collections.Generic;
using Game.Rendering;
using Game.Tools;
using Unity.Entities;
using UnityEngine;
using UnityEngine.Rendering;

namespace CitiesMFG
{
    internal sealed class RoadNames
    {
        internal const int Visible = 0, Fade = 1, Hidden = 2;
        private struct Change
        {
            internal Material Material;
            internal int Property;
            internal Color Original, Applied;
        }

        private readonly List<Change> changes = new List<Change>(32);
        private readonly MotionFade fade = new MotionFade();
        private Mod owner;
        private Camera previous;
        private Vector3 position, forward, up;
        private int face, outline, underlay, frame = -2;
        private float fov;
        private double time;
        private bool failed, seen;
        private int mode;
        private int order;
        internal string Status => failed ? "Unavailable · see log" : order < 0 ? "Check capture order" :
            order == 0 ? "Checking render order" : mode == Visible ? "Captured with scene" :
            !seen ? "Waiting for road names" : mode == Hidden ? "Hide active" : "Fade active";

        internal void RecordOrder(int names, int capture)
        {
            int result = names >= 0 && capture > names ? 1 : -1;
            if (order == result) return;
            order = result;
            string message = $"Render order · world labels {names}, MFG capture {capture}";
            if (order > 0) Mod.Log.Info(message);
            else Mod.Log.Warn(message + ". Could not confirm road names are included.");
        }

        internal void Attach(Mod mod)
        {
            owner = mod;
            face = Shader.PropertyToID("_FaceColor");
            outline = Shader.PropertyToID("_OutlineColor");
            underlay = Shader.PropertyToID("_UnderlayColor");
            RenderPipelineManager.beginContextRendering += Before;
            RenderPipelineManager.endContextRendering += After;
        }

        internal void Detach()
        {
            RenderPipelineManager.beginContextRendering -= Before;
            RenderPipelineManager.endContextRendering -= After;
            Restore();
            owner = null;
        }

        private float Opacity(Camera camera)
        {
            var t = camera.transform;
            Vector3 p = t.position, f = t.forward, u = t.up;
            double now = Time.realtimeSinceStartupAsDouble;
            double dt = now - time;
            float angle = camera.fieldOfView;
            float result = 1;
            if (camera == previous && frame == Time.frameCount - 1 && dt > 0 && dt < 0.5)
            {
                float distance = Mathf.Max(25, Mathf.Abs(p.y));
                float focal = camera.pixelHeight / (2 * Mathf.Tan(Mathf.Max(1, angle) * Mathf.Deg2Rad * 0.5f));
                float pixels = focal * (Vector3.Distance(position, p) / distance +
                    Vector3.Distance(forward, f) + Vector3.Distance(up, u) + Mathf.Abs(fov - angle) * Mathf.Deg2Rad);
                result = fade.Step(now, dt, pixels);
            }
            else fade.Reset();
            previous = camera; frame = Time.frameCount; time = now;
            position = p; forward = f; up = u; fov = angle;
            return result;
        }

        private void Before(ScriptableRenderContext context, List<Camera> cameras)
        {
            if (failed) return;
            int selected = owner.Settings.RoadNameMode;
            if (selected != mode)
            {
                previous = null;
                seen = false;
                mode = selected;
            }
            if ((mode != Fade && mode != Hidden) || owner.Token == IntPtr.Zero ||
                owner.LastCapture != Time.frameCount - 1 || frame == Time.frameCount) return;
            try
            {
                Restore();
                foreach (var camera in cameras)
                {
                    if (!camera || camera.cameraType != CameraType.Game || camera.orthographic ||
                        camera.targetTexture || camera.pixelWidth != Screen.width || camera.pixelHeight != Screen.height) continue;
                    if (mode == Hidden)
                    {
                        frame = Time.frameCount;
                        Apply(0);
                        return;
                    }
                    float alpha = Opacity(camera);
                    if (alpha < 1) Apply(alpha);
                    return;
                }
            }
            catch (Exception e)
            {
                failed = true;
                Restore();
                Mod.Log.Warn("Road name fade disabled for this session. " + e.Message);
            }
        }

        private void Apply(float alpha)
        {
            var world = World.DefaultGameObjectInjectionWorld;
            if (world == null || !world.IsCreated) return;
            if (world.GetExistingSystemManaged<RenderingSystem>()?.hideOverlay == true ||
                world.GetExistingSystemManaged<ToolSystem>()?.activeTool?.requireNetArrows == true) return;
            var names = world.GetExistingSystemManaged<AggregateMeshSystem>();
            if (names == null) return;
            int count = names.GetNameMaterialCount();
            for (int i = 0; i < count; i++)
            {
                if (!names.GetNameMesh(i, out _, out int parts)) continue;
                for (int j = 0; j < parts; ++j)
                {
                    if (!names.GetNameMaterial(i, j, out var mat) || !mat) continue;
                    Tint(mat, face, alpha);
                    Tint(mat, outline, alpha);
                    Tint(mat, underlay, alpha);
                }
            }
            if (changes.Count > 0) seen = true;
        }

        private void Tint(Material material, int property, float alpha)
        {
            if (!material.HasProperty(property)) return;
            var original = material.GetColor(property);
            if (original.a <= 0) return;
            var applied = original;
            applied.a *= alpha;
            changes.Add(new Change { Material = material, Property = property, Original = original, Applied = applied });
            material.SetColor(property, applied);
        }

        private void After(ScriptableRenderContext context, List<Camera> cameras) => Restore();

        // Save no changes to the game materials. Respect an underground view
        // or another mod changing the same property while rendering.
        private void Restore()
        {
            for (int i = changes.Count - 1; i >= 0; --i)
            {
                var item = changes[i];
                if (item.Material && item.Material.GetColor(item.Property) == item.Applied)
                    item.Material.SetColor(item.Property, item.Original);
            }
            changes.Clear();
        }
    }
}
