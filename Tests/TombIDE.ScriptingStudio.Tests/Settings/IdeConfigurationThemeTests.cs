using System.IO;
using System.Text;
using TombIDE.Shared;

namespace TombIDE.ScriptingStudio.Tests.Settings;

/// <summary>
/// The WinForms TombIDE keeps the id of the color theme in <c>TombIDEConfiguration.xml</c> (R9 plan, slice I2), next to its other settings.
/// </summary>
[TestClass]
public class IdeConfigurationThemeTests
{
	[TestMethod]
	public void TheColorTheme_IsEmptyByDefault_SoTheStudioStartsOnDark()
		=> Assert.AreEqual(string.Empty, new IDEConfiguration().ColorTheme);

	[TestMethod]
	public void TheColorTheme_SurvivesASaveAndALoad()
	{
		using var stream = new MemoryStream();

		new IDEConfiguration { ColorTheme = "user.midnight", Start_OpenMaximized = true }.Save(stream);

		stream.Position = 0;

		IDEConfiguration loaded = IDEConfiguration.Load(stream);

		Assert.AreEqual("user.midnight", loaded.ColorTheme);
		Assert.IsTrue(loaded.Start_OpenMaximized, "The other settings of the file are kept.");
	}

	[TestMethod]
	public void TheTextRendering_IsEmptyByDefault_AndSurvivesASaveAndALoad()
	{
		Assert.AreEqual(string.Empty, new IDEConfiguration().TextRendering);

		using var stream = new MemoryStream();

		new IDEConfiguration { TextRendering = "Smooth", ColorTheme = "darkui.classic" }.Save(stream);

		stream.Position = 0;

		IDEConfiguration loaded = IDEConfiguration.Load(stream);

		Assert.AreEqual("Smooth", loaded.TextRendering);
		Assert.AreEqual("darkui.classic", loaded.ColorTheme);
	}

	[TestMethod]
	public void AFileOfAnOlderVersion_WithoutTheElement_LoadsWithTheDefault()
	{
		const string Old = "<?xml version=\"1.0\" encoding=\"utf-8\"?><IDEConfiguration><Start_OpenMaximized>true</Start_OpenMaximized></IDEConfiguration>";

		using var stream = new MemoryStream(Encoding.UTF8.GetBytes(Old));

		IDEConfiguration loaded = IDEConfiguration.Load(stream);

		Assert.AreEqual(string.Empty, loaded.ColorTheme);
		Assert.AreEqual(string.Empty, loaded.TextRendering);
		Assert.IsTrue(loaded.Start_OpenMaximized);
	}
}
