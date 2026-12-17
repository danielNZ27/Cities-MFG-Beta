using System;

namespace CitiesMFG
{
    internal sealed class MotionFade
    {
        private double holdUntil;
        private float opacity = 1;
        internal void Reset() { holdUntil = 0; opacity = 1; }

        // Estimate movement from the camera transform, never its jittered projection.
        // Different thresholds for starting and stopping prevent flicker on slow pans.
        internal float Step(double now, double seconds, double pixels)
        {
            double threshold = opacity < 1 ? 5 : 15;
            if (pixels >= Math.Max(0.08, threshold * seconds)) holdUntil = now + 0.16;
            if (now < holdUntil)
                opacity = Math.Max(0, opacity - (float)(seconds / 0.055));
            else
                opacity = Math.Min(1, opacity + (float)(seconds / 0.22));
            return opacity;
        }
    }
}
