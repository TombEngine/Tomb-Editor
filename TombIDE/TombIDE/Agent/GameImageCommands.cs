using Nickelony.Toolkit.Commands;
using NLog;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Engines;
using TombIDE.Core.Game;
using TombIDE.Core.Projects;
using TombIDE.Presentation.Game;
using TombIDE.Presentation.Shell;
using TombIDE.ScriptingStudio.Agent;
using TombLib.Workbench.Commands;

namespace TombIDE.Agent;

/// <summary>
/// The commands of an agent for the in-game pictures of a project that the In-game pictures section of the Game page changes: the loading screens, the logo, the legal screen and the
/// menu image, as the engine of the project has them.
/// </summary>
/// <remarks>
/// They go through the store of the page, so a picture is checked by the rules of its slot (types, sizes, transparency) before anything is written, a picture of another type is converted,
/// and a script that names the picture under its old type is changed through the Scripting Studio, as on the page. Where the page asks the user to choose a fix, the agent names it or is
/// refused. They refuse while the Game page is busy. The files are written at once; the Undo that the page offers in the status bar is not offered for a change of an agent. The versions of a
/// picture for shapes of screen are changed on the page only.
/// </remarks>
internal sealed class GameImageCommands(ShellViewModel shell, IImageSlotStore images) : ICommandContributor
{
	private const string Category = "Game";

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <inheritdoc/>
	public string Contributor => "agent.gameImages";

	/// <inheritdoc/>
	public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
	{
		yield return CommandDescriptor
			.Create<ListGameImagesArguments, GameImageListAnswer>(AgentCommandIds.ListGameImages, CommandKind.Query, ListAsync)
			.WithTitle("List In-Game Pictures")
			.WithCategory(Category)
			.WithDescription("Lists the in-game pictures of a project that the In-game pictures section of the Game page changes, as the engine has them: the id of each slot, what it holds, its file, the sizes and types that the game takes, whether it offers a blank or the picture of the engine, and what is wrong with it.");

		yield return CommandDescriptor
			.Create<SetGameImageArguments, GameImageAnswer>(AgentCommandIds.SetGameImage, CommandKind.Action, SetAsync)
			.WithTitle("Set In-Game Picture")
			.WithCategory(Category)
			.WithDescription("Sets an in-game picture of a project from a file, writes its blank (Use Blank), or brings back the picture of the engine (Reset to default), as the In-game pictures section of the Game page does. A picture that the slot does not take as it is needs the fixes that the page offers for it, and is refused without them. A script that names the picture is changed when the type of the picture changes, and a script that is open with unsaved changes is not changed: the command is refused until it is saved. Answers the slot as it is after the command.");
	}

	private async Task<GameImageListAnswer> ListAsync(ListGameImagesArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		ProjectSessionViewModel session = await AgentProjects.FindStartedAsync(shell, arguments.Project, cancellationToken).ConfigureAwait(true);
		Func<Project> current = () => session.Session.Project;
		List<GameImageEntry> slots = [];

		foreach (ImageSlot slot in session.Session.Project.Engine.Images.Slots)
			slots.Add(Describe(await images.ReadAsync(current, slot, cancellationToken).ConfigureAwait(true)));

		return new GameImageListAnswer(session.Name, slots);
	}

