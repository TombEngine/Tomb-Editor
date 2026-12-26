using CommunityToolkit.Mvvm.Messaging;
using TestSupport;
using TombEditor.Tests.Infrastructure;
using TombEditor.Viewport;
using TombLib.Rendering;

namespace TombEditor.Tests;

/// <summary>The animation that brings the color of a kind of sector forward.</summary>
[TestClass]
[DoNotParallelize]
public sealed class SectorColoringManagerTests
{
    [TestMethod]
    public void EveryStepOfTheAnimationIsAnnounced_AndTheLastOneShowsTheWholeColor()
        => StaUiThread.Run(() =>
        {
            var messenger = new StrongReferenceMessenger();
            using var coloring = new SectorColoringManager(TestSettings.Create(), messenger);
            var steps = new List<float>();
            var ended = new TaskCompletionSource();

            messenger.Register<SectorColoringChangedMessage>(steps, (_, _) =>
            {
                steps.Add(coloring.Info.TransitionValue);

                if (coloring.Info.TransitionValue >= 1.0f)
                    _ = ended.TrySetResult();
            });

            coloring.SetPriority(SectorColoringType.Trigger);
            Assert.AreEqual(0, steps.Count);

            StaUiThread.Wait(ended.Task, TimeSpan.FromSeconds(30));

            Assert.IsTrue(steps.Count > 1);
            CollectionAssert.AreEqual(steps.Order().ToList(), steps);
            Assert.AreEqual(1.0f, steps[^1]);
        });
}
