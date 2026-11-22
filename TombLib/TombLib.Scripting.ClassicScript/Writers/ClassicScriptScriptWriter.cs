using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Text.RegularExpressions;
using TombLib.Scripting.ClassicScript.Services;
using TombLib.Scripting.Editing;

namespace TombLib.Scripting.ClassicScript.Writers;

/// <summary>
/// Produces the edits that level automation makes to a ClassicScript <c>Script.txt</c>: appending a level block, adding a
/// plugin entry and renaming a level. Every method reads a snapshot and returns a workspace edit that the host applies in one
/// undo step; <see langword="null"/> means there is nothing to change.
/// </summary>
public sealed class ClassicScriptScriptWriter
{
	private static readonly Regex s_nameCommandRegex = new(@"^\s*\bName\s*=\s*", RegexOptions.IgnoreCase);

	private readonly IClassicScriptCommandService _commandService;
	private readonly IClassicScriptIndexService _indexService;
	private readonly IClassicScriptLineService _lineService;

	/// <summary>
	/// Initializes a new instance of the <see cref="ClassicScriptScriptWriter"/> class.
	/// </summary>
	/// <param name="commandService">The command service that locates sections.</param>
	/// <param name="indexService">The index service that finds the next free plugin index.</param>
	/// <param name="lineService">The line service that cleans lines before they are matched.</param>
	public ClassicScriptScriptWriter(
		IClassicScriptCommandService commandService,
		IClassicScriptIndexService indexService,
		IClassicScriptLineService lineService)
	{
		_commandService = commandService;
		_indexService = indexService;
		_lineService = lineService;
	}

	/// <summary>
	/// Appends a level block (a <c>[Level]</c> section with its commands) at the end of the script, on its own lines.
	/// </summary>
	/// <param name="documentUri">The script file.</param>
	/// <param name="script">The text of the script.</param>
	/// <param name="levelBlock">The text of the block, without surrounding line breaks.</param>
	/// <returns>The edit that appends the block.</returns>
	public WorkspaceEdit AppendLevelBlock(DocumentUri documentUri, ITextSnapshot script, string levelBlock)
	{
		string text = Environment.NewLine + levelBlock + Environment.NewLine;
		TextEdit edit = SnapshotEdits.Insert(script, script.TextLength, text);

		return new WorkspaceEdit([new TextDocumentEdit(documentUri, [edit])]);
	}

	/// <summary>
	/// Appends a plugin entry to the end of the <c>[Options]</c> section, with the next free plugin index.
	/// </summary>
	/// <param name="documentUri">The script file.</param>
	/// <param name="script">The text of the script.</param>
	/// <param name="pluginString">The plugin definition that follows the index.</param>
	/// <returns>
	/// The edit, or <see langword="null"/> when the script has no <c>[Options]</c> section or the plugin is already defined.
	/// </returns>
	public WorkspaceEdit? AddPluginEntry(DocumentUri documentUri, ITextSnapshot script, string pluginString)
	{
		if (_commandService.FindDocumentLineOfSection(script, "Options") is not { } optionsSectionLineNumber)
			return null;

		if (_commandService.IsPluginDefined(script, pluginString))
			return null;

		ITextLine optionsLine = script.GetLineByNumber(optionsSectionLineNumber);

		if (_commandService.GetLastLineOfCurrentSection(script, optionsLine.Offset) is not { } lastSectionLineNumber)
			return null;

		int nextFreePluginIndex = _indexService.GetNextFreeIndex(script, optionsLine.Offset, "Plugin");
		ITextLine lastSectionLine = script.GetLineByNumber(lastSectionLineNumber);
		int insertOffset = lastSectionLine.Offset + lastSectionLine.Length;

		string text = $"{Environment.NewLine}Plugin= {nextFreePluginIndex}, {pluginString}, IGNORE";

		return SnapshotEdits.ToWorkspaceEdit(documentUri, SnapshotEdits.Insert(script, insertOffset, text));
	}

	/// <summary>
	/// Renames a level in the <c>Name=</c> command of its <c>[Level]</c> block. Only the first block with that name changes.
	/// </summary>
	/// <param name="documentUri">The script file.</param>
	/// <param name="script">The text of the script.</param>
	/// <param name="oldName">The current level name.</param>
	/// <param name="newName">The new level name.</param>
	/// <returns>The edit, or <see langword="null"/> when no <c>Name=</c> command holds <paramref name="oldName"/>.</returns>
	public WorkspaceEdit? RenameLevelScript(DocumentUri documentUri, ITextSnapshot script, string oldName, string newName)
	{
		TextEdit? edit = SnapshotEdits.ReplaceFirstMatchingLine(script, lineText =>
		{
			if (!s_nameCommandRegex.IsMatch(lineText))
				return null;

			string cleanName = s_nameCommandRegex.Replace(_lineService.RemoveComments(lineText), string.Empty).Trim();

			return cleanName == oldName ? ClassicScriptCodeValue.Replace(lineText, oldName, newName) : null;
		});

		return SnapshotEdits.ToWorkspaceEdit(documentUri, edit);
	}
}
