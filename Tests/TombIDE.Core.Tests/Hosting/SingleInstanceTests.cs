using TombIDE.Core.Hosting;

namespace TombIDE.Core.Tests.Hosting;

/// <summary>
/// Single instance (plan step 4.1): the first start owns the name and receives the command lines of the later starts, which hand them over and exit.
/// </summary>
[TestClass]
public class SingleInstanceTests
{
	private static string NewName()
		=> "TombIDE.Wpf-test-" + Guid.NewGuid().ToString("N");

	[TestMethod]
	public void TheNameStandsForTheConfigurationFolder()
	{
		string folder = Path.Combine(Path.GetTempPath(), "tide-config");
		string name = SingleInstanceGuard.NameFor(folder);

		Assert.AreEqual(name, SingleInstanceGuard.NameFor(folder + Path.DirectorySeparatorChar));
		Assert.AreEqual(name, SingleInstanceGuard.NameFor(folder.ToUpperInvariant()));
		Assert.AreNotEqual(name, SingleInstanceGuard.NameFor(Path.Combine(Path.GetTempPath(), "other-config")));
		StringAssert.StartsWith(name, "TombIDE.Wpf-");
	}

	[TestMethod]
	public void OnlyTheFirstStartBecomesThePrimaryInstance()
	{
		string name = NewName();

		using SingleInstanceGuard? first = SingleInstanceGuard.TryBecomePrimary(name);

		Assert.IsNotNull(first);
		Assert.IsNull(SingleInstanceGuard.TryBecomePrimary(name));

		using SingleInstanceGuard? other = SingleInstanceGuard.TryBecomePrimary(NewName());

		Assert.IsNotNull(other, "Another name is another instance.");
	}

	[TestMethod]
	public void TheNameIsFreeAgainWhenThePrimaryInstanceEnds()
	{
		string name = NewName();

		SingleInstanceGuard.TryBecomePrimary(name)?.Dispose();

		using SingleInstanceGuard? next = SingleInstanceGuard.TryBecomePrimary(name);

		Assert.IsNotNull(next);
	}

	[TestMethod]
	public async Task ALaterStartHandsItsCommandLineToThePrimaryInstance()
	{
		string name = NewName();

		using SingleInstanceGuard guard = SingleInstanceGuard.TryBecomePrimary(name) ?? throw new AssertFailedException("Not primary.");
		var received = new TaskCompletionSource<ForwardedCommand>();

		guard.CommandReceived += (_, command) => received.TrySetResult(command);
		guard.BeginReceiving();

		bool taken = await SingleInstanceClient.ForwardAsync(name, new ForwardedCommand(@"C:\Work", ["game.trproj", "--config-dir=X"]), TimeSpan.FromSeconds(10));

		Assert.IsTrue(taken);

		ForwardedCommand command = await received.Task.WaitAsync(TimeSpan.FromSeconds(10));

		Assert.AreEqual(@"C:\Work", command.WorkingDirectory);
		CollectionAssert.AreEqual(new[] { "game.trproj", "--config-dir=X" }, command.Arguments.ToArray());
		CollectionAssert.AreEqual(new[] { @"C:\Work\game.trproj" }, command.ResolveFiles().ToArray(), "A relative path is relative to the folder of the second start.");
	}

	[TestMethod]
	public async Task ACommandThatArrivesBeforeTheShellIsReadyWaitsAndIsThenDelivered()
	{
		string name = NewName();

		using SingleInstanceGuard guard = SingleInstanceGuard.TryBecomePrimary(name) ?? throw new AssertFailedException("Not primary.");
		var received = new List<ForwardedCommand>();

		guard.CommandReceived += (_, command) =>
		{
			lock (received)
				received.Add(command);
		};

		Task<bool> forward = SingleInstanceClient.ForwardAsync(name, new ForwardedCommand(@"C:\Work", ["early.trproj"]), TimeSpan.FromSeconds(20));

		await Task.Delay(300);

		Assert.IsFalse(forward.IsCompleted, "The sender waits for its answer.");
		lock (received)
			Assert.AreEqual(0, received.Count);

		guard.BeginReceiving();

		Assert.IsTrue(await forward);
		lock (received)
			Assert.AreEqual(1, received.Count);
	}

	[TestMethod]
	public async Task SeveralLaterStartsAreAllDelivered()
	{
		string name = NewName();

		using SingleInstanceGuard guard = SingleInstanceGuard.TryBecomePrimary(name) ?? throw new AssertFailedException("Not primary.");
		var received = new List<string>();

		guard.CommandReceived += (_, command) =>
		{
			lock (received)
				received.AddRange(command.Arguments);
		};

		guard.BeginReceiving();

		bool[] results = await Task.WhenAll(Enumerable.Range(0, 8).Select(index => SingleInstanceClient.ForwardAsync(name, new ForwardedCommand(@"C:\Work", ["file" + index + ".trproj"]), TimeSpan.FromSeconds(20))));

		Assert.IsTrue(results.All(static result => result));
		lock (received)
			CollectionAssert.AreEquivalent(Enumerable.Range(0, 8).Select(static index => "file" + index + ".trproj").ToArray(), received.ToArray());
	}

	[TestMethod]
	public async Task HandingOverWithNoPrimaryInstanceFailsAtOnceAfterTheTimeout()
	{
		bool taken = await SingleInstanceClient.ForwardAsync(NewName(), new ForwardedCommand(@"C:\Work", []), TimeSpan.FromMilliseconds(300));

		Assert.IsFalse(taken);
	}

	[TestMethod]
	public void ACommandIsWrittenAsOneLineAndReadBack()
	{
		var command = new ForwardedCommand(@"C:\Work Folder", ["a b.trproj", "--config-dir", @"C:\x y\"]);

		string text = command.Serialize();

		Assert.IsFalse(text.Contains('\n', StringComparison.Ordinal));
		Assert.AreEqual(command.WorkingDirectory, ForwardedCommand.TryDeserialize(text)?.WorkingDirectory);
		CollectionAssert.AreEqual(command.Arguments.ToArray(), ForwardedCommand.TryDeserialize(text)?.Arguments.ToArray());
	}

	[TestMethod]
	[DataRow("")]
	[DataRow("not json")]
	[DataRow("{}")]
	[DataRow("{\"version\":2,\"workingDirectory\":\"C:\\\\x\",\"arguments\":[]}")]
	[DataRow("{\"version\":1,\"workingDirectory\":\"relative\",\"arguments\":[]}")]
	[DataRow("{\"version\":1,\"workingDirectory\":\"C:\\\\x\"}")]
	public void ATextThatIsNotACommandIsRefused(string text)
		=> Assert.IsNull(ForwardedCommand.TryDeserialize(text));

	[TestMethod]
	public void ATextThatIsTooLongIsRefused()
		=> Assert.IsNull(ForwardedCommand.TryDeserialize(new string('x', ForwardedCommand.MaxMessageLength + 1)));

	[TestMethod]
	public void ACommandWithNoFileOnlyWantsTheWindowInFront()
		=> Assert.AreEqual(0, new ForwardedCommand(@"C:\Work", ["--config-dir", @"C:\x"]).ResolveFiles().Count);
}
