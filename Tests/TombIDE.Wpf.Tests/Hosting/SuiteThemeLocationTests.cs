using TombIDE.Core.Hosting;
using TombIDE.Wpf.Hosting;
using TombLib.Theming.Wpf;

namespace TombIDE.Wpf.Tests.Hosting;

/// <summary>
/// Where the new TombIDE reads the suite theme (owner decision 58): the file of the program folder, which the tools beside it share, unless its configuration folder was named,
/// which keeps a file of its own so a test or a second instance never changes the theme of the installed tools.
/// </summary>
[TestClass]
public class SuiteThemeLocationTests
{
	private const string ProgramDirectory = @"C:\Tools\TombEditor";

	[TestMethod]
	public void TheDefaultConfigurationFolder_SharesTheFileOfTheProgramFolder()
	{
		SuiteThemeOptions suite = Program.CreateSuiteTheme(CreateEnvironment(ConfigFolder.DefaultFolder(), configSwitch: null));

		Assert.AreEqual(Path.Combine(ProgramDirectory, "Configs", SuiteThemeOptions.FileName), suite.FilePath);
		Assert.AreEqual(SuiteThemeOptions.TombIDE, suite.AppName);
	}

	[TestMethod]
	public void ANamedConfigurationFolder_KeepsAFileOfItsOwn()
	{
		const string Named = @"D:\Isolated\TombIDE";

		SuiteThemeOptions suite = Program.CreateSuiteTheme(CreateEnvironment(Named, configSwitch: Named));

		Assert.AreEqual(Path.Combine(Named, SuiteThemeOptions.FileName), suite.FilePath);
		Assert.AreEqual(SuiteThemeOptions.TombIDE, suite.AppName);
	}

	private static AppEnvironment CreateEnvironment(string configDirectory, string? configSwitch)
		=> new(ProgramDirectory, Path.Combine(ProgramDirectory, "TombIDE.Wpf.exe"), configDirectory, configSwitch, "test");
}
