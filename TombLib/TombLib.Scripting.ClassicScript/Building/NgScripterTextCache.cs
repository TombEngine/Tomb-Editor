using Nickelony.CodeKit.Text;
using System;
using System.Collections.Generic;
using System.IO;
using TombLib.Scripting.IO;

namespace TombLib.Scripting.ClassicScript.Building;

/// <summary>
/// Reads the text of the files that an analysis or a build reports diagnostics for, once each, as the compiler read them: the unsaved
/// buffer of the application when there is one, else the file as Windows-1252 text.
/// </summary>
/// <remarks>
/// The diagnostics of NG_Scripter.NET count columns and lengths in this text, so the diagnostic mapper reads them against it. A file
/// that cannot be read has no text, and its diagnostics keep their line and column without a precise range. A cache serves one run on
/// one thread.
/// </remarks>
internal sealed class NgScripterTextCache
{
	private readonly IReadOnlyDictionary<string, string>? _buffers;
	private readonly Dictionary<string, ITextSnapshot?> _texts = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>
	/// Initializes a new instance of the <see cref="NgScripterTextCache"/> class.
	/// </summary>
	/// <param name="buffers">The unsaved text of the open documents, keyed by full path, or <see langword="null"/> for none.</param>
	public NgScripterTextCache(IReadOnlyDictionary<string, string>? buffers = null)
		=> _buffers = buffers;

	/// <summary>
	/// Gets the text of a file.
	/// </summary>
	/// <param name="filePath">The full path of the file, or <see langword="null"/>.</param>
	/// <returns>The text, or <see langword="null"/> when there is no path or the file cannot be read.</returns>
	public ITextSnapshot? Get(string? filePath)
	{
		if (filePath is null)
			return null;

		if (_texts.TryGetValue(filePath, out ITextSnapshot? cached))
			return cached;

		ITextSnapshot? text = null;

		if (_buffers is not null && _buffers.TryGetValue(filePath, out string? buffer))
		{
			text = new StringTextSnapshot(buffer);
		}
		else
		{
			try
			{
				text = new StringTextSnapshot(File.ReadAllText(filePath, ScriptEncodings.Windows1252));
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				// A diagnostic keeps its line and column when the file cannot be read for a precise range.
			}
		}

		_texts[filePath] = text;

		return text;
	}
}
