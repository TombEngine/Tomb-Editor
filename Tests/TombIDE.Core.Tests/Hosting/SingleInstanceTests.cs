using Nickelony.Toolkit.SingleInstance;
using TombIDE.Core.Hosting;

namespace TombIDE.Core.Tests.Hosting;

/// <summary>
/// Single instance over the gate of the Toolkit: the first start owns the name and receives the files of the later starts, which hand them over as full paths and exit;
/// a command that arrives before the shell is ready waits.
/// </summary>
[TestClass]
public class SingleInstanceTests
{
	private static string NewName()
		=> "tombide-t" + Guid.NewGuid().ToString("N")[..12];

	[TestMethod]
	public void TheNameStandsForTheConfigurationFolder()
	{
		string folder = Path.Combine(Path.GetTempPath(), "tide-config");
		string name = IdeInstance.NameFor(folder);

		Assert.AreEqual(name, IdeInstance.NameFor(folder + Path.DirectorySeparatorChar));
		Assert.AreEqual(name, IdeInstance.NameFor(folder.ToUpperInvariant()));
		Assert.AreNotEqual(name, IdeInstance.NameFor(Path.Combine(Path.GetTempPath(), "other-config")));
		StringAssert.StartsWith(name, "tombide-");
	}

	[TestMethod]
	public void TheNameFollowsTheRulesOfThePipeNamesOfTheToolkit()
	{
		// A name that breaks the rules makes the gate throw.
		string name = IdeInstance.NameFor(Path.Combine(Path.GetTempPath(), "tide-config-" + Guid.NewGuid().ToString("N")));

		using SingleInstanceGate? gate = Own(name, new StartupCommandGate());

		Assert.IsNotNull(gate);
	}

	[TestMethod]
	public void ARelativeFileIsHandedOverAsAFullPath_AndASwitchIsNotHandedOver()
	{
		IReadOnlyList<string> arguments = IdeInstance.HandOverArguments(["game.trproj", "--config-dir", @"C:\x", @"D:\Other\b.trproj"]);

		CollectionAssert.AreEqual(new[] { Path.GetFullPath("game.trproj"), @"D:\Other\b.trproj" }, arguments.ToArray());
		Assert.IsTrue(Path.IsPathRooted(arguments[0]));
	}

	[TestMethod]
	public void TheFilesBeyondTheBoundsOfOneHandOverStayBehindAndTheGateAcceptsWhatIsLeft()
	{
		string folder = Path.GetTempPath();
		string[] files = [.. Enumerable.Range(0, SingleInstanceGate.MaxArguments + 40).Select(index => Path.Combine(folder, "level-" + index + ".trproj"))];
		string tooLong = Path.Combine(folder, new string('x', SingleInstanceGate.MaxArgumentBytes) + ".trproj");

		IReadOnlyList<string> arguments = IdeInstance.HandOverArguments([tooLong, .. files]);

		Assert.AreEqual(SingleInstanceGate.MaxArguments, arguments.Count, "The first files that fit are handed over.");
		Assert.AreEqual(files[0], arguments[0], "A path that is over the bound of one argument is left out, the others keep their order.");
		Assert.AreEqual(files[SingleInstanceGate.MaxArguments - 1], arguments[^1]);

		// The gate refuses a hand-over beyond its bounds with an ArgumentException, so what the IDE hands over must be accepted.
		string name = NewName();

		using SingleInstanceGate? owner = Own(name, new StartupCommandGate());

		Assert.IsNotNull(owner);
		Assert.AreEqual(SingleInstanceSendOutcome.Delivered, SingleInstanceGate.SendAsync(name, arguments).GetAwaiter().GetResult());
	}

	[TestMethod]
	public void ACommandLineWithNoFileOnlyWantsTheWindowInFront()
		=> Assert.AreEqual(0, IdeInstance.HandOverArguments(["--config-dir", @"C:\x"]).Count);

	[TestMethod]
	public void OnlyTheFirstStartBecomesTheOwner()
	{
		string name = NewName();

		using SingleInstanceGate? first = Own(name, new StartupCommandGate());

		Assert.IsNotNull(first);

		InstanceStart second = IdeInstance.Start(name, [], new StartupCommandGate(), out SingleInstanceGate? other);

		using SingleInstanceGate? secondGate = other;

		Assert.AreEqual(InstanceStart.HandedOver, second);
		Assert.IsNull(other);

		InstanceStart another = IdeInstance.Start(NewName(), [], new StartupCommandGate(), out SingleInstanceGate? anotherGate);

		using SingleInstanceGate? ownedAnotherGate = anotherGate;

		Assert.AreEqual(InstanceStart.Owner, another, "Another name is another instance.");
	}

	[TestMethod]
	public void TheNameIsFreeAgainWhenTheOwnerEnds()
	{
		string name = NewName();

		Own(name, new StartupCommandGate())?.Dispose();

		using SingleInstanceGate? next = Own(name, new StartupCommandGate());

		Assert.IsNotNull(next);
	}

