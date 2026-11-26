using TombIDE.Fixtures;
using TombIDE.Shared;
using TombIDE.Shared.NewStructure.Implementations;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombIDE.Characterization.Tests.Projects;

/// <summary>
/// How the legacy code encodes and decodes the paths of a V1 <c>.trproj</c> (<c>LegacyTrprojFile.EncodeProjectPaths</c> and <c>DecodeProjectPaths</c>): the project
/// folder is a text prefix that is replaced by <c>$(ProjectDirectory)</c>, with no check for a separator after it, and every occurrence of it is replaced. Decoding is the
/// exact reverse, so the encoding of a folder that only starts like the project folder is a key that is followed by text. The reader of the rewrite must decode these files the
/// same way (the checkpoint review of phases 0 and 1, finding 1).
/// </summary>
[TestClass]
public class LegacyPathEncodingTests
{
	[TestMethod]
	public void AFolderThatOnlyStartsLikeTheProjectFolderIsEncodedAsTheKeyFollowedByText()
	{
		using var workspace = new FixtureWorkspace();
		string project = workspace.PathOf(FixtureProjects.DefaultName);
		string[] folders = [project + @"2\Levels\Sibling", project + @" Assets\Cave", project + @"\Levels\Inside"];

		(string text, LegacyTrprojFile decoded) = WriteAndRead(project, folders);

		StringAssert.Contains(text, @"<FolderPath>$(ProjectDirectory)2\Levels\Sibling</FolderPath>");
		StringAssert.Contains(text, @"<FolderPath>$(ProjectDirectory) Assets\Cave</FolderPath>");
		StringAssert.Contains(text, @"<FolderPath>$(ProjectDirectory)\Levels\Inside</FolderPath>");

		// Decoding replaces the key by the project folder and nothing else, so the folders come back as they were.
		CollectionAssert.AreEqual(folders, decoded.Levels.Select(static level => level.FolderPath).ToArray());
	}

	[TestMethod]
	public void EveryOccurrenceOfTheProjectFolderInAValueIsEncodedAndDecoded()
	{
		// Not a path that a project can have (it has a drive letter in the middle), but the legacy code does not look: it replaces all occurrences.
		using var workspace = new FixtureWorkspace();
		string project = workspace.PathOf(FixtureProjects.DefaultName);
		string[] folders = [project + @"\Nested\" + project];

		(string text, LegacyTrprojFile decoded) = WriteAndRead(project, folders);

		StringAssert.Contains(text, @"<FolderPath>$(ProjectDirectory)\Nested\$(ProjectDirectory)</FolderPath>");
		CollectionAssert.AreEqual(folders, decoded.Levels.Select(static level => level.FolderPath).ToArray());
	}

	private static (string Text, LegacyTrprojFile Decoded) WriteAndRead(string project, string[] levelFolders)
	{
		Directory.CreateDirectory(project);

		string path = Path.Combine(project, "tomb4.trproj");

		var trproj = new LegacyTrprojFile
		{
			Name = FixtureProjects.DefaultName,
			GameVersion = TRVersion.Game.TR4,
			LevelsPath = project + @"\Levels",
			ScriptPath = project + @"\Script",
			LaunchFilePath = project + @"\PLAY.exe",
			Levels = [.. levelFolders.Select(static (folder, index) => new LegacyProjectLevel { Name = "Level " + index, FolderPath = folder })]
		};

		trproj.WriteToFile(path);

		string text = File.ReadAllText(path);

		// What the legacy reader does with the file, without the side effects of FromLegacy (it writes a project.trlvl into every level folder).
		var decoded = XmlUtils.ReadXmlFile<LegacyTrprojFile>(path);

		decoded.DecodeProjectPaths(path);

		return (text, decoded);
	}
}
