using System;

namespace TombLib.Scripting.IO;

/// <summary>
/// The exception thrown when a script file holds a character that Windows-1252 cannot represent and the file is about to be written
/// for a game that needs Windows-1252.
/// </summary>
/// <remarks>
/// The game reads compiled strings as Windows-1252 and may crash on any other encoding, so such a character is never replaced
/// by <c>?</c>: the build stops and names the place.
/// </remarks>
public sealed class ScriptEncodingException : InvalidOperationException
{
	/// <summary>
	/// Initializes a new instance of the <see cref="ScriptEncodingException"/> class.
	/// </summary>
	/// <param name="filePath">The file that holds the character.</param>
	/// <param name="line">The one-based line of the character.</param>
	/// <param name="character">The one-based position of the character in its line.</param>
	/// <param name="text">The character, or the surrogate pair, as text.</param>
	public ScriptEncodingException(string filePath, int line, int character, string text)
		: base($"{filePath}({line},{character}): the character '{text}' (U+{char.ConvertToUtf32(text, 0):X4}) cannot be written in Windows-1252, which the game requires. Remove or replace it.")
	{
		FilePath = filePath;
		Line = line;
		Character = character;
		Text = text;
	}

	/// <summary>
	/// Gets the file that holds the character.
	/// </summary>
	public string FilePath { get; }

	/// <summary>
	/// Gets the one-based line of the character.
	/// </summary>
	public int Line { get; }

	/// <summary>
	/// Gets the one-based position of the character in its line.
	/// </summary>
	public int Character { get; }

	/// <summary>
	/// Gets the character, or the surrogate pair, as text.
	/// </summary>
	public string Text { get; }
}
