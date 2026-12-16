using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using TombIDE.ScriptingStudio.State;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Tests.Performance;

namespace TombIDE.ScriptingStudio.Tests.State;

/// <summary>
/// The state writes of the project: the file work runs on the thread pool (a trace of 30 tab opens put 1.05 s of UI time into the atomic writer of the state files), the writes of the
/// files keep their order, a burst of writes of one file costs the writes that the writer reaches and the last document wins, and the disposal of the service flushes the queue.
/// The document carries a converter that runs where the toolkit serializes it, so the tests see on which thread the write works and can hold it.
/// </summary>
[TestClass]
public class ProjectStateWriteQueueTests
{
	private string _folder = string.Empty;
	private string _root = string.Empty;

	[TestInitialize]
	public void SetUp()
	{
		_folder = Path.Combine(Path.GetTempPath(), "TombIdeStateQueue", Path.GetRandomFileName());
		_root = Path.Combine(_folder, "Project");
		_ = Directory.CreateDirectory(_root);
		Probe.Reset();
	}

	[TestCleanup]
	public void TearDown()
	{
		Probe.Reset();

		if (Directory.Exists(_folder))
		{
			foreach (string directory in Directory.EnumerateDirectories(_folder, "*", SearchOption.AllDirectories))
				File.SetAttributes(directory, FileAttributes.Normal);

			Directory.Delete(_folder, recursive: true);
		}
	}

	[TestMethod]
	public void TheFileWork_RunsOnThePool_SoASlowWriteDoesNotBlockTheDispatcher() => WpfTestHost.RunAsync(async () =>
	{
		ProjectStateService service = Create();
		using UiStallProbe stalls = UiStallProbe.Start(WpfTestHost.Dispatcher);

		// The write takes 400 ms in the converter. Where it runs, the thread of that place is gone for that time.
		Probe.SerializeDelay = TimeSpan.FromMilliseconds(400);
		Probe.UiDispatcher = WpfTestHost.Dispatcher;
		stalls.Reset();

		var clock = Stopwatch.StartNew();
		Task<bool> write = service.WriteAsync("tabs.json", new Slow { Name = "one" });
		TimeSpan returned = clock.Elapsed;

		Assert.IsTrue(await write);

		TimeSpan finished = clock.Elapsed;

		Assert.IsTrue(returned < TimeSpan.FromMilliseconds(200), $"The call came back after {returned.TotalMilliseconds:F0} ms, before the write was done.");
		Assert.IsTrue(finished >= TimeSpan.FromMilliseconds(350), $"The write took {finished.TotalMilliseconds:F0} ms.");
		Assert.AreEqual(0, Probe.CallsOnTheDispatcher, "The document was serialized on the thread of the dispatcher.");
		Assert.IsTrue(stalls.MaxMilliseconds < 200, $"The dispatcher was away for {stalls.MaxMilliseconds:F0} ms while the state was written.");
		StringAssert.Contains(File.ReadAllText(Path.Combine(_root, ".tide", "state", "tabs.json")), "one");
	});

	[TestMethod]
	public async Task ABurstOfWritesOfOneFile_CostsFewWrites_AndTheLastDocumentWins()
	{
		ProjectStateService service = Create();

		Probe.Hold = new ManualResetEventSlim(initialState: false);

		// The first write waits in its converter; the nine after it queue behind it and keep only the newest.
		Task<bool> first = service.WriteAsync("tabs.json", new Slow { Name = "first" });

		Assert.IsTrue(Probe.Started.Wait(TimeSpan.FromSeconds(10)), "The first write started.");

		List<Task<bool>> burst = [];

		for (int i = 1; i <= 9; i++)
			burst.Add(service.WriteAsync("tabs.json", new Slow { Name = "burst" + i }));

		Probe.Hold.Set();

		Assert.IsTrue(await first);
		Assert.IsTrue((await Task.WhenAll(burst)).All(static result => result), "Every waiting request is answered with the write that covered it.");
		await service.FlushAsync();

		Assert.AreEqual(2, Probe.Calls, "The first write and one write for the nine after it.");
		StringAssert.Contains(File.ReadAllText(Path.Combine(_root, ".tide", "state", "tabs.json")), "burst9");
		Assert.IsFalse(File.ReadAllText(Path.Combine(_root, ".tide", "state", "tabs.json")).Contains("burst8", StringComparison.Ordinal), "The older documents of the burst were never written.");
	}

