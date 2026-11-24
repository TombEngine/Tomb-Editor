using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Windows.Forms;
using TombIDE.ScriptingStudio.Composition;
using TombIDE.ScriptingStudio.Hosting;

namespace TombIDE.ScriptingStudio.Tests.Hosting;

[TestClass]
public class StartupStepTests
{
	[TestMethod]
	public void Mount_RunsTheStepsInRegistrationOrder_AndDoesNotWaitForThem()
	{
		StaTest.Run(() =>
		{
			var calls = new List<string>();
			var gate = new TaskCompletionSource();
			using ServiceProvider provider = BuildProvider(
				services =>
				{
					services.AddScoped<IStudioStartupStep>(_ => new Step("first", calls, gate.Task));
					services.AddScoped<IStudioStartupStep>(_ => new Step("second", calls));
				});
			IScriptingStudioHost host = provider.GetRequiredService<IScriptingStudioHostFactory>().Create(new FakeProjectSource());
			using var container = new Panel();
			using var owner = new Form();

			host.Mount(container, owner);

			// The first step is still running, so Mount returned without waiting for it, and the second has not started.
			Assert.IsFalse(((ScriptingStudioHost)host).Startup.IsCompleted);
			CollectionAssert.AreEqual(new[] { "first:start" }, calls);

			gate.SetResult();
			StaTest.Pump(((ScriptingStudioHost)host).Startup);

			CollectionAssert.AreEqual(new[] { "first:start", "first:end", "second:start", "second:end" }, calls);
			StaTest.Pump(host.StopAsync());
		});
	}

	[TestMethod]
	public void AFailingStep_IsLogged_AndTheNextStepsStillRun()
	{
		StaTest.Run(() =>
		{
			var calls = new List<string>();
			using ServiceProvider provider = BuildProvider(services =>
			{
				services.AddScoped<IStudioStartupStep>(_ => new FailingStep());
				services.AddScoped<IStudioStartupStep>(_ => new Step("after", calls));
			});
			IScriptingStudioHost host = provider.GetRequiredService<IScriptingStudioHostFactory>().Create(new FakeProjectSource());
			using var container = new Panel();
			using var owner = new Form();

			host.Mount(container, owner);
			StaTest.Pump(((ScriptingStudioHost)host).Startup);

			CollectionAssert.AreEqual(new[] { "after:start", "after:end" }, calls);
			StaTest.Pump(host.StopAsync());
		});
	}

	[TestMethod]
	public void StopAsync_CancelsARunningStep_AndWaitsForItBeforeTheScopeGoes()
	{
		StaTest.Run(() =>
		{
			var step = new CancellableStep();
			using ServiceProvider provider = BuildProvider(services => services.AddScoped<IStudioStartupStep>(_ => step));
			IScriptingStudioHost host = provider.GetRequiredService<IScriptingStudioHostFactory>().Create(new FakeProjectSource());
			using var container = new Panel();
			using var owner = new Form();
			host.Mount(container, owner);
			Assert.IsTrue(step.Started.Wait(TimeSpan.FromSeconds(5)));

			StaTest.Pump(host.StopAsync());

			Assert.IsTrue(step.WasCanceled);
			Assert.IsTrue(((ScriptingStudioHost)host).Startup.IsCompleted);
		});
	}

