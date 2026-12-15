using TombIDE.Core.Settings;

namespace TombIDE.Core.Tests.Settings;

/// <summary>
/// The rules of the sidebar shortcuts (plan step 4.3, [SHELL-SHORTCUTS]) and the settings file that keeps them.
/// </summary>
[TestClass]
public class SidebarShortcutRulesTests
{
	[TestMethod]
	public void TheDefaultsAreTheThreeToolsOfTheSuiteNextToTheIde()
	{
		IReadOnlyList<string> defaults = SidebarShortcutRules.GetDefaults(@"C:\TombIDE");

		CollectionAssert.AreEqual(new[] { @"C:\TombIDE\TombEditor.exe", @"C:\TombIDE\WadTool.exe", @"C:\TombIDE\SoundTool.exe" }, defaults.ToArray());
		CollectionAssert.AreEqual(defaults.ToArray(), SuiteTools.FromProgramDirectory(@"C:\TombIDE").Paths.ToArray());
	}

	[TestMethod]
	public void ADuplicateIsRejectedWithoutRegardToCaseOrDotSegments()
	{
		IReadOnlyList<string> list = [@"C:\Tools\A.exe"];

		Assert.IsFalse(SidebarShortcutRules.TryAdd(list, @"c:\tools\a.EXE", out IReadOnlyList<string> same));
		Assert.AreSame(list, same);
		Assert.IsFalse(SidebarShortcutRules.TryAdd(list, @"C:\Tools\..\Tools\A.exe", out _));
		Assert.IsTrue(SidebarShortcutRules.TryAdd(list, @"C:\Tools\B.exe", out IReadOnlyList<string> added));
		CollectionAssert.AreEqual(new[] { @"C:\Tools\A.exe", @"C:\Tools\B.exe" }, added.ToArray());
	}

	[TestMethod]
	public void RemoveAndMoveKeepTheRestInOrder()
	{
		IReadOnlyList<string> list = [@"C:\A.exe", @"C:\B.exe", @"C:\C.exe"];

		CollectionAssert.AreEqual(new[] { @"C:\A.exe", @"C:\C.exe" }, SidebarShortcutRules.Remove(list, @"c:\b.exe").ToArray());
		CollectionAssert.AreEqual(new[] { @"C:\C.exe", @"C:\A.exe", @"C:\B.exe" }, SidebarShortcutRules.Move(list, @"C:\C.exe", 0).ToArray());
		CollectionAssert.AreEqual(new[] { @"C:\B.exe", @"C:\C.exe", @"C:\A.exe" }, SidebarShortcutRules.Move(list, @"C:\A.exe", 99).ToArray(), "The place is clamped to the list.");
		Assert.AreSame(list, SidebarShortcutRules.Move(list, @"C:\Missing.exe", 0));
	}

	[TestMethod]
	public void ABatchFileAndAProgramWithoutAProductNameAreNamedByTheirFile()
	{
		Assert.AreEqual("Start (Batch File)", SidebarShortcutRules.GetDisplayName(@"C:\Nowhere\Start.bat"));
		Assert.IsFalse(string.IsNullOrWhiteSpace(SidebarShortcutRules.GetDisplayName(Path.Combine(Environment.SystemDirectory, "notepad.exe"))), "A program that exists is named by its product, or by its file.");
		Assert.AreEqual("Missing", SidebarShortcutRules.GetDisplayName(@"C:\Nowhere\Missing.exe"));
	}
}

/// <summary>
/// The settings file of the IDE.
/// </summary>
[TestClass]
public class IdeSettingsStoreTests
{
	private string _folder = string.Empty;

	[TestInitialize]
	public void Create()
		=> _folder = Path.Combine(Path.GetTempPath(), "tombide-settings", Guid.NewGuid().ToString("N"));

	[TestCleanup]
	public void Delete()
	{
		if (Directory.Exists(_folder))
			Directory.Delete(_folder, recursive: true);
	}

	[TestMethod]
	public async Task AMissingFileGivesTheDefaultsAndAChangeIsWrittenAndReadBack()
	{
		var store = new IdeSettingsStore(_folder);

		IdeSettings defaults = await store.LoadAsync();

		Assert.IsNull(defaults.VsCodePath);
		Assert.IsFalse(defaults.DoNotAskToInstallLuaExtension);
		Assert.IsNull(defaults.SidebarShortcuts, "Never changed: the sidebar shows the tools of the suite.");
		Assert.IsNull(defaults.BuildOutputHeight, "Never dragged: the Output pane has its default height.");

		_ = await store.UpdateAsync(static settings => settings with { VsCodePath = "code", DoNotAskToInstallLuaExtension = true, SidebarShortcuts = [@"C:\A.exe"], BuildOutputHeight = 312.5 });

		IdeSettings read = await new IdeSettingsStore(_folder).LoadAsync();

		Assert.AreEqual("code", read.VsCodePath);
		Assert.IsTrue(read.DoNotAskToInstallLuaExtension);
		CollectionAssert.AreEqual(new[] { @"C:\A.exe" }, read.SidebarShortcuts?.ToArray());
		Assert.AreEqual(312.5, read.BuildOutputHeight);
	}

