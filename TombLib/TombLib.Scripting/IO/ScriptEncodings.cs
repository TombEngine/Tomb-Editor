using System.Text;

namespace TombLib.Scripting.IO;

/// <summary>
/// Provides the encodings that script and language files use. The classic engines read Windows-1252 text.
/// </summary>
public static class ScriptEncodings
{
	private static readonly Encoding s_windows1252 = CreateWindows1252();

	/// <summary>
	/// Gets the Windows-1252 encoding, which decodes every byte and replaces a character it cannot encode with <c>?</c>.
	/// </summary>
	public static Encoding Windows1252 => s_windows1252;

	private static Encoding CreateWindows1252()
	{
		// The code page encodings are not part of the default set on .NET; registering twice is harmless.
		Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

		return Encoding.GetEncoding(1252);
	}
}
