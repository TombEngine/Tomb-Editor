using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace TombLib.Scripting.Tests.Architecture;

/// <summary>
/// The source rules of the new TombIDE projects, added to the <c>SourceScanner</c> that the studio architecture tests use
/// (<c>Tests/TombLib.Scripting.Tests/Architecture/SourceScanner.cs</c>, linked into this project, not copied). They look at tokens and syntax nodes, so a name in a
/// comment is never a finding. The rule about engines is in <c>SourceScanner.EngineIdentity.cs</c>.
/// </summary>
internal static partial class SourceScanner
{
	// The namespaces of UI frameworks that the UI-free projects must not use. System.Windows.Input is allowed only for ICommand (see FindUiFrameworkUses).
	// System.Drawing is banned for the sake of a later port to another UI framework (the rule of the owner for Core). It is a rule about source only: the assembly cannot be banned,
	// because System.Drawing.Common reaches the projects through TombLib, so a type of it can still come in through a TombLib signature; what a source names is what the rule sees.
	private static readonly string[][] s_uiNamespaces =
	[
		["System", "Windows"],
		["System", "Drawing"],
		["System", "Xaml"],
		["Microsoft", "Xaml"],
		["DarkUI"],
		["TombLib", "Forms"],
		["TombLib", "WPF"],
	];

	// The namespaces of the legacy TombIDE projects. The root namespace of the TombIDE executable (TombIDE) is shared with the new projects, so its types
	// are caught by the assembly reference rule instead.
	private static readonly string[][] s_legacyTombIdeNamespaces =
	[
		["TombIDE", "Shared"],
		["TombIDE", "ProjectMaster"],
		["TombIDE", "Forms"],
		["TombIDE", "Controls"],
		["TombIDE", "Hosting"],
	];

	/// <summary>
	/// Finds the uses of UI framework namespaces: <c>System.Windows</c> and everything below it, <c>System.Drawing</c>, <c>System.Xaml</c>, <c>DarkUI</c>, <c>TombLib.Forms</c> and
	/// <c>TombLib.WPF</c>. <c>System.Windows.Input.ICommand</c> and the using directive of <c>System.Windows.Input</c> are allowed: the interface lives in
	/// System.ObjectModel and is what view models expose commands as.
	/// </summary>
	/// <param name="source">The C# source text.</param>
	/// <returns>The offending names, one for each use.</returns>
	public static IReadOnlyList<string> FindUiFrameworkUses(string source)
	{
		SyntaxToken[] tokens = Tokenize(source);
		var findings = new List<string>();

		foreach (string[] ns in s_uiNamespaces)
		{
			foreach (int start in FindNameStarts(tokens, ns))
			{
				string name = ReadDottedName(tokens, start);

				if (!IsAllowedUiName(name, tokens, start))
					findings.Add(name);
			}
		}

		return findings;
	}

	/// <summary>
	/// Finds the uses of namespaces of the legacy TombIDE projects: <c>TombIDE.Shared</c>, <c>TombIDE.ProjectMaster</c> and the namespaces of the TombIDE executable.
	/// </summary>
	/// <param name="source">The C# source text.</param>
	/// <returns>The offending names, one for each use.</returns>
	public static IReadOnlyList<string> FindLegacyTombIdeUses(string source)
	{
		SyntaxToken[] tokens = Tokenize(source);

		return [.. s_legacyTombIdeNamespaces.SelectMany(ns => FindNameStarts(tokens, ns).Select(start => ReadDottedName(tokens, start)))];
	}

	private static List<int> FindNameStarts(SyntaxToken[] tokens, string[] segments)
	{
		var starts = new List<int>();

		for (int i = 0; i + (segments.Length * 2) - 2 < tokens.Length; i++)
		{
			// A name that continues a longer one (Other.System.Windows) is another name.
			if (i > 0 && tokens[i - 1].IsKind(SyntaxKind.DotToken))
				continue;

			bool matches = true;

			for (int segment = 0; segment < segments.Length && matches; segment++)
			{
				SyntaxToken identifier = tokens[i + (segment * 2)];

				matches = identifier.IsKind(SyntaxKind.IdentifierToken) && identifier.ValueText == segments[segment]
					&& (segment == segments.Length - 1 || tokens[i + (segment * 2) + 1].IsKind(SyntaxKind.DotToken));
			}

			if (matches)
				starts.Add(i);
		}

		return starts;
	}

	private static string ReadDottedName(SyntaxToken[] tokens, int start)
	{
		var segments = new List<string> { tokens[start].ValueText };

		for (int i = start + 1; i + 1 < tokens.Length && tokens[i].IsKind(SyntaxKind.DotToken) && tokens[i + 1].IsKind(SyntaxKind.IdentifierToken); i += 2)
			segments.Add(tokens[i + 1].ValueText);

		return string.Join('.', segments);
	}

	private static bool IsAllowedUiName(string name, SyntaxToken[] tokens, int start)
	{
		// "using System.Windows.Input;" and "System.Windows.Input.ICommand" are the only allowed uses of System.Windows.
		if (name == "System.Windows.Input")
			return start + 5 < tokens.Length && tokens[start + 5].IsKind(SyntaxKind.SemicolonToken);

		return name == "System.Windows.Input.ICommand";
	}
}
