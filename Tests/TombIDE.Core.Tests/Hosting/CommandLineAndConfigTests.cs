using TombIDE.Core.Hosting;
using TombLib.Utils;

namespace TombIDE.Core.Tests.Hosting;

/// <summary>
/// The command line of the IDE and the configuration folder: a project file is the first file, the switches work in both forms, and the folder
/// of the old IDE is never used.
/// </summary>
[TestClass]
public class CommandLineAndConfigTests
{
	private static readonly string s_program = Path.Combine(Path.GetTempPath(), "tide-program");

	[TestMethod]
	public void NoArgumentsIsANormalStart()
	{
		CommandLineOptions options = CommandLineOptions.Parse([]);

		Assert.IsFalse(options.IsAgentRelay);
		Assert.IsNull(options.ConfigDirectory);
		Assert.IsNull(options.WaitFor);
		Assert.AreEqual(0, options.Files.Count);
	}

	[TestMethod]
	public void AProjectFileIsTheFirstFile()
	{
		CommandLineOptions options = CommandLineOptions.Parse([@"C:\Projects\My Game\My Game.trproj", "second.trproj"]);

		CollectionAssert.AreEqual(new[] { @"C:\Projects\My Game\My Game.trproj", "second.trproj" }, options.Files.ToArray());
	}

	[TestMethod]
	public void TheSwitchesWorkInBothFormsInAnyOrderAndAnyCase()
	{
		CommandLineOptions separate = CommandLineOptions.Parse(["game.trproj", "--CONFIG-DIR", @"C:\Config Folder", "--mcp-relay"]);
		CommandLineOptions joined = CommandLineOptions.Parse(["--config-dir=C:\\Other", "game.trproj"]);

		Assert.AreEqual(@"C:\Config Folder", separate.ConfigDirectory);
		Assert.IsTrue(separate.IsAgentRelay);
		CollectionAssert.AreEqual(new[] { "game.trproj" }, separate.Files.ToArray());
		Assert.AreEqual(@"C:\Other", joined.ConfigDirectory);
		CollectionAssert.AreEqual(new[] { "game.trproj" }, joined.Files.ToArray());
	}

	[TestMethod]
	public void TheSwitchThatLeavesTheExtensionsOutIsNoFile()
	{
		CommandLineOptions options = CommandLineOptions.Parse(["--No-Extensions", "game.trproj"]);

		Assert.IsTrue(options.NoExtensions);
		CollectionAssert.AreEqual(new[] { "game.trproj" }, options.Files.ToArray());
		Assert.IsFalse(CommandLineOptions.Parse(["game.trproj"]).NoExtensions);
	}

	[TestMethod]
	public void TheFolderOfAnExtensionIsNoFile_AndIsNotHandedOver()
	{
		string[] args = ["--extension", "Backup", "game.trproj", "--extension=Other"];
		CommandLineOptions options = CommandLineOptions.Parse(args);

		CollectionAssert.AreEqual(new[] { "Backup", "Other" }, options.Extensions.ToArray());
		CollectionAssert.AreEqual(new[] { "game.trproj" }, options.Files.ToArray());
		Assert.AreEqual(1, IdeInstance.HandOverArguments(args).Count);
		Assert.AreEqual(string.Empty, CommandLineOptions.Parse(["--extension"]).Extensions.Single());
	}

	[TestMethod]
	public void ASwitchWithoutAValueNamesNothingAndIsNotAFile()
	{
		CommandLineOptions options = CommandLineOptions.Parse(["--config-dir"]);

		Assert.IsNull(options.ConfigDirectory);
		Assert.AreEqual(0, options.Files.Count);
	}

	[TestMethod]
	public void TheProcessToWaitForIsReadWithItsStartTime()
	{
		DateTime start = new(2026, 11, 27, 8, 30, 0, DateTimeKind.Utc);
		string value = CommandLineOptions.FormatWaitValue(4242, start);

		CommandLineOptions with = CommandLineOptions.Parse(["--wait-for-exit", value, "game.trproj"]);
		CommandLineOptions without = CommandLineOptions.Parse(["--wait-for-exit", "77"]);

		Assert.AreEqual(new ProcessToWaitFor(4242, start), with.WaitFor);
		CollectionAssert.AreEqual(new[] { "game.trproj" }, with.Files.ToArray());
		Assert.AreEqual(new ProcessToWaitFor(77, null), without.WaitFor);
		Assert.IsNull(CommandLineOptions.Parse(["--wait-for-exit", "not a number"]).WaitFor);
	}

	[TestMethod]
	public void TheCommandLineOutranksTheEnvironmentAndTheEnvironmentOutranksTheDefault()
	{
		string fromSwitch = Path.Combine(Path.GetTempPath(), "from-switch");
		string fromEnvironment = Path.Combine(Path.GetTempPath(), "from-environment");
		string fallback = Path.Combine(Path.GetTempPath(), "fallback");

		Assert.AreEqual(fromSwitch, ConfigFolder.Resolve(fromSwitch, s_program, _ => fromEnvironment, fallback));
		Assert.AreEqual(fromEnvironment, ConfigFolder.Resolve(null, s_program, name => name == ConfigFolder.EnvironmentVariable ? fromEnvironment : null, fallback));
		Assert.AreEqual(fromEnvironment, ConfigFolder.Resolve(null, s_program, name => name == ConfigFolder.LegacyEnvironmentVariable ? fromEnvironment : null, fallback), "The former name still works.");
		Assert.AreEqual(fromEnvironment, ConfigFolder.Resolve(null, s_program, name => name == ConfigFolder.EnvironmentVariable ? fromEnvironment : fromSwitch, fallback), "The new name outranks the former one.");
		Assert.AreEqual(fallback, ConfigFolder.Resolve(null, s_program, _ => null, fallback));
		Assert.AreEqual(fallback, ConfigFolder.Resolve("  ", s_program, _ => " ", fallback), "A blank value names nothing.");
	}

	[TestMethod]
	public void TheDefaultFolderIsTheFolderOfTombIdeInTheUserDataOfTheSuiteAndNeverBelowTheProgram()
	{
		string folder = ConfigFolder.DefaultFolder();

		Assert.AreEqual(SuiteUserData.GetToolFolder(SuiteUserData.TombIDE), folder);
		StringAssert.EndsWith(folder, Path.Combine("TombEditor", "TombIDE"));
		Assert.AreEqual(folder, ConfigFolder.Resolve(null, s_program, _ => null));
	}

	[TestMethod]
	[DataRow("Configs")]
	[DataRow("configs")]
	[DataRow("Configs\\")]
	[DataRow("..\\tide-program\\Configs")]
	public void TheConfigFolderOfTheOldIdeIsRefusedWhateverWayItIsNamed(string relative)
	{
		string named = Path.Combine(s_program, relative);

		Assert.ThrowsException<ConfigFolderException>(() => ConfigFolder.Resolve(named, s_program, _ => null, "unused"));
		Assert.ThrowsException<ConfigFolderException>(() => ConfigFolder.Resolve(null, s_program, _ => named, "unused"));
	}

	[TestMethod]
	public void AFolderBesideOrBelowTheOldOneIsFine()
	{
		Assert.IsFalse(ConfigFolder.IsLegacyFolder(Path.Combine(s_program, "Configs", "WpfPreview"), s_program));
		Assert.IsFalse(ConfigFolder.IsLegacyFolder(Path.Combine(s_program, "ConfigsWpf"), s_program));
		Assert.IsFalse(ConfigFolder.IsLegacyFolder(s_program, s_program));
	}
}
