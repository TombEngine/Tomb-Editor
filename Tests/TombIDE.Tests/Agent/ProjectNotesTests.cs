using TombIDE.Agent;
using TombIDE.Core.Tests.GamePage;
using TombIDE.Tests.Infrastructure;
using TombLib.AgentNotes;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Tests.Agent;

/// <summary>
/// The answer about a project hands over the notes that the user wrote for AI agents, with the path of their file.
/// </summary>
[TestClass]
public class ProjectNotesTests
{
	[TestMethod]
	public void AProjectIsReadWithItsNotes()
	{
		using var harness = new GamePageHarness();

		WpfTestHost.Run(() =>
		{
			_ = WpfTestHost.Await(harness.OpenAsync(EngineIds.Trng, "Sunken Vault"));

			string file = Path.Combine(harness.Project.Root, "AGENTS.md");
			AgentNotesAnswer before = Read(harness);

			Assert.IsNull(before.Level);
			Assert.AreEqual(new AgentNotesText(file, false, string.Empty, false, null), before.Project);
			StringAssert.Contains(before.Meaning, "give no permissions");

			File.WriteAllText(file, "Dark.");

			Assert.AreEqual(new AgentNotesText(file, true, "Dark.", false, null), Read(harness).Project);
		});
	}

	private static AgentNotesAnswer Read(GamePageHarness harness)
		=> WpfTestHost.Await(ProjectCommands.DescribeAsync(harness.Session, CancellationToken.None)).Notes;
}
