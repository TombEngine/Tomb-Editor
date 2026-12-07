using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System.Windows.Forms;
using System.Windows.Forms.Integration;
using TombIDE.ScriptingStudio.Composition;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Tests.Hosting;

/// <summary>
/// Two studios in one process (plan step 4.4, the multi-project shell): every session of the new shell has a studio of its own, so two hosts of one container must be mounted, asked
/// and stopped without touching each other. The studio UI itself is mounted in step 8.1; these tests use the host and the project scope that the shell will hold.
/// </summary>
[TestClass]
public class TwoStudiosTests
{
	[TestMethod]
	public void TheRealCompositionMakesTwoHostsWithScopesOfTheirOwn()
	{
		using ServiceProvider provider = CreateProvider(services => services.AddScriptingStudio(new UiDispatcherStub()));
		var factory = provider.GetRequiredService<IScriptingStudioHostFactory>();

		IScriptingStudioHost first = factory.Create(new FakeProjectSource { DisplayName = "First", ProjectRoot = @"C:\Projects\First" });
		IScriptingStudioHost second = factory.Create(new FakeProjectSource { DisplayName = "Second", ProjectRoot = @"C:\Projects\Second" });

		Assert.AreNotSame(first, second);
		Assert.AreNotSame(ScopeOf(first), ScopeOf(second));
		Assert.AreEqual("First", SourceOf(first).DisplayName);
		Assert.AreEqual("Second", SourceOf(second).DisplayName);
		Assert.AreNotSame(first.Requests, second.Requests, "The requests of a session reach its own studio.");
	}

	[TestMethod]
	public void TwoMountedStudiosAreIndependent()
	{
		StaTest.Run(() =>
		{
			using ServiceProvider provider = CreateProvider(static services => services.AddStudioHosting());
			var factory = provider.GetRequiredService<IScriptingStudioHostFactory>();
			IScriptingStudioHost first = factory.Create(new FakeProjectSource { DisplayName = "First" });
			IScriptingStudioHost second = factory.Create(new FakeProjectSource { DisplayName = "Second" });
			using var firstContainer = new Panel();
			using var secondContainer = new Panel();
			using var owner = new Form();
			_ = owner.Handle;

			first.Mount(firstContainer, owner);
			second.Mount(secondContainer, owner);

			Assert.AreEqual(1, firstContainer.Controls.OfType<ElementHost>().Count());
			Assert.AreEqual(1, secondContainer.Controls.OfType<ElementHost>().Count());
			Assert.AreNotSame(firstContainer.Controls.OfType<ElementHost>().Single(), secondContainer.Controls.OfType<ElementHost>().Single());

			// A notification for one studio never reaches the other.
			var focusOfFirst = new List<bool>();
			var focusOfSecond = new List<bool>();

			ProjectScope firstScope = ScopeOf(first);
			ProjectScope secondScope = ScopeOf(second);

			firstScope.MainWindowFocusChanged += (_, isFocused) => focusOfFirst.Add(isFocused);
			secondScope.MainWindowFocusChanged += (_, isFocused) => focusOfSecond.Add(isFocused);

			first.NotifyMainWindowFocusChanged(true);

			CollectionAssert.AreEqual(new[] { true }, focusOfFirst);
			Assert.AreEqual(0, focusOfSecond.Count);

			// Stopping one studio leaves the other mounted and alive.
			first.StopAsync().GetAwaiter().GetResult();

			Assert.AreEqual(0, firstContainer.Controls.Count);
			Assert.AreEqual(1, secondContainer.Controls.OfType<ElementHost>().Count());

			second.NotifyMainWindowFocusChanged(true);

			CollectionAssert.AreEqual(new[] { true }, focusOfSecond);

			second.StopAsync().GetAwaiter().GetResult();
		});
	}

	[TestMethod]
	public async Task TheCloseQuestionIsAskedOfEachStudioOnItsOwn()
	{
		using ServiceProvider provider = CreateProvider(static services =>
		{
			services.AddStudioHosting();

			// The studio of the project called "Unsaved" has a document to save and refuses; the other one agrees.
			services.AddScoped<IStudioCloseParticipant>(static scope => new AnswerParticipant(scope.GetRequiredService<IScriptingStudioProjectSource>().DisplayName != "Unsaved"));
		});
		var factory = provider.GetRequiredService<IScriptingStudioHostFactory>();
		IScriptingStudioHost unsaved = factory.Create(new FakeProjectSource { DisplayName = "Unsaved" });
		IScriptingStudioHost clean = factory.Create(new FakeProjectSource { DisplayName = "Clean" });

		Assert.IsFalse(await unsaved.RequestCloseAsync());
		Assert.IsTrue(await clean.RequestCloseAsync());

		await clean.StopAsync();

		Assert.IsFalse(await unsaved.RequestCloseAsync(), "The studio that is still open is still asked.");
	}

	private static ServiceProvider CreateProvider(Action<IServiceCollection> compose)
	{
		var services = new ServiceCollection();

		services.AddSingleton<ILocalizationService, StubLocalization>();
		services.AddSingleton(WpfTestHost.Themes);
		compose(services);
		services.TryAddSingleton<IUiDispatcher>(new UiDispatcherStub());
		services.AddLogging();

		return services.BuildServiceProvider();
	}

	private static IServiceProvider ScopeProviderOf(IScriptingStudioHost host)
	{
		// The scope is owned by the host; reflection is the only way to look at it from outside, and only the tests do.
		var field = typeof(ScriptingStudioHost).GetField("_scope", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;

		return ((AsyncServiceScope)field.GetValue(host)!).ServiceProvider;
	}

	private static ProjectScope ScopeOf(IScriptingStudioHost host)
		=> ScopeProviderOf(host).GetRequiredService<ProjectScope>();

	private static IScriptingStudioProjectSource SourceOf(IScriptingStudioHost host)
		=> ScopeProviderOf(host).GetRequiredService<IScriptingStudioProjectSource>();

	private sealed class AnswerParticipant(bool answer) : IStudioCloseParticipant
	{
		public Task<bool> CanCloseAsync(CancellationToken cancellationToken)
			=> Task.FromResult(answer);
	}
}
