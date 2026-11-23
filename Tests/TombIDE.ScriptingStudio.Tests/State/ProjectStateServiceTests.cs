using Microsoft.Extensions.Logging;
using System.IO;
using TombIDE.ScriptingStudio.State;

namespace TombIDE.ScriptingStudio.Tests.State;

[TestClass]
public class ProjectStateServiceTests
{
	private string _folder = string.Empty;
	private string _root = string.Empty;

	[TestInitialize]
	public void SetUp()
	{
		_folder = Path.Combine(Path.GetTempPath(), "TombIdeProjectState", Path.GetRandomFileName());
		_root = Path.Combine(_folder, "Project");
		Directory.CreateDirectory(_root);
	}

	[TestCleanup]
	public void TearDown()
	{
		if (Directory.Exists(_folder))
		{
			// A test may have left a read-only or hidden folder behind.
			foreach (string directory in Directory.EnumerateDirectories(_folder, "*", SearchOption.AllDirectories))
				File.SetAttributes(directory, FileAttributes.Normal);

			Directory.Delete(_folder, recursive: true);
		}
	}

	[TestMethod]
	public void CreatingTheService_AndReading_TouchNoFile()
	{
		var service = Create();

		Assert.IsNull(service.ReadAsync<TabsFile>("tabs.json").GetAwaiter().GetResult());
		Assert.IsFalse(Directory.Exists(Path.Combine(_root, ".tide")), "Nothing creates .tide before the first write.");
		Assert.AreEqual(Path.Combine(_root, ".tide", "state"), service.StateFolderPath);
		Assert.AreEqual(Path.Combine(_root, ".tide", "settings.json"), service.SettingsFilePath, "The settings file is beside state, not inside it.");
	}

	[TestMethod]
	public async Task TheFirstStateWrite_HidesTheFolder_AndIgnoresTheState()
	{
		var service = Create();

		bool written = await service.WriteAsync("tabs.json", new TabsFile { Paths = ["Script/Script.txt"] });

		Assert.IsTrue(written);
		Assert.IsTrue(new DirectoryInfo(Path.Combine(_root, ".tide")).Attributes.HasFlag(FileAttributes.Hidden), ".tide is hidden after the first write.");
		Assert.AreEqual("/state/\n", File.ReadAllText(Path.Combine(_root, ".tide", ".gitignore")));
		Assert.IsTrue(File.Exists(Path.Combine(_root, ".tide", "state", "tabs.json")));
		Assert.IsFalse(File.Exists(Path.Combine(_root, ".tide", "settings.json")), "The state service writes no settings file; the settings store does.");

		TabsFile? read = await service.ReadAsync<TabsFile>("tabs.json");
		CollectionAssert.AreEqual(new[] { "Script/Script.txt" }, read?.Paths.ToArray());
	}

	[TestMethod]
	public async Task AnEditedGitignore_SurvivesALaterWrite_EvenWhenStateIsCreatedAgain()
	{
		var service = Create();
		await service.WriteAsync("tabs.json", new TabsFile());
		string ignore = Path.Combine(_root, ".tide", ".gitignore");
		File.WriteAllText(ignore, "/state/\n/extra/\n");

		await service.WriteAsync("layout.json", new TabsFile());
		Directory.Delete(Path.Combine(_root, ".tide", "state"), recursive: true);
		await service.WriteAsync("tabs.json", new TabsFile());

		Assert.AreEqual("/state/\n/extra/\n", File.ReadAllText(ignore), "The marks never overwrite a file that exists.");
	}

	[TestMethod]
	public async Task AnExistingStateFolder_IsNeverMarked()
	{
		string state = Path.Combine(_root, ".tide", "state");
		Directory.CreateDirectory(state);
		var service = Create();

		await service.WriteAsync("tabs.json", new TabsFile());

		Assert.IsFalse(new DirectoryInfo(Path.Combine(_root, ".tide")).Attributes.HasFlag(FileAttributes.Hidden), "The marks are applied only by the write that creates state.");
		Assert.IsFalse(File.Exists(Path.Combine(_root, ".tide", ".gitignore")));
	}

