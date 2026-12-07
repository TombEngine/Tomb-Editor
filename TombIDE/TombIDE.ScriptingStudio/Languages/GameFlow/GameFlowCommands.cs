using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.MessageBox;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombLib.Scripting;
using TombLib.Scripting.Resources;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Dialogs;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Languages.GameFlow;

/// <summary>
/// The commands of the GameFlow module (parity inventory 1a, Help menu): the manual and the manual of the extra commands of tomb3.
/// </summary>
/// <remarks>
/// <para>
/// Both are Help entries that need no document. The extra commands manual is listed for TR2 as well as TR3, as WinForms did: the module does not know the game, and
/// both engines use the language. A manual that is not installed is a message, never a silent no-op (WinForms did nothing).
/// </para>
/// </remarks>
internal sealed class GameFlowCommands(IFileShell shell, IScriptResourceLocator resources, IMessageBoxService messages, ILocalizationService localization, ILogger<GameFlowCommands> logger)
{
	private const string HelpMenu = "Help";

	/// <summary>
	/// Creates the command descriptors.
	/// </summary>
	/// <returns>The commands, in menu order.</returns>
	public IEnumerable<CommandDescriptor> Create()
	{
		yield return CommandDescriptor
			.CreateWithoutResult(GameFlowCommandIds.OpenManual, CommandKind.Action, (_, _) => OpenManualAsync("TRGameflow.pdf"))
			.WithMenuPlacement(HelpMenu)
			.WithIcon("General/help");

		yield return CommandDescriptor
			.CreateWithoutResult(GameFlowCommandIds.OpenExtraCommandsManual, CommandKind.Action, (_, _) => OpenManualAsync("TRGameflow extra commands.pdf"))
			.WithMenuPlacement(HelpMenu)
			.WithIcon("General/help");
	}

	private Task OpenManualAsync(string fileName)
	{
		string path = resources.GetPath(ScriptResourceArea.Resources, "GameFlow", fileName);

		if (!File.Exists(path))
		{
			logger.LogWarning("The GameFlow manual {Path} is not installed.", path);

			return messages.ShowErrorAsync(localization.Format("~TombIDE.GameFlow.ManualMissing", path), localization["~TombIDE.GameFlow.ManualCaption"]);
		}

		shell.Open(path);

		return Task.CompletedTask;
	}
}
