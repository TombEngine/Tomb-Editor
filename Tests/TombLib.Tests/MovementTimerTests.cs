using System.Diagnostics;
using System.Windows.Threading;
using TombLib.Input;
using TombLib.Utils;
using TombLib.WPF.Controls.Rendering;

namespace TombLib.Test;

[TestClass]
public class MovementTimerTests
{
    [TestMethod]
    public void MovementRunsOnWpfDispatcherAndStopsAfterDisposal()
    {
        StaTest.Run(() => {
            int ticks = 0;
            var movement = new MovementTimer((_, _) => ticks++);
            Assert.IsTrue(movement.Engage(EditorKey.Up));
            PumpUntil(() => ticks > 0);

            movement.Dispose();
            int stoppedTicks = ticks;
            PumpFor(TimeSpan.FromMilliseconds(80));

            Assert.AreEqual(stoppedTicks, ticks);
            Assert.AreEqual(AnimationMode.Idle, movement.Mode);
            Assert.IsFalse(movement.Engage(EditorKey.Up));
            movement.Animate(AnimationMode.Snap, 1.0f);
            Assert.AreEqual(AnimationMode.Idle, movement.Mode);
        });
    }

    [TestMethod]
    public void AutomaticTransitionDiscardsHeldDirectionsAndIgnoresTheirReleases()
    {
        StaTest.Run(() =>
        {
            using var movement = new MovementTimer((_, _) => { });
            movement.Engage(EditorKey.Left);
            movement.Engage(EditorKey.Up);
            movement.Engage(EditorKey.PageDown);
            movement.Release(EditorKey.Up);
            movement.Release(EditorKey.Left);
            Assert.AreEqual(EditorKey.PageDown, movement.MoveKey);

            movement.Engage(EditorKey.Right);
            movement.Animate(AnimationMode.Snap, 1.0f);
            movement.Release(EditorKey.PageDown);
            Assert.IsTrue(movement.Animating);
            Assert.AreEqual(EditorKey.None, movement.MoveKey);

            movement.Stop(true);
            movement.Engage(EditorKey.Down);
            movement.Release(EditorKey.Right);
            Assert.AreEqual(EditorKey.Down, movement.MoveKey);
            movement.Release(EditorKey.Down);
            Assert.AreEqual(AnimationMode.Idle, movement.Mode);
        });
    }

    [TestMethod]
    public void AutomaticTransitionUsesSecondsForItsProgress()
    {
        StaTest.Run(() => {
            // The clock is the test's own, so the time between the start and the first frame is what the test says, not what a loaded machine makes of it.
            var clock = new ManualTimeProvider();
            float firstProgress = 0.0f;
            MovementTimer? observedMovement = null;
            using var movement = new MovementTimer((_, _) => {
                if (observedMovement is not null && firstProgress == 0.0f)
                    firstProgress = observedMovement.MoveMultiplier;
            }, timeProvider: clock);
            observedMovement = movement;
            movement.Animate(AnimationMode.Snap, 2.0f);
            clock.Advance(TimeSpan.FromSeconds(0.5));
            PumpUntil(() => firstProgress > 0.0f);

            Assert.IsTrue(movement.Animating);

            // Half a second of a transition that lasts two seconds is a quarter of it, eased.
            Assert.AreEqual((float)MathC.SmoothStep(0.0, 1.0, 0.25), firstProgress, 1e-6f, "The progress is the elapsed seconds over the duration in seconds.");
        });
    }

    [DataTestMethod]
    [DataRow(0.0f)]
    [DataRow(-1.0f)]
    [DataRow(float.NaN)]
    public void InvalidDurationDoesNotStartTransition(float duration)
    {
        StaTest.Run(() => {
            using var movement = new MovementTimer((_, _) => { });
            movement.Animate(AnimationMode.Snap, duration);
            Assert.AreEqual(AnimationMode.Idle, movement.Mode);
            Assert.AreEqual(0.0f, movement.MoveMultiplier);
        });
    }

    private sealed class ManualTimeProvider : TimeProvider
    {
        private long _timestamp;

        public override long TimestampFrequency => 1000;

        public override long GetTimestamp() => _timestamp;

        public void Advance(TimeSpan span) => _timestamp += (long)(span.TotalSeconds * TimestampFrequency);
    }

    private static void PumpUntil(Func<bool> condition)
    {
        var elapsed = Stopwatch.StartNew();
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(5) };
        timer.Tick += (_, _) => {
            if (condition() || elapsed.Elapsed > TimeSpan.FromSeconds(2))
                frame.Continue = false;
        };
        timer.Start();
        Dispatcher.PushFrame(frame);
        timer.Stop();
        Assert.IsTrue(condition(), "The dispatcher timer did not advance.");
    }

    private static void PumpFor(TimeSpan duration)
    {
        var elapsed = Stopwatch.StartNew();
        PumpUntil(() => elapsed.Elapsed >= duration);
    }

}
