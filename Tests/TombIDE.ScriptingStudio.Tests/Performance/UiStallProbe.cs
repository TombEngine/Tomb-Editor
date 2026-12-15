using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Threading;

namespace TombIDE.ScriptingStudio.Tests.Performance;

/// <summary>
/// Measures how long the UI thread stays away from its queue (plan phase 10, performance pass): a thread of its own posts a ping at input priority every few milliseconds and records how
/// long the dispatcher took to run it. A synchronous handler that holds the thread for 150 ms shows up as a ping that took about 150 ms; work that yields (an <c>await</c>, small
/// batches) does not. Input priority is what a click or a key press gets, so the longest ping is how long the window would not have answered.
/// </summary>
internal sealed class UiStallProbe : IDisposable
{
	private static readonly string s_timingsFile = Path.Combine(Path.GetTempPath(), "studio-perf", "timings.txt");

	private readonly Dispatcher _dispatcher;
	private readonly Thread _thread;
	private readonly object _gate = new();
	private readonly List<(double Seconds, double Milliseconds)> _stalls = [];
	private readonly Stopwatch _clock = Stopwatch.StartNew();

	private readonly List<string> _operations = [];
	private readonly Dictionary<string, (int Count, double Milliseconds)> _totals = [];
	private readonly Stopwatch _operation = new();

	private volatile bool _stopped;
	private double _max;
	private int _generation;

	private UiStallProbe(Dispatcher dispatcher)
	{
		_dispatcher = dispatcher;
		_dispatcher.Hooks.OperationStarted += HandleOperationStarted;
		_dispatcher.Hooks.OperationCompleted += HandleOperationCompleted;
		_thread = new Thread(Run) { IsBackground = true, Name = "UI stall probe" };
		_thread.Start();
	}

	/// <summary>Gets the longest ping since the start or the last <see cref="Reset"/>, in milliseconds.</summary>
	public double MaxMilliseconds
	{
		get
		{
			lock (_gate)
				return _max;
		}
	}

	/// <summary>Gets the pings over 100 ms since the last <see cref="Reset"/>: when (seconds since the start of the probe) and how long.</summary>
	public IReadOnlyList<(double Seconds, double Milliseconds)> Stalls
	{
		get
		{
			lock (_gate)
				return [.. _stalls];
		}
	}

	/// <summary>Gets the dispatcher operations that took over 80 ms since the last <see cref="Reset"/>, each with the method it ran, so a stall can be traced to its code.</summary>
	public IReadOnlyList<string> LongOperations
	{
		get
		{
			lock (_gate)
				return [.. _operations];
		}
	}

	/// <summary>Gets the operations that took the most time in all since the last <see cref="Reset"/> (those of 0.1 ms or more), as text: the total, the count and what they ran.</summary>
	public string TopOperations
	{
		get
		{
			lock (_gate)
				return string.Join(" | ", _totals.OrderByDescending(static pair => pair.Value.Milliseconds).Take(5).Select(static pair => $"{pair.Value.Milliseconds:F0} ms in {pair.Value.Count} x {pair.Key}"));
		}
	}

	/// <summary>
	/// Starts a probe on a dispatcher.
	/// </summary>
	/// <param name="dispatcher">The dispatcher of the UI thread.</param>
	/// <returns>The probe.</returns>
	public static UiStallProbe Start(Dispatcher dispatcher)
		=> new(dispatcher);

	/// <summary>
	/// Forgets what was measured so far.
	/// </summary>
	public void Reset()
	{
		lock (_gate)
		{
			// A ping that was posted before the reset belongs to the time before it.
			_generation++;
			_max = 0;
			_stalls.Clear();
			_operations.Clear();
			_totals.Clear();
		}
	}

