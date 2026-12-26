using TombIDE.Agent;
using TombIDE.Core.Tests.GamePage;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.Game;
using TombIDE.ScriptingStudio.Agent;
using TombIDE.Tests.Infrastructure;
using TombLib.AgentNotes;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Tests.Agent;

/// <summary>
/// The answer about a project hands over the notes that the user wrote for agents, with the path of their file, and an agent does not close a project over them.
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

	[TestMethod]
	public void AProjectIsNotClosedOverNotesThatWaitForAChoice()
	{
		using var harness = new GamePageHarness();
		var dispatcher = new ManualDispatcher();

		harness.Parts.GameDispatcher.Inner = dispatcher;

		WpfTestHost.Run(() =>
		{
			GamePageViewModel page = WpfTestHost.Await(harness.OpenAsync(EngineIds.Trng, "Sunken Vault"));
			ShellParts parts = harness.Parts;
			using var runner = new AgentCommandRunner(new ProjectCommands(parts.Shell, null!, null!, null!, null!, null!, null!, null!));
			string file = Path.Combine(harness.Project.Root, "AGENTS.md");

			page.Notes.Document.Text = "Mine.";
			File.WriteAllText(file, "From something else.");

			StringAssert.Contains(WpfTestHost.Await(runner.RefusedAsync(AgentCommandIds.CloseProject, new ProjectArguments())), "notes on its Game page");
			Assert.AreEqual(0, parts.Prompts.Choices.Count, "An agent brings no question to the screen.");
			Assert.AreEqual("Mine.", page.Notes.Document.Text);

			page.Notes.Document.KeepText();

			_ = WpfTestHost.Await(runner.ReadAsync<CloseProjectResult>(AgentCommandIds.CloseProject, new ProjectArguments()));

			Assert.AreEqual("Mine.", File.ReadAllText(file), "What waits a moment to be written is written first.");
			Assert.AreEqual(0, parts.Shell.Sessions.Count);
		});
	}

	private static AgentNotesAnswer Read(GamePageHarness harness)
		=> WpfTestHost.Await(ProjectCommands.DescribeAsync(harness.Session, CancellationToken.None)).Notes;
}
