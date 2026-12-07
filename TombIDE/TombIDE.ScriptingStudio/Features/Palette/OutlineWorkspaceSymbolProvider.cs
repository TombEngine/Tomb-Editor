using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using Nickelony.CodeKit.LanguageFeatures.WorkspaceSymbols;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Languages;
using TombLib.Scripting.State;

namespace TombIDE.ScriptingStudio.Features.Palette;

/// <summary>
/// The workspace symbols of a language that has document symbols but no server (plan T47d): the symbols of every file of the binding, read through the outline of the
/// language (IrisScript, GameFlow, TRX). A file that is open is read from its editor; the others from the disk.
/// </summary>
/// <remarks>
/// The files are the ones that the binding owns below its root; a symbol is listed when its name contains the query (the palette ranks what is listed). The text of a
/// file is read again when the file changed (its time stamp), so a query that repeats with each key costs the outline of the changed files only.
/// </remarks>
internal sealed class OutlineWorkspaceSymbolProvider(ActiveBinding binding, LanguageBindingRegistry bindings, DocumentAccess documents) : IWorkspaceSymbolProvider
{
	private const int MaxSymbols = 2000;

	private readonly ConcurrentDictionary<string, (DateTime Stamp, string Text, IReadOnlyList<WorkspaceSymbol> Symbols)> _cache = new(StringComparer.OrdinalIgnoreCase);

	/// <inheritdoc/>
	public async Task<IReadOnlyList<WorkspaceSymbol>> GetWorkspaceSymbolsAsync(WorkspaceSymbolRequest request, CancellationToken cancellationToken = default)
	{
		if (binding.GetFeatures().Features.DocumentSymbols is not { } provider)
			return [];

		var result = new List<WorkspaceSymbol>();

		foreach (string path in EnumerateFiles())
		{
			cancellationToken.ThrowIfCancellationRequested();

			foreach (WorkspaceSymbol symbol in await ReadSymbolsAsync(provider, path, cancellationToken).ConfigureAwait(true))
			{
				if (request.Query.Length == 0 || symbol.Name.Contains(request.Query, StringComparison.OrdinalIgnoreCase))
					result.Add(symbol);

				if (result.Count >= MaxSymbols)
					return result;
			}
		}

		return result;
	}

	private IEnumerable<string> EnumerateFiles()
	{
		if (!Directory.Exists(binding.Root))
			yield break;

		foreach (string path in Directory.EnumerateFiles(binding.Root, "*", SearchOption.AllDirectories))
		{
			if (!ProjectStateFolder.IsExcludedRelativePath(Path.GetRelativePath(binding.Root, path)) && ReferenceEquals(bindings.FindBinding(path), binding))
				yield return path;
		}
	}

	private async Task<IReadOnlyList<WorkspaceSymbol>> ReadSymbolsAsync(IDocumentSymbolProvider provider, string path, CancellationToken cancellationToken)
	{
		var uri = DocumentUri.FromLocalPath(path);
		string? open = await documents.TryGetOpenTextAsync(uri).ConfigureAwait(true);
		DateTime stamp = File.GetLastWriteTimeUtc(path);
		string text;

		try
		{
			// A closed file is decoded as the documents are (strict UTF-8, then Windows-1252), so an accented name of a game script reads right.
			if (open is not null)
				text = open;
			else if (await documents.GetSnapshotAsync(path, cancellationToken).ConfigureAwait(true) is { } snapshot)
				text = snapshot.GetText(0, snapshot.TextLength);
			else
				return [];
		}
		catch (IOException)
		{
			return [];
		}

		// The cache holds what the text gave; an open document is never trusted to its time stamp, only to its text.
		if (_cache.TryGetValue(path, out var cached) && cached.Text == text && (open is not null || cached.Stamp == stamp))
			return cached.Symbols;

		// No answer lists nothing and is not cached, so the next search asks again.
		if (await provider.GetDocumentSymbolsAsync(new DocumentSymbolRequest(uri, text), cancellationToken).ConfigureAwait(true) is not { } symbols)
			return [];

		var flat = new List<WorkspaceSymbol>();

		Flatten(symbols, null, uri, LineStarts(text), flat);

		_cache[path] = (stamp, text, flat);

		return flat;
	}

	private static void Flatten(IReadOnlyList<DocumentSymbol> symbols, string? container, DocumentUri uri, int[] lineStarts, List<WorkspaceSymbol> into)
	{
		foreach (DocumentSymbol symbol in symbols)
		{
			TextRange? range = symbol.SelectionRange ?? symbol.Range;
			TextPositionRange? position = range is { } found ? new TextPositionRange(PositionOf(lineStarts, found.Offset), PositionOf(lineStarts, found.EndOffset)) : null;

			into.Add(new WorkspaceSymbol(symbol.Name, symbol.Kind, new WorkspaceSymbolLocation(uri, position)) { ContainerName = container });

			if (symbol.Children is { Count: > 0 } children)
				Flatten(children, symbol.Name, uri, lineStarts, into);
		}
	}

	private static int[] LineStarts(string text)
	{
		var starts = new List<int> { 0 };

		for (int i = 0; i < text.Length; i++)
		{
			if (text[i] == '\n')
				starts.Add(i + 1);
		}

		return [.. starts];
	}

	private static TextPosition PositionOf(int[] lineStarts, int offset)
	{
		int index = Array.BinarySearch(lineStarts, offset);
		int line = index >= 0 ? index : ~index - 1;

		return new TextPosition(line, offset - lineStarts[line]);
	}
}