	[TestMethod]
	public async Task AWriteThatCannotHappen_IsAResult_LoggedOnce_AndThrowsNothing()
	{
		// A file where the folder should be: the same failure as a read-only project, on any platform.
		File.WriteAllText(Path.Combine(_root, ".tide"), "not a folder");
		var logger = new CapturingLogger();
		var service = Create(logger);

		bool first = await service.WriteAsync("tabs.json", new TabsFile());
		bool second = await service.WriteAsync("tabs.json", new TabsFile());
		bool third = await service.WriteAsync("layout.json", new TabsFile());

		Assert.IsFalse(first);
		Assert.IsFalse(second);
		Assert.IsFalse(third);
		Assert.AreEqual(1, logger.Warnings.Count, "One warning however many writes fail: " + string.Join(" | ", logger.Warnings));
	}

	[TestMethod]
	public async Task AStateFileThatCannotBeRead_IsIgnoredAndLoggedOnce_AndTheNextWriteReplacesIt()
	{
		var logger = new CapturingLogger();
		var service = Create(logger);
		await service.WriteAsync("tabs.json", new TabsFile { Paths = ["a"] });
		string file = Path.Combine(_root, ".tide", "state", "tabs.json");
		File.WriteAllText(file, "{ broken");

		Assert.IsNull(await service.ReadAsync<TabsFile>("tabs.json"));
		Assert.IsNull(await service.ReadAsync<TabsFile>("tabs.json"));
		Assert.AreEqual(1, logger.Warnings.Count);

		await service.WriteAsync("tabs.json", new TabsFile { Paths = ["b"] });
		CollectionAssert.AreEqual(new[] { "b" }, (await service.ReadAsync<TabsFile>("tabs.json"))?.Paths.ToArray());
	}

	[TestMethod]
	public void AKeyThatLeavesTheProject_IsNeverFollowed()
	{
		var service = Create();

		foreach (string key in new[]
		{
			@"..\..\x",
			"../../x",
			@"Script\..\..\x.txt",
			@"C:\Windows\System32\drivers\etc\hosts",
			@"\\server\share\Script.txt",
			"//server/share/Script.txt",
			@"\\?\C:\Windows\win.ini",
			@".tide\state\tabs.json",
			".tide/settings.json",
			"Script/.tide/x.txt",
			"",
			"   ",
			"con:",
			@"C:\Projects\NotMine\Script.txt"
		})
		{
			Assert.IsFalse(service.TryResolveKey(key, out string path), $"The key '{key}' was followed to '{path}'.");
			Assert.AreEqual(string.Empty, path);
		}

		Assert.IsFalse(service.TryResolveKey(null, out _));
	}

	[TestMethod]
	public void AKeyBelowTheRoot_IsFollowed_AndAFullPathInTheScriptFolderOutsideTheRoot_Too()
	{
		string scripts = Path.Combine(_folder, "Scripts");
		var service = Create(scriptFolder: scripts);

		Assert.IsTrue(service.TryResolveKey("Script/Script.txt", out string below));
		Assert.AreEqual(Path.Combine(_root, "Script", "Script.txt"), below, ignoreCase: true);

		Assert.IsTrue(service.TryResolveKey(Path.Combine(scripts, "Gameflow.lua"), out string outside));
		Assert.AreEqual(Path.Combine(scripts, "Gameflow.lua"), outside, ignoreCase: true);

		Assert.IsTrue(service.TryResolveKey(Path.Combine(_root, "Script", "Script.txt"), out _), "A full path below the root is fine.");
	}

