using TombIDE.Core.Settings;

namespace TombIDE.Core.Tests.Settings;

/// <summary>
/// The choice "Text rendering" has one store, <c>IdeSettings.json</c> (decision 171): the new shell and the WinForms shell both read and write it, and a value that only the old WinForms
/// configuration held moves over once. Every test works in a folder of its own below the temporary folder; none touches the configuration of the user.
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
		TextRenderingSetting setting = TextRenderingSetting.ReadAtStartup(new IdeSettingsStore(_folder));

		Assert.IsNull(setting.Name);
		Assert.IsFalse(setting.SettledLegacy);
		Assert.IsFalse(File.Exists(Path.Combine(_folder, IdeSettingsStore.FileName)), "Reading the choice never creates the file.");
	}

	[TestMethod]
	public async Task AChoiceThatOneShellSaved_IsReadByTheOther()
	{
		var newShell = TextRenderingSetting.ReadAtStartup(new IdeSettingsStore(_folder));

		await newShell.SaveAsync("SmoothInScriptEditor");

		TextRenderingSetting oldShell = TextRenderingSetting.ReadAtStartup(new IdeSettingsStore(_folder), legacyName: null);

		Assert.AreEqual("SmoothInScriptEditor", oldShell.Name);

		await oldShell.SaveAsync("Smooth");

		Assert.AreEqual("Smooth", oldShell.Name);
		Assert.AreEqual("Smooth", TextRenderingSetting.ReadAtStartup(new IdeSettingsStore(_folder)).Name, "The next start of the other shell sees the choice that was made last.");
	}

	[TestMethod]
	public async Task AChoiceOnlyTheOldShellHad_MovesOverOnce_AndTheOldFieldIsSettled()
	{
		TextRenderingSetting first = TextRenderingSetting.ReadAtStartup(new IdeSettingsStore(_folder), legacyName: "Smooth");

		Assert.AreEqual("Smooth", first.Name);
		Assert.IsTrue(first.SettledLegacy, "The caller may clear the old field.");
		Assert.AreEqual("Smooth", (await new IdeSettingsStore(_folder).LoadAsync()).TextRendering, "The settings hold the choice now.");

		// The user changes it in the new shell. A later start of the old shell still offers its stale field, which must not win.
		await first.SaveAsync("Aliased");

		TextRenderingSetting second = TextRenderingSetting.ReadAtStartup(new IdeSettingsStore(_folder), legacyName: "Smooth");

		Assert.AreEqual("Aliased", second.Name, "The old field is not read once the settings hold a choice.");
		Assert.IsTrue(second.SettledLegacy);
	}

	[TestMethod]
	public async Task AnOldChoice_DoesNotReplaceAChoiceOfTheSettings_AndKeepsTheOtherSettings()
	{
		var settings = new IdeSettingsStore(_folder);

		_ = await settings.UpdateAsync(static current => current with { TextRendering = "Smooth", VsCodePath = "code" });

		TextRenderingSetting setting = TextRenderingSetting.ReadAtStartup(new IdeSettingsStore(_folder), legacyName: "SmoothInScriptEditor");

		Assert.AreEqual("Smooth", setting.Name);
		Assert.AreEqual("code", (await settings.LoadAsync()).VsCodePath);
	}

	[TestMethod]
	public async Task TheMove_KeepsTheOtherSettings()
	{
		var settings = new IdeSettingsStore(_folder);

		_ = await settings.UpdateAsync(static current => current with { ColorTheme = "darkui.classic" });

		_ = TextRenderingSetting.ReadAtStartup(settings, legacyName: "Smooth");

		IdeSettings stored = await settings.LoadAsync();

		Assert.AreEqual("Smooth", stored.TextRendering);
		Assert.AreEqual("darkui.classic", stored.ColorTheme);
	}

	[TestMethod]
	public void ABlankOldName_MovesNothing()
	{
		TextRenderingSetting setting = TextRenderingSetting.ReadAtStartup(new IdeSettingsStore(_folder), legacyName: " ");

		Assert.IsNull(setting.Name);
		Assert.IsFalse(File.Exists(Path.Combine(_folder, IdeSettingsStore.FileName)));
	}

	[TestMethod]
	public void WhenTheSettingsCannotBeWrittenNow_TheOldChoiceStaysInUse_AndTheMoveIsNotSettled()
	{
		// A file where the folder should be: the settings can be neither read as a file nor written.
		string blocked = Path.Combine(_folder, "blocked");

		File.WriteAllText(blocked, "not a folder");

		TextRenderingSetting setting = TextRenderingSetting.ReadAtStartup(new IdeSettingsStore(blocked), legacyName: "Smooth");

		Assert.AreEqual("Smooth", setting.Name, "The user keeps the look they had for this run.");
		Assert.IsFalse(setting.SettledLegacy, "The old field is kept, so the move is tried again at the next start.");
	}
}
