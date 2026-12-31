using System.Windows.Threading;
using TombIDE.Core.LevelManager;
using TombIDE.Core.PluginManager;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.Studio;
using TombLib.Scripting.Integration;
using CoreLevelStatus = TombIDE.Core.LevelManager.LevelScriptStatus;
using StudioLevelStatus = TombLib.Scripting.Integration.LevelScriptStatus;

namespace TombIDE.Tests.Studio;

/// <summary>
/// What Core produces (<see cref="ScriptRegistration"/>, <see cref="PluginScriptRequest"/>) reaches the studio of the session as the studio's own requests, and what the studio reports comes
/// back as the Core type. Each session has a mapper over its own studio.
/// </summary>
[TestClass]
public class StudioRequestMapperTests
{
	// The words of the undo history come from the application, in its language; the mapper has none of its own.
	private static string Describe(string file)
		=> "Described " + file;

	[TestMethod]
	public async Task ALevelRegistration_BecomesTheLevelRegistrationOfTheStudio()
	{
		var studio = new RecordingStudioRequests();
		var mapper = new StudioRequestMapper(studio, Dispatcher.CurrentDispatcher, Describe);

		await mapper.RegisterLevelAsync(new ScriptRegistration("Temple", "temple", 123, Horizon: true));

		LevelRegistration registered = studio.Registered.Single();

		Assert.AreEqual("Temple", registered.LevelName);
		Assert.AreEqual("temple", registered.DataFileName);
		Assert.AreEqual(123, registered.AmbientSoundId);
		Assert.IsTrue(registered.Horizon);
		Assert.IsNull(registered.Extras);
	}

	[TestMethod]
	public async Task TheStatusOfTheStudio_IsTheStatusOfCore()
	{
		var studio = new RecordingStudioRequests { Status = new StudioLevelStatus(ScriptEntryDefined: true, StringDefined: false) };
		var mapper = new StudioRequestMapper(studio, Dispatcher.CurrentDispatcher, Describe);

		CoreLevelStatus status = await mapper.GetLevelStatusAsync("Temple");

		Assert.AreEqual(new CoreLevelStatus(true, false), status);
		CollectionAssert.AreEqual(new[] { "status Temple" }, studio.Calls);
	}

	[TestMethod]
	public async Task ARename_ARemoval_AndAPluginsChangedNotice_ReachTheStudio()
	{
		var studio = new RecordingStudioRequests();
		var mapper = new StudioRequestMapper(studio, Dispatcher.CurrentDispatcher, Describe);

		Assert.IsTrue(await mapper.RenameLevelAsync("Temple", "Palace"));
		Assert.AreEqual((true, false), await mapper.CheckLevelChangesAsync("Palace"));
		Assert.IsTrue(await mapper.RemoveLevelAsync("Palace"));
		await mapper.PluginsChangedAsync();

		CollectionAssert.AreEqual(new[] { "rename Temple Palace", "check Palace", "remove Palace", "plugins changed" }, studio.Calls);
	}

	[TestMethod]
	public async Task ANewPlugin_IsNamedInTheScriptAndGetsItsString_InThatOrder()
	{
		var studio = new RecordingStudioRequests();
		var mapper = new StudioRequestMapper(studio, Dispatcher.CurrentDispatcher, Describe);

		await mapper.AddPluginAsync(new PluginScriptRequest("Plugin_Video"));

		CollectionAssert.AreEqual(new[] { "plugin entry Plugin_Video", "ng string Plugin_Video" }, studio.Calls);
	}

	[TestMethod]
	public async Task TheRequestsOfTwoSessions_ReachTheirOwnStudioAndNoOther()
	{
		var first = new RecordingStudioRequests();
		var second = new RecordingStudioRequests();
		var firstMapper = new StudioRequestMapper(first, Dispatcher.CurrentDispatcher, Describe);
		var secondMapper = new StudioRequestMapper(second, Dispatcher.CurrentDispatcher, Describe);

		await firstMapper.RegisterLevelAsync(new ScriptRegistration("In First", "first", 1, Horizon: false));
		await secondMapper.RenameLevelAsync("Old", "New");

		CollectionAssert.AreEqual(new[] { "register In First" }, first.Calls);
		CollectionAssert.AreEqual(new[] { "rename Old New" }, second.Calls);
	}

	[TestMethod]
	public async Task ACancellationToken_ReachesTheStudio()
	{
		var studio = new RecordingStudioRequests();
		var mapper = new StudioRequestMapper(studio, Dispatcher.CurrentDispatcher, Describe);
		using var cancellation = new CancellationTokenSource();

		await mapper.RenameLevelAsync("A", "B", cancellation.Token);

		Assert.AreEqual(cancellation.Token, studio.LastToken);
	}

