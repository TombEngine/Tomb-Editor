using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace TombLib.Scripting.Tests.Architecture;

/// <summary>
/// The rule about ambient project state (rewrite plan, section 2): Core and Presentation have no active-project singleton. Their services take the session or the project as
/// input, and only the shell holds the pointer to the front session. The rule is a scan of syntax, so it works from shapes and names: mutable static state, thread or
/// async-local state, a static member that holds a project or a session, and a static member that is named like a global current-project accessor.
/// </summary>
internal static partial class SourceScanner
{
	// The types that stand for the open project: a static member of one of these is a global pointer to a project.
	private static readonly string[] s_projectStateTypes = ["Project", "ProjectDocument", "ProjectSession", "IProjectSession", "IProjectSessionManager", "ProjectSessionManager"];

	// The prefixes that make a static member a "current project" accessor: CurrentProject, ActiveSession, FrontProject.
	private static readonly string[] s_currentPrefixes = ["Current", "Active", "Selected", "Foreground", "Front"];

	// The collections that are mutable even when the field that holds them is readonly. A plain one that is filled where it is declared is a table of constants; one that
	// starts empty is a place to put things.
	private static readonly string[] s_mutableCollections =
		["List", "Dictionary", "HashSet", "SortedDictionary", "SortedSet", "Queue", "Stack", "ObservableCollection"];

	// The types that are made to be changed from several places, or that carry state through the call context: always a finding.
	private static readonly string[] s_ambientContainers =
		["ConcurrentDictionary", "ConcurrentBag", "ConcurrentQueue", "ConcurrentStack", "ConditionalWeakTable", "AsyncLocal", "ThreadLocal"];

	/// <summary>
	/// Finds static state that a project or session could hide in: a static field that is neither <see langword="const"/> nor <see langword="readonly"/>, a static property
	/// with a <see langword="set"/> or <see langword="init"/> accessor, a static member that is an empty mutable collection, a concurrent collection, an <c>AsyncLocal</c> or a <c>ThreadLocal</c>, a
	/// <c>[ThreadStatic]</c> field, a static member whose type is a project or a session, and a static member (field, property or method) named
	/// <c>Current</c>, <c>Active</c>, <c>Selected</c>, <c>Front</c> or the like plus <c>Project</c> or <c>Session</c>. A logger, an options object, a table of constants or a
	/// shared catalog (a readonly field of an immutable type) is not a finding.
	/// </summary>
	/// <param name="source">The C# source text.</param>
	/// <returns>A description with the line of each finding.</returns>
	public static IReadOnlyList<string> FindAmbientProjectState(string source)
	{
		SyntaxNode root = CSharpSyntaxTree.ParseText(source).GetRoot();
		var findings = new List<string>();

		foreach (SyntaxNode node in root.DescendantNodes())
		{
			switch (node)
			{
				case FieldDeclarationSyntax field when IsStatic(field.Modifiers) && !IsConstant(field.Modifiers):
					foreach (VariableDeclaratorSyntax variable in field.Declaration.Variables)
					{
						if (ReasonForField(field, variable) is { } reason)
							findings.Add(Describe(field, "the static field " + variable.Identifier.ValueText + " " + reason));
					}

					break;

				case PropertyDeclarationSyntax property when IsStatic(property.Modifiers):
					if (ReasonForProperty(property) is { } propertyReason)
						findings.Add(Describe(property, "the static property " + property.Identifier.ValueText + " " + propertyReason));

					break;

				case MethodDeclarationSyntax method when IsStatic(method.Modifiers) && IsCurrentAccessorName(WithoutGetPrefix(method.Identifier.ValueText)):
					findings.Add(Describe(method, "the static method " + method.Identifier.ValueText + " is a global current-project accessor"));
					break;
			}
		}

		return findings;
	}