	[TestMethod]
	public void AStepThatNeverEnds_DoesNotHoldTheStop_IsNamedInAWarning_AndTheStopStepsStillRun()
	{
		StaTest.Run(() =>
		{
			var capture = new CapturingLoggerProvider();
			var never = new TaskCompletionSource();
			var stopped = new List<string>();
			using ServiceProvider provider = BuildProvider(services =>
			{
				services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Debug).AddProvider(capture));
				services.AddScoped<IStudioStartupStep>(_ => new IgnoringStep(never.Task));
				services.AddScoped<IStudioStopStep>(_ => new RecordingStopStep(stopped));
			});
			IScriptingStudioHost host = provider.GetRequiredService<IScriptingStudioHostFactory>().Create(new FakeProjectSource());
			using var container = new Panel();
			using var owner = new Form();

			((ScriptingStudioHost)host).StartupStopLimit = TimeSpan.FromMilliseconds(300);
			host.Mount(container, owner);

			var clock = System.Diagnostics.Stopwatch.StartNew();

			StaTest.Pump(host.StopAsync(), TimeSpan.FromSeconds(20));

			Assert.IsTrue(clock.Elapsed < TimeSpan.FromSeconds(10), $"The stop waited {clock.Elapsed.TotalSeconds:F1} s for a step that never ends.");
			Assert.IsFalse(((ScriptingStudioHost)host).Startup.IsCompleted, "The step is still running: the stop did not wait for it.");
			CollectionAssert.AreEqual(new[] { "stopped" }, stopped, "The stop steps ran.");
			Assert.IsTrue(capture.Entries.Any(static entry => entry.Level == LogLevel.Warning && entry.Message.Contains("IgnoringStep", StringComparison.Ordinal)), "The warning names the step that was still running: " + string.Join(" | ", capture.Entries.Select(static entry => entry.Message)));

			// The step ends late; nothing is thrown at anybody.
			never.SetResult();
		});
	}

	[TestMethod]
	public void EveryStartupStepAndStopStep_IsTimedInTheLog()
	{
		StaTest.Run(() =>
		{
			var capture = new CapturingLoggerProvider();
			var calls = new List<string>();
			using ServiceProvider provider = BuildProvider(services =>
			{
				services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Debug).AddProvider(capture));
				services.AddScoped<IStudioStartupStep>(_ => new Step("timed", calls));
				services.AddScoped<IStudioStopStep>(_ => new RecordingStopStep([]));
			});
			IScriptingStudioHost host = provider.GetRequiredService<IScriptingStudioHostFactory>().Create(new FakeProjectSource());
			using var container = new Panel();
			using var owner = new Form();

			host.Mount(container, owner);
			StaTest.Pump(((ScriptingStudioHost)host).Startup);
			StaTest.Pump(host.StopAsync());

			Assert.IsTrue(capture.Entries.Any(static entry => entry.Level == LogLevel.Debug && entry.Message.Contains("startup step Step took", StringComparison.Ordinal)), "The duration of a startup step is logged.");
			Assert.IsTrue(capture.Entries.Any(static entry => entry.Level == LogLevel.Debug && entry.Message.Contains("stop step RecordingStopStep took", StringComparison.Ordinal)), "The duration of a stop step is logged.");
		});
	}

	[TestMethod]
	public void TheTokenOfAStep_IsCanceledWhenTheStudioStops()
	{
		StaTest.Run(() =>
		{
			var step = new TokenKeepingStep();
			using ServiceProvider provider = BuildProvider(services => services.AddScoped<IStudioStartupStep>(_ => step));
			IScriptingStudioHost host = provider.GetRequiredService<IScriptingStudioHostFactory>().Create(new FakeProjectSource());
			using var container = new Panel();
			using var owner = new Form();

			host.Mount(container, owner);
			Assert.IsTrue(step.Started.Wait(TimeSpan.FromSeconds(5)));
			Assert.IsFalse(step.Token.IsCancellationRequested);

			StaTest.Pump(host.StopAsync());

			Assert.IsTrue(step.Token.IsCancellationRequested, "A step that passes its token down is stopped by it.");
		});
	}

	[TestMethod]
	public void WithoutAMountThereIsNothingToStart()
	{
		using ServiceProvider provider = BuildProvider(services => services.AddScoped<IStudioStartupStep>(_ => new FailingStep()));
		IScriptingStudioHost host = provider.GetRequiredService<IScriptingStudioHostFactory>().Create(new FakeProjectSource());

		Assert.IsTrue(((ScriptingStudioHost)host).Startup.IsCompleted);
	}

	private static ServiceProvider BuildProvider(Action<IServiceCollection> configure)
	{
		var services = new ServiceCollection();
		services.AddLogging();
		services.AddSingleton<TombLib.WPF.Services.Abstract.ILocalizationService, StubLocalization>();
		services.AddStudioHosting();
		configure(services);

		return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
	}

	private sealed class Step(string name, List<string> calls, Task? gate = null) : IStudioStartupStep
	{
		public StudioStage Stage => StudioStage.Load;

		public async Task StartAsync(CancellationToken cancellationToken)
		{
			calls.Add(name + ":start");

			if (gate is not null)
				await gate;

			calls.Add(name + ":end");
		}
	}

	private sealed class FailingStep : IStudioStartupStep
	{
		public StudioStage Stage => StudioStage.Load;

		public Task StartAsync(CancellationToken cancellationToken)
			=> Task.FromException(new InvalidOperationException("boom"));
	}

	private sealed class CancellableStep : IStudioStartupStep
	{
		public StudioStage Stage => StudioStage.Load;

		public ManualResetEventSlim Started { get; } = new();

		public bool WasCanceled { get; private set; }

		public async Task StartAsync(CancellationToken cancellationToken)
		{
			Started.Set();

			try
			{
				await Task.Delay(Timeout.Infinite, cancellationToken);
			}
			catch (OperationCanceledException)
			{
				WasCanceled = true;

				throw;
			}
		}
	}

	private sealed class IgnoringStep(Task never) : IStudioStartupStep
	{
		public StudioStage Stage => StudioStage.Load;

		// A step that does not look at its token.
		public async Task StartAsync(CancellationToken cancellationToken)
			=> await never;
	}

	private sealed class TokenKeepingStep : IStudioStartupStep
	{
		public StudioStage Stage => StudioStage.Load;

		public ManualResetEventSlim Started { get; } = new();

		public CancellationToken Token { get; private set; }

		public async Task StartAsync(CancellationToken cancellationToken)
		{
			Token = cancellationToken;
			Started.Set();

			try
			{
				await Task.Delay(Timeout.Infinite, cancellationToken);
			}
			catch (OperationCanceledException)
			{
			}
		}
	}

	private sealed class RecordingStopStep(List<string> stopped) : IStudioStopStep
	{
		public StudioStage Stage => StudioStage.Load;

		public Task StopAsync(CancellationToken cancellationToken)
		{
			stopped.Add("stopped");

			return Task.CompletedTask;
		}
	}

	private sealed class CapturingLoggerProvider : ILoggerProvider
	{
		private readonly List<(LogLevel Level, string Message)> _entries = [];

		public IReadOnlyList<(LogLevel Level, string Message)> Entries
		{
			get
			{
				lock (_entries)
					return [.. _entries];
			}
		}

		public ILogger CreateLogger(string categoryName)
			=> new CapturingLogger(this);

		public void Dispose()
		{
		}

		private sealed class CapturingLogger(CapturingLoggerProvider owner) : ILogger
		{
			public IDisposable? BeginScope<TState>(TState state)
				where TState : notnull
				=> null;

			public bool IsEnabled(LogLevel logLevel)
				=> true;

			public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
			{
				lock (owner._entries)
					owner._entries.Add((logLevel, formatter(state, exception)));
			}
		}
	}
}