	[TestMethod]
	public async Task TheNameOfAPictureInAScript_IsChangedByTheStudioWithTheEditsThatCoreWorksOut()
	{
		var studio = new RecordingStudioRequests { FileText = "{\n    \"main_menu_picture\": \"title.webp\",\n}" };
		var mapper = new StudioRequestMapper(studio, Dispatcher.CurrentDispatcher, Describe);
		var locator = (TombIDE.Core.Engines.ScriptReferenceLocator)TombIDE.Core.Engines.EngineCatalog.BuiltIn.Get("tr1x").Images.Find("menu-image")!.Locator;

		bool changed = await mapper.ChangeAsync(new TombIDE.Core.Game.ScriptReferenceChange(@"C:\P\Engine\cfg\tr1\gameflow.json5", locator, "title.webp", "title.png"));

		Assert.IsTrue(changed);
		CollectionAssert.AreEqual(new[] { "change text gameflow.json5: Described gameflow.json5" }, studio.Calls);

		ScriptTextChange edit = studio.TextChanges.Single()!.Single();

		Assert.AreEqual("title.png", edit.Text);
		Assert.AreEqual("title.webp".Length, edit.Length);
		Assert.AreEqual("title.webp", studio.FileText.Substring(edit.Offset, edit.Length));
	}

	[TestMethod]
	public async Task AChangeThatTheScriptDoesNotAllow_IsRefusedByTheStudio()
	{
		var studio = new RecordingStudioRequests { FileText = "{\n    \"main_menu_picture\": \"other.webp\",\n}" };
		var mapper = new StudioRequestMapper(studio, Dispatcher.CurrentDispatcher, Describe);
		var locator = (TombIDE.Core.Engines.ScriptReferenceLocator)TombIDE.Core.Engines.EngineCatalog.BuiltIn.Get("tr1x").Images.Find("menu-image")!.Locator;

		bool changed = await mapper.ChangeAsync(new TombIDE.Core.Game.ScriptReferenceChange(@"C:\P\gameflow.json5", locator, "title.webp", "title.png"));

		Assert.IsFalse(changed, "The script names another picture than the change expects.");
	}

	[TestMethod]
	public async Task AnOpenAtRequest_ReachesTheStudioWithTheFileAndThePlaceOfTheLocation_AndTheSessionCanOpenAt()
	{
		var studio = new RecordingStudioRequests();
		var mapper = new StudioRequestMapper(studio, Dispatcher.CurrentDispatcher, Describe);

		bool opened = await mapper.OpenAtAsync(new TombIDE.Core.Game.ScriptLocation(@"C:\P\Script\Gameflow.lua", 41, 6));

		Assert.IsTrue(opened);
		Assert.IsTrue(mapper.CanOpenAt, "A session with a studio can show a place in a script.");
		CollectionAssert.AreEqual(new[] { @"C:\P\Script\Gameflow.lua:41:6" }, studio.Opened);
		CollectionAssert.AreEqual(new[] { "open Gameflow.lua:41:6" }, studio.Calls);
	}

	[TestMethod]
	public async Task TheQuestionOfUnsavedChanges_ReachesTheStudioAndTheAnswerComesBack()
	{
		var studio = new RecordingStudioRequests();
		var mapper = new StudioRequestMapper(studio, Dispatcher.CurrentDispatcher, Describe);

		studio.Unsaved.Add(@"C:\P\Script\Gameflow.lua");

		Assert.IsTrue(await mapper.HasUnsavedChangesAsync(@"C:\P\Script\Gameflow.lua"));
		Assert.IsFalse(await mapper.HasUnsavedChangesAsync(@"C:\P\Script\Strings.lua"));
		CollectionAssert.AreEqual(new[] { "unsaved Gameflow.lua", "unsaved Strings.lua" }, studio.Calls);
	}

	[TestMethod]
	public async Task EveryRequest_ReachesTheStudioOnItsOwnThread_WhateverThreadAsks()
	{
		// The picture store of the Game page works on pool threads, and the studio reads the text of an open editor, which belongs to the thread of the studio.
		var studio = new RecordingStudioRequests { FileText = "{\n    \"main_menu_picture\": \"title.webp\",\n}" };
		using var started = new ManualResetEventSlim();
		Dispatcher? dispatcher = null;
		int studioThread = 0;

		var thread = new Thread(() =>
		{
			dispatcher = Dispatcher.CurrentDispatcher;
			studioThread = Environment.CurrentManagedThreadId;
			started.Set();
			Dispatcher.Run();
		});

		thread.SetApartmentState(ApartmentState.STA);
		thread.IsBackground = true;
		thread.Start();
		started.Wait();

		// The mapper is made here, on the thread of the test, over the dispatcher of the thread of the studio: it never takes the dispatcher of the thread that makes it.
		var mapper = new StudioRequestMapper(studio, dispatcher ?? throw new AssertFailedException("The thread of the studio has no dispatcher."), Describe);
		var locator = (TombIDE.Core.Engines.ScriptReferenceLocator)TombIDE.Core.Engines.EngineCatalog.BuiltIn.Get("tr1x").Images.Find("menu-image")!.Locator;

		try
		{
			await Task.Run(async () =>
			{
				await mapper.GetLevelStatusAsync("Temple");
				await mapper.RegisterLevelAsync(new ScriptRegistration("Temple", "temple", 1, Horizon: false));
				await mapper.RenameLevelAsync("Temple", "Palace");
				await mapper.AddPluginAsync(new PluginScriptRequest("Plugin_Video"));
				await mapper.PluginsChangedAsync();
				await mapper.ChangeAsync(new TombIDE.Core.Game.ScriptReferenceChange(@"C:\P\gameflow.json5", locator, "title.webp", "title.png"));
				await mapper.OpenAtAsync(new TombIDE.Core.Game.ScriptLocation(@"C:\P\gameflow.json5", 1, 4));
				await mapper.HasUnsavedChangesAsync(@"C:\P\gameflow.json5");
			});

			Assert.AreEqual(9, studio.Threads.Count);
			Assert.IsTrue(studio.Threads.All(id => id == studioThread), "A request ran on a thread that is not the thread of the studio.");
			Assert.AreNotEqual(Environment.CurrentManagedThreadId, studioThread);
		}
		finally
		{
			dispatcher!.InvokeShutdown();
		}
	}

