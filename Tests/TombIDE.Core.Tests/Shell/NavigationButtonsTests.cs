using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Navigation;
using TombIDE.Presentation.Shell.Pages;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// Global Back and Forward (plan step 4.2b, design V07b): they work on the history of the project in front, are disabled without history, and their tooltips name the target.
/// </summary>
[TestClass]
public class NavigationButtonsTests
{
	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
		=> _parts = new ShellParts([new EmptySessionPageFactory(), new TestPageFactory(ShellPageIds.Script), new TestPageFactory(ShellPageIds.Plugins)]);

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	[TestMethod]
	public void WithNoProjectInFrontBothButtonsAreDisabled()
	{
		Assert.IsFalse(_parts.TitleBar.BackCommand.CanExecute(null));
		Assert.IsFalse(_parts.TitleBar.ForwardCommand.CanExecute(null));
		Assert.AreEqual("TombIDE.Shell.TitleBar.Back(Alt+Left)", _parts.TitleBar.BackTooltip);
		Assert.AreEqual("TombIDE.Shell.TitleBar.Forward(Alt+Right)", _parts.TitleBar.ForwardTooltip);
	}

	[TestMethod]
	public async Task BackAndForwardWalkThePagesOfTheProjectInFront()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		Assert.IsFalse(_parts.TitleBar.BackCommand.CanExecute(null), "A new project has been nowhere.");

		_ = session.NavigateTo(ShellPageIds.Script);

		Assert.IsTrue(_parts.TitleBar.BackCommand.CanExecute(null));
		StringAssert.Contains(_parts.TitleBar.BackTooltip, "TombIDE.Shell.TitleBar.BackTo");
		StringAssert.Contains(_parts.TitleBar.BackTooltip, "TombIDE.Shell.EmptyPage.Title", "The tooltip names the page that Back goes to.");
		StringAssert.Contains(_parts.TitleBar.BackTooltip, "Alt+Left");

		_parts.TitleBar.BackCommand.Execute(null);

		Assert.AreEqual(session.Navigation.Entries[0].PageId, session.Navigation.Current?.PageId);
		Assert.IsFalse(_parts.TitleBar.BackCommand.CanExecute(null));
		Assert.IsTrue(_parts.TitleBar.ForwardCommand.CanExecute(null));
		StringAssert.Contains(_parts.TitleBar.ForwardTooltip, "TombIDE.Shell.Modes.Script.Title");

		_parts.TitleBar.ForwardCommand.Execute(null);

		Assert.AreEqual(ShellPageIds.Script, session.Navigation.Current?.PageId);
	}

	[TestMethod]
	public async Task EachProjectHasItsOwnHistory()
	{
		ProjectSessionViewModel first = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		_ = first.NavigateTo(ShellPageIds.Script);

		ProjectSessionViewModel second = await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);

		Assert.IsFalse(_parts.TitleBar.BackCommand.CanExecute(null), "Switching projects is the switcher's job and not an entry of any history.");

		_parts.Shell.SwitchTo(first);

		Assert.IsTrue(_parts.TitleBar.BackCommand.CanExecute(null));
		Assert.AreEqual(1, second.Navigation.Entries.Count);
	}

	[TestMethod]
	public async Task ThePlaceInADocumentIsNamedByItsFileAndLine()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		session.Navigation.NavigateTo(new NavigationEntry(ShellPageIds.Script, null, new NavigationLocation(@"C:\Scripts\Gameflow.lua", 42)));
		_ = session.NavigateTo(ShellPageIds.Plugins);

		StringAssert.Contains(_parts.TitleBar.BackTooltip, "Gameflow.lua:42");
	}

	[TestMethod]
	public async Task AFileThatWasDeletedIsSkippedByBack()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);
		string file = Path.Combine(_parts.Workspace.Root, "temp.lua");

		File.WriteAllText(file, "x");
		session.Navigation.NavigateTo(new NavigationEntry(ShellPageIds.Script, null, new NavigationLocation(file, 10)));
		_ = session.NavigateTo(ShellPageIds.Plugins);

		File.Delete(file);

		_parts.TitleBar.BackCommand.Execute(null);

		Assert.AreEqual(session.Navigation.Entries[0].PageId, session.Navigation.Current?.PageId, "The deleted file is skipped, and Back lands on the page before it.");
		Assert.AreEqual(2, session.Navigation.Entries.Count, "The entry for the deleted file left the history.");
	}
}
