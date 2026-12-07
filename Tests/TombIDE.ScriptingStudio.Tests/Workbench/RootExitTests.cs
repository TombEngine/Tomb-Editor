using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.EditorGroups;
using System.IO;
using TombIDE.ScriptingStudio.Composition;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Tests.Workbench;

/// <summary>
/// The end of the root service provider of the application (phase 10 part B review 5): the exit of TombIDE disposes it asynchronously, so the services that hold something unwritten
/// (the named layouts) flush it, and a provider that is disposed the other way works too.
/// </summary>
[TestClass]
public class RootExitTests
{
	private static ServiceProvider CreateRoot(string folder, Action<IServiceCollection>? configure = null)
	{
		var services = new ServiceCollection();

		services.AddSingleton<ILocalizationService, LocalizationService>();
		services.AddSingleton(WpfTestHost.Themes);
		services.AddSingleton(new TombIDE.ScriptingStudio.Settings.StudioSettingsOptions(Path.Combine(folder, "settings.json"), AccountSettingsFile: Path.Combine(folder, "account.json")));
		services.AddSingleton(new StudioWorkbenchOptions(Path.Combine(folder, "keys.json"), Path.Combine(folder, "layouts.json")));
		services.AddScriptingStudio();
		configure?.Invoke(services);

		return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
	}

	private static string NewFolder()
		=> Path.Combine(Path.GetTempPath(), "studio-tests", Guid.NewGuid().ToString("N"));

	[TestMethod]
	public void TheExit_DisposesTheServicesThatOnlyDisposeAsynchronously_AndTheLayoutsAreOnDisk() => WpfTestHost.RunAsync(async () =>
	{
		string folder = NewFolder();
		var slow = new SlowService();
		ServiceProvider root = CreateRoot(folder, services => services.AddSingleton(_ => slow));

		try
		{
			_ = root.GetRequiredService<SlowService>();

			var layouts = root.GetRequiredService<NamedLayoutStore>();

			Assert.IsTrue(layouts.Save("Mine", new EditorLayoutState(), "panels"));

			// The test body runs on the WPF thread with its synchronization context, as the exit of TombIDE runs on the thread of its message loop that has ended: a disposal that
			// resumes on that context while the caller waits for it would never finish.
			Assert.IsTrue(root.DisposeAtExit(TimeSpan.FromSeconds(5)), "Every service ended in time.");
			Assert.IsTrue(slow.IsDisposed, "A service that disposes asynchronously and resumes on the context it started on was waited for.");
			StringAssert.Contains(File.ReadAllText(Path.Combine(folder, "layouts.json")), "Mine");
		}
		finally
		{
			if (Directory.Exists(folder))
				Directory.Delete(folder, recursive: true);
		}

		await Task.CompletedTask;
	});

	[TestMethod]
	public void AProviderThatIsDisposedSynchronously_DoesNotRefuseTheNamedLayouts() => WpfTestHost.RunAsync(async () =>
	{
		string folder = NewFolder();
		ServiceProvider root = CreateRoot(folder);

		try
		{
			var layouts = root.GetRequiredService<NamedLayoutStore>();

			// A container refuses to dispose a service that is only IAsyncDisposable when it is disposed synchronously.
			root.Dispose();

			Assert.IsTrue(layouts.Save("Late", new EditorLayoutState(), "panels"), "The store still works after the disposal; it only stops writing.");
			Assert.IsFalse(File.Exists(Path.Combine(folder, "layouts.json")) && File.ReadAllText(Path.Combine(folder, "layouts.json")).Contains("Late", StringComparison.Ordinal), "A change after the disposal is not written.");
		}
		finally
		{
			if (Directory.Exists(folder))
				Directory.Delete(folder, recursive: true);
		}

		await Task.CompletedTask;
	});

	[TestMethod]
	public void AServiceThatNeverEnds_IsLoggedAndGivenUpOn_WithinTheCap() => WpfTestHost.RunAsync(async () =>
	{
		string folder = NewFolder();
		var log = new CapturingLoggerProvider();
		ServiceProvider root = CreateRoot(folder, services =>
		{
			services.AddSingleton<ILoggerProvider>(log);
			services.AddSingleton(_ => new HangingService());
		});

		try
		{
			_ = root.GetRequiredService<HangingService>();

			var watch = System.Diagnostics.Stopwatch.StartNew();
			bool ended = root.DisposeAtExit(TimeSpan.FromMilliseconds(200));

			watch.Stop();

			Assert.IsFalse(ended, "The service does not end, so the exit says that it gave up.");
			Assert.IsTrue(watch.Elapsed < TimeSpan.FromSeconds(3), "The exit waits for the cap and not for the service: " + watch.Elapsed);
			Assert.IsTrue(log.Entries.Any(static entry => entry.Level == LogLevel.Warning && entry.Message.Contains("did not end in time", StringComparison.Ordinal)), "The give-up is logged.");
		}
		finally
		{
			TryDelete(folder);
		}

		await Task.CompletedTask;
	});

	[TestMethod]
	public void AServiceWhoseDisposalThrows_IsLoggedAndDoesNotReachTheCaller() => WpfTestHost.RunAsync(async () =>
	{
		string folder = NewFolder();
		var log = new CapturingLoggerProvider();
		ServiceProvider root = CreateRoot(folder, services =>
		{
			services.AddSingleton<ILoggerProvider>(log);
			services.AddSingleton(_ => new ThrowingService());
		});

		try
		{
			_ = root.GetRequiredService<ThrowingService>();

			bool ended = false;

			try
			{
				ended = root.DisposeAtExit(TimeSpan.FromSeconds(5));
			}
			catch (Exception exception)
			{
				Assert.Fail("The exit must not throw: " + exception);
			}

			Assert.IsFalse(ended, "A service that failed to end is a failed exit.");
			Assert.IsTrue(log.Entries.Any(static entry => entry.Level == LogLevel.Warning && entry.Message.Contains("failed to end", StringComparison.Ordinal)), "The failure is logged.");
		}
		finally
		{
			TryDelete(folder);
		}

		await Task.CompletedTask;
	});

	private static void TryDelete(string folder)
	{
		try
		{
			if (Directory.Exists(folder))
				Directory.Delete(folder, recursive: true);
		}
		catch (IOException)
		{
			// A layout write that outlives a give-up may still hold the folder; the temporary folder is left behind and the test does not fail for it.
		}
	}

	private sealed class HangingService : IAsyncDisposable
	{
		public ValueTask DisposeAsync()
			=> new(new TaskCompletionSource().Task);
	}

	private sealed class ThrowingService : IAsyncDisposable
	{
		public async ValueTask DisposeAsync()
		{
			await Task.Delay(10).ConfigureAwait(false);

			throw new InvalidOperationException("The service cannot end.");
		}
	}

	private sealed class SlowService : IAsyncDisposable
	{
		public bool IsDisposed { get; private set; }

		public async ValueTask DisposeAsync()
		{
			await Task.Delay(50).ConfigureAwait(true);

			IsDisposed = true;
		}
	}
}
