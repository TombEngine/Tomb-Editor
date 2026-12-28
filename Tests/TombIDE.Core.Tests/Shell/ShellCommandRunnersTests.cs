using CommunityToolkit.Mvvm.Input;
using System.Windows.Input;
using TombIDE.Fixtures;
using TombIDE.Presentation.Game;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.PluginManager;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Commands;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// The end of a command of the shell: whoever runs it through the catalog can wait for its work, whatever wraps it.
/// </summary>
[TestClass]
public class ShellCommandRunnersTests
{
	// The commands that start no work which goes on after them: they show something, or start a program. A command with work of its own has to be an asynchronous one, or its end and its failure are
	// lost. So look at the command before its id is added here. An asynchronous command that starts work without waiting for it is not noticed: such work belongs into GetStartedWork.
	private static readonly string[] s_immediate =
	[
		GameCommandIds.EditSplashBars,
		GameCommandIds.NextProblem,
		GameCommandIds.OpenEngineFolder,
		GameCommandIds.OpenLevelsFolder,
		GameCommandIds.OpenScriptFolder,
		GameCommandIds.PreviousProblem,
		ShellCommandIds.LevelOpenInEditor,
		ShellCommandIds.ReapplyEngineUpdate,
		ShellCommandIds.UpdateEngine,
		ShellCommandIds.PluginDownload,
		ShellCommandIds.PluginOpenFolder,
		ShellCommandIds.About,
		ShellCommandIds.Exit,
		ShellCommandIds.GoToAnything,
		ShellCommandIds.NavigateBack,
		ShellCommandIds.NavigateForward,
		ShellCommandIds.NewProject,
		ShellCommandIds.SearchProjects,
		ShellCommandIds.ShowAllCommands,
		ShellCommandIds.ShowStartPage,
		ShellCommandIds.SwitchProject
	];

	[TestMethod]
	public async Task TheWorkOfEveryCommandCanBeWaitedFor()
	{
		using var parts = new ShellParts(static self => self.StandardPages());
		var found = new HashSet<string>();
		var immediate = new SortedSet<string>(StringComparer.Ordinal);

		foreach (string engine in EngineIds.All)
		{
			ProjectSessionViewModel session = await parts.OpenAsync("Project " + engine, engine);

			foreach (string pageId in session.GetModePageIds())
			{
				Assert.IsTrue(session.NavigateTo(pageId), pageId);

				await (session.CurrentPage switch
				{
					LevelManagerPageViewModel levels => levels.Loaded,
					PluginManagerPageViewModel list => list.Loaded,
					GamePageViewModel game => game.Loaded,
					_ => Task.CompletedTask
				});

				foreach (ShellCommand command in parts.Shell.Commands.Commands)
					Look(command);
			}
		}

		CollectionAssert.AreEquivalent(parts.Shell.Commands.Commands.Select(static command => command.Id).ToArray(), found.ToArray(), "A page answers each command.");
		Assert.AreEqual(string.Join("\n", s_immediate), string.Join("\n", immediate));

		void Look(ShellCommand command)
		{
			ICommand? inner = command.Command;

			while (inner is IWrappingCommand wrapper)
				inner = wrapper.Inner;

			if (inner is null)
				return;

			Assert.IsTrue(inner is IRelayCommand, command.Id + " is a command that nobody can wait for.");
			_ = found.Add(command.Id);

			if (inner is not IAsyncRelayCommand)
				_ = immediate.Add(command.Id);
		}
	}

	[TestMethod]
	public async Task ACommandThatCannotRunSaysSo()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		Assert.AreEqual(ShellCommandStop.CannotRun, await Run(ShellCommandIds.LaunchGame), "No project is open.");
		Assert.AreEqual(ShellCommandStop.CannotRun, await Run(ShellCommandIds.LevelRebuildAll), "No page answers it.");
		Assert.IsNull(await Run(ShellCommandIds.ShowStartPage));

		Task<ShellCommandStop?> Run(string id)
			=> (parts.Shell.Commands.Find(id) ?? throw new AssertFailedException(id)).RunAsync();
	}
}