	// One reason for each member, the most telling first.
	private static string? ReasonForField(FieldDeclarationSyntax field, VariableDeclaratorSyntax variable)
	{
		string typeName = TypeNameOf(field.Declaration.Type);

		if (field.AttributeLists.SelectMany(static list => list.Attributes).Any(static attribute => attribute.Name.ToString().Contains("ThreadStatic", StringComparison.Ordinal)))
			return "is thread-static";

		if (s_projectStateTypes.Contains(typeName))
			return "holds a project or a session (" + typeName + ")";

		if (IsCurrentAccessorName(variable.Identifier.ValueText))
			return "is a global current-project accessor";

		if (!field.Modifiers.Any(SyntaxKind.ReadOnlyKeyword))
			return "is not readonly";

		return IsHiddenState(typeName, variable.Initializer?.Value) ? "holds mutable state (" + typeName + ")" : null;
	}

	private static string? ReasonForProperty(PropertyDeclarationSyntax property)
	{
		string typeName = TypeNameOf(property.Type);
		bool hasSetter = property.AccessorList?.Accessors.Any(static accessor => accessor.IsKind(SyntaxKind.SetAccessorDeclaration) || accessor.IsKind(SyntaxKind.InitAccessorDeclaration)) is true;

		if (s_projectStateTypes.Contains(typeName))
			return "holds a project or a session (" + typeName + ")";

		if (IsCurrentAccessorName(property.Identifier.ValueText))
			return "is a global current-project accessor";

		if (hasSetter)
			return "has a setter";

		// A property computed from other members (an expression body or a getter body) has no storage of its own.
		return property.Initializer is not null && IsHiddenState(typeName, property.Initializer.Value) ? "holds mutable state (" + typeName + ")" : null;
	}

	private static bool IsStatic(SyntaxTokenList modifiers)
		=> modifiers.Any(SyntaxKind.StaticKeyword);

	private static bool IsConstant(SyntaxTokenList modifiers)
		=> modifiers.Any(SyntaxKind.ConstKeyword);

	private static bool IsHiddenState(string typeName, ExpressionSyntax? initializer)
		=> s_ambientContainers.Contains(typeName) || (s_mutableCollections.Contains(typeName) && IsEmptyInitializer(initializer));

	// No value, new(), new Dictionary<string, int>() or []: an empty collection that code will fill later. A table that is filled where it is declared is a table of constants.
	private static bool IsEmptyInitializer(ExpressionSyntax? initializer) => initializer switch
	{
		null => true,
		ImplicitObjectCreationExpressionSyntax creation => creation.Initializer is null,
		ObjectCreationExpressionSyntax creation => creation.Initializer is null,
		CollectionExpressionSyntax collection => collection.Elements.Count == 0,
		_ => false,
	};

	private static string WithoutGetPrefix(string name)
		=> name.StartsWith("Get", StringComparison.Ordinal) ? name[3..] : name;

	private static bool IsCurrentAccessorName(string rawName)
	{
		// A private field is written s_currentProject or _currentProject: the rule reads the name without that prefix.
		string name = rawName.StartsWith("s_", StringComparison.Ordinal) || rawName.StartsWith("t_", StringComparison.Ordinal) ? rawName[2..] : rawName.TrimStart('_');

		if (name.Length > 0)
			name = char.ToUpperInvariant(name[0]) + name[1..];

		foreach (string prefix in s_currentPrefixes)
		{
			if (name.StartsWith(prefix, StringComparison.Ordinal) && (name.EndsWith("Project", StringComparison.Ordinal) || name.EndsWith("Session", StringComparison.Ordinal)))
				return true;
		}

		return false;
	}

	// The simple name of a type without its generic arguments, array brackets, nullable mark or namespace: Dictionary<string, int>? is Dictionary.
	private static string TypeNameOf(TypeSyntax type)
	{
		return type switch
		{
			NullableTypeSyntax nullable => TypeNameOf(nullable.ElementType),
			ArrayTypeSyntax array => TypeNameOf(array.ElementType),
			QualifiedNameSyntax qualified => TypeNameOf(qualified.Right),
			GenericNameSyntax generic => generic.Identifier.ValueText,
			IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
			AliasQualifiedNameSyntax alias => TypeNameOf(alias.Name),
			_ => type.ToString(),
		};
	}
}
