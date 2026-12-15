using DarkUI.WPF;
using DarkUI.WPF.Theming;
using Nickelony.Toolkit.QuickPick.Wpf;
using TombIDE.Wpf.Tests.Infrastructure;
using TombLib.Theming.Wpf;
using TombLib.Workbench.Wpf.Theming;

namespace TombIDE.Wpf.Tests.Hosting;

/// <summary>
/// The shell starts on one swap of the palette (R9 plan, finding 8): <c>ShellApplication.Initialize</c> registers the bridge of the Toolkit controls before the stored theme is applied, so the
/// startup does not apply the theme a second time when the bridge is registered.
/// </summary>
[TestClass]
public class ShellApplicationThemeTests
{
	[TestMethod]
	public void TheStartup_AppliesTheTheme_Once()
		=> Assert.AreEqual(1, WpfTestHost.StartupThemeApplies, "The bridge is registered before the first apply, so its registration does not apply the theme again.");

	[TestMethod]
	public void TheBridgeIsRegisteredAtStartup_SoAnotherRegistrationAppliesNothing()
		=> WpfTestHost.Run(() =>
		{
			int applies = 0;

			void Count(ThemeDefinition definition)
				=> applies++;

			ThemeManager.ThemeDefinitionChanged += Count;

			try
			{
				NickelonyThemeBridge.EnsureRegistered(WpfTestHost.Themes);
			}
			finally
			{
				ThemeManager.ThemeDefinitionChanged -= Count;
			}

			Assert.AreEqual(0, applies, "The registration is idempotent: the bridge was added before the first apply.");
			Assert.IsNotNull(System.Windows.Application.Current.TryFindResource(QuickPickResourceKeys.QuickPickBoxBackground), "The key of the bridge is in the palette that the first apply swapped in.");
		});

	[TestMethod]
	public void AContributorAddedLater_AppliesTheThemeAgain_AndSoDoesItsRemoval()
		=> WpfTestHost.Run(() =>
		{
			int applies = 0;

			void Count(ThemeDefinition definition)
				=> applies++;

			ThemeManager.ThemeDefinitionChanged += Count;

			try
			{
				IDisposable registration = WpfTestHost.Themes.AddContributor(new EmptyContributor());

				Assert.AreEqual(1, applies, "A contributor that is added after the first apply is part of what is on screen from one more swap.");

				registration.Dispose();

				Assert.AreEqual(2, applies);
			}
			finally
			{
				ThemeManager.ThemeDefinitionChanged -= Count;
			}
		});

	private sealed class EmptyContributor : IThemeContributor
	{
		public int Order => 900;

		public void Contribute(ThemeContribution contribution) { }
	}
}
