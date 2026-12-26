using TombIDE.Core.Projects;
using TombIDE.Core.Publish;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Publish;

/// <summary>
/// What the Publish page and the command of an agent share: the archive that is suggested, what is wrong with a path, and what a plan says about the levels and the README.
/// </summary>
[TestClass]
public class PublishArchivePathTests
{
	[TestMethod]
	public async Task ThePlanTellsTheCompiledLevelsAndWhetherThereIsAGameToShip()
	{
		using var workspace = new FixtureWorkspace();

		FixtureProject fixture = workspace.CreateProject(EngineIds.Ten, name: "Verdant Temple");

		FixtureContent.AddGameFiles(fixture);
		_ = FixtureProjects.WriteText(fixture.Root, "Engine/Data/moss_garden.ten", "level");

		Project project = Documents.ProjectOf(fixture);
		var publisher = new PublishService();
		PublishPlan plan = await publisher.PlanAsync(project);
		PublishEntry[] compiled = [.. plan.CompiledLevels(project)];

		Assert.IsTrue(plan.HasEngineFiles);
		Assert.AreEqual("Engine/Data/moss_garden.ten", compiled.Single().ArchivePath);
		Assert.IsFalse(new PublishPlan([.. plan.Entries.Where(static entry => !entry.ArchivePath.StartsWith("Engine/", StringComparison.Ordinal))]).HasEngineFiles, "A launcher alone is no game.");
		Assert.AreEqual(Path.Combine(project.Root, "Verdant_Temple.zip"), PublishArchivePath.Suggest(publisher, project));
	}

	[TestMethod]
	public void APathIsAZipFileInAFolderThatExists()
	{
		string folder = Path.GetTempPath();

		Assert.IsTrue(PublishArchivePath.Check(Path.Combine(folder, "game.ZIP")).IsValid);
		Assert.AreEqual(PublishPathProblem.Empty, PublishArchivePath.Check(" ").Problem);
		Assert.AreEqual(PublishPathProblem.NotZip, PublishArchivePath.Check(Path.Combine(folder, "game.rar")).Problem);

		PublishPathCheck missing = PublishArchivePath.Check(Path.Combine(folder, "no such folder", "game.zip"));

		Assert.AreEqual(PublishPathProblem.FolderMissing, missing.Problem);
		Assert.AreEqual(Path.Combine(folder, "no such folder"), missing.Folder);
	}

	[TestMethod]
	[DataRow(null, 0L)]
	[DataRow("  \r\n", 0L)]
	[DataRow("A\u00e9", 3L)]
	public void TheReadmeIsAsLongAsItsText_AndABlankOneIsNotWritten(string? text, long expected)
		=> Assert.AreEqual(expected, PublishRequest.ReadmeSize(text));
}
