using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Studio;
using TombIDE.Wpf.Hosting;

namespace TombIDE.Wpf.Tests.Hosting;

/// <summary>
/// The messenger of the IDE in the composition: one strong-reference messenger for a run, the same one for whoever asks, and not the static default of the toolkit.
/// </summary>
[TestClass]
public class MessengerCompositionTests
{
	[TestMethod]
	public void TheCompositionHasOneStrongReferenceMessengerThatIsNotTheDefault()
	{
		var services = new ServiceCollection();

		_ = services.AddTombIdeMessenger();

		using ServiceProvider provider = services.BuildServiceProvider();

		IMessenger first = provider.GetRequiredService<IMessenger>();

		Assert.IsInstanceOfType(first, typeof(StrongReferenceMessenger));
		Assert.AreSame(first, provider.GetRequiredService<IMessenger>(), "One for the whole run.");
		Assert.AreNotSame(StrongReferenceMessenger.Default, first);
		Assert.AreNotSame(WeakReferenceMessenger.Default, first);
	}

	[TestMethod]
	public void TheCompositionOfTheIdeHasOneMessengerThatTheSessionsAndTheStudiosShare()
	{
		var environment = new AppEnvironment("program", "program\\TombIDE.exe", "config", null, "instance");
		var services = new ServiceCollection();

		// The order of Program: the core, the studio (which registers the factory of the studios) and the shell.
		_ = services.AddTombIdeCore(environment).AddTombIdeStudio(environment).AddTombIdeShell(environment);

		Assert.AreEqual(1, services.Count(static descriptor => descriptor.ServiceType == typeof(IMessenger)), "Two registrations would give the studios and the sessions two messengers.");
		Assert.AreEqual(ServiceLifetime.Singleton, services.Single(static descriptor => descriptor.ServiceType == typeof(IMessenger)).Lifetime, "A transient messenger would give each recipient a messenger of its own.");
		Assert.AreEqual(typeof(ProjectSessionViewModelFactory), services.Single(static descriptor => descriptor.ServiceType == typeof(IProjectSessionViewModelFactory)).ImplementationType);
		Assert.IsTrue(services.Any(static descriptor => descriptor.ServiceType == typeof(ISessionStudioFactory)));
	}

	[TestMethod]
	public void AskingTwiceRegistersItOnce_AndAMessengerThatWasRegisteredFirstStays()
	{
		var mine = new StrongReferenceMessenger();
		var services = new ServiceCollection();

		_ = services.AddSingleton<IMessenger>(mine);
		_ = services.AddTombIdeMessenger();
		_ = services.AddTombIdeMessenger();

		using ServiceProvider provider = services.BuildServiceProvider();

		Assert.AreSame(mine, provider.GetRequiredService<IMessenger>());
		Assert.AreEqual(1, services.Count(static descriptor => descriptor.ServiceType == typeof(IMessenger)));
	}
}
