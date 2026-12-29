using TestSupport;

namespace TombLib.Extensions.Hosting.Tests;

/// <summary>
/// The buttons among the options of an extension: what they get, what their answer is when they fail or are cancelled, and that they are nothing with a value.
/// </summary>
[TestClass]
public sealed class ExtensionButtonTests
{
    private static readonly TextOption s_address = new("address", "Address", "localhost");

    [TestMethod]
    public async Task AButtonReadsWhatTheOptionsShow_AndAnswers()
    {
        using var rig = new ExtensionRig();
        var button = new ButtonOption("test", "Test", static run => Task.FromResult(new ButtonAnswer(run.Get(s_address)) { HasFailed = run.Values.Count == 0 }));

        Assert.AreEqual(new ButtonAnswer("example.org"), await Run(rig, button, ("address", "example.org")));
        Assert.AreEqual(new ButtonAnswer("localhost") { HasFailed = true }, await Run(rig, button), "An option without a value has its default.");
    }

    [TestMethod]
    public async Task AButtonThatThrows_HasFailed_AndTheLogKnowsMore()
    {
        using var rig = new ExtensionRig();

        Assert.AreEqual(new ButtonAnswer("No server.") { HasFailed = true }, await Run(rig, new ButtonOption("test", "Test", static _ => throw new IOException("No server."))));
        Assert.AreEqual(new ButtonAnswer("Too slow.") { HasFailed = true }, await Run(rig, new ButtonOption("test", "Test", static async _ =>
        {
            await Task.Yield();
            throw new OperationCanceledException("Too slow.");
        })), "Nobody has cancelled it, so it is a failure, such as a time that is over.");

        CollectionAssert.AreEqual(new[] { "Extension Test.One", "Extension Test.One" }, rig.Log.Entries.Select(static entry => entry.Stamp).ToArray());
        StringAssert.StartsWith(rig.Log.Entries[0].Text, "The button \"Test\" failed.\n    System.IO.IOException: No server.");
        Assert.AreEqual(0, rig.Messages.All.Count, "The answer stands beside the button.");
    }

    [TestMethod]
    public async Task AButtonEndsWithoutAnAnswer_WhenTheUserCancelsIt_AndWhenTheProgramEnds()
    {
        using var rig = new ExtensionRig();
        using var user = new CancellationTokenSource();

        Task<ButtonAnswer?> first = Run(rig, WaitForever("first"), user.Token);
        Task<ButtonAnswer?> second = Run(rig, WaitForever("second"));

        user.Cancel();
        Assert.IsNull(await first);
        Assert.IsFalse(second.IsCompleted);

        await rig.Get<ExtensionProgram>().EndAsync();
        Assert.IsNull(await second);
        Assert.AreEqual(0, rig.Log.Entries.Count);
    }

    [TestMethod]
    public async Task APressWhileTheWorkGoesOn_JoinsIt()
    {
        using var rig = new ExtensionRig();
        using var user = new CancellationTokenSource();
        var end = new TaskCompletionSource<ButtonAnswer>();
        int runs = 0;
        var button = new ButtonOption("download", "Download", _ =>
        {
            runs++;

            return end.Task;
        });

        Task<ButtonAnswer?>[] presses = [Run(rig, button), Run(rig, button)];

        Assert.AreEqual((1, true), (runs, rig.Get<ExtensionButtons>().IsRunning("Test.One", button)));
        Assert.IsFalse(rig.Get<ExtensionButtons>().IsRunning("Test.Two", button), "Another extension can have a button with the same name.");
        end.SetResult(new ButtonAnswer("Done."));
        CollectionAssert.AreEqual(new[] { new ButtonAnswer("Done."), new ButtonAnswer("Done.") }, await Task.WhenAll(presses));
        Assert.IsFalse(rig.Get<ExtensionButtons>().IsRunning("Test.One", button));

        await Run(rig, button);
        Assert.AreEqual(2, runs, "The work has ended, so this is a new press.");

        // Whoever joins can cancel the work, for the first one too.
        ButtonOption waits = WaitForever("wait");
        presses = [Run(rig, waits), Run(rig, waits, user.Token)];
        user.Cancel();
        CollectionAssert.AreEqual(new ButtonAnswer?[] { null, null }, await Task.WhenAll(presses));
    }

    [TestMethod]
    public async Task AButtonIsAnOption_AndNoValueOfACommand()
    {
        const string Button = "new ButtonOption(\"test\", \"Test\", _ => Task.FromResult(new ButtonAnswer(\"Done.\")))";

        using var rig = new ExtensionRig();
        rig.Extensions.Add("Good", $"public sealed class Entry : IExtension {{ public void Register(IExtensionRegistration registration) => registration.Add({Button}); }}");
        rig.Extensions.Add("Bad", $$"""
            public sealed class Entry : IExtension
            {
                public void Register(IExtensionRegistration registration)
                    => registration.Add(new ExtensionCommand("Run", "Run", _ => Task.CompletedTask) { Values = [{{Button}}] });
            }
            """);

        await rig.StartAsync("test.Good", "test.Bad");

        Assert.AreEqual("Test", rig.Host.Running.Single().Options.Single().Title);
        StringAssert.Contains(rig.Host.Failures.Single().Reason, "is a button");
    }

    private static ButtonOption WaitForever(string name)
        => new(name, "Wait", static async run =>
        {
            await Task.Delay(Timeout.Infinite, run.CancellationToken);

            return new ButtonAnswer("Never.");
        });

    private static Task<ButtonAnswer?> Run(ExtensionRig rig, ButtonOption button, params (string Name, object Value)[] values)
        => rig.Get<ExtensionButtons>().RunAsync("Test.One", button, values.ToDictionary(static item => item.Name, static item => item.Value), CancellationToken.None);

    private static Task<ButtonAnswer?> Run(ExtensionRig rig, ButtonOption button, CancellationToken cancellationToken)
        => rig.Get<ExtensionButtons>().RunAsync("Test.One", button, new Dictionary<string, object>(), cancellationToken);
}
