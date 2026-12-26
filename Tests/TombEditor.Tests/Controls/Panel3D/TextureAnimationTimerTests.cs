using System.Diagnostics;
using System.Windows.Threading;
using TestSupport;
using TombEditor.Controls.Panel3D;
using TombEditor.Tests.Infrastructure;

namespace TombEditor.Tests.Controls.Panel3D;

/// <summary>The 3D view draws again when an animated texture shows its next picture, and rests when there is none or when nobody can see it.</summary>
[TestClass]
[DoNotParallelize]
public sealed class TextureAnimationTimerTests
{
    private static readonly TimeSpan s_step = TimeSpan.FromMilliseconds(30);

    [TestMethod]
    public void AFrameIsAskedForWhenTheNextPictureIsDue()
        => StaUiThread.Run(static () =>
        {
            int frames = 0;
            var redrawn = TimeSpan.Zero;
            TextureAnimationTimer? timer = null;

            timer = new TextureAnimationTimer(static () => true, () =>
            {
                frames++;
                redrawn = timer!.Time;
            });

            using (timer)
            {
                TimeSpan due = timer.Time + s_step;
                timer.Schedule(due);
                Assert.IsTrue(timer.IsWaiting);

                Wait(() => frames > 0);
                Assert.AreEqual(1, frames);
                Assert.IsTrue(redrawn >= due - TimeSpan.FromMilliseconds(2), $"{redrawn} is before {due}.");
                Assert.IsFalse(timer.IsWaiting, "Only the next frame can ask for another one.");

                // A picture that is already due.
                timer.Schedule(TimeSpan.Zero);
                Wait(() => frames > 1);
                Assert.AreEqual(2, frames);
            }
        });

    [TestMethod]
    public void NoFrameIsAskedForWithoutAnAnimatedTexture()
        => StaUiThread.Run(static () =>
        {
            int frames = 0;
            using var timer = new TextureAnimationTimer(static () => true, () => frames++);

            timer.Schedule(timer.Time + s_step);
            timer.Schedule(null);
            Assert.IsFalse(timer.IsWaiting);

            Wait(static () => false);
            Assert.AreEqual(0, frames);
        });

    [TestMethod]
    public void NoFrameIsAskedForWhileNobodySeesTheView()
        => StaUiThread.Run(static () =>
        {
            int frames = 0;
            bool visible = false;
            using var timer = new TextureAnimationTimer(() => visible, () => frames++);

            timer.Schedule(timer.Time + s_step);
            Assert.IsFalse(timer.IsWaiting);

            // The view goes away while the picture is not due yet.
            visible = true;
            timer.Schedule(timer.Time + s_step);
            visible = false;

            Wait(static () => false);
            Assert.AreEqual(0, frames);
            Assert.IsFalse(timer.IsWaiting);
        });

    // Lets the dispatcher run until something happens, or for ten steps.
    private static void Wait(Func<bool> happened)
    {
        var clock = Stopwatch.StartNew();

        while (!happened() && clock.Elapsed < s_step * 10)
            Dispatcher.CurrentDispatcher.Invoke(static () => Thread.Sleep(1), DispatcherPriority.Background);
    }
}
