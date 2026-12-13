using TombIDE.Core.Hosting;
using TombIDE.Wpf.Hosting;
using TombLib.Theming.Wpf;
using TombLib.Utils;

namespace TombIDE.Wpf.Tests.Hosting;

/// <summary>
/// Where the new TombIDE reads the suite theme (owner decision 58): the file in the user data of the suite, which all the tools share, unless its configuration folder was named,
/// which keeps a file of its own so a test or a second instance never changes the theme of the installed tools.
/// </summary>
[TestClass]
public class SuiteThemeLocationTests
{
	private const string ProgramDirectory = @"C:\Tools\TombEditor";

	[TestMethod]
	public void TheDefaultConfigurationFolder_SharesTheFileOfTheSuite()
	{
		SuiteThemeOptions suite = Program.CreateSuiteTheme(CreateEnvironment(ConfigFolder.DefaultFolder(), configSwitch: null));

		Assert.AreEqual(SuiteUserData.SuiteThemeFile, suite.FilePath);
		Assert.AreEqual(SuiteThemeOptions.TombIDE, suite.AppName);
	}

	[TestMethod]
	public void TheDefaultConfigurationFolder_SharesTheUserThemesOfTheSuite_AndANamedOneKeepsItsOwn()
	{
		const string Named = @"D:\Isolated\TombIDE";

		Assert.AreEqual(SuiteUserData.ThemesFolder, Program.GetThemesFolder(CreateEnvironment(ConfigFolder.DefaultFolder(), configSwitch: null)));
		Assert.AreEqual(Path.Combine(Named, "Themes"), Program.GetThemesFolder(CreateEnvironment(Named, configSwitch: Named)));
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
