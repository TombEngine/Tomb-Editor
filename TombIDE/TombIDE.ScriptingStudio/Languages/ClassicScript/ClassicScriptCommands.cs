using ICSharpCode.AvalonEdit.Document;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents.Views.Layout;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.MessageBox;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Languages.ClassicScript.StringTable;
using TombLib.Scripting;
using TombLib.Scripting.ClassicScript;
using TombLib.Scripting.Resources;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Dialogs;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Languages.ClassicScript;

/// <summary>
/// The commands of the ClassicScript module (plan T47e; parity inventory 1b, 1c): type the first available ID, new file at the caret, and the manual.
/// </summary>
/// <remarks>
/// <para>
/// Each command acts on the active editor and is unavailable, with the reason, while the active document is not a ClassicScript document. Reindent
/// (<c>document.reindent</c>) and open link (<c>edit.openLink</c>) are not here: they work on any language that has a formatting or a document link
/// provider, so the Edit slice owns them. The manual is a Help menu entry that needs no document.
/// </para>
/// </remarks>
internal sealed class ClassicScriptCommands(
	DocumentSession documents,
	NewFileService newFiles,
	IFileShell shell,
	IScriptResourceLocator resources,
	IMessageBoxService messages,
	ILocalizationService localization,
	ILogger<ClassicScriptCommands> logger)
{
	private const string DocumentMenu = "Document";
	private const string HelpMenu = "Help";

	// The answer of FindStringTableDocument for the last text that was asked about (the availability is queried on every state change, and the check copies the document).
	private (ScriptEditorView View, string Path, ITextSourceVersion Version, bool IsTable)? _stringTableAnswer;

	/// <summary>
	/// Creates the command descriptors.
	/// </summary>
	/// <returns>The commands, in menu order.</returns>
	public IEnumerable<CommandDescriptor> Create()
	{
		yield return CommandDescriptor
			.CreateWithoutResult(ClassicScriptCommandIds.TypeFirstAvailableId, CommandKind.Action, (_, _) => TypeFirstAvailableId())
			.WithMenuPlacement(DocumentMenu, beginsGroup: true)
			.WithAvailability(NotClassicScriptReason);

		yield return CommandDescriptor
			.CreateWithoutResult(ClassicScriptCommandIds.NewInclude, CommandKind.Interactive, (_, cancellationToken) => NewIncludeAsync(cancellationToken))
			.WithMenuPlacement(DocumentMenu)
			.WithAvailability(NotClassicScriptReason);

		// The two views of a language file: the string table and the text, each beside the other, on one document.
		yield return CommandDescriptor
			.CreateWithoutResult(ClassicScriptCommandIds.ViewCode, CommandKind.Action, (_, _) => ViewCodeAsync())
			.WithMenuPlacement(DocumentMenu, beginsGroup: true)
			.WithAvailability(() => documents.ActiveEditor is StringTableEditor ? null : localization["~TombIDE.ClassicScript.NotAStringTable"]);

		yield return CommandDescriptor
			.CreateWithoutResult(ClassicScriptCommandIds.OpenStringTable, CommandKind.Action, (_, _) => OpenStringTableAsync())
			.WithMenuPlacement(DocumentMenu)
			.WithAvailability(() => FindStringTableDocument() is null ? localization["~TombIDE.ClassicScript.NotAStringTable"] : null);

		yield return CommandDescriptor
			.CreateWithoutResult(ClassicScriptCommandIds.OpenManual, CommandKind.Action, (_, _) => OpenManual())
			.WithMenuPlacement(HelpMenu);
	}

	private string? NotClassicScriptReason()
		=> documents.ActiveView is { } view && IsClassicScript(view) ? null : localization["~TombIDE.ClassicScript.NotAClassicScriptDocument"];

	private static bool IsClassicScript(ScriptEditorView view)
		=> view.ScriptLanguage.Id == ClassicScriptIds.Language;

	private Task TypeFirstAvailableId()
	{
		if (documents.ActiveView is not { } view || !IsClassicScript(view) || documents.BindingOf(view)?.GetFeatures() is not ClassicScriptFeatureSet features)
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
		if (documents.ActiveView is not { } view || !IsClassicScript(view) || view.DocumentUri?.LocalPath is not { } documentPath)
			return;

		// The new file opens in its own tab, so the editor that asked is kept to type into.
		EditorTab? created = await newFiles.CreateAsync(cancellationToken).ConfigureAwait(true);

		if (created?.DocumentUri.LocalPath is not { } createdPath)
			return;

		string folder = Path.GetDirectoryName(documentPath) ?? string.Empty;
		string relative = Path.GetRelativePath(folder, createdPath).Replace('/', '\\');

		view.Editor.TextArea.PerformTextInput($"\r\n#INCLUDE \"{relative}\"");
	}

	private Task ViewCodeAsync()
		=> documents.ActiveEditor is StringTableEditor editor ? editor.ViewModel.ViewCodeCommand.ExecuteAsync(null) : Task.CompletedTask;

	// The path of the active text document when it is a language file that the string table can show; the answer is kept for the version of the text.
	private string? FindStringTableDocument()
	{
		if (documents.ActiveView is not { } view || !IsClassicScript(view) || view.DocumentUri?.LocalPath is not { } path)
			return null;

		// Every change of the text gives the document a new version object.
		ITextSourceVersion version = view.Editor.Document.Version;

		if (_stringTableAnswer is { } known && ReferenceEquals(known.View, view) && ReferenceEquals(known.Version, version) && known.Path == path)
			return known.IsTable ? path : null;

		string fileName = Path.GetFileName(path);
		var text = new StringTextSnapshot(view.Editor.Document.Text);
		bool isTable = view.ScriptLanguage.CustomEditors.Any(contribution => contribution.EditorId == ClassicScriptLanguage.StringTableEditorId && contribution.Matches(fileName, text));

		_stringTableAnswer = (view, path, version, isTable);

		return isTable ? path : null;
	}

	private async Task OpenStringTableAsync()
	{
		if (FindStringTableDocument() is { } path)
			_ = await documents.OpenAsync(path, editorId: ClassicScriptLanguage.StringTableEditorId).ConfigureAwait(true);
	}

	private Task OpenManual()
	{
		string path = resources.GetPath(ScriptResourceArea.Resources, "ClassicScript", "TRNG Script Reference Manual.pdf");

		if (!File.Exists(path))
		{
			logger.LogWarning("The script manual {Path} is not installed.", path);

			return messages.ShowErrorAsync(localization.Format("~TombIDE.ClassicScript.ManualMissing", path), localization["~TombIDE.ClassicScript.ManualCaption"]);
		}

		shell.Open(path);

		return Task.CompletedTask;
	}
}