	private sealed class RecordingStudioRequests : IScriptingStudioRequests
	{
		public List<string> Calls { get; } = [];

		/// <summary>The managed thread that each call came in on.</summary>
		public List<int> Threads { get; } = [];

		private void Called(string call)
		{
			Calls.Add(call);
			Threads.Add(Environment.CurrentManagedThreadId);
		}

		public List<LevelRegistration> Registered { get; } = [];

		public StudioLevelStatus Status { get; set; } = new(false, false);

		public CancellationToken LastToken { get; private set; }

		public Task<StudioLevelStatus> GetLevelStatusAsync(string levelName, CancellationToken cancellationToken = default)
		{
			Called("status " + levelName);

			return Task.FromResult(Status);
		}

		public Task<bool> RegisterLevelAsync(LevelRegistration level, CancellationToken cancellationToken = default)
		{
			Registered.Add(level);
			Called("register " + level.LevelName);

			return Task.FromResult(true);
		}

		public Task<bool> RenameLevelAsync(string oldName, string newName, CancellationToken cancellationToken = default)
		{
			LastToken = cancellationToken;
			Called($"rename {oldName} {newName}");

			return Task.FromResult(true);
		}

		public Task<(bool CanRename, bool CanRemove)> CheckLevelChangesAsync(string levelName, CancellationToken cancellationToken = default)
		{
			Called("check " + levelName);

			return Task.FromResult((true, false));
		}

		public Task<bool> RemoveLevelAsync(string levelName, CancellationToken cancellationToken = default)
		{
			LastToken = cancellationToken;
			Called("remove " + levelName);

			return Task.FromResult(true);
		}

		public Task AddPluginEntryAsync(string pluginName, CancellationToken cancellationToken = default)
		{
			Called("plugin entry " + pluginName);

			return Task.CompletedTask;
		}

		public Task AddNgStringAsync(string text, CancellationToken cancellationToken = default)
		{
			Called("ng string " + text);

			return Task.CompletedTask;
		}

		public Task PluginsChangedAsync(CancellationToken cancellationToken = default)
		{
			Called("plugins changed");

			return Task.CompletedTask;
		}

		/// <summary>The text that the file of a text change has in the studio.</summary>
		public string? FileText { get; set; }

		/// <summary>What the studio does with the text of the file: the replacements that the caller worked out, or none when the caller refused.</summary>
		public List<IReadOnlyList<ScriptTextChange>?> TextChanges { get; } = [];

		public Task<bool> ChangeTextAsync(string file, Func<string, IReadOnlyList<ScriptTextChange>?> compute, string description, CancellationToken cancellationToken = default)
		{
			Called("change text " + Path.GetFileName(file) + ": " + description);

			IReadOnlyList<ScriptTextChange>? changes = FileText is null ? null : compute(FileText);

			TextChanges.Add(changes);

			return Task.FromResult(changes is not null);
		}

		/// <summary>The places that the studio was asked to show.</summary>
		public List<string> Opened { get; } = [];

		public Task<bool> OpenAtAsync(string file, int line, int column, CancellationToken cancellationToken = default)
		{
			Called("open " + Path.GetFileName(file) + ":" + line + ":" + column);

			Opened.Add(file + ":" + line + ":" + column);

			return Task.FromResult(true);
		}

		/// <summary>The files that the studio holds open with unsaved changes.</summary>
		public HashSet<string> Unsaved { get; } = new(StringComparer.OrdinalIgnoreCase);

		public Task<bool> HasUnsavedChangesAsync(string file, CancellationToken cancellationToken = default)
		{
			Called("unsaved " + Path.GetFileName(file));

			return Task.FromResult(Unsaved.Contains(file));
		}
	}
}
