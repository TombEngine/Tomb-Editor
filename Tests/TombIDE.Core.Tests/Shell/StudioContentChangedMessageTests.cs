using CommunityToolkit.Mvvm.Messaging;
using TombIDE.Core.Projects;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;
using TombIDE.Presentation.Shell.Studio;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// <see cref="StudioContentChangedMessage"/>: the studio of a session publishes it, the view model of that session (and no other) draws attention to the Script tile, and the messenger lets go of
/// the session when it ends. It replaces the event of the studio contract and the relay of the host, the session and the sidebar.
/// </summary>
[TestClass]
public class StudioContentChangedMessageTests
{
	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
		=> _parts = new ShellParts(static self => self.StandardPages());

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	[TestMethod]
	public async Task TheMessageOfAStudioReachesItsOwnSessionAndNoOther()
	{
		ProjectSessionViewModel first = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);
		ProjectSessionViewModel second = await _parts.OpenAsync("Sunken Archive", EngineIds.Ten);

		_parts.Studios.Studios["Sunken Archive"].ChangeExternalContent();

		Assert.IsTrue(second.ScriptNeedsAttention);
		Assert.IsFalse(first.ScriptNeedsAttention, "The studio of the other project said nothing.");
	}

	[TestMethod]
	public async Task TheSessionStillHearsItsStudioAfterTheFolderRenameMadeAnotherStudio()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);
		FakeStudio before = _parts.Studios.Created.Single();

		_ = await session.RenameAsync(new ProjectRenamer(), "Verdant Temple Final", renameFolder: true);

		Assert.AreEqual(2, _parts.Studios.Created.Count, "The rename made a new studio.");

		before.ChangeExternalContent();

		Assert.IsTrue(session.ScriptNeedsAttention, "The messages are of the session, not of one studio: the session registered once.");

		_ = session.NavigateTo(ShellPageIds.Script);

		Assert.IsFalse(session.ScriptNeedsAttention);

		_parts.Studios.Created[1].ChangeExternalContent();

		Assert.IsFalse(session.ScriptNeedsAttention, "The Script page is on screen, so the news is in front of the user.");

		_ = session.NavigateTo(ShellPageIds.Levels);

		_parts.Studios.Created[1].ChangeExternalContent();

		Assert.IsTrue(session.ScriptNeedsAttention, "The new studio speaks for the session too.");
	}

	[TestMethod]
	public async Task TheMessengerLetsGoOfTheSessionWhenItEnds()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);
		FakeStudio studio = _parts.Studios.Studios["Verdant Temple"];

		Assert.IsTrue(_parts.Messenger.IsRegistered<StudioContentChangedMessage>(session));

		Assert.IsTrue(await _parts.Shell.CloseSessionAsync(session));

		Assert.IsFalse(_parts.Messenger.IsRegistered<StudioContentChangedMessage>(session), "A strong messenger would keep the ended session alive.");

		studio.ChangeExternalContent();

		Assert.IsFalse(session.ScriptNeedsAttention);
	}
}
