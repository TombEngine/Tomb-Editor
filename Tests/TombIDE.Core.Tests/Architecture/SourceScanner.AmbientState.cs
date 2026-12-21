using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TestSupport;

namespace TombLib.Scripting.Tests.Architecture;

/// <summary>
/// The rule about ambient project state: Core and Presentation have no active-project singleton. Their services take the session or the project as
/// input, and only the shell holds the pointer to the front session. The rule is a scan of syntax, so it works from shapes and names: mutable static state, thread or
/// async-local state, a static member that holds a project or a session, and a static member that is named like a global current-project accessor.
/// </summary>
internal static partial class SourceScanner
{
	// The types that stand for the open project: a static member of one of these is a global pointer to a project.
	private static readonly string[] s_projectStateTypes = ["Project", "ProjectDocument", "ProjectSession", "IProjectSession", "IProjectSessionManager", "ProjectSessionManager"];

	// The prefixes that make a static member a "current project" accessor: CurrentProject, ActiveSession, FrontProject.
	private static readonly string[] s_currentPrefixes = ["Current", "Active", "Selected", "Foreground", "Front"];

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
				case FieldDeclarationSyntax field when StaticStateScan.IsStatic(field.Modifiers) && !StaticStateScan.IsConstant(field.Modifiers):
					foreach (VariableDeclaratorSyntax variable in field.Declaration.Variables)
					{
						if (ReasonForField(field, variable) is { } reason)
							findings.Add(StaticStateScan.Describe(field, "the static field " + variable.Identifier.ValueText + " " + reason));
					}

					break;

				case PropertyDeclarationSyntax property when StaticStateScan.IsStatic(property.Modifiers):
					if (ReasonForProperty(property) is { } propertyReason)
						findings.Add(StaticStateScan.Describe(property, "the static property " + property.Identifier.ValueText + " " + propertyReason));

					break;

				case MethodDeclarationSyntax method when StaticStateScan.IsStatic(method.Modifiers) && IsCurrentAccessorName(WithoutGetPrefix(method.Identifier.ValueText)):
					findings.Add(StaticStateScan.Describe(method, "the static method " + method.Identifier.ValueText + " is a global current-project accessor"));
					break;
			}
		}

		return findings;
	}

	// One reason for each member, the most telling first: thread-static, then the project or the session, then the mutable state that any static member can hold.
	private static string? ReasonForField(FieldDeclarationSyntax field, VariableDeclaratorSyntax variable)
	{
		string typeName = StaticStateScan.TypeNameOf(field.Declaration.Type);

		if (StaticStateScan.IsThreadStatic(field))
			return "is thread-static";

		if (s_projectStateTypes.Contains(typeName))
			return "holds a project or a session (" + typeName + ")";

		if (IsCurrentAccessorName(variable.Identifier.ValueText))
			return "is a global current-project accessor";

		return StaticStateScan.ReasonForField(field, variable);
	}

	private static string? ReasonForProperty(PropertyDeclarationSyntax property)
	{
		string typeName = StaticStateScan.TypeNameOf(property.Type);

		if (s_projectStateTypes.Contains(typeName))
			return "holds a project or a session (" + typeName + ")";

		if (IsCurrentAccessorName(property.Identifier.ValueText))
			return "is a global current-project accessor";

		return StaticStateScan.ReasonForProperty(property);
	}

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
}
