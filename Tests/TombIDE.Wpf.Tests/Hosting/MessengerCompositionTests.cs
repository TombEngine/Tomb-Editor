using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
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
