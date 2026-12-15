using TombIDE.Core.Recents;
using TombIDE.Core.Settings;

namespace TombIDE.Core.Tests.Settings;

/// <summary>
/// The app-wide stores when two TombIDE processes write them at the same moment (the extra step of phase 5): a write takes the turn on the file, reads it as it is then, and applies its
/// change to that, so one process never drops the change of another. Two store objects over one folder are two writers: each has a gate of its own, so only the lock on the file keeps their
/// writes apart, as it does for two processes (the lock is a file that is open without sharing).
/// </summary>
[TestClass]
public class TwoProcessStoreTests
{
	private string _root = null!;
	private string _config = null!;

	[TestInitialize]
	public void CreateFolders()
	{
		_root = Directory.CreateTempSubdirectory("tide-stores-").FullName;
		_config = Path.Combine(_root, "config");

		_ = Directory.CreateDirectory(_config);
	}

	[TestCleanup]
	public void DeleteFolders()
		=> Directory.Delete(_root, recursive: true);

	private string ProjectFile(string name)
	{
		string folder = Path.Combine(_root, "projects", name);
		string file = Path.Combine(folder, name + ".trproj");

		_ = Directory.CreateDirectory(folder);
		File.WriteAllText(file, "{}");

		return file;
	}

	[TestMethod]
	public async Task ALockIsHeldUntilItIsDisposedAndTheNextWriterWaitsForIt()
	{
		string file = Path.Combine(_config, "guarded.json");
		IDisposable first = await CrossProcessFileLock.AcquireAsync(file);

		Task<IDisposable> second = CrossProcessFileLock.AcquireAsync(file);

		await Task.Delay(150);

		Assert.IsFalse(second.IsCompleted, "The second writer waits for its turn.");

		first.Dispose();

		using IDisposable turn = await second.WaitAsync(TimeSpan.FromSeconds(5));

		Assert.IsTrue(File.Exists(file + CrossProcessFileLock.Suffix), "The second writer holds the file now.");
	}

	[TestMethod]
	public async Task AWriterThatWaitsTooLongGetsAnIoExceptionAndACanceledWaitEndsAtOnce()
	{
		string file = Path.Combine(_config, "guarded.json");

		using IDisposable held = await CrossProcessFileLock.AcquireAsync(file);

		IOException failure = await Assert.ThrowsExceptionAsync<IOException>(() => CrossProcessFileLock.AcquireAsync(file, TimeSpan.FromMilliseconds(120)));

		StringAssert.Contains(failure.Message, "guarded.json");

		using var cancellation = new CancellationTokenSource();

		Task<IDisposable> waiting = CrossProcessFileLock.AcquireAsync(file, cancellationToken: cancellation.Token);

		await cancellation.CancelAsync();

		_ = await Assert.ThrowsExceptionAsync<TaskCanceledException>(() => waiting);
	}

	[TestMethod]
	public async Task TheLockFileGoesAwayWhenTheTurnEndsSoAKilledProcessLeavesNone()
	{
		string file = Path.Combine(_config, "guarded.json");

		using (await CrossProcessFileLock.AcquireAsync(file))
			Assert.IsTrue(File.Exists(file + CrossProcessFileLock.Suffix));

		Assert.IsFalse(File.Exists(file + CrossProcessFileLock.Suffix), "The file is deleted when the holder closes it.");
	}

	[TestMethod]
	public async Task TwoWritersOfTheListOfProjectsNeverDropAnEntry()
	{
		const int each = 25;
		var first = new RecentProjectsStore(_config);
		var second = new RecentProjectsStore(_config);

		Task Add(RecentProjectsStore store, string prefix)
			=> Task.Run(async () =>
			{
				for (int index = 0; index < each; index++)
				{
					string file = ProjectFile(prefix + index);

					_ = await store.AddAsync(file);
					_ = await store.RecordOpenedAsync(file);
				}
			});

		await Task.WhenAll(Add(first, "first-"), Add(second, "second-"));

		IReadOnlyList<RecentProject> list = await new RecentProjectsStore(_config).LoadAsync();

		Assert.AreEqual(each * 2, list.Count, "Every project that either process added is on the list.");
		Assert.AreEqual(each * 2, list.Count(static entry => entry.LastOpenedUtc is not null), "And has its time of the last opening.");
	}

	[TestMethod]
	public async Task OneWriterRemovesWhileTheOtherAddsAndNeitherChangeIsLost()
	{
		var first = new RecentProjectsStore(_config);
		var second = new RecentProjectsStore(_config);
		string[] kept = [.. Enumerable.Range(0, 10).Select(index => ProjectFile("kept-" + index))];
		string[] removed = [.. Enumerable.Range(0, 10).Select(index => ProjectFile("removed-" + index))];

		foreach (string file in kept.Concat(removed))
			_ = await first.AddAsync(file);

		string[] added = [.. Enumerable.Range(0, 10).Select(index => ProjectFile("added-" + index))];

		await Task.WhenAll(
			Task.Run(async () =>
			{
				foreach (string file in removed)
					_ = await first.RemoveAsync(file);
			}),
			Task.Run(async () =>
			{
				foreach (string file in added)
					_ = await second.AddAsync(file);
			}));

		string[] list = [.. (await new RecentProjectsStore(_config).LoadAsync()).Select(static entry => entry.ProjectFile)];

		Assert.AreEqual(20, list.Length);
		Assert.IsTrue(kept.All(file => list.Contains(file)));
		Assert.IsTrue(added.All(file => list.Contains(file)));
		Assert.IsFalse(removed.Any(file => list.Contains(file)));
	}

	[TestMethod]
	public async Task TwoWritersOfTheSettingsNeverDropAChange()
	{
		const int each = 20;
		var first = new IdeSettingsStore(_config);
		var second = new IdeSettingsStore(_config);

		Task Append(IdeSettingsStore store, string prefix)
			=> Task.Run(async () =>
			{
				for (int index = 0; index < each; index++)
				{
					string program = prefix + index;

					_ = await store.UpdateAsync(settings => settings with { SidebarShortcuts = [.. settings.SidebarShortcuts ?? [], program] });
				}
			});

		await Task.WhenAll(Append(first, "a-"), Append(second, "b-"));

		IdeSettings settings = await new IdeSettingsStore(_config).LoadAsync();

		Assert.AreEqual(each * 2, settings.SidebarShortcuts?.Count, "Every shortcut that either process added is there.");
	}

	[TestMethod]
	public async Task ASettingThatOneWriterChangedSurvivesAnotherWritersChangeOfAnotherSetting()
	{
		var first = new IdeSettingsStore(_config);
		var second = new IdeSettingsStore(_config);

		_ = await first.UpdateAsync(static settings => settings with { VsCodePath = "code" });
		_ = await second.UpdateAsync(static settings => settings with { DoNotAskToInstallLuaExtension = true });

		IdeSettings settings = await first.LoadAsync();

		Assert.AreEqual("code", settings.VsCodePath);
		Assert.IsTrue(settings.DoNotAskToInstallLuaExtension);
	}
}
