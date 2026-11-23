using Microsoft.Extensions.DependencyInjection;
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
}
