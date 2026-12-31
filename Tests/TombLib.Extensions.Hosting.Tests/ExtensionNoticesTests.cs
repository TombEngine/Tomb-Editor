using WadTool.Tests.Infrastructure;

namespace TombLib.Extensions.Hosting.Tests;

/// <summary>
/// How the program tells the extensions what happened, and how it waits for them when it ends. The extensions are compiled and run as in the programs.
/// </summary>
[TestClass]
public sealed class ExtensionNoticesTests
{
    private static readonly TimeSpan s_longTime = TimeSpan.FromSeconds(30);

    [TestMethod]
    [DataRow("_ => throw new InvalidOperationException(\"No disk.\")")]
    [DataRow("async _ => { await Task.Yield(); throw new InvalidOperationException(\"No disk.\"); }")]
    public async Task AHandlerThatFails_IsNamed_AndTheOthersHearTheNotice(string handler)
    {
        using var rig = new ExtensionRig();
        AddFollower(rig, "Faulty", $"program.Ending += {handler};");
        AddFollower(rig, "Other", "program.Ready += async _ => messages.Show(\"ready\"); program.Ending += async _ => { await Task.Yield(); messages.Show(\"ended\"); };");

        await rig.StartAsync("test.Faulty", "test.Other");
        rig.Get<ExtensionProgram>().AnnounceReady();
        await rig.Get<ExtensionProgram>().EndAsync(s_longTime);

        CollectionAssert.AreEquivalent(new[] { "The extension Faulty failed: No disk.", "Other: ready", "Other: ended" }, rig.Messages.All.Select(static message => message.Text).ToArray());
    }

    [TestMethod]
    public async Task AHandlerThatGivesUpWithTheProgram_IsNoFailure()
    {
        using var rig = new ExtensionRig();
        AddFollower(rig, "Watcher", "program.Ready += notice => Task.Delay(Timeout.Infinite, notice.CancellationToken);");

        await rig.StartAsync("test.Watcher");
        rig.Get<ExtensionProgram>().AnnounceReady();
        await rig.Get<ExtensionProgram>().EndAsync(s_longTime);

        Assert.AreEqual(0, rig.Messages.All.Count);
    }

    [TestMethod]
    public async Task WhenTheWindowIsClosedBeforeTheProgramIsReady_TheExtensionHearsOnlyOfTheEnd()
    {
        using var rig = new ExtensionRig();
        AddFollower(rig, "Watcher", "Task worker = null; program.Ready += _ => { worker = Task.Delay(1); messages.Show(\"ready\"); return worker; }; program.Ending += _ => { messages.Show(\"ended\"); return worker; };");

        await rig.StartAsync("test.Watcher");

        Task end = rig.Get<ExtensionProgram>().EndAsync(s_longTime);

        rig.Get<ExtensionProgram>().AnnounceReady();
        await end;

        Assert.AreEqual("Watcher: ended", rig.Messages.All.Single().Text, "A worker that was never started is no failure either.");
    }

    [TestMethod]
    public async Task TheProgramWaitsUntilAWorkerHasEnded()
    {
        const string Worker = """
            Task worker = null;

            program.Ready += _ => { worker = Task.Run(WorkAsync); return Task.CompletedTask; };
            program.Ending += _ => worker;

            async Task WorkAsync()
            {
                try
                {
                    await Task.Delay(Timeout.Infinite, program.CancellationToken);
                }
                catch (OperationCanceledException)
                {
                    await Task.Delay(100);
                    messages.Show("closed the files");
                }
            }
            """;

        using var rig = new ExtensionRig();
        AddFollower(rig, "Worker", Worker);

        await rig.StartAsync("test.Worker");
        rig.Get<ExtensionProgram>().AnnounceReady();
        await rig.Get<ExtensionProgram>().EndAsync(s_longTime);

        Assert.AreEqual("Worker: closed the files", rig.Messages.All.Single().Text);
    }

