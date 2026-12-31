using System;
using System.Security.Cryptography;
using System.Text;

namespace TombLib.Scripting.Editing;

/// <summary>
/// A short fingerprint of a text, so a reader can tell whether a document changed since it read it, whatever version numbers an editor gave it meanwhile.
/// </summary>
public static class TextFingerprint
{
	/// <summary>
	/// Computes the fingerprint of a text: two equal texts have the same fingerprint, and any change of a character, line terminator included, gives another one.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>Sixteen lowercase hexadecimal digits.</returns>
	public static string Of(string text)
		=> Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)), 0, 8).ToLowerInvariant();
}
