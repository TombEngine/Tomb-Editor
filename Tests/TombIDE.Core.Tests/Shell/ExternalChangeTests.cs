using TombIDE.Presentation.Shell;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// The review of projects that changed on the disk when the window comes to the front (plan step 4.7, [SHELL-RELOAD]): a project file that something else edited is offered for Reload or Keep Mine,
/// the studios are told, and nothing is asked when nothing changed.
/// </summary>
[TestClass]
public class ExternalChangeTests
{
	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
		=> _parts = new ShellParts();

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	private static async Task WaitForStartAsync(ProjectSessionViewModel session)
	{
		for (int attempt = 0; attempt < 200 && session.IsStarting; attempt++)
			await Task.Delay(20);
	}

	private static void EditOnDisk(ProjectSessionViewModel session, string newName)
	{
		string text = File.ReadAllText(session.ProjectFile);

		File.WriteAllText(session.ProjectFile, text.Replace("\"" + session.Name + "\"", "\"" + newName + "\"", StringComparison.Ordinal));
	}

	[TestMethod]
	public async Task NothingIsAskedWhenNothingChanged()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);

		await WaitForStartAsync(session);
		await _parts.Shell.NotifyWindowActivatedAsync();

		Assert.AreEqual(0, _parts.Dialogs.Reloads.Count);
	}

	[TestMethod]
	public async Task EveryStudioIsToldThatTheWindowCameToTheFront()
	{
		ProjectSessionViewModel first = await _parts.OpenAsync("First", EngineIds.Trng);
		ProjectSessionViewModel second = await _parts.OpenAsync("Second", EngineIds.Ten);

		await WaitForStartAsync(first);
		await WaitForStartAsync(second);
		await _parts.Shell.NotifyWindowActivatedAsync();

		Assert.AreEqual(1, _parts.Studios.Studios["First"].Activations, "A project in the background is looked at like the one in front.");
		Assert.AreEqual(1, _parts.Studios.Studios["Second"].Activations);
	}

	[TestMethod]
	public async Task AnEditedProjectFileIsOfferedAndReloadTakesIt()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);

		await WaitForStartAsync(session);

		EditOnDisk(session, "Edited elsewhere");

		_parts.Dialogs.ReloadAnswer = true;

		await _parts.Shell.NotifyWindowActivatedAsync();

		Assert.AreEqual(1, _parts.Dialogs.Reloads.Count);
		Assert.AreEqual("Edited elsewhere", session.Session.Project.Name);

		await _parts.Shell.NotifyWindowActivatedAsync();

		Assert.AreEqual(1, _parts.Dialogs.Reloads.Count, "Once reloaded, the file is the project, and nothing is asked again.");
	}

	[TestMethod]
	public async Task KeepMineWritesTheOpenProjectBack()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);

		await WaitForStartAsync(session);

		EditOnDisk(session, "Edited elsewhere");

		_parts.Dialogs.ReloadAnswer = false;

		await _parts.Shell.NotifyWindowActivatedAsync();

		Assert.AreEqual("Sunken Archive", session.Session.Project.Name);
		StringAssert.Contains(File.ReadAllText(session.ProjectFile), "Sunken Archive");

		await _parts.Shell.NotifyWindowActivatedAsync();

		Assert.AreEqual(1, _parts.Dialogs.Reloads.Count, "Kept, so the file matches again.");
	}

	[TestMethod]
	public async Task AProjectThatIsStillStartingIsNotLookedAt()
	{
		TaskCompletionSource gate = new();

		_parts.Preparation.Gate = gate;

		ProjectSessionViewModel session = await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);

		EditOnDisk(session, "Edited elsewhere");

		await _parts.Shell.NotifyWindowActivatedAsync();

		Assert.AreEqual(0, _parts.Dialogs.Reloads.Count);

		gate.SetResult();

		await WaitForStartAsync(session);
	}
}
