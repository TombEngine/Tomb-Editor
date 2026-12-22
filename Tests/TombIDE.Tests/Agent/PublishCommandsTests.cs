using System.IO.Compression;
using TombIDE.Agent;
using TombIDE.Core.Tests.Shell;
using TombIDE.Fixtures;
using TombIDE.ScriptingStudio.Agent;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Tests.Agent;

/// <summary>
/// The commands of an agent that make the release archive: the plan is what the archive then holds, and an archive that is there is replaced only when the command says so.
/// </summary>
[TestClass]
public class PublishCommandsTests
{
	[TestMethod]
	public async Task TheArchiveHoldsWhatThePlanLists_AndIsReplacedOnlyWhenAsked()
	{
		using var parts = new ShellParts(static self => self.StandardPages());
		using var runner = new AgentCommandRunner(new PublishCommands(parts.Shell, parts.Publisher, parts.StatusBar, parts.Text));

		FixtureProject fixture = parts.Workspace.CreateProject(EngineIds.Ten, name: "Verdant Temple");

		FixtureContent.AddGameFiles(fixture);
		_ = FixtureProjects.WriteText(fixture.Root, "Engine/Data/moss_garden.ten", "level");
		_ = await parts.Shell.OpenProjectAsync(fixture.TrprojPath);

		PublishPlanResult plan = await runner.ReadAsync<PublishPlanResult>(AgentCommandIds.GetPublishPlan, new ProjectArguments());

		Assert.IsTrue(plan.CanPublish, plan.Problem);
		Assert.IsFalse(plan.ArchiveExists);
		Assert.AreEqual(1, plan.CompiledLevelCount);
		Assert.AreEqual(plan.FileCount, plan.Entries.Sum(static entry => entry.FileCount));
		Assert.AreEqual(plan.TotalBytes, plan.Entries.Sum(static entry => entry.Bytes));
		Assert.IsFalse(File.Exists(plan.SuggestedArchiveFile), "A plan writes nothing.");

		PublishAnswer published = await runner.ReadAsync<PublishAnswer>(AgentCommandIds.PublishProject, new PublishArguments(ReadmeText: "Have fun."));

		Assert.AreEqual(plan.SuggestedArchiveFile, published.ArchiveFile);
		Assert.IsTrue(published.HasReadme);
		Assert.IsFalse(published.Replaced);

		using (ZipArchive archive = ZipFile.OpenRead(published.ArchiveFile))
		{
			Assert.AreEqual(plan.FileCount + 1, archive.Entries.Count, "The files of the plan and the README.");
			Assert.IsNotNull(archive.GetEntry("README.txt"));
		}

		StringAssert.Contains(await runner.RefusedAsync(AgentCommandIds.PublishProject, new PublishArguments()), "overwrite");

		PublishAnswer replaced = await runner.ReadAsync<PublishAnswer>(AgentCommandIds.PublishProject, new PublishArguments(Overwrite: true));

		Assert.IsTrue(replaced.Replaced);
		Assert.IsFalse(replaced.HasReadme);

		StringAssert.Contains(await runner.RefusedAsync(AgentCommandIds.PublishProject, new PublishArguments(Path.Combine(fixture.Root, "game.rar"))), ".zip");
		StringAssert.Contains(await runner.RefusedAsync(AgentCommandIds.PublishProject, new PublishArguments(Path.Combine(fixture.Root, "none", "game.zip"))), "does not exist");
		StringAssert.Contains(await runner.RefusedAsync(AgentCommandIds.PublishProject, new PublishArguments("game.zip")), "full path");
	}
}
