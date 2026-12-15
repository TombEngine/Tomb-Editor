using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace TombLib.Scripting.Tests.Architecture;

/// <summary>
/// The rule about engines (rewrite plan, section 2): only the engine catalog and its services, in <c>TombIDE.Core/Engines</c>, know which engine a project has.
/// Everything else asks the <c>EngineDefinition</c> what the engine supports. The rule is a scan of syntax, not of types, so it works from names: the legacy engine value,
/// the id types of the rewrite, the members that hold an engine (<c>Engine</c>, <c>Family</c>, <c>Trx</c>, the <c>Id</c> of an engine) and the ids themselves. It does not
/// tell a variable that has another name from an id, and a value that was passed through a method is not followed; the first is caught as soon as the variable
/// is assigned from one of the names above.
/// </summary>
internal static partial class SourceScanner
{
	// What names an engine wherever it is in a decision: the legacy engine value, the id types of the rewrite, and the kind of engine.
	private static readonly string[] s_engineIdentifiers = ["TRVersion", "GameVersion", "EngineId", "EngineIds", "Family", "EngineFamily", "Trx", "TrxIdentity"];

	// The members whose value is an engine: the Engine of a project document, a detection or a project, and the Family and Trx of an engine definition.
	private static readonly string[] s_engineMembers = ["Engine", "Family", "Trx"];

	private static readonly string[] s_engineIdLiterals = ["ten", "trle", "trng", "tr1x", "tr2x", "tr3x", "tr2main", "tomb3"];

	// The methods that compare their receiver or an argument with another value, or look something up by it.
	private static readonly string[] s_comparingMethods =
		["Equals", "StartsWith", "EndsWith", "Contains", "ContainsKey", "TryGetValue", "IndexOf", "Compare", "CompareTo", "CompareOrdinal"];

	// A method that gives its receiver's value back in another form.
	private static readonly string[] s_valuePassingMethods = ["ToString", "ToLower", "ToLowerInvariant", "ToUpper", "ToUpperInvariant", "Trim"];

	// The only lookups of an engine by its id: the engine catalog's.
	private static readonly string[] s_catalogLookups = ["Get", "TryGet"];

	/// <summary>
	/// Finds the decisions that branch on an engine: an <c>if</c>, <c>while</c> or <c>do</c> condition, a <c>?:</c> condition, a <c>switch</c> statement or
	/// expression, an <c>is</c> test or pattern, or an equality comparison that names the legacy engine value (<c>TRVersion</c>, <c>GameVersion</c>), an engine id type
	/// (<c>EngineId</c>, <c>EngineIds</c>), the kind of engine (<c>Family</c>, <c>EngineFamily</c>, <c>Trx</c>, <c>TrxIdentity</c>) or a string literal that is the id of
	/// an engine. Only the decision counts: an engine id inside the body of an <c>if</c> is not branching.
	/// <para>
	/// It also finds the comparisons that do not name an id but have an engine as an operand: an equality of the <c>Engine</c> of a document, a detection or a project, or of
	/// the <c>Id</c> of an engine, with anything but <see langword="null"/> or the same member of another object (which is the equality of two documents); the same
	/// comparison through <c>Equals</c>, <c>StartsWith</c>, <c>Contains</c> and the like; a <c>switch</c> on such a value; an <c>is</c> test against a constant; and a lookup in a
	/// dictionary or a set by it. A variable that is assigned from an engine value, or from a pattern that tests one, counts as an engine value in the member where it is
	/// declared.
	/// </para>
	/// </summary>
	/// <param name="source">The C# source text.</param>
	/// <returns>A description with the line of each decision.</returns>
	public static IReadOnlyList<string> FindEngineBranching(string source)
	{
		SyntaxNode root = CSharpSyntaxTree.ParseText(source).GetRoot();
		var values = new EngineValues(root);
		var findings = new List<string>();

		foreach (SyntaxNode node in root.DescendantNodes())
		{
			if (DecisionParts(node).Any(NamesAnEngine) || values.IsComparisonOfAnEngine(node))
				findings.Add(Describe(node));
		}

		return findings;
	}

