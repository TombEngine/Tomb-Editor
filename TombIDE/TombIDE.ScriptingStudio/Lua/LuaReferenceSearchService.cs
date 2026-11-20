#nullable enable

using Nickelony.CodeKit.Editor.Wpf.Text;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.FileSystem;
using Nickelony.CodeKit.Documents.Views.Coordination;
using Nickelony.Lsp.Provider.Abstractions;
using Nickelony.Toolkit.TextFiles;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.UI.Presentation;
using TombLib.Scripting.UI.Bases;
using TombLib.Scripting.UI.Editors;

namespace TombIDE.ScriptingStudio.Lua;

internal sealed class LuaReferenceSearchService(
	ITextEditorHost textEditorHost,
	IReferenceProvider referencesProvider,
	string scriptRootDirectoryPath,
	IDocumentViewCoordinator? documentManager = null)
{
	private readonly ITextEditorHost _textEditorHost = textEditorHost ?? throw new ArgumentNullException(nameof(textEditorHost));
	private readonly IReferenceProvider _referencesProvider = referencesProvider ?? throw new ArgumentNullException(nameof(referencesProvider));
	private readonly string _scriptRootDirectoryPath = scriptRootDirectoryPath ?? string.Empty;
	private readonly IDocumentViewCoordinator? _documentManager = documentManager;

	// A language-server provider reports whether its server finds references; any other provider is taken to support it.
	public bool SupportsReferences => _referencesProvider is not ILanguageServerCapabilitiesSource capabilitiesSource
		|| capabilitiesSource.Capabilities.SupportsReferences;

	public async Task<IReadOnlyList<TextReferenceGroup>> FindReferencesAsync(LuaEditor editor, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(editor);

		IReadOnlyList<ReferenceLocation> references = await _referencesProvider
			.GetReferencesAsync(
				new ReferenceRequest(
					editor.LanguageDocumentUri,
					editor.Text,
					editor.CaretOffset),
				cancellationToken)
			.ConfigureAwait(true);

		return await BuildReferenceGroupsAsync(references, cancellationToken).ConfigureAwait(true);
	}

	private async Task<IReadOnlyList<TextReferenceGroup>> BuildReferenceGroupsAsync(
		IReadOnlyList<ReferenceLocation> references,
		CancellationToken cancellationToken)
	{
		if (references.Count == 0)
			return [];

		var snapshotCache = new Dictionary<string, ITextSnapshot?>(StringComparer.OrdinalIgnoreCase);
		var groups = new List<TextReferenceGroup>();

		// A reference in a document that is no file has no path to show or open, so it is left out.
		foreach (IGrouping<string, ReferenceLocation> fileGroup in references
			.Where(reference => reference.DocumentUri.IsFile)
			.GroupBy(reference => reference.DocumentUri.LocalPath!, StringComparer.OrdinalIgnoreCase)
			.OrderBy(group => GetDisplayPath(group.Key), StringComparer.OrdinalIgnoreCase))
		{
			var items = new List<TextReferenceListItem>();
			foreach (ReferenceLocation reference in fileGroup
				.OrderBy(reference => reference.Range.Start.Line)
				.ThenBy(reference => reference.Range.Start.Character))
			{
				items.Add(new TextReferenceListItem(
					reference.DocumentUri.LocalPath!,
					reference.Range,
					reference.Range.Start.Line + 1,
					reference.Range.Start.Character + 1,
					await GetPreviewTextAsync(
						reference.DocumentUri.LocalPath!,
						reference.Range.Start.Line + 1,
						snapshotCache,
						cancellationToken).ConfigureAwait(true)));
			}

			groups.Add(new TextReferenceGroup(fileGroup.Key, GetDisplayPath(fileGroup.Key), [.. items]));
		}

		return groups;
	}

	private string GetDisplayPath(string filePath)
	{
		string fullFilePath = Path.GetFullPath(filePath);
		string fullScriptRootPath = Path.GetFullPath(_scriptRootDirectoryPath);

		if (!fullScriptRootPath.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
			fullScriptRootPath += Path.DirectorySeparatorChar;

		if (fullFilePath.StartsWith(fullScriptRootPath, StringComparison.OrdinalIgnoreCase))
			return Path.GetRelativePath(fullScriptRootPath, fullFilePath);

		return fullFilePath;
	}

	private async Task<string> GetPreviewTextAsync(
		string filePath,
		int lineNumber,
		Dictionary<string, ITextSnapshot?> snapshotCache,
		CancellationToken cancellationToken)
	{
		if (!snapshotCache.TryGetValue(filePath, out ITextSnapshot? snapshot))
		{
			snapshot = await TryGetSnapshotAsync(filePath, cancellationToken).ConfigureAwait(true);
			snapshotCache[filePath] = snapshot;
		}

		return TryGetSnapshotLineText(snapshot, lineNumber)?.Trim() ?? string.Empty;
	}

	private async Task<ITextSnapshot?> TryGetSnapshotAsync(string filePath, CancellationToken cancellationToken)
	{
		TextEditorBase? textEditor = _textEditorHost.GetOpenEditors(filePath)
			.OfType<TextEditorBase>()
			.FirstOrDefault();

		if (textEditor is not null)
			return new TextDocumentSnapshot(textEditor.Document);

		if (_documentManager is null)
			return null;

DocumentViewCoordinatorOpenResult result = await _documentManager
			.OpenAsync(filePath, DefaultWorkspaceOpenOptions, cancellationToken)
			.ConfigureAwait(true);

		return result.Snapshot?.Text;
	}

	private static string? TryGetSnapshotLineText(ITextSnapshot? snapshot, int lineNumber)
	{
		if (snapshot is null || lineNumber < 1 || lineNumber > snapshot.LineCount)
			return null;

		ITextLine line = snapshot.GetLineByNumber(lineNumber);
		return snapshot.GetText(line.Offset, line.Length);
	}

	private static readonly DocumentOpenOptions DefaultWorkspaceOpenOptions = new()
	{
		NoBomEncodings = [TextEncoding.Utf8],
		NewFileFormat = new TextFileFormat(TextEncoding.Utf8, false, LineTerminatorStyle.Lf)
	};
}