	private async Task<GameImageAnswer> SetAsync(SetGameImageArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		bool hasFile = !string.IsNullOrWhiteSpace(arguments.File);

		if ((hasFile ? 1 : 0) + (arguments.Blank ? 1 : 0) + (arguments.Reset ? 1 : 0) != 1)
			throw new CommandInvalidArgumentsException("Give one of file (the full path of a picture), blank true (Use Blank) or reset true (the picture of the engine).");

		if (!hasFile && arguments.Fixes is { Count: > 0 })
			throw new CommandInvalidArgumentsException("The fixes are for a picture from a file; leave them out with blank or reset.");

		(ProjectSessionViewModel session, GamePageViewModel? page) = await GamePageAccess.FindIdleAsync(shell, arguments.Project, cancellationToken).ConfigureAwait(true);
		Func<Project> current = () => session.Session.Project;
		ImageSlot slot = FindSlot(session, arguments.Slot);
		ImageSlotState before = await images.ReadAsync(current, slot, cancellationToken).ConfigureAwait(true);
		string what = $"The picture {slot.Id} of '{session.Name}'";

		if (arguments.Blank && slot.Blank == BlankKind.None)
			throw new CommandInvalidArgumentsException($"The slot {slot.Id} has no blank: the game needs a picture there.");

		if (arguments.Reset && slot.Default is null)
			throw new CommandInvalidArgumentsException($"The engine has no picture of its own for the slot {slot.Id}.");

		// The page offers neither while the slot holds it already.
		if ((arguments.Blank && before.Status == ImageSlotStatus.Blank) || (arguments.Reset && before.Status == ImageSlotStatus.Default))
			return new GameImageAnswer(Changed: false, Describe(before));

		if (hasFile && !before.CanChoose)
			throw new CommandUnavailableException($"{what} cannot be changed: its script has no place for the name of a picture. Open the script ({before.ScriptFile ?? slot.ScriptLinkFile}) and name one first.");

		ImageChange change;

		try
		{
			if (arguments.Blank)
			{
				change = await images.UseBlankAsync(current, slot, cancellationToken).ConfigureAwait(true);
			}
			else if (arguments.Reset)
			{
				change = await images.ResetAsync(current, slot, session.ScriptRequests, cancellationToken).ConfigureAwait(true);
			}
			else
			{
				ImageCandidate candidate = await GamePageAccess.CheckPictureAsync(images, current, slot, arguments.File, arguments.Fixes ?? [], cancellationToken).ConfigureAwait(true);

				change = await images.UseAsync(current, slot, candidate, session.ScriptRequests, cancellationToken).ConfigureAwait(true);
			}
		}
		catch (ImageSlotException exception)
		{
			throw GamePageAccess.NotChanged(what, exception);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			throw new CommandUnavailableException($"{what} was not changed: {exception.Message}", exception);
		}

		s_logger.Info("An agent changed the picture {0} of {1} ({2}, {3}).", slot.Id, session.Name, change.Kind, change.File);

		await GamePageAccess.RefreshAsync(page).ConfigureAwait(true);

		return new GameImageAnswer(Changed: true, Describe(await images.ReadAsync(current, slot, cancellationToken).ConfigureAwait(true)));
	}

	private static ImageSlot FindSlot(ProjectSessionViewModel session, string? id)
	{
		IReadOnlyList<ImageSlot> slots = session.Session.Project.Engine.Images.Slots;

		if (slots.Count == 0)
			throw new CommandUnavailableException($"The engine of '{session.Name}' has no in-game pictures that the Game page changes.");

		return slots.FirstOrDefault(slot => string.Equals(slot.Id, id?.Trim(), StringComparison.OrdinalIgnoreCase))
			?? throw new CommandInvalidArgumentsException($"'{id}' is not a slot of '{session.Name}'. Its slots are {string.Join(", ", slots.Select(static slot => slot.Id))}.");
	}

	private static GameImageEntry Describe(ImageSlotState state)
		=> new(
			state.Slot.Id,
			state.Status.ToString(),
			state.PicturePath,
			state.ReferenceName,
			state.ScriptFile,
			state.Info?.Width,
			state.Info?.Height,
			[.. state.Slot.Rules.AllowedSizes.Select(static size => string.Create(CultureInfo.InvariantCulture, $"{size.Width} x {size.Height}"))],
			state.Slot.Rules.AcceptedExtensions,
			state.CanChoose,
			state.CanUseBlank,
			state.CanReset,
			[.. state.Versions.Select(static version => version.Shape.Name)],
			[.. state.CountedProblems.Select(GamePageAccess.DescribeProblem)]);
}