	/// <summary>
	/// Finds the uses of engine ids: <c>EngineIds</c> (a member of it, or the type) anywhere but as the argument of the catalog's <c>Get</c> or <c>TryGet</c>, a
	/// <c>using static</c> of it, and a string literal that is the id of an engine as an element of a collection or dictionary or as a key. A table that is keyed by engine id
	/// is a switch on the engine written as data; what an engine has belongs in its <c>EngineDefinition</c>.
	/// </summary>
	/// <param name="source">The C# source text.</param>
	/// <returns>A description with the line of each use.</returns>
	public static IReadOnlyList<string> FindEngineIdUses(string source)
	{
		SyntaxNode root = CSharpSyntaxTree.ParseText(source).GetRoot();
		var findings = new List<string>();

		foreach (SyntaxNode node in root.DescendantNodes())
		{
			switch (node)
			{
				case UsingDirectiveSyntax { StaticKeyword.RawKind: not 0 } directive when directive.Name is { } name && LastName(name) == "EngineIds":
					findings.Add(Describe(directive, "using static EngineIds"));
					break;

				case IdentifierNameSyntax { Identifier.ValueText: "EngineIds" } identifier when OutermostUse(identifier) is { } use && !IsCatalogLookupArgument(use):
					findings.Add(Describe(use, use.ToString()));
					break;

				case LiteralExpressionSyntax literal when IsEngineIdLiteral(literal) && IsElementOrKey(literal):
					findings.Add(Describe(literal, "the literal " + literal + " as an element or a key"));
					break;
			}
		}

		return findings;
	}

	private static string Describe(SyntaxNode node, string? what = null)
		=> "line " + (node.GetLocation().GetLineSpan().StartLinePosition.Line + 1) + ": " + (what ?? node.Kind().ToString());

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

	private static bool IsEngineIdLiteral(LiteralExpressionSyntax literal)
		=> literal.IsKind(SyntaxKind.StringLiteralExpression) && s_engineIdLiterals.Contains(literal.Token.ValueText, StringComparer.OrdinalIgnoreCase);

	private static string? LastName(NameSyntax name) => name switch
	{
		QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
		SimpleNameSyntax simple => simple.Identifier.ValueText,
		_ => null
	};

	// The EngineIds in "EngineIds.Ten", "Engines.EngineIds.Ten" and "global::TombIDE.Core.Engines.EngineIds.Ten": the whole use, which is the member that is read, or the type
	// itself when it is used in another way (typeof, nameof).
	private static SyntaxNode? OutermostUse(IdentifierNameSyntax identifier)
	{
		SyntaxNode current = identifier;

		while (current.Parent is MemberAccessExpressionSyntax qualifier && qualifier.Name == current)
			current = qualifier;

		while (current.Parent is QualifiedNameSyntax qualified && qualified.Right == current)
			current = qualified;

		// A using directive names the type, which is not a use of an id; "using static" is a finding of its own.
		if (current.FirstAncestorOrSelf<UsingDirectiveSyntax>() is not null)
			return null;

		return current.Parent is MemberAccessExpressionSyntax member && member.Expression == current ? member : current;
	}