	/// <summary>
	/// Writes a line of timings for a person to read: the name of the operation, how long it took and the longest stall in it.
	/// </summary>
	/// <param name="operation">The operation.</param>
	/// <param name="elapsedMilliseconds">How long the operation took, from start to finish.</param>
	/// <param name="detail">Anything else worth reading (the size of the project).</param>
	public void Report(string operation, double elapsedMilliseconds, string detail = "")
	{
		string line = $"{DateTime.Now:HH:mm:ss} {operation}: took {elapsedMilliseconds:F0} ms, longest UI stall {MaxMilliseconds:F0} ms, {Stalls.Count} stall(s) over 100 ms. {detail}".TrimEnd();

		if (LongOperations.Count > 0)
			line += Environment.NewLine + "    long operations: " + string.Join(" | ", LongOperations);

		if (TopOperations.Length > 0)
			line += Environment.NewLine + "    top operations by total time: " + TopOperations;

		_ = Directory.CreateDirectory(Path.GetDirectoryName(s_timingsFile)!);
		File.AppendAllText(s_timingsFile, line + Environment.NewLine);
		Console.WriteLine(line);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		_dispatcher.Hooks.OperationStarted -= HandleOperationStarted;
		_dispatcher.Hooks.OperationCompleted -= HandleOperationCompleted;

		_stopped = true;
		_ = _thread.Join(2000);
	}

	private void HandleOperationStarted(object? sender, DispatcherHookEventArgs e)
		=> _operation.Restart();

	private void HandleOperationCompleted(object? sender, DispatcherHookEventArgs e)
	{
		double milliseconds = _operation.Elapsed.TotalMilliseconds;

		// The sum of the short operations, by what they ran, so a stall made of many operations that each take a few milliseconds (a queue of them at normal priority holds back the ping
		// at input priority) can be attributed.
		if (milliseconds >= 0.1)
		{
			string key = NameOf(e.Operation);

			lock (_gate)
				_totals[key] = _totals.TryGetValue(key, out (int Count, double Milliseconds) total) ? (total.Count + 1, total.Milliseconds + milliseconds) : (1, milliseconds);
		}

		if (milliseconds < 80)
			return;

		string name = NameOf(e.Operation);

		lock (_gate)
			_operations.Add($"{milliseconds:F0} ms {name}");
	}

	// The code that an operation ran: the method of its delegate, or the method that an async continuation resumes.
	private static string NameOf(DispatcherOperation operation)
	{
		// The operation holds the delegate that it ran; its method names the code.
		string name = typeof(DispatcherOperation).GetField("_method", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(operation) is Delegate callback
			? $"{callback.Method.DeclaringType?.FullName}.{callback.Method.Name} on {callback.Target?.GetType().FullName}"
			: operation.Priority.ToString();

		// A continuation of an async method is posted through the context of the dispatcher: the box of its state machine names the method that resumed.
		if (typeof(DispatcherOperation).GetField("_args", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(operation) is { } continuation)
		{
			object? action = continuation.GetType().GetField("m_action", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy)?.GetValue(continuation)
				?? continuation.GetType().BaseType?.GetField("m_action", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(continuation);

			if (action is Delegate resumed && resumed.Target?.GetType() is { } box)
				name = "resumes " + (box.IsGenericType ? string.Join(",", box.GetGenericArguments().Select(static type => type.FullName)) : box.FullName);
		}

		return name;
	}

	private void Run()
	{
		while (!_stopped)
		{
			var posted = Stopwatch.StartNew();
			int generation;

			lock (_gate)
				generation = _generation;

			using var done = new ManualResetEventSlim();
			double latency = 0;

			try
			{
				_ = _dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
				{
					latency = posted.Elapsed.TotalMilliseconds;
					done.Set();
				});
			}
			catch (Exception)
			{
				return;
			}

			while (!done.Wait(50))
			{
				if (_stopped)
					return;
			}

			lock (_gate)
			{
				if (generation != _generation)
					continue;

				_max = Math.Max(_max, latency);

				if (latency > 100)
					_stalls.Add((_clock.Elapsed.TotalSeconds, latency));
			}

			Thread.Sleep(5);
		}
	}
}
