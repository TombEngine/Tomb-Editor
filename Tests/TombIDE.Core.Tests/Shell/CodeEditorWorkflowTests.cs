using TombIDE.Core.CodeEditors;
using TombIDE.Core.Settings;
using TombIDE.Presentation.Shell;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// Visual Studio Code discovery and the extension prompt (plan step 4.3, [SHELL-VSCODE]): what is asked, in which order, and what is kept.
/// </summary>
[TestClass]
public class CodeEditorWorkflowTests
{
	private const string Folder = @"C:\Projects\Verdant Temple\Scripts";

	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
		=> _parts = new ShellParts();

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	private Task<bool> OpenAsync()
		=> _parts.CodeEditor.OpenFolderAsync(_parts.Shell, Folder);

	[TestMethod]
	public async Task AFoundVsCodeOpensTheFolderAndItsPathIsKept()
	{
		_parts.VsCode.Valid.Add("code");
		_parts.VsCode.Found = "code";
		_parts.VsCode.LuaInstalled = true;

		Assert.IsTrue(await OpenAsync());
		CollectionAssert.AreEqual(new[] { ("code", Folder) }, _parts.VsCode.Opened);
		Assert.AreEqual("code", (await _parts.Settings.LoadAsync()).VsCodePath);
		Assert.AreEqual(0, _parts.Questions.MissingAsked, "Nothing is asked when it is found.");
	}

	[TestMethod]
	public async Task AVerifiedPathThatWasKeptIsUsedBeforeTheSearch()
	{
		string saved = Path.Combine(_parts.Workspace.Root, "code");

		File.WriteAllText(saved, "x");

		_parts.VsCode.Valid.Add(saved);
		_parts.VsCode.LuaInstalled = true;

		_ = await _parts.Settings.UpdateAsync(static settings => settings);
		_ = await _parts.Settings.UpdateAsync(settings => settings with { VsCodePath = saved });

		Assert.IsTrue(await OpenAsync());
		Assert.AreEqual(saved, _parts.VsCode.Opened[0].CodePath);
	}

	[TestMethod]
	public async Task WhenNothingIsFoundTheUserIsOfferedTheDownloadBrowsingOrCancel()
	{
		_parts.Questions.MissingChoice = VsCodeMissingChoice.Cancel;

		Assert.IsFalse(await OpenAsync());
		Assert.AreEqual(1, _parts.Questions.MissingAsked);
		Assert.AreEqual(0, _parts.VsCode.Opened.Count);
		Assert.AreEqual(0, _parts.Starter.Addresses.Count);
	}

	[TestMethod]
	public async Task TheDownloadChoiceOpensTheDownloadPageAndOpensNothing()
	{
		_parts.Questions.MissingChoice = VsCodeMissingChoice.Download;

		Assert.IsFalse(await OpenAsync());
		CollectionAssert.AreEqual(new[] { ShellLinks.VisualStudioCode }, _parts.Starter.Addresses);
	}

	[TestMethod]
	public async Task BrowsingForCodeExeVerifiesItAndKeepsThePath()
	{
		_parts.Questions.MissingChoice = VsCodeMissingChoice.Browse;
		_parts.Dialogs.PickedFile = @"C:\Portable\Code.exe";
		_parts.VsCode.FromCodeExe = @"C:\Portable\bin\code";
		_parts.VsCode.LuaInstalled = true;

		Assert.IsTrue(await OpenAsync());
		Assert.AreEqual(@"C:\Portable\bin\code", _parts.VsCode.Opened[0].CodePath);
		Assert.AreEqual(@"C:\Portable\bin\code", (await _parts.Settings.LoadAsync()).VsCodePath);
	}

	[TestMethod]
	public async Task AFileThatIsNotVsCodeIsRefusedWithAnErrorAndNothingIsKept()
	{
		_parts.Questions.MissingChoice = VsCodeMissingChoice.Browse;
		_parts.Dialogs.PickedFile = @"C:\Tools\NotCode.exe";
		_parts.VsCode.FromCodeExe = null;

		Assert.IsFalse(await OpenAsync());
		CollectionAssert.Contains(_parts.Prompts.Errors, "TombIDE.Shell.VsCode.Invalid.Text");
		Assert.IsNull((await _parts.Settings.LoadAsync()).VsCodePath);
	}

	[TestMethod]
	public async Task AMissingLuaExtensionIsOfferedOnceAndInstalledOnRequest()
	{
		_parts.VsCode.Valid.Add("code");
		_parts.VsCode.Found = "code";
		_parts.Questions.LuaChoice = LuaExtensionChoice.Install;

		Assert.IsTrue(await OpenAsync());
		CollectionAssert.AreEqual(new[] { "code" }, _parts.VsCode.LuaInstalls);
		Assert.IsTrue((await _parts.Settings.LoadAsync()).DoNotAskToInstallLuaExtension, "After the install it is not offered again.");

		Assert.IsTrue(await OpenAsync());
		Assert.AreEqual(1, _parts.Questions.LuaAsked);
	}

	[TestMethod]
	public async Task NotNowAsksAgainAndDontAskAgainDoesNot()
	{
		_parts.VsCode.Valid.Add("code");
		_parts.VsCode.Found = "code";
		_parts.Questions.LuaChoice = LuaExtensionChoice.NotNow;

		_ = await OpenAsync();
		_ = await OpenAsync();

		Assert.AreEqual(2, _parts.Questions.LuaAsked);
		Assert.AreEqual(0, _parts.VsCode.LuaInstalls.Count);

		_parts.Questions.LuaChoice = LuaExtensionChoice.DontAskAgain;

		_ = await OpenAsync();
		_ = await OpenAsync();

		Assert.AreEqual(3, _parts.Questions.LuaAsked, "Dont Ask Again is kept and the folder opens each time.");
		Assert.AreEqual(4, _parts.VsCode.Opened.Count);
		Assert.AreEqual(0, _parts.VsCode.LuaInstalls.Count);
	}

	[TestMethod]
	public async Task AnInstalledExtensionIsNotOffered()
	{
		_parts.VsCode.Valid.Add("code");
		_parts.VsCode.Found = "code";
		_parts.VsCode.LuaInstalled = true;

		_ = await OpenAsync();

		Assert.AreEqual(0, _parts.Questions.LuaAsked);
	}

	[TestMethod]
	public void TheStartFileOfCodeExeIsTheBinCodeFileNextToIt()
	{
		Assert.AreEqual(@"C:\Portable\bin\code", VsCodeLocator.GetStartFile(@"C:\Portable\Code.exe"));
		Assert.AreEqual(@"C:\Portable\bin\code", VsCodeLocator.GetStartFile(@"C:\Portable\code.EXE"));
		Assert.IsNull(VsCodeLocator.GetStartFile(@"C:\Portable\Other.exe"));
		Assert.AreEqual(3, VsCodeLocator.GetKnownLocations().Count);
	}
}
