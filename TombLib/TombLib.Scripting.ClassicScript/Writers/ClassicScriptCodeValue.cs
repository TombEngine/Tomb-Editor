using Nickelony.CodeKit.Editor.Comments;
using Nickelony.CodeKit.Editor.Scanning;
using Nickelony.CodeKit.Text;

namespace TombLib.Scripting.ClassicScript.Writers;

/// <summary>
/// Replaces a name inside the code part of a ClassicScript line and leaves a trailing comment alone.
/// </summary>
internal static class ClassicScriptCodeValue
{
	private static readonly CommentSyntax s_commentSyntax = new(";", null, StringLiteralStyles.None);

	/// <summary>
	/// Replaces every occurrence of <paramref name="oldName"/> in the code part of the line.
	/// </summary>
	/// <param name="lineText">The text of the line, without its terminator.</param>
	/// <param name="oldName">The name to replace.</param>
	/// <param name="newName">The new name.</param>
	/// <returns>The line with the code part rewritten and the comment unchanged.</returns>
	public static string Replace(string lineText, string oldName, string newName)
	{
		TextRange codeRange = CommentOperations.GetCodeRange(lineText, s_commentSyntax);
		string codeText = lineText[..codeRange.Length];

		return codeText.Replace(oldName, newName) + lineText[codeRange.Length..];
	}
}
