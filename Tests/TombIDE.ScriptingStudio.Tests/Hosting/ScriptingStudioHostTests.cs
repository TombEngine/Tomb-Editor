using Microsoft.Extensions.DependencyInjection;
using System.ComponentModel;
using System.Windows.Forms;
using System.Windows.Forms.Integration;
using TombIDE.ScriptingStudio.Composition;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Tests.Hosting;

[TestClass]
public class ScriptingStudioHostTests
{
	[TestMethod]
	public void Create_GivesTheScopeTheProjectSourceOfTheHost()
	{
		var source = new FakeProjectSource { DisplayName = "Source of the host" };
		using ServiceProvider provider = CreateProvider();

		IScriptingStudioHost host = provider.GetRequiredService<IScriptingStudioHostFactory>().Create(source);

		Assert.AreSame(source, ProjectScopeOf(host).Source);
	}

	[TestMethod]
	public void EveryProject_GetsItsOwnScope()
	{
		using ServiceProvider provider = CreateProvider();
		var factory = provider.GetRequiredService<IScriptingStudioHostFactory>();

		IScriptingStudioHost first = factory.Create(new FakeProjectSource());
		IScriptingStudioHost second = factory.Create(new FakeProjectSource());

		Assert.AreNotSame(ProjectScopeOf(first), ProjectScopeOf(second));
		Assert.AreNotSame(ProjectScopeOf(first).Source, ProjectScopeOf(second).Source);
	}

	[TestMethod]
	public void Mount_FillsTheContainerWithAnElementHostAndRecordsTheOwnerHandle()
	{
		StaTest.Run(() =>
		{
			using ServiceProvider provider = CreateProvider();
			IScriptingStudioHost host = provider.GetRequiredService<IScriptingStudioHostFactory>().Create(new FakeProjectSource());
			using var container = new Panel();
			using var owner = new Form();
			_ = owner.Handle;

			host.Mount(container, owner);

			var elementHost = container.Controls.OfType<ElementHost>().Single();
			Assert.AreEqual(DockStyle.Fill, elementHost.Dock);
			Assert.IsNotNull(elementHost.Child);
			Assert.AreNotEqual(IntPtr.Zero, ProjectScopeOf(host).OwnerHandle);
			Assert.AreEqual(owner.Handle, ProjectScopeOf(host).OwnerHandle);
		});
	}

	[TestMethod]
	public void ANewContent_ReplacesTheOldRootInTheThemeFollowers_AndTheOldOneStopsFollowing()
	{
		StaTest.Run(() =>
		{
			using ServiceProvider provider = CreateProvider();
			IScriptingStudioHost host = provider.GetRequiredService<IScriptingStudioHostFactory>().Create(new FakeProjectSource());
			using var container = new Panel();
			using var owner = new Form();

			host.Mount(container, owner);

			ProjectScope scope = ProjectScopeOf(host);
			var first = new System.Windows.Controls.Border();
			var second = new System.Windows.Controls.Border();

			scope.SetContent(first);
			Assert.AreNotEqual(System.Windows.DependencyProperty.UnsetValue, first.ReadLocalValue(System.Windows.Documents.TextElement.ForegroundProperty), "The first root follows the palette.");

			scope.SetContent(second);

			Assert.AreEqual(System.Windows.DependencyProperty.UnsetValue, first.ReadLocalValue(System.Windows.Documents.TextElement.ForegroundProperty), "The replaced root was unregistered.");
			Assert.AreNotEqual(System.Windows.DependencyProperty.UnsetValue, second.ReadLocalValue(System.Windows.Documents.TextElement.ForegroundProperty), "The new root follows the palette.");

			scope.SetContent(second);
			Assert.AreNotEqual(System.Windows.DependencyProperty.UnsetValue, second.ReadLocalValue(System.Windows.Documents.TextElement.ForegroundProperty), "The same content set again stays registered.");
		});
	}

	[TestMethod]
	public void Mount_Twice_Throws()
	{
		StaTest.Run(() =>
		{
			using ServiceProvider provider = CreateProvider();
			IScriptingStudioHost host = provider.GetRequiredService<IScriptingStudioHostFactory>().Create(new FakeProjectSource());
			using var container = new Panel();
			using var owner = new Form();

			host.Mount(container, owner);

			Assert.ThrowsException<InvalidOperationException>(() => host.Mount(container, owner));
		});
	}

	[TestMethod]
	public void StopAsync_RemovesTheViewAndDisposesTheScope()
	{
		StaTest.Run(() =>
		{
			using ServiceProvider provider = CreateProvider();
			IScriptingStudioHost host = provider.GetRequiredService<IScriptingStudioHostFactory>().Create(new FakeProjectSource());
			using var container = new Panel();
			using var owner = new Form();
			host.Mount(container, owner);
			_ = ScopeProviderOf(host).GetRequiredService<CountingService>();

			host.StopAsync().GetAwaiter().GetResult();

			Assert.AreEqual(0, container.Controls.Count);
			Assert.AreEqual(1, CountingService.Disposed);
		});
	}

	[TestMethod]
	public async Task StopAsync_TwiceIsHarmless()
	{
		using ServiceProvider provider = CreateProvider();
		IScriptingStudioHost host = provider.GetRequiredService<IScriptingStudioHostFactory>().Create(new FakeProjectSource());
		_ = ScopeProviderOf(host).GetRequiredService<CountingService>();

		await host.StopAsync();
		await host.StopAsync();
		await host.DisposeAsync();

		Assert.AreEqual(1, CountingService.Disposed);
	}

