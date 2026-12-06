using NUnit.Framework;
using TomorrowsCrime.Simulation;

namespace TomorrowsCrime.Tests.EditMode
{
    [TestFixture]
    public class SimulationClockTests
    {
        [Test]
        public void Clock_InitializesWithDefaultTwentyMinutes()
        {
            var clock = new SimulationClockModel();

            Assert.AreEqual(1200f, clock.Duration, 0.001f);
            Assert.AreEqual(0f, clock.ElapsedSeconds, 0.001f);
            Assert.AreEqual(1200f, clock.RemainingSeconds, 0.001f);
            Assert.AreEqual(1, clock.LoopCount);
            Assert.AreEqual(1.0f, clock.TimeScale, 0.001f);
            Assert.IsFalse(clock.IsPaused);
            Assert.IsFalse(clock.IsTimeExpired);
            Assert.AreEqual("00:00", clock.GetFormattedTime());
            Assert.AreEqual("20:00", clock.GetFormattedRemainingTime());
        }

        [Test]
        public void Clock_TickAdvancesElapsedTimeAndDecreasesRemainingTime()
        {
            var clock = new SimulationClockModel(1200f);

            clock.Tick(30f);

            Assert.AreEqual(30f, clock.ElapsedSeconds, 0.001f);
            Assert.AreEqual(1170f, clock.RemainingSeconds, 0.001f);
            Assert.AreEqual("00:30", clock.GetFormattedTime());
            Assert.AreEqual("19:30", clock.GetFormattedRemainingTime());
            Assert.AreEqual(0.025f, clock.NormalizedProgress, 0.001f);
        }

        [Test]
        public void Clock_PausedClockDoesNotAdvanceOnTick()
        {
            var clock = new SimulationClockModel(1200f);
            clock.SetPaused(true);

            clock.Tick(15f);

            Assert.AreEqual(0f, clock.ElapsedSeconds, 0.001f);
            Assert.IsTrue(clock.IsPaused);
        }

        [Test]
        public void Clock_TimeScaleAcceleratesProgression()
        {
            var clock = new SimulationClockModel(1200f);
            clock.SetTimeScale(2.0f);

            clock.Tick(10f); // 10 real seconds * 2x = 20 sim seconds

            Assert.AreEqual(20f, clock.ElapsedSeconds, 0.001f);
            Assert.AreEqual(1180f, clock.RemainingSeconds, 0.001f);
        }

        [Test]
        public void Clock_ExpiresAtDurationWithoutResettingDay()
        {
            var clock = new SimulationClockModel(1200f);
            bool timeExpiredFired = false;

            clock.OnTimeExpired += () =>
            {
                timeExpiredFired = true;
            };

            clock.Tick(1200f);

            Assert.IsTrue(timeExpiredFired, "OnTimeExpired should fire when 20-minute duration is reached.");
            Assert.IsTrue(clock.IsTimeExpired, "Clock should remain expired.");
            Assert.AreEqual(1, clock.LoopCount, "LoopCount should remain 1 (no day reset).");
            Assert.AreEqual(1200f, clock.ElapsedSeconds, 0.001f, "Elapsed seconds should remain at 1200s.");
            Assert.AreEqual(0f, clock.RemainingSeconds, 0.001f);
        }

        [Test]
        public void Clock_ManualTurnoverResetsElapsedAndIncrementsLoop()
        {
            var clock = new SimulationClockModel(300f);
            clock.Tick(120f);

            clock.TriggerLoopTurnover();

            Assert.AreEqual(2, clock.LoopCount);
            Assert.AreEqual(0f, clock.ElapsedSeconds, 0.001f);
        }
    }
}
