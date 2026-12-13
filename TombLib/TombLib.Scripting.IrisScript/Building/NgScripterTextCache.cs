using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Scripting.IrisScript.Building;

/// <summary>
/// Reads the text of the files that an analysis or a build reports diagnostics for, once each: the unsaved buffer of the application
/// when there is one, else the file as the compiler reads it and as the editor shows it (see <see cref="NgScripterText"/>).
/// </summary>
/// <remarks>
/// The diagnostics of IrisScript count columns and lengths in the text of the compiler, so the diagnostic mapper reads them against it
/// and moves the range to the text of the editor. A file that cannot be read has no text, and its diagnostics keep their line and column without a precise range. A cache serves one run, one
/// call at a time (the asynchronous read may continue on another thread, but never overlaps another call).
/// </remarks>
internal sealed class NgScripterTextCache
{
	private readonly IReadOnlyDictionary<string, string>? _buffers;
	private readonly IReadOnlyDictionary<string, string>? _openTexts;
	private readonly Dictionary<string, NgScripterText?> _texts = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>
	/// Initializes a new instance of the <see cref="NgScripterTextCache"/> class.
	/// </summary>
	/// <param name="buffers">The unsaved text of the open documents, keyed by full path, or <see langword="null"/> for none.</param>
	/// <param name="openTexts">
	/// The text that the editors show for the open documents, keyed by full path, or <see langword="null"/> for none; the text of a document
	/// that equals its file tells how the editor decoded the file.
	/// </param>
	public NgScripterTextCache(IReadOnlyDictionary<string, string>? buffers = null, IReadOnlyDictionary<string, string>? openTexts = null)
	{
		_buffers = buffers;
		_openTexts = openTexts;
	}

	/// <summary>
	/// Gets the text of a file.
	/// </summary>
	/// <param name="filePath">The full path of the file, or <see langword="null"/>.</param>
	/// <returns>The text, or <see langword="null"/> when there is no path or the file cannot be read.</returns>
	public NgScripterText? Get(string? filePath)
	{
		if (filePath is null)
			return null;

		if (TryGetKnown(filePath, out NgScripterText? known))
			return known;

		NgScripterText? text = null;

		try
		{
			text = NgScripterText.FromBytes(File.ReadAllBytes(filePath), GetOpenText(filePath));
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
	public async Task<NgScripterText?> GetAsync(string? filePath, CancellationToken cancellationToken)
	{
		if (filePath is null)
			return null;

		if (TryGetKnown(filePath, out NgScripterText? known))
			return known;

		NgScripterText? text = null;

		try
		{
			text = NgScripterText.FromBytes(await File.ReadAllBytesAsync(filePath, cancellationToken).ConfigureAwait(false), GetOpenText(filePath));
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// A diagnostic keeps its line and column when the file cannot be read for a precise range.
		}

		_texts[filePath] = text;

		return text;
	}

	private string? GetOpenText(string filePath)
		=> _openTexts is not null && _openTexts.TryGetValue(filePath, out string? openText) ? openText : null;

	// The text of a file that was read before, or the unsaved buffer of the application.
	private bool TryGetKnown(string filePath, out NgScripterText? text)
	{
		if (_texts.TryGetValue(filePath, out text))
			return true;

		if (_buffers is not null && _buffers.TryGetValue(filePath, out string? buffer))
		{
			text = NgScripterText.Of(buffer);
			_texts[filePath] = text;

			return true;
		}

		return false;
	}
}
