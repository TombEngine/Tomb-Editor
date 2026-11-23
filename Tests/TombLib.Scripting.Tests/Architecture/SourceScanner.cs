using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System.Text.RegularExpressions;

namespace TombLib.Scripting.Tests.Architecture;

/// <summary>
/// Syntax-aware source rules for the studio architecture tests. The rules look at tokens, so a name in a comment is never a
/// finding and a fully qualified or global use is never missed, which a text search cannot promise.
/// </summary>
internal static partial class SourceScanner
{
	private static readonly string[] s_projectModelIdentifiers = ["TRVersion", "IGameProject", "ILevelProject", "TrprojFile"];

	private static readonly string[] s_projectModelLiterals = [".trproj", ".trlvl"];

	// The helpers of TombIDE.Shared that carry engine knowledge and shell state; the studio takes paths from engine profiles instead (plan T27).
	private static readonly string[] s_legacyHelperIdentifiers = ["PathHelper", "GameVersionHelper", "SharedMethods", "DefaultLayouts"];

	[GeneratedRegex(@"^(TombEngine|TEN|TRX)")]
	private static partial Regex EngineIdentifierPattern();

	[GeneratedRegex(@"\b(TombEngine|TEN|TRX)\w*\b|\.API")]
	private static partial Regex EngineLiteralPattern();

	/// <summary>
	/// Enumerates the C# sources of a folder, leaving out build output.
	/// </summary>
	/// <param name="folder">The folder to scan.</param>
	/// <returns>The full paths of the source files.</returns>
	public static IEnumerable<string> EnumerateSources(string folder)
	{
		string obj = Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar;
		string bin = Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar;

		return Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories)
			.Where(file => !file.Contains(obj, StringComparison.Ordinal) && !file.Contains(bin, StringComparison.Ordinal));
	}

	/// <summary>
	/// Determines whether a source names the project model: <c>TRVersion</c>, <c>IGameProject</c>, <c>ILevelProject</c>,
	/// <c>TrprojFile</c>, a <c>.trproj</c> or a <c>.trlvl</c> literal.
	/// </summary>
	/// <param name="source">The C# source text.</param>
	/// <returns><see langword="true"/> when a token, not a comment, names the project model.</returns>
	public static bool UsesProjectModel(string source)
	{
		SyntaxToken[] tokens = Tokenize(source);

		return tokens.Any(static token => token.IsKind(SyntaxKind.IdentifierToken) && s_projectModelIdentifiers.Contains(token.ValueText))
			|| tokens.Any(static token => IsStringLiteral(token) && s_projectModelLiterals.Any(literal => token.ValueText.Contains(literal, StringComparison.OrdinalIgnoreCase)));
	}

	/// <summary>
	/// Determines whether a source uses a type from <c>TombIDE.Shared</c>: a using directive (global and static ones too) or a
	/// fully qualified name.
	/// </summary>
	/// <param name="source">The C# source text.</param>
	/// <returns><see langword="true"/> when the token sequence <c>TombIDE . Shared</c> appears outside a comment or literal.</returns>
	public static bool UsesTombIdeShared(string source)
	{
		SyntaxToken[] tokens = Tokenize(source);

		for (int i = 0; i + 2 < tokens.Length; i++)
		{
			bool isStart = i == 0 || !tokens[i - 1].IsKind(SyntaxKind.DotToken);

			if (isStart
				&& tokens[i].IsKind(SyntaxKind.IdentifierToken) && tokens[i].ValueText == "TombIDE"
				&& tokens[i + 1].IsKind(SyntaxKind.DotToken)
				&& tokens[i + 2].IsKind(SyntaxKind.IdentifierToken) && tokens[i + 2].ValueText == "Shared")
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// Determines whether a source uses a legacy helper of <c>TombIDE.Shared</c>: <c>PathHelper</c>, <c>GameVersionHelper</c>, <c>SharedMethods</c>,
	/// <c>DefaultLayouts</c> or the singleton <c>IDE.Instance</c>.
	/// </summary>
	/// <param name="source">The C# source text.</param>
	/// <returns><see langword="true"/> when a token, not a comment or literal, names one of them.</returns>
	public static bool UsesLegacyHelpers(string source)
	{
		SyntaxToken[] tokens = Tokenize(source);

		if (tokens.Any(static token => token.IsKind(SyntaxKind.IdentifierToken) && s_legacyHelperIdentifiers.Contains(token.ValueText)))
			return true;

		for (int i = 0; i + 2 < tokens.Length; i++)
		{
			if (tokens[i].IsKind(SyntaxKind.IdentifierToken) && tokens[i].ValueText == "IDE"
				&& tokens[i + 1].IsKind(SyntaxKind.DotToken)
				&& tokens[i + 2].IsKind(SyntaxKind.IdentifierToken) && tokens[i + 2].ValueText == "Instance")
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// Determines whether a source holds an engine-specific constant: an identifier that starts with <c>TombEngine</c>,
	/// <c>TEN</c> or <c>TRX</c>, or a string literal that names them or the <c>.API</c> folder.
	/// </summary>
	/// <param name="source">The C# source text.</param>
	/// <returns><see langword="true"/> when a token, not a comment, holds an engine constant.</returns>
	public static bool UsesEngineConstants(string source)
	{
		SyntaxToken[] tokens = Tokenize(source);

		return tokens.Any(static token => token.IsKind(SyntaxKind.IdentifierToken) && EngineIdentifierPattern().IsMatch(token.ValueText))
			|| tokens.Any(static token => IsStringLiteral(token) && EngineLiteralPattern().IsMatch(token.ValueText));
	}

	private static SyntaxToken[] Tokenize(string source)
		=> [.. CSharpSyntaxTree.ParseText(source).GetRoot().DescendantTokens()];

	private static bool IsStringLiteral(SyntaxToken token)
	{
		return token.Kind() is SyntaxKind.StringLiteralToken
			or SyntaxKind.InterpolatedStringTextToken
			or SyntaxKind.SingleLineRawStringLiteralToken
			or SyntaxKind.MultiLineRawStringLiteralToken
			or SyntaxKind.Utf8StringLiteralToken;
	}
}
