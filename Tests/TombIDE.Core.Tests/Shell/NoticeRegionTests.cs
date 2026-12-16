using TombIDE.Core.Updates;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Loading;
using TombIDE.Presentation.Shell.Pages;
using TombIDE.Presentation.Shell.Updates;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// The notice region of the shell: the update notice first, then the notices of the page in front, and nothing (no band and no margin) once every notice is dismissed.
/// </summary>
[TestClass]
public class NoticeRegionTests
{
	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
		=> _parts = new ShellParts(static self => self.StandardPages());

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	[TestMethod]
	public async Task TheUpdateNoticeComesFirst_ThenTheNoticesOfThePage_AndTheyLeaveWhenDismissed()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);
		ConversionNoticeViewModel converted = session.Notice ?? throw new AssertFailedException("The fixture is a project of the old format.");

		session.NavigateTo(ShellPageIds.Script);

		CollectionAssert.AreEqual(new[] { converted }, _parts.Shell.Notices.Items.ToArray(), "The page has a notice and the suite has no update.");

		_parts.Updater.Check = new AppUpdateCheck(AppUpdateState.Available, "2.1.5", "2.1.6", "stable", null);
		await _parts.Updates.CheckAsync();

		UpdateNoticeViewModel update = _parts.TitleBar.UpdateNotice ?? throw new AssertFailedException("The update has a notice.");

		CollectionAssert.AreEqual(new object[] { update, converted }, _parts.Shell.Notices.Items.ToArray());

		converted.DismissCommand.Execute(null);

		CollectionAssert.AreEqual(new[] { update }, _parts.Shell.Notices.Items.ToArray());
		Assert.IsTrue(_parts.Shell.Notices.HasItems);

		update.DismissCommand.Execute(null);

		Assert.IsFalse(_parts.Shell.Notices.HasItems, "The region has no size while it holds no notice.");
	}

	[TestMethod]
	public async Task TheNoticesOfAPageLeaveWithThePage_AndTheUpdateNoticeStaysOnEveryPage()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);

		_parts.Updater.Check = new AppUpdateCheck(AppUpdateState.Available, "2.1.5", "2.1.6", "stable", null);
		await _parts.Updates.CheckAsync();

		session.NavigateTo(ShellPageIds.Levels);

		Assert.AreEqual(2, _parts.Shell.Notices.Items.Count, "The update, and the conversion of the project file.");

		session.NavigateTo(ShellPageIds.NewLevel);

		Assert.AreEqual(1, _parts.Shell.Notices.Items.Count, "The page of a new level has no notice of its own.");
		Assert.IsInstanceOfType(_parts.Shell.Notices.Items[0], typeof(UpdateNoticeViewModel));
	}
}