	[TestMethod]
	public async Task WritesOfSeveralFiles_KeepTheOrderOfTheirFirstRequest()
	{
		ProjectStateService service = Create();

		Probe.Hold = new ManualResetEventSlim(initialState: false);

		Task<bool> tabs = service.WriteAsync("tabs.json", new Slow { Name = "tabs" });

		Assert.IsTrue(Probe.Started.Wait(TimeSpan.FromSeconds(10)));

		Task<bool> layout = service.WriteAsync("layout.json", new Slow { Name = "layout" });
		Task<bool> explorer = service.WriteAsync("explorer.json", new Slow { Name = "explorer" });
		Task<bool> tabsAgain = service.WriteAsync("tabs.json", new Slow { Name = "tabs2" });

		Probe.Hold.Set();

		_ = await Task.WhenAll(tabs, layout, explorer, tabsAgain);

		CollectionAssert.AreEqual(new[] { "tabs", "layout", "explorer", "tabs2" }, Probe.Names, "A file that is asked for again while it is being written goes behind the others that wait.");
	}

	[TestMethod]
	public async Task TheDisposalOfTheService_FlushesTheWritesThatWereNotAwaited()
	{
		ProjectStateService service = Create();

		Probe.SerializeDelay = TimeSpan.FromMilliseconds(150);

		_ = service.WriteAsync("tabs.json", new Slow { Name = "old" });
		_ = service.WriteAsync("tabs.json", new Slow { Name = "last" });
		_ = service.WriteAsync("layout.json", new Slow { Name = "layout" });

		await service.DisposeAsync();

		StringAssert.Contains(File.ReadAllText(Path.Combine(_root, ".tide", "state", "tabs.json")), "last");
		Assert.IsTrue(File.Exists(Path.Combine(_root, ".tide", "state", "layout.json")), "The write that nobody awaited is on disk when the disposal returns.");
	}

	[TestMethod]
	public async Task AWriteAfterTheDisposal_IsNotWritten_AndAnswersFalse()
	{
		ProjectStateService service = Create();

		await service.DisposeAsync();

		Assert.IsFalse(await service.WriteAsync("tabs.json", new Slow { Name = "late" }));
		await service.FlushAsync();

		Assert.IsFalse(Directory.Exists(Path.Combine(_root, ".tide")), "Nothing is written behind the disposal.");
	}

	[TestMethod]
	public async Task ACanceledWrite_IsNotWritten_AndAnswersFalse()
	{
		ProjectStateService service = Create();

		using var cancellation = new CancellationTokenSource();

		cancellation.Cancel();

		Assert.IsFalse(await service.WriteAsync("tabs.json", new Slow { Name = "never" }, cancellation.Token));
		await service.FlushAsync();

		Assert.IsFalse(File.Exists(Path.Combine(_root, ".tide", "state", "tabs.json")));
	}

	[TestMethod]
	public async Task ADocumentThatCannotBeWritten_IsLogged_FailsOnlyItsOwnRequests_AndTheFilesBehindItAreWritten()
	{
		var capture = new CapturingLoggerProvider();
		using ILoggerFactory factory = LoggerFactory.Create(builder => builder.AddProvider(capture));
		ProjectStateService service = Create(factory.CreateLogger("State"));

		Task<bool> faulty = service.WriteAsync("tabs.json", new Faulty { Name = "fail" });
		Task<bool> layout = service.WriteAsync("layout.json", new Faulty { Name = "layout" });

		_ = await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => faulty);
		Assert.IsTrue(await layout, "The file behind the failing one is written.");
		Assert.IsTrue(await service.WriteAsync("tabs.json", new Faulty { Name = "again" }), "A later write of the file that failed runs.");