	[TestMethod]
	public async Task AFileThatIsNotJsonIsSetAsideAndTheDefaultsApply()
	{
		Directory.CreateDirectory(_folder);
		File.WriteAllText(Path.Combine(_folder, IdeSettingsStore.FileName), "{ not json");

		IdeSettings settings = await new IdeSettingsStore(_folder).LoadAsync();

		Assert.IsNull(settings.VsCodePath);
		Assert.IsTrue(File.Exists(Path.Combine(_folder, IdeSettingsStore.FileName + ".corrupt")));
	}

	[TestMethod]
	public async Task AFileWithAValueOfTheWrongKindIsSetAsideLikeAFileThatIsNotJson()
	{
		Directory.CreateDirectory(_folder);
		File.WriteAllText(Path.Combine(_folder, IdeSettingsStore.FileName), "{ \"doNotAskToInstallLuaExtension\": \"yes\" }");

		IdeSettings settings = await new IdeSettingsStore(_folder).LoadAsync();

		Assert.IsFalse(settings.DoNotAskToInstallLuaExtension);
		Assert.IsTrue(File.Exists(Path.Combine(_folder, IdeSettingsStore.FileName + ".corrupt")));
	}

	[TestMethod]
	public async Task AChangeAfterAFileThatIsNotJsonWritesTheNewFileAndKeepsTheOldOne()
	{
		Directory.CreateDirectory(_folder);
		string file = Path.Combine(_folder, IdeSettingsStore.FileName);
		File.WriteAllText(file, "{ not json");

		IdeSettings updated = await new IdeSettingsStore(_folder).UpdateAsync(static settings => settings with { VsCodePath = "code" });

		Assert.AreEqual("code", updated.VsCodePath);
		Assert.AreEqual("{ not json", File.ReadAllText(file + ".corrupt"), "The file of the user is kept beside the new one.");
		Assert.AreEqual("code", (await new IdeSettingsStore(_folder).LoadAsync()).VsCodePath);
	}

	[TestMethod]
	public async Task AFileThatIsNotJsonAndCannotBeSetAsideRefusesAChangeWithAnIoExceptionAndIsKept()
	{
		Directory.CreateDirectory(_folder);
		string file = Path.Combine(_folder, IdeSettingsStore.FileName);
		File.WriteAllText(file, "{ not json");

		// A folder where the set-aside copy would go makes the move fail.
		Directory.CreateDirectory(file + ".corrupt");

		var store = new IdeSettingsStore(_folder);

		Assert.IsNull((await store.LoadAsync()).VsCodePath, "The defaults apply.");

		IOException exception = await Assert.ThrowsExceptionAsync<IOException>(() => store.UpdateAsync(static settings => settings with { VsCodePath = "code" }));

		Assert.IsNotNull(exception.InnerException, "The cause is kept inside.");
		Assert.AreEqual("{ not json", File.ReadAllText(file), "The file of the user is not written over.");
	}

	[TestMethod]
	public async Task AFileThatAnEditorSavedWithAByteOrderMarkIsRead()
	{
		Directory.CreateDirectory(_folder);
		File.WriteAllText(Path.Combine(_folder, IdeSettingsStore.FileName), "{ \"vsCodePath\": \"code\" }", new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

		Assert.AreEqual("code", (await new IdeSettingsStore(_folder).LoadAsync()).VsCodePath);
	}

	[TestMethod]
	public async Task AFileThatIsInUseIsNeitherSetAsideNorWrittenOver()
	{
		var store = new IdeSettingsStore(_folder);
		string file = Path.Combine(_folder, IdeSettingsStore.FileName);

		_ = await store.UpdateAsync(static settings => settings with { VsCodePath = "code", SidebarShortcuts = [@"C:\A.exe"] });

		string before = File.ReadAllText(file);

		using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
		{
			Assert.IsNull((await store.LoadAsync()).VsCodePath, "The defaults apply for the moment.");
			_ = await Assert.ThrowsExceptionAsync<IOException>(() => store.UpdateAsync(static settings => settings with { DoNotAskToInstallLuaExtension = true }));
		}

		Assert.AreEqual(before, File.ReadAllText(file), "The shortcuts and the code editor of the user are kept.");
		Assert.IsFalse(File.Exists(file + ".corrupt"));
	}

	[TestMethod]
	public async Task TwoChangesAtOnceBothSurvive()
	{
		var store = new IdeSettingsStore(_folder);

		await Task.WhenAll(
			store.UpdateAsync(static settings => settings with { VsCodePath = "code" }),
			store.UpdateAsync(static settings => settings with { DoNotAskToInstallLuaExtension = true }));

		IdeSettings read = await store.LoadAsync();

		Assert.AreEqual("code", read.VsCodePath);
		Assert.IsTrue(read.DoNotAskToInstallLuaExtension);
	}
}
