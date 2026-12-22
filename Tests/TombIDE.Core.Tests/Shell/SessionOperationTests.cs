using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Shell;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// An operation on a project that no page runs, such as an engine update of an agent: the project is busy until it ends, as it is while a page runs one.
/// </summary>
[TestClass]
public class SessionOperationTests
{
	[TestMethod]
	public async Task AProjectWithAnOperationIsNotClosedRenamedOrBuilt_AndIsFreeAfterwards()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		ProjectSessionViewModel session = await parts.OpenAsync("Verdant Temple");
		var levels = (LevelManagerPageViewModel)(session.CurrentPage ?? throw new AssertFailedException("No page."));

		await levels.Loaded;

		using (session.BeginOperation("Update Engine"))
		{
			Assert.IsTrue(session.HasOperation);
			Assert.IsFalse(session.CanLeaveCurrentPage);
			Assert.AreEqual("Update Engine", session.BusyTitle);
			_ = Assert.ThrowsException<InvalidOperationException>(() => session.BeginOperation("Publish"));

			await levels.Build.RebuildAllAsync();

			Assert.AreEqual(0, parts.Builder.Requests.Count, "No level is built into the folder that the operation changes.");
			Assert.IsFalse(await parts.Shell.CloseSessionAsync(session));
			CollectionAssert.Contains(parts.Shell.Sessions, session);
		}

		Assert.IsFalse(session.HasOperation);
		Assert.IsTrue(session.CanLeaveCurrentPage);
		Assert.IsTrue(await parts.Shell.CloseSessionAsync(session));
	}
}
