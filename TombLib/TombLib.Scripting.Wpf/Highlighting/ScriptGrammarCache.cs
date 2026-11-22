using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.TextMate.Wpf;
using System;
using System.Collections.Concurrent;
using System.IO;
using TextMateSharp.Grammars;

namespace TombLib.Scripting.Wpf.Highlighting;

/// <summary>
/// Reads each TextMate grammar file once and shares the grammar between the editors of its language.
/// </summary>
/// <remarks>
/// A grammar is immutable, so one read serves every editor; the read costs about ten milliseconds, which a window with several
/// scripts open would otherwise pay again for each. An entry is read again when the file changed (its write time), so a grammar
/// that a developer edits takes effect in the next editor.
/// </remarks>
internal static class ScriptGrammarCache
{
	private static readonly ConcurrentDictionary<string, Entry> s_grammars = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>
	/// Gets the grammar of a file.
	/// </summary>
	/// <param name="path">The full path of the <c>.tmLanguage.json</c> file.</param>
	/// <param name="logger">Receives the reason when the grammar cannot be read.</param>
	/// <returns>The grammar, or <see langword="null"/> when the file is missing or holds no usable grammar (the editor then shows plain text).</returns>
	public static IGrammar? TryGet(string path, ILogger logger)
	{
		try
		{
			DateTime writeTime = File.GetLastWriteTimeUtc(path);

			if (s_grammars.TryGetValue(path, out Entry? cached) && cached.WriteTime == writeTime)
				return cached.Grammar;

			IGrammar grammar = TextMateGrammarReader.ReadFile(path);

			s_grammars[path] = new Entry(grammar, writeTime);

			return grammar;
		}
		catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
		{
			logger.LogWarning(exception, "The editor shows plain text: the TextMate grammar '{Path}' could not be read.", path);

			return null;
		}
	}

	private sealed record Entry(IGrammar Grammar, DateTime WriteTime);
}
