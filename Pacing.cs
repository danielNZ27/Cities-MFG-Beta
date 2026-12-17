using System;

namespace CitiesMFG
{
    // Debounce the settings sliders. Changing the target reconfigures DLSS-G
    // and restarts its history, so never send every value crossed while dragging.
    internal sealed class SettledValue
    {
        private int current, pending;
        private double changed;
        internal int Read(int value, double now, bool reset)
        {
            if (reset || current == 0) current = value;
            if (reset || value != pending) { pending = value; changed = now; }
            if (now - changed >= 0.30) current = pending;
            return current;
        }
    }

    internal sealed class Pacing
    {
        private const int Block = 100, Window = 500;
        private readonly double[] samples = new double[Window], sorted = new double[Window];
        private int index, count, ceiling, mode, slowBlocks, stableBlocks;
        private bool steady;
        private double last, ready;
        internal int Cap { get; private set; }
        internal double Low { get; private set; }
        internal double Worst { get; private set; }
        internal int Hitches { get; private set; }
        internal int Progress { get { return count; } }

        internal void Pause() { mode = 0; }

        // Called after Reflex sleep, once per real game frame. The timestamp
        // is monotonic and independent of simulation speed and time scale.
        internal void Tick(double now, int requestedMode, int limit, bool balance)
        {
            balance &= requestedMode > 0;
            if (requestedMode < 0) limit = 0;
            if (requestedMode != mode || ceiling != limit || balance != steady)
            {
                mode = requestedMode;
                ceiling = Cap = limit;
                steady = balance;
                index = count = slowBlocks = stableBlocks = Hitches = 0;
                Low = Worst = 0;
                ready = now + 1;
                last = now;
                return;
            }
            double elapsed = (now - last) * 1000;
            last = now;
            if (now <= ready || now - elapsed / 1000 < ready || elapsed <= 0) return;
            samples[index++] = elapsed;
            if (count < Window) ++count;
            if (index % Block != 0) return;
            if (steady && ceiling > 30)
            {
                Array.Copy(samples, index - Block, sorted, 0, Block);
                Array.Sort(sorted, 0, Block);
                Adjust(sorted[79]);
            }
            if (index == Window) index = 0;
            if (count != Window) return;
            Array.Copy(samples, sorted, Window);
            Array.Sort(sorted);
            double tail = 0;
            for (int i = Window - 5; i < Window; i++) tail += sorted[i];
            Low = 5000 / tail;
            Worst = sorted[Window - 1];
            Hitches = 0;
            for (int i = Window - 1; i >= 0 && sorted[i] >= 50; --i) ++Hitches;
        }

        private void Adjust(double p80)
        {
            // Require sustained overload. A single autosave or shader compile
            // stays in the low measurement but cannot drag down the limiter.
            double budget = 1000.0 / Cap;
            slowBlocks = p80 > budget * 1.10 ? slowBlocks + 1 : 0;
            stableBlocks = p80 <= budget * 1.05 && Cap < ceiling ? stableBlocks + 1 : 0;
            if (slowBlocks >= 2)
            {
                Cap = Math.Max(30, Math.Max(Cap - 12, (int)(970 / p80)));
                slowBlocks = 0;
            }
            else if (stableBlocks >= 5)
            {
                Cap = Math.Min(ceiling, Cap + 2);
                stableBlocks = 0;
            }
        }
    }
}
