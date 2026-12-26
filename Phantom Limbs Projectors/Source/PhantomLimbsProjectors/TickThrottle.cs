using Verse;

namespace PhantomLimbsProjectors
{
    public sealed class TickThrottle
    {
        public const int RemoveCheckInterval = 30;

        private readonly int interval;
        private bool has;
        private int checkedTick;
        private bool cached;

        public TickThrottle(int interval)
        {
            this.interval = interval;
        }

        private static int Now => Find.TickManager?.TicksGame ?? 0;

        public bool Fresh(out bool value)
        {
            value = cached;
            int tick = Now;
            return has && tick >= checkedTick && tick - checkedTick < interval;
        }

        public bool Set(bool value)
        {
            has = true;
            checkedTick = Now;
            cached = value;
            return value;
        }
    }
}
