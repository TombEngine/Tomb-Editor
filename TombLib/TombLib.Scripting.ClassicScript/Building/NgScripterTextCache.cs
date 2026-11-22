using Nickelony.CodeKit.Text;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.IO;

namespace TombLib.Scripting.ClassicScript.Building;

/// <summary>
/// Reads the text of the files that an analysis or a build reports diagnostics for, once each, as the compiler read them: the unsaved
/// buffer of the application when there is one, else the file as Windows-1252 text.
/// </summary>
/// <remarks>
/// The diagnostics of NG_Scripter.NET count columns and lengths in this text, so the diagnostic mapper reads them against it. A file
/// that cannot be read has no text, and its diagnostics keep their line and column without a precise range. A cache serves one run, one
/// call at a time (the asynchronous read may continue on another thread, but never overlaps another call).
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

		if (TryGetKnown(filePath, out ITextSnapshot? known))
			return known;

		ITextSnapshot? text = null;

		try
		{
			text = new StringTextSnapshot(File.ReadAllText(filePath, ScriptEncodings.Windows1252));
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// A diagnostic keeps its line and column when the file cannot be read for a precise range.
		}

		_texts[filePath] = text;

		return text;
	}

	/// <summary>
	/// Gets the text of a file, reading it without blocking and stopping when the analysis is canceled.
	/// </summary>
	/// <param name="filePath">The full path of the file, or <see langword="null"/>.</param>
	/// <param name="cancellationToken">The token of the analysis.</param>
	/// <returns>The text, or <see langword="null"/> when there is no path or the file cannot be read.</returns>
	/// <exception cref="OperationCanceledException">The token was canceled while the file was read.</exception>
	public async Task<ITextSnapshot?> GetAsync(string? filePath, CancellationToken cancellationToken)
	{
		if (filePath is null)
			return null;

		if (TryGetKnown(filePath, out ITextSnapshot? known))
			return known;

		ITextSnapshot? text = null;

		try
		{
			text = new StringTextSnapshot(await File.ReadAllTextAsync(filePath, ScriptEncodings.Windows1252, cancellationToken).ConfigureAwait(false));
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// A diagnostic keeps its line and column when the file cannot be read for a precise range.
		}

		_texts[filePath] = text;

		return text;
	}

	// The text of a file that was read before, or the unsaved buffer of the application.
	private bool TryGetKnown(string filePath, out ITextSnapshot? text)
	{
		if (_texts.TryGetValue(filePath, out text))
			return true;

		if (_buffers is not null && _buffers.TryGetValue(filePath, out string? buffer))
		{
			text = new StringTextSnapshot(buffer);
			_texts[filePath] = text;

			return true;
		}

		return false;
	}
}
