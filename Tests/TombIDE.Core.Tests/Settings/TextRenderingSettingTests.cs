using TombIDE.Core.Settings;

namespace TombIDE.Core.Tests.Settings;

/// <summary>
/// The choice "Text rendering" has one store, <c>IdeSettings.json</c> (decision 171). Every test works in a folder of its own below the temporary folder; none touches the configuration of the user.
/// </summary>
[TestClass]
public class TextRenderingSettingTests
{
	private string _folder = string.Empty;

	[TestInitialize]
	public void CreateFolder()
		=> _folder = Directory.CreateTempSubdirectory("tide-text-rendering-").FullName;

	[TestCleanup]
	public void DeleteFolder()
		=> Directory.Delete(_folder, recursive: true);

	[TestMethod]
	public void WithoutAChoice_TheNameIsNull_AndNothingIsWritten()
	{
		var setting = new TextRenderingSetting(new IdeSettingsStore(_folder), null);

		Assert.IsNull(setting.Name);
		Assert.IsFalse(File.Exists(Path.Combine(_folder, IdeSettingsStore.FileName)), "Creating the setting never creates the file.");
	}

	[TestMethod]
	public async Task ASavedChoice_IsTheNameNow_AndTheNextStartReadsIt()
	{
		var setting = new TextRenderingSetting(new IdeSettingsStore(_folder), null);

		await setting.SaveAsync("SmoothInScriptEditor");

		Assert.AreEqual("SmoothInScriptEditor", setting.Name);
		Assert.AreEqual("SmoothInScriptEditor", (await new IdeSettingsStore(_folder).LoadAsync()).TextRendering);
	}

	[TestMethod]
	public async Task TheChoice_KeepsTheOtherSettings()
	{
		var settings = new IdeSettingsStore(_folder);

		_ = await settings.UpdateAsync(static current => current with { ColorTheme = "darkui.classic", VsCodePath = "code" });

		await new TextRenderingSetting(settings, null).SaveAsync("Smooth");

		IdeSettings stored = await settings.LoadAsync();

		Assert.AreEqual("Smooth", stored.TextRendering);
		Assert.AreEqual("darkui.classic", stored.ColorTheme);
		Assert.AreEqual("code", stored.VsCodePath);
	}
}