	private static bool IsCatalogLookupArgument(SyntaxNode node)
		=> node.Parent is ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax invocation } }
			&& s_catalogLookups.Contains(MethodName(invocation));

	private static string? MethodName(InvocationExpressionSyntax invocation) => invocation.Expression switch
	{
		MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
		MemberBindingExpressionSyntax binding => binding.Name.Identifier.ValueText,
		SimpleNameSyntax name => name.Identifier.ValueText,
		_ => null
	};

	// A literal that is an element of a collection or dictionary initializer ("{ "ten", "trle" }", "{ { "ten", 1 } }"), of a collection expression or of an array, or the key
	// of an index ("["ten"] = 1", "values["ten"]").
	private static bool IsElementOrKey(LiteralExpressionSyntax literal)
		=> literal.Parent switch
		{
			InitializerExpressionSyntax => true,
			ExpressionElementSyntax => true,
			ArgumentSyntax { Parent: BracketedArgumentListSyntax } => true,
			_ => false
		};

	/// <summary>
	/// The values of a source that are engines: what a name says, and the variables that were assigned from such a name.
	/// </summary>
	private sealed class EngineValues
	{
		// The names that were assigned an engine value, by the member (or the type, for a field) in which they are visible.
		private readonly Dictionary<SyntaxNode, HashSet<string>> _tainted = [];

		public EngineValues(SyntaxNode root)
		{
			var candidates = new List<(SyntaxNode Scope, string Name, ExpressionSyntax Value)>();

			foreach (SyntaxNode node in root.DescendantNodes())
			{
				switch (node)
				{
					case VariableDeclaratorSyntax { Initializer.Value: { } value } declarator:
						candidates.Add((ScopeOfDeclaration(declarator), declarator.Identifier.ValueText, value));
						break;

					case PropertyDeclarationSyntax { Initializer.Value: { } value } property:
						candidates.Add((property.Parent ?? root, property.Identifier.ValueText, value));
						break;

					case AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression } assignment when FlattenNames(assignment.Left) is { Count: > 0 } names:
						// A field that is assigned in a constructor is read in other members, and the name of a field starts with an underscore.
						candidates.Add((names[^1].StartsWith('_') ? ScopeOfType(assignment) : ScopeOfUse(assignment), names[^1], assignment.Right));
						break;

					case IsPatternExpressionSyntax test:
						// "x is { } id" and "x is string id": the variable holds the value that was tested.
						foreach (SingleVariableDesignationSyntax designation in test.Pattern.DescendantNodesAndSelf().OfType<SingleVariableDesignationSyntax>())
							candidates.Add((ScopeOfUse(test), designation.Identifier.ValueText, test.Expression));

						break;
				}
			}

			// A variable assigned from a variable that holds an engine holds one too, so the candidates are looked at until nothing changes.
			for (bool changed = true; changed;)
			{
				changed = false;

				foreach ((SyntaxNode scope, string name, ExpressionSyntax value) in candidates)
				{
					if (IsTainted(scope, name) || !IsEngineValue(value))
						continue;

					if (!_tainted.TryGetValue(scope, out HashSet<string>? names))
						_tainted[scope] = names = [];

					changed |= names.Add(name);
				}
			}
		}

		/// <summary>
		/// Whether a node compares an engine, switches on one, tests one against a constant or looks something up by one.
		/// </summary>
		public bool IsComparisonOfAnEngine(SyntaxNode node)
		{
			switch (node)
			{
				case BinaryExpressionSyntax comparison when comparison.Kind() is SyntaxKind.EqualsExpression or SyntaxKind.NotEqualsExpression:
					return IsComparison(comparison.Left, comparison.Right);

				// "p.Engine is Names.Ten": whether the right side is a type or a constant is a question for the compiler, so it counts when it is not null.
				case BinaryExpressionSyntax test when test.IsKind(SyntaxKind.IsExpression):
					return IsEngineValue(test.Left) && !IsNull(test.Right);

				case InvocationExpressionSyntax invocation when s_comparingMethods.Contains(MethodName(invocation)):
					return IsComparingInvocation(invocation);

				case ElementAccessExpressionSyntax access:
					return access.ArgumentList.Arguments.Any(argument => IsEngineValue(argument.Expression));

				case ElementBindingExpressionSyntax binding:
					return binding.ArgumentList.Arguments.Any(argument => IsEngineValue(argument.Expression));

				case SwitchStatementSyntax statement:
					return IsEngineValue(statement.Expression);

				case SwitchExpressionSyntax expression:
					return IsEngineValue(expression.GoverningExpression);

				case IsPatternExpressionSyntax test:
					return IsEngineValue(test.Expression) && test.Pattern.DescendantNodesAndSelf().OfType<ConstantPatternSyntax>().Any(static constant => !IsNull(constant.Expression));

				default:
					return false;
			}
		}

		private bool IsComparison(ExpressionSyntax left, ExpressionSyntax right)
			=> (IsEngineValue(left) || IsEngineValue(right)) && !IsNull(left) && !IsNull(right) && !IsSameMember(left, right);

		private bool IsComparingInvocation(InvocationExpressionSyntax invocation)
		{
			var operands = new List<ExpressionSyntax>();

			// The receiver of "id.Equals(other)" is an operand; the receiver of "string.Equals(a, b)" is a type.
			if (invocation.Expression is MemberAccessExpressionSyntax { Expression: { } receiver } && receiver is not PredefinedTypeSyntax && LastName(receiver) != "String")
				operands.Add(receiver);

			operands.AddRange(invocation.ArgumentList.Arguments.Select(static argument => argument.Expression));
			operands.RemoveAll(IsNull);

			List<ExpressionSyntax> engines = [.. operands.Where(IsEngineValue)];

			// "string.Equals(a.Engine, b.Engine, comparison)" is the equality of two documents.
			if (engines.Count >= 2 && engines.All(engine => LastName(engine) is { } name && name == LastName(engines[0])))
				return false;

			return engines.Count > 0;
		}

		private static string? LastName(ExpressionSyntax expression)
			=> FlattenNames(expression) is { Count: > 0 } names ? names[^1] : null;

		private static bool IsNull(ExpressionSyntax expression)
			=> expression is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.NullLiteralExpression)
				|| expression.IsKind(SyntaxKind.DefaultLiteralExpression);

		// "Engine == other.Engine" is the equality of two documents, not a decision on an engine.
		private static bool IsSameMember(ExpressionSyntax left, ExpressionSyntax right)
			=> LastName(left) is { } name && name == LastName(right);

		private bool IsEngineValue(ExpressionSyntax? expression)
		{
			if (expression is LiteralExpressionSyntax literal)
				return IsEngineIdLiteral(literal);

			if (expression is null || FlattenNames(expression) is not { Count: > 0 } names)
				return false;

			string last = names[^1];
			string? previous = names.Count > 1 ? names[^2] : null;

			if (names.Any(static name => s_engineIdentifiers.Contains(name)) && !(last == "Engine" && previous == "ProjectFolderNames"))
				return true;

			// The Engine property of a document, a detection or a project, but not the name of the Engine folder (ProjectFolderNames.Engine).
			if (s_engineMembers.Contains(last))
				return !(last == "Engine" && previous == "ProjectFolderNames");

			// The id of an engine: engine.Id, project.Engine.Id, _engine.Id.
			if (last == "Id" && previous is not null && previous.Contains("Engine", StringComparison.OrdinalIgnoreCase))
				return true;

			if (last.Contains("EngineId", StringComparison.OrdinalIgnoreCase) || last.Contains("GameVersion", StringComparison.OrdinalIgnoreCase))
				return true;

			// A variable of the member (or a field of the type) that was assigned an engine value; "this._id" is the field "_id".
			return names.Count == 1 && IsTainted(expression, last);
		}

		private bool IsTainted(SyntaxNode where, string name)
			=> where.AncestorsAndSelf().Any(scope => _tainted.TryGetValue(scope, out HashSet<string>? names) && names.Contains(name));

		// A local is visible in its member; a field or property is visible in its type.
		private static SyntaxNode ScopeOfDeclaration(VariableDeclaratorSyntax declarator)
			=> declarator.Parent?.Parent is FieldDeclarationSyntax or EventFieldDeclarationSyntax
				? ScopeOfType(declarator)
				: ScopeOfUse(declarator);

		private static SyntaxNode ScopeOfType(SyntaxNode node)
			=> node.FirstAncestorOrSelf<BaseTypeDeclarationSyntax>() ?? node.SyntaxTree.GetRoot();

		private static SyntaxNode ScopeOfUse(SyntaxNode node)
			=> node.FirstAncestorOrSelf<MemberDeclarationSyntax>() ?? node.SyntaxTree.GetRoot();

		// The names of a chain of member accesses, from the left: "project.Document.Engine" is project, Document, Engine. The chain may pass "?.", a cast, parentheses, "!" and
		// the methods that give the value back in another form (ToString, ToLower); any other expression is not a chain of names.
		private static List<string>? FlattenNames(ExpressionSyntax expression)
		{
			switch (expression)
			{
				case IdentifierNameSyntax identifier:
					return [identifier.Identifier.ValueText];

				case MemberAccessExpressionSyntax access:
					return Join(FlattenNames(access.Expression) ?? [], access.Name.Identifier.ValueText);

				case MemberBindingExpressionSyntax binding:
					return [binding.Name.Identifier.ValueText];

				case ConditionalAccessExpressionSyntax conditional:
					return FlattenNames(conditional.Expression) is { } receiver && FlattenNames(conditional.WhenNotNull) is { } rest ? [.. receiver, .. rest] : null;

				case ThisExpressionSyntax:
					return [];

				case ParenthesizedExpressionSyntax parenthesized:
					return FlattenNames(parenthesized.Expression);

				case CastExpressionSyntax cast:
					return FlattenNames(cast.Expression);

				case PostfixUnaryExpressionSyntax postfix when postfix.IsKind(SyntaxKind.SuppressNullableWarningExpression):
					return FlattenNames(postfix.Operand);

				case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax method } when s_valuePassingMethods.Contains(method.Name.Identifier.ValueText):
					return FlattenNames(method.Expression);

				case InvocationExpressionSyntax { Expression: MemberBindingExpressionSyntax method } when s_valuePassingMethods.Contains(method.Name.Identifier.ValueText):
					return [];

				default:
					return null;
			}
		}

		private static List<string> Join(List<string> names, string last)
		{
			names.Add(last);

			return names;
		}
	}
}