	[TestMethod]
	public async Task ALaterStartHandsTheFilesOfItsCommandLineToTheOwner_AsFullPaths()
	{
		string name = NewName();
		var commands = new StartupCommandGate();
		var received = new TaskCompletionSource<IReadOnlyList<string>>();

		using SingleInstanceGate gate = Own(name, commands) ?? throw new AssertFailedException("Not the owner.");

		commands.Open(arguments => received.TrySetResult(arguments));

		InstanceStart start = await Task.Run(() => IdeInstance.Start(name, ["game.trproj", "--config-dir=X"], new StartupCommandGate(), out _));

		Assert.AreEqual(InstanceStart.HandedOver, start);

		IReadOnlyList<string> files = await received.Task.WaitAsync(TimeSpan.FromSeconds(10));

		CollectionAssert.AreEqual(new[] { Path.GetFullPath("game.trproj") }, files.ToArray());
	}

	[TestMethod]
	public async Task ACommandThatArrivesBeforeTheShellIsReadyWaitsAndIsThenDelivered()
	{
		string name = NewName();
		var commands = new StartupCommandGate();
		var received = new List<IReadOnlyList<string>>();

		using SingleInstanceGate gate = Own(name, commands) ?? throw new AssertFailedException("Not the owner.");

		// The hand-over is acknowledged at once, so the later start is done; the owner holds the command.
		InstanceStart start = await Task.Run(() => IdeInstance.Start(name, [@"C:\Work\early.trproj"], new StartupCommandGate(), out _));

		Assert.AreEqual(InstanceStart.HandedOver, start);

		await Task.Delay(300);

		lock (received)
			Assert.AreEqual(0, received.Count);

		commands.Open(arguments =>
		{
			lock (received)
				received.Add(arguments);
		});

		await WaitUntilAsync(() => received.Count == 1, received);

		lock (received)
			CollectionAssert.AreEqual(new[] { @"C:\Work\early.trproj" }, received.Single().ToArray());
	}

	[TestMethod]
	public void TheCommandsThatWaitedAreDeliveredInOrder_BeforeTheOnesThatComeLater()
	{
		var gate = new StartupCommandGate();
		var received = new List<string>();

		gate.Post(["one"]);
		gate.Post(["two"]);
		gate.Open(arguments => received.AddRange(arguments));
		gate.Post(["three"]);

		CollectionAssert.AreEqual(new[] { "one", "two", "three" }, received);
	}

	[TestMethod]
	public async Task SeveralLaterStartsAreAllDelivered()
	{
		const int starts = 8;

		string name = NewName();
		var commands = new StartupCommandGate();
		var received = new List<string>();

		using SingleInstanceGate gate = Own(name, commands) ?? throw new AssertFailedException("Not the owner.");

		commands.Open(arguments =>
		{
			lock (received)
				received.AddRange(arguments);
		});

		// Each later start blocks while it hands over, as a real second process does, and its connection blocks a thread of the pool as well, for as long as the pipe is taken.
		// A real start has a pool of its own. Here the eight share one with the owner, which needs it to answer them, and the pool adds threads so slowly that the hand-overs
		// time out on a machine with few cores. So the pool gets the threads that the eight take from it.
		ThreadPool.GetMinThreads(out int workers, out int completions);
		ThreadPool.SetMinThreads(workers + (2 * starts), completions);

		InstanceStart[] results;

		try
		{
			results = await Task.WhenAll(Enumerable.Range(0, starts).Select(index => Task.Factory.StartNew(() => IdeInstance.Start(name, [@"C:\Work\file" + index + ".trproj"], new StartupCommandGate(), out _),
				CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)));
		}
		finally
		{
			ThreadPool.SetMinThreads(workers, completions);
		}

		Assert.IsTrue(results.All(static result => result == InstanceStart.HandedOver), "Outcomes: " + string.Join(", ", results));

		// The owner acknowledges a hand-over when it has queued it, so the files arrive a moment later.
		await WaitUntilAsync(() => received.Count == starts, received);

		lock (received)
			CollectionAssert.AreEquivalent(Enumerable.Range(0, starts).Select(static index => @"C:\Work\file" + index + ".trproj").ToArray(), received.ToArray());
	}

	private static SingleInstanceGate? Own(string name, StartupCommandGate commands)
	{
		InstanceStart start = IdeInstance.Start(name, [], commands, out SingleInstanceGate? gate);

		return start == InstanceStart.Owner ? gate : null;
	}

	private static async Task WaitUntilAsync(Func<bool> condition, object gate)
	{
		DateTime limit = DateTime.UtcNow.AddSeconds(10);

		while (DateTime.UtcNow < limit)
		{
			lock (gate)
			{
				if (condition())
					return;
			}

			await Task.Delay(20);
		}
	}
}