    [TestMethod]
    public async Task TheProgramDoesNotWaitForeverForAnExtension_AndTellsItSo()
    {
        const string Endless = "program.Ending += async notice => { try { await Task.Delay(Timeout.Infinite, notice.CancellationToken); } catch (OperationCanceledException) { messages.Show(\"too late\"); } };";

        using var rig = new ExtensionRig();
        var isTold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        rig.Messages.Shown += () => isTold.TrySetResult();
        AddFollower(rig, "Endless", Endless);

        await rig.StartAsync("test.Endless");
        await rig.Get<ExtensionProgram>().EndAsync(TimeSpan.FromMilliseconds(50)).WaitAsync(s_longTime);
        await isTold.Task.WaitAsync(s_longTime);

        Assert.AreEqual("Endless: too late", rig.Messages.All.Single().Text);
    }

    [TestMethod]
    public async Task CodeThatFailsWhenItsWorkIsCancelled_KeepsTheProgramFromNothing()
    {
        using var rig = new ExtensionRig();
        AddFollower(rig, "Faulty", "program.CancellationToken.Register(() => throw new InvalidOperationException(\"No luck.\")); program.Ending += async _ => messages.Show(\"ended\");");

        await rig.StartAsync("test.Faulty");
        await rig.Get<ExtensionProgram>().EndAsync(s_longTime);

        Assert.AreEqual("Faulty: ended", rig.Messages.All.Single().Text);
    }

    [TestMethod]
    public void ANoticeHasAnAuthorOnlyWhenOneExtensionMadeAllOfTheChange()
    {
        using var rig = new ExtensionRig();
        ExtensionNotices notices = rig.Get<ExtensionNotices>();
        var dispatcher = new QueueingDispatcher();
        var told = new List<(string, string?)>();
        var queue = new NoticeQueue<string>(dispatcher, (thing, author) => told.Add((thing, author)), notices);

        ChangeAs("A", "own");
        ChangeAs("A", "own");
        ChangeAs("A", "of two");
        ChangeAs("B", "of two");
        ChangeAs("A", "of the user too");
        queue.Add("of the user too");
        ChangeAs("A", "of the user too");
        dispatcher.RunPosted();

        CollectionAssert.AreEqual(new (string, string?)[] { ("of the user too", null), ("of two", null), ("own", "A") }, told);
        Assert.IsNull(notices.Author);

        void ChangeAs(string extension, string thing)
            => notices.ChangeAs(extension, () =>
            {
                queue.Add(thing);

                return true;
            });
    }

    [TestMethod]
    public void WhatIsToldBeforeItsTurn_IsNotToldAgain_AndWhatComesThenIs()
    {
        var dispatcher = new QueueingDispatcher();
        var told = new List<string>();
        NoticeQueue<string>? queue = null;

        queue = new NoticeQueue<string>(dispatcher, (thing, _) =>
        {
            told.Add(thing);

            if (thing == "b")
                queue!.Add("after b");
        });

        queue.Add("b");
        queue.Add("a");
        queue.TellNow();
        CollectionAssert.AreEqual(new[] { "a", "b" }, told);

        queue.Add("c");
        dispatcher.RunPosted();
        dispatcher.RunPosted();
        queue.TellNow();
        CollectionAssert.AreEqual(new[] { "a", "b", "after b", "c" }, told);
    }

    [TestMethod]
    public void ANoticeIsToldApartFromTheWorkThatItComesFrom()
    {
        var step = new AsyncLocal<string?>();
        var dispatcher = new QueueingDispatcher();
        var told = new List<string?>();
        var queue = new NoticeQueue<string>(dispatcher, (_, _) => told.Add(step.Value));

        step.Value = "the undo step of the user";
        queue.Add("changed");
        Assert.AreEqual("the undo step of the user", step.Value);
        step.Value = null;
        dispatcher.RunPosted();

        Assert.IsNull(told.Single(), "What an extension does then is no part of the step.");
    }

    private static void AddFollower(ExtensionRig rig, string name, string code)
        => rig.Extensions.Add(name, $$"""
            public sealed class Entry(IProgram program, IExtensionMessages messages) : IExtension
            {
                public void Register(IExtensionRegistration registration)
                {
                    {{code}}
                }
            }
            """);
}
