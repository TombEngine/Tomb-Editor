using System.Security.Cryptography;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Support;

/// <summary>
/// The fixture projects that the tests run over. A scenario key is an engine id, or an engine id and a layout variant separated by a colon
/// (<c>trle:custom-script-folder</c>). The same keys are the keys of the expected-results files. This is the same convention as in the characterization tests
/// of the legacy code, so that both read the same files.
/// </summary>
internal static class Scenarios
{
	public static string EngineOf(string key)
		=> key.Split(':')[0];

	public static FixtureOptions OptionsOf(string key)
	{
		if (!key.Contains(':'))
			return new FixtureOptions();

		return key.Split(':')[1] switch
		{
			"custom-script-folder" => new FixtureOptions { CustomScriptFolder = "Custom Scripts" },
			"legacy-structure" => new FixtureOptions { LegacyStructure = true },
			"legacy-executable" => new FixtureOptions { LegacyExecutableName = true },
			"ten-without-bin" => new FixtureOptions { TenWithoutBin = true },
			"maps-folder" => new FixtureOptions { LevelsFolderName = "maps" },
			_ => throw new ArgumentOutOfRangeException(nameof(key), key, "Unknown variant.")
		};
	}

	public static FixtureProject Create(FixtureWorkspace workspace, string key)
		=> workspace.CreateProject(EngineOf(key), OptionsOf(key));

	/// <summary>
	/// The fixture project of a scenario, with the V1 project file that the legacy code wrote (the golden file of the scenario) in place of the one that the fixture generates.
	/// </summary>
	public static FixtureProject CreateFromGolden(FixtureWorkspace workspace, string key)
	{
		FixtureProject fixture = Create(workspace, key);

		File.WriteAllText(fixture.TrprojPath, GoldenFiles.Read(GoldenFiles.FileNameOf(key), workspace.Root));

		return fixture;
	}

	/// <summary>
	/// The paths of all files and folders below a folder, relative to it, so that a test can show that something did not write.
	/// </summary>
	public static string[] Snapshot(string root)
		=> [.. Directory.EnumerateFileSystemEntries(root, "*", SearchOption.AllDirectories).Select(path => Path.GetRelativePath(root, path) + "|" + (File.Exists(path) ? new FileInfo(path).LastWriteTimeUtc.Ticks + "|" + new FileInfo(path).Length : string.Empty)).Order(StringComparer.Ordinal)];

	/// <summary>
	/// The paths of all files and folders below a folder, relative to it, with a hash of what each file holds: the files that were written back with the bytes they had are as they were,
	/// which the times of <see cref="Snapshot"/> do not say.
	/// </summary>
	public static string[] Contents(string root)
		=> [.. Directory.EnumerateFileSystemEntries(root, "*", SearchOption.AllDirectories).Select(path => Path.GetRelativePath(root, path) + "|" + (File.Exists(path) ? Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))) : string.Empty)).Order(StringComparer.Ordinal)];
}