	[TestMethod]
	public void TheKeyOfAFile_BelowTheRootIsRelative_ElsewhereInTheScriptFolderIsFull_AndOtherwiseNone()
	{
		string scripts = Path.Combine(_folder, "Scripts");
		var service = Create(scriptFolder: scripts);

		Assert.IsTrue(service.TryGetKey(Path.Combine(_root, "Script", "Script.txt"), out string below));
		Assert.AreEqual("Script/Script.txt", below);

		Assert.IsTrue(service.TryGetKey(Path.Combine(scripts, "Gameflow.lua"), out string outside));
		Assert.AreEqual(Path.Combine(scripts, "Gameflow.lua"), outside, ignoreCase: true);

		Assert.IsFalse(service.TryGetKey(@"C:\Windows\win.ini", out _), "A file that is not part of the project is never stored.");
		Assert.IsFalse(service.TryGetKey(Path.Combine(_root, ".tide", "state", "tabs.json"), out _), "The state folder is not part of the project's files.");
		Assert.IsFalse(service.TryGetKey(@"\\server\share\x.txt", out _));
		Assert.IsFalse(service.TryGetKey(null, out _));
	}

	[TestMethod]
	public void TheScriptFolder_MayBeTheRoot_AndTheStateFolderIsStillExcluded()
	{
		var service = Create(scriptFolder: _root);

		Assert.IsTrue(service.IsAllowed(Path.Combine(_root, "Script.txt")));
		Assert.IsFalse(service.IsAllowed(Path.Combine(_root, ".tide", "state", "tabs.json")), "The shared .tide exclusion applies even when the script folder is the root.");
		Assert.IsFalse(service.IsAllowed(Path.Combine(_root, "Script", ".TIDE", "x")), "Case never matters, because the folder travels in archives.");
		Assert.IsTrue(service.IsAllowed(Path.Combine(_root, ".tidex", "file.txt")), "Only the exact name is excluded.");
	}

	[TestMethod]
	public void AProjectOnANetworkShare_RestoresItsOwnFiles_ButNothingElseOnTheNetwork()
	{
		string root = @"\\server\share\Project";
		var service = new ProjectStateService(root, root + @"\Script", new CapturingLogger());

		Assert.IsTrue(service.IsAllowed(root + @"\Script\Script.txt"), "Below a project on a share, a network path is the project's own file, so tabs, the session and drafts restore.");
		Assert.IsTrue(service.TryGetKey(root + @"\Notes.txt", out string key));
		Assert.IsTrue(service.TryResolveKey(key, out string resolved));
		Assert.AreEqual(root + @"\Notes.txt", resolved, ignoreCase: true);

		Assert.IsFalse(service.IsAllowed(@"\\server\share\Other\x.txt"), "Another place on the network is still outside the project.");
		Assert.IsFalse(service.IsAllowed(root + @"\.tide\state\tabs.json"), "The state folder stays excluded.");
		Assert.IsFalse(service.IsAllowed(@"C:\Windows\win.ini"));
	}

	[TestMethod]
	public void AProjectStoredUnderAFolderNamedTide_KeepsItsFiles()
	{
		string odd = Path.Combine(_folder, ".tide", "Project");
		Directory.CreateDirectory(odd);
		var service = new ProjectStateService(odd, Path.Combine(odd, "Script"), new CapturingLogger());

		Assert.IsTrue(service.IsAllowed(Path.Combine(odd, "Script", "Script.txt")), "Only the part below the root counts (plan T46).");
	}

	private ProjectStateService Create(CapturingLogger? logger = null, string? scriptFolder = null)
		=> new(_root, scriptFolder ?? Path.Combine(_root, "Script"), logger ?? new CapturingLogger());

	private sealed class TabsFile
	{
		public List<string> Paths { get; set; } = [];
	}

	private sealed class CapturingLogger : ILogger
	{
		public List<string> Warnings { get; } = [];

		public IDisposable? BeginScope<TState>(TState state)
			where TState : notnull
			=> null;

		public bool IsEnabled(LogLevel logLevel)
			=> true;

		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
		{
			if (logLevel >= LogLevel.Warning)
				Warnings.Add(formatter(state, exception));
		}
	}
}