		Assert.IsTrue(
			capture.Entries.Any(static entry => entry.Level == LogLevel.Warning && entry.Message.Contains("could not be written", StringComparison.Ordinal)),
			"The failure reaches the log although nobody awaits the write: " + string.Join(" | ", capture.Entries.Select(static entry => entry.Message)));
	}

	[TestMethod]
	public async Task AWriterThatEndsWithAnExceptionTheBatchDoesNotTake_IsMarkedAsStopped_SoTheNextWriteStartsANewOne()
	{
		ProjectStateService service = Create();

		// An OutOfMemoryException is not taken by the batch; it ends the writer, and the requests of the batch are not left waiting.
		Task<bool> doomed = service.WriteAsync("tabs.json", new Faulty { Name = "oom" });

		_ = await Assert.ThrowsExceptionAsync<TaskCanceledException>(() => doomed);

		Task<bool> next = service.WriteAsync("layout.json", new Faulty { Name = "layout" });

		Assert.IsTrue(await next.WaitAsync(TimeSpan.FromSeconds(10)), "A write after the failed writer starts a new writer, instead of queueing for ever.");
		StringAssert.Contains(File.ReadAllText(Path.Combine(_root, ".tide", "state", "layout.json")), "layout");
	}

	private ProjectStateService Create(Microsoft.Extensions.Logging.ILogger? logger = null)
		=> new(_root, Path.Combine(_root, "Script"), logger ?? NullLogger.Instance);

	private sealed class Faulty
	{
		[JsonConverter(typeof(FaultyConverter))]
		public string Name { get; set; } = string.Empty;
	}

	// Writes the name, or fails the way the name asks.
	private sealed class FaultyConverter : JsonConverter<string>
	{
		public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
			=> reader.GetString() ?? string.Empty;

		public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
		{
			if (value == "fail")
				throw new InvalidOperationException("The document cannot be serialized.");

			if (value == "oom")
				throw new OutOfMemoryException("Not enough memory.");

			writer.WriteStringValue(value);
		}
	}

	private static class Probe
	{
		private static readonly object s_gate = new();
		private static readonly List<string> s_names = [];

		public static TimeSpan SerializeDelay { get; set; }

		public static ManualResetEventSlim? Hold { get; set; }

		public static ManualResetEventSlim Started { get; private set; } = new(false);

		public static System.Windows.Threading.Dispatcher? UiDispatcher { get; set; }

		public static int CallsOnTheDispatcher { get; private set; }

		public static int Calls
		{
			get
			{
				lock (s_gate)
					return s_names.Count;
			}
		}

		public static string[] Names
		{
			get
			{
				lock (s_gate)
					return [.. s_names];
			}
		}

		public static void Reset()
		{
			lock (s_gate)
				s_names.Clear();

			SerializeDelay = TimeSpan.Zero;
			Hold?.Set();
			Hold = null;
			Started = new ManualResetEventSlim(false);
			UiDispatcher = null;
			CallsOnTheDispatcher = 0;
		}

		public static void Serializing(string name)
		{
			if (UiDispatcher?.CheckAccess() == true)
				CallsOnTheDispatcher++;

			lock (s_gate)
				s_names.Add(name);

			Started.Set();

			// Only the first write waits for the test; the ones after it run when it lets go.
			ManualResetEventSlim? hold = Hold;

			if (hold is not null && s_names.Count == 1)
				_ = hold.Wait(TimeSpan.FromSeconds(20));

			if (SerializeDelay > TimeSpan.Zero)
				Thread.Sleep(SerializeDelay);
		}
	}

	private sealed class Slow
	{
		[JsonConverter(typeof(ProbeConverter))]
		public string Name { get; set; } = string.Empty;
	}

	// Writes the name as a string and reports to the probe where it runs; the toolkit calls it while it serializes the document for the file.
	private sealed class ProbeConverter : JsonConverter<string>
	{
		public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
			=> reader.GetString() ?? string.Empty;

		public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
		{
			Probe.Serializing(value);
			writer.WriteStringValue(value);
		}
	}
}
