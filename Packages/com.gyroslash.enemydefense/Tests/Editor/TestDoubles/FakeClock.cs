using EnemyDefense.Timing;

namespace EnemyDefense.Tests.TestDoubles
{
    /// <summary>Testlerde elle ilerletilen saat; gerçek bekleme gerektirmez.</summary>
    public sealed class FakeClock : IClock
    {
        public FakeClock(long startMs = 0)
        {
            NowMs = startMs;
        }

        /// <summary>Saat geriye alınabilir; FSM'in bunu reddettiğini test etmek için.</summary>
        public long NowMs { get; set; }

        public void Advance(long ms)
        {
            NowMs += ms;
        }
    }
}
