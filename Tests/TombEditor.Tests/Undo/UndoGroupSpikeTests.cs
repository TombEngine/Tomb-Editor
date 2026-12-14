using Nickelony.Toolkit.Undo;
using System.Windows.Threading;
using TestSupport;

namespace TombEditor.Tests.Undo;

/// <summary>
/// The spike of the undo bridge (survey section E.4, point 3): does the ambient group of the Toolkit reach a push that a legacy command makes from the nested message loop of a dialog?
/// The tests record what the group does, so the choice of the bridge (it collects the pushes of the thread itself) rests on a measurement and not on the remark of the documentation.
/// </summary>
[TestClass]
[DoNotParallelize]
public class UndoGroupSpikeTests
{
    public TestContext? TestContext { get; set; }

    [TestMethod]
    public void WhatTheAmbientGroupOfTheToolkitCoversInANestedMessageLoop()
    {
        StaUiThread.Run(() =>
        {
            var tracker = new UndoTracker();
            var history = tracker.CreateHistory("spike");
            var dispatcher = Dispatcher.CurrentDispatcher;
            using var gate = new ManualResetEventSlim();

            // A thread that started before the group opens, and posts later: its context has no group.
            var poster = Task.Run(() =>
            {
                gate.Wait();
                dispatcher.BeginInvoke(() => history.Record(UndoEntryFactory.Create("posted from a context without the group", () => { }, () => { })));
            });

            using (tracker.BeginGroup("the run"))
            {
                history.Record(UndoEntryFactory.Create("pushed in the handler", () => { }, () => { }));

                // Posted by the handler, and delivered by the message loop of a dialog (a frame that the handler pushes).
                dispatcher.BeginInvoke(() => history.Record(UndoEntryFactory.Create("posted by the handler, delivered in the nested frame", () => { }, () => { })));

                var frame = new DispatcherFrame();

                gate.Set();
                poster.Wait();
                dispatcher.BeginInvoke(() => frame.Continue = false, DispatcherPriority.Background);
                Dispatcher.PushFrame(frame);
            }

            string observed = string.Join(" | ", history.UndoDescriptions);

            TestContext?.WriteLine("Steps of the history, newest first: " + observed);

            // Measured: the entries that the handler pushed, and the one that it posted and the nested frame delivered, are in the group (the context of a post is the context of its
            // poster). The entry that a thread posted from a context that began before the group is a step of its own, although it ran inside the nested loop of the run. The bridge
            // does not use the ambient group for that reason: it collects what the thread pushes between the start and the end of the run.
            CollectionAssert.AreEqual(new[] { "the run", "posted from a context without the group" }, history.UndoDescriptions.ToArray(), observed);
        });
    }
}
