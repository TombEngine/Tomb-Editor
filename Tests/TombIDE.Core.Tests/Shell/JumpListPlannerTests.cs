using TombIDE.Core.Recents;
using TombIDE.Presentation.Shell;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// The entries of the taskbar jump list (plan step 4.1): the recent projects by project name, the project opened last first, and only the projects that are there.
/// </summary>
[TestClass]
public class JumpListPlannerTests
{
	private static readonly DateTime s_now = new(2026, 11, 27, 12, 0, 0, DateTimeKind.Utc);

	private static RecentProject Recent(string folder, DateTime? opened = null)
		=> new(Path.Combine(@"C:\Projects", folder, folder + ".trproj"), opened);

	private static string? NameFromFolder(string file)
		=> Path.GetFileName(Path.GetDirectoryName(file)) + " Name";

	[TestMethod]
	public void TheProjectsAreNamedByTheirProjectName()
	{
		JumpListEntry[] entries = [.. JumpListPlanner.Plan([Recent("Alpha")], NameFromFolder, static _ => true)];

		Assert.AreEqual(1, entries.Length);
		Assert.AreEqual("Alpha Name", entries[0].Title);
		Assert.AreEqual(@"C:\Projects\Alpha", entries[0].Description);
		Assert.AreEqual(@"C:\Projects\Alpha\Alpha.trproj", entries[0].ProjectFile);
	}

	[TestMethod]
	public void AProjectWhoseNameCannotBeReadIsNamedByItsFile()
	{
		JumpListEntry entry = JumpListPlanner.Plan([Recent("Alpha")], static _ => null, static _ => true).Single();

		Assert.AreEqual("Alpha", entry.Title);
	}

	[TestMethod]
	public void TheProjectOpenedLastComesFirstAndTheOnesNeverOpenedFollowInListOrder()
	{
		RecentProject[] recents =
		[
			Recent("Never One"),
			Recent("Old", s_now.AddDays(-5)),
			Recent("Never Two"),
			Recent("New", s_now)
		];

		string[] titles = [.. JumpListPlanner.Plan(recents, NameFromFolder, static _ => true).Select(static entry => entry.Title)];

		CollectionAssert.AreEqual(new[] { "New Name", "Old Name", "Never One Name", "Never Two Name" }, titles);
	}

	[TestMethod]
	public void AProjectWhoseFileIsGoneIsLeftOut()
	{
		RecentProject[] recents = [Recent("Here"), Recent("Gone")];

		JumpListEntry[] entries = [.. JumpListPlanner.Plan(recents, NameFromFolder, static file => file.Contains("Here", StringComparison.Ordinal))];

		Assert.AreEqual(1, entries.Length);
		Assert.AreEqual("Here Name", entries[0].Title);
	}

	[TestMethod]
	public void TheListHoldsTenEntriesAtMost()
	{
		RecentProject[] recents = [.. Enumerable.Range(0, 25).Select(index => Recent("P" + index, s_now.AddMinutes(index)))];

		JumpListEntry[] entries = [.. JumpListPlanner.Plan(recents, NameFromFolder, static _ => true)];

		Assert.AreEqual(JumpListPlanner.MaxEntries, entries.Length);
		Assert.AreEqual("P24 Name", entries[0].Title);
	}
}