	[TestMethod]
	public async Task RequestCloseAsync_WithoutParticipants_Agrees()
	{
		using ServiceProvider provider = CreateProvider();
		IScriptingStudioHost host = provider.GetRequiredService<IScriptingStudioHostFactory>().Create(new FakeProjectSource());

		Assert.IsTrue(await host.RequestCloseAsync());
	}

	[TestMethod]
	public async Task RequestCloseAsync_AwaitsAnAsyncPromptWithoutPumpingMessages()
	{
		var prompt = new TaskCompletionSource<bool>();
		var participant = new PromptingParticipant(prompt.Task);
		using ServiceProvider provider = CreateProvider(services => services.AddScoped<IStudioCloseParticipant>(_ => participant));
		IScriptingStudioHost host = provider.GetRequiredService<IScriptingStudioHostFactory>().Create(new FakeProjectSource());

		Task<bool> close = host.RequestCloseAsync();

		// The prompt is pending: the call returned a task instead of blocking the caller (no sync-over-async, T40).
		Assert.IsFalse(close.IsCompleted);
		Assert.AreEqual(1, participant.Asked);

		prompt.SetResult(true);

		Assert.IsTrue(await close);
	}

	[TestMethod]
	public async Task RequestCloseAsync_StopsAtTheFirstRefusal()
	{
		var first = new PromptingParticipant(Task.FromResult(false));
		var second = new PromptingParticipant(Task.FromResult(true));
		using ServiceProvider provider = CreateProvider(services =>
		{
			services.AddScoped<IStudioCloseParticipant>(_ => first);
			services.AddScoped<IStudioCloseParticipant>(_ => second);
		});
		IScriptingStudioHost host = provider.GetRequiredService<IScriptingStudioHostFactory>().Create(new FakeProjectSource());

		Assert.IsFalse(await host.RequestCloseAsync());
		Assert.AreEqual(1, first.Asked);
		Assert.AreEqual(0, second.Asked);
	}

	[TestMethod]
	public void ExitRequested_ReachesTheHost()
	{
		using ServiceProvider provider = CreateProvider();
		IScriptingStudioHost host = provider.GetRequiredService<IScriptingStudioHostFactory>().Create(new FakeProjectSource());
		int raised = 0;
		host.ExitRequested += (_, _) => raised++;

		ProjectScopeOf(host).RequestExit();

		Assert.AreEqual(1, raised);
	}

	[TestMethod]
	public void FocusAndTabNotifications_ReachTheScopeUntilTheStudioStops()
	{
		using ServiceProvider provider = CreateProvider();
		IScriptingStudioHost host = provider.GetRequiredService<IScriptingStudioHostFactory>().Create(new FakeProjectSource());
		ProjectScope scope = ProjectScopeOf(host);
		var focus = new List<bool>();
		int tabs = 0;
		scope.MainWindowFocusChanged += (_, isFocused) => focus.Add(isFocused);
		scope.HostTabActivated += (_, _) => tabs++;

		host.NotifyMainWindowFocusChanged(true);
		host.NotifyMainWindowFocusChanged(false);
		host.NotifyHostTabActivated();
		host.StopAsync().GetAwaiter().GetResult();
		host.NotifyMainWindowFocusChanged(true);
		host.NotifyHostTabActivated();

		CollectionAssert.AreEqual(new[] { true, false }, focus);
		Assert.AreEqual(1, tabs);
	}

	[TestMethod]
	public void ProjectSource_IsResolvableFromTheProjectScopeOnly()
	{
		using ServiceProvider provider = CreateProvider(services => services.AddScoped<SourceReader>());
		var source = new FakeProjectSource { DisplayName = "Resolved" };
		IScriptingStudioHost host = provider.GetRequiredService<IScriptingStudioHostFactory>().Create(source);

		// From the root there is no project: the source only exists in a scope that the factory initialized.
		Assert.ThrowsException<InvalidOperationException>(() => provider.GetService<IScriptingStudioProjectSource>());
		Assert.AreSame(source, ScopeProviderOf(host).GetRequiredService<SourceReader>().Source);
	}

	private static ServiceProvider CreateProvider(Action<IServiceCollection>? configure = null)
	{
		CountingService.Reset();

		var services = new ServiceCollection();
		services.AddStudioHosting();
		services.AddSingleton<ILocalizationService, StubLocalization>();
		services.AddScoped<CountingService>();
		configure?.Invoke(services);

		return services.BuildServiceProvider();
	}

	private static ProjectScope ProjectScopeOf(IScriptingStudioHost host)
		=> ScopeProviderOf(host).GetRequiredService<ProjectScope>();

	private static IServiceProvider ScopeProviderOf(IScriptingStudioHost host)
	{
		// The scope is owned by the host; reflection is the only way to look at it from outside, and only the tests do.
		var field = typeof(ScriptingStudioHost).GetField("_scope", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;

		return ((AsyncServiceScope)field.GetValue(host)!).ServiceProvider;
	}

	private sealed class PromptingParticipant(Task<bool> answer) : IStudioCloseParticipant
	{
		public int Asked { get; private set; }

		public Task<bool> CanCloseAsync(CancellationToken cancellationToken)
		{
			Asked++;

			return answer;
		}
	}

	private sealed class SourceReader(IScriptingStudioProjectSource source)
	{
		public IScriptingStudioProjectSource Source { get; } = source;
	}

	private sealed class CountingService : IDisposable
	{
		public CountingService()
			=> Created++;

		public static int Created { get; private set; }

		public static int Disposed { get; private set; }

		public static void Reset()
		{
			Created = 0;
			Disposed = 0;
		}

		public void Dispose()
			=> Disposed++;
	}
}
