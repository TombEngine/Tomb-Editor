using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.MessageBox;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombLib.Scripting;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.Resources;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Dialogs;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Languages.IrisScript;

/// <summary>
/// The commands of the IrisScript module (plan T47e; parity inventory 1b, 1c): type the first available ID, new file at the caret, and the manual.
/// </summary>
/// <remarks>
/// <para>
/// Each command acts on the active editor and is unavailable, with the reason, while the active document is not an IrisScript document. Reindent
/// (<c>document.reindent</c>) and open link (<c>edit.openLink</c>) are not here: they work on any language that has a formatting or a document link
/// provider, so the Edit slice owns them. The manual is a Help menu entry that needs no document.
/// </para>
/// </remarks>
internal sealed class IrisScriptCommands(
	DocumentSession documents,
	NewFileService newFiles,
	IFileShell shell,
	IScriptResourceLocator resources,
	IMessageBoxService messages,
	ILocalizationService localization,
	ILogger<IrisScriptCommands> logger)
{
	/// <summary>
	/// Creates the command descriptors.
	/// </summary>
	/// <returns>The commands, in menu order.</returns>
	public IEnumerable<CommandDescriptor> Create()
	{
		yield return CommandDescriptor
			.CreateWithoutResult(IrisScriptCommandIds.TypeFirstAvailableId, CommandKind.Action, (_, _) => TypeFirstAvailableId())
			.WithAvailability(NotIrisScriptReason);

		yield return CommandDescriptor
			.CreateWithoutResult(IrisScriptCommandIds.NewInclude, CommandKind.Interactive, (_, cancellationToken) => NewIncludeAsync(cancellationToken))
			.WithIcon("General/create_new")
			.WithAvailability(NotIrisScriptReason);

		yield return CommandDescriptor
			.CreateWithoutResult(IrisScriptCommandIds.OpenManual, CommandKind.Action, (_, _) => OpenManual())
			.WithIcon("General/help");
	}

	private string? NotIrisScriptReason()
		=> documents.ActiveView is { } view && IsIrisScript(view) ? null : localization["~TombIDE.IrisScript.NotAIrisScriptDocument"];

	private static bool IsIrisScript(ScriptEditorView view)
		=> view.ScriptLanguage.Id == IrisScriptIds.Language;

	private Task TypeFirstAvailableId()
	{
		if (documents.ActiveView is not { } view || !IsIrisScript(view) || documents.BindingOf(view)?.GetFeatures() is not IrisScriptFeatureSet features)
			return Task.CompletedTask;

		var text = new StringTextSnapshot(view.Editor.Document.Text);
		int index = features.IndexService.GetNextFreeIndex(text, view.Editor.CaretOffset);

		// -1: the line is no command that counts indices, or the command has no free one; the old studio typed nothing then.
		if (index != -1)
			view.Editor.TextArea.PerformTextInput(index.ToString(CultureInfo.InvariantCulture));

		return Task.CompletedTask;
	}

	private async Task NewIncludeAsync(CancellationToken cancellationToken)
	{
		if (documents.ActiveView is not { } view || !IsIrisScript(view) || view.DocumentUri?.LocalPath is not { } documentPath)
			return;

		// The new file opens in its own tab, so the editor that asked is kept to type into.
		EditorTab? created = await newFiles.CreateAsync(cancellationToken).ConfigureAwait(true);

		if (created?.DocumentUri.LocalPath is not { } createdPath)
			return;

		string folder = Path.GetDirectoryName(documentPath) ?? string.Empty;
		string relative = Path.GetRelativePath(folder, createdPath).Replace('/', '\\');

		view.Editor.TextArea.PerformTextInput($"\r\n#INCLUDE \"{relative}\"");
	}

	private Task OpenManual()
	{
		string path = resources.GetPath(ScriptResourceArea.Resources, "IrisScript", "TRNG Script Reference Manual.pdf");

		if (!File.Exists(path))
		{
			logger.LogWarning("The script manual {Path} is not installed.", path);

			return messages.ShowErrorAsync(localization.Format("~TombIDE.IrisScript.ManualMissing", path), localization["~TombIDE.IrisScript.ManualCaption"]);
		}

		shell.Open(path);

		return Task.CompletedTask;
	}
}
