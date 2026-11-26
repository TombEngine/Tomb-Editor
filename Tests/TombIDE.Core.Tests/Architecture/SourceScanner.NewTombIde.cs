using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace TombLib.Scripting.Tests.Architecture;

/// <summary>
/// The source rules of the new TombIDE projects, added to the <c>SourceScanner</c> that the studio architecture tests use
/// (<c>Tests/TombLib.Scripting.Tests/Architecture/SourceScanner.cs</c>, linked into this project, not copied). They look at tokens and syntax nodes, so a name in a
/// comment is never a finding.
/// </summary>
internal static partial class SourceScanner
{
	// The namespaces of UI frameworks that the UI-free projects must not use. System.Windows.Input is allowed only for ICommand (see FindUiFrameworkUses).
	private static readonly string[][] s_uiNamespaces =
	[
		["System", "Windows"],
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

	// What names an engine in a decision: the legacy engine value, and the id types of the rewrite.
	private static readonly string[] s_engineIdentifiers = ["TRVersion", "GameVersion", "EngineId", "EngineIds"];

	private static readonly string[] s_engineIdLiterals = ["ten", "trle", "trng", "tr1x", "tr2x", "tr3x", "tr2main", "tomb3"];

	/// <summary>
	/// Finds the uses of UI framework namespaces: <c>System.Windows</c> and everything below it, <c>System.Xaml</c>, <c>DarkUI</c>, <c>TombLib.Forms</c> and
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

	/// <summary>
	/// Finds the decisions that branch on an engine: an <c>if</c>, <c>while</c> or <c>do</c> condition, a <c>?:</c> condition, a <c>switch</c> statement or
	/// expression, an <c>is</c> test or pattern, or an equality comparison that names the legacy engine value (<c>TRVersion</c>, <c>GameVersion</c>), an engine id type
	/// (<c>EngineId</c>, <c>EngineIds</c>) or a string literal that is the id of an engine. Only the decision counts: an engine id inside the body of an
	/// <c>if</c> is not branching.
	/// </summary>
	/// <param name="source">The C# source text.</param>
	/// <returns>A description with the line of each decision.</returns>
	public static IReadOnlyList<string> FindEngineBranching(string source)
	{
		SyntaxNode root = CSharpSyntaxTree.ParseText(source).GetRoot();
		var findings = new List<string>();

		foreach (SyntaxNode node in root.DescendantNodes())
		{
			if (DecisionParts(node).Any(NamesAnEngine))
				findings.Add("line " + (node.GetLocation().GetLineSpan().StartLinePosition.Line + 1) + ": " + node.Kind());
		}

		return findings;
	}

	private static IEnumerable<SyntaxNode> DecisionParts(SyntaxNode node)
	{
		switch (node)
		{
			case IfStatementSyntax statement:
				yield return statement.Condition;
				break;

			case WhileStatementSyntax statement:
				yield return statement.Condition;
				break;

			case DoStatementSyntax statement:
				yield return statement.Condition;
				break;

			case ConditionalExpressionSyntax expression:
				yield return expression.Condition;
				break;

			case SwitchStatementSyntax statement:
				yield return statement.Expression;

				foreach (SwitchLabelSyntax label in statement.Sections.SelectMany(static section => section.Labels))
					yield return label;

				break;

			case SwitchExpressionSyntax expression:
				yield return expression.GoverningExpression;

				foreach (SwitchExpressionArmSyntax arm in expression.Arms)
				{
					yield return arm.Pattern;

					if (arm.WhenClause is not null)
						yield return arm.WhenClause;
				}

				break;

			case IsPatternExpressionSyntax pattern:
				yield return pattern;
				break;

			case BinaryExpressionSyntax comparison when comparison.Kind() is SyntaxKind.EqualsExpression or SyntaxKind.NotEqualsExpression or SyntaxKind.IsExpression:
				yield return comparison;
				break;
		}
	}

	private static bool NamesAnEngine(SyntaxNode node)
	{
		return node.DescendantTokens().Any(static token =>
			(token.IsKind(SyntaxKind.IdentifierToken) && s_engineIdentifiers.Contains(token.ValueText))
			|| (IsStringLiteral(token) && s_engineIdLiterals.Contains(token.ValueText, StringComparer.OrdinalIgnoreCase)));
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
