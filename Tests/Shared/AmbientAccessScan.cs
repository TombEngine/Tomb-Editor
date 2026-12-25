using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.IO;

namespace TestSupport;

/// <summary>
/// Finds the ways into the state of an application that bypass injection, in C# source as syntax (no compilation): the uses of a static member such as an editor
/// singleton, the mentions of a type, the subscriptions to an event of a hub, and mutable static state. A name in a comment, an XML documentation reference or a string is
/// never a finding. Each application lists its rules beside its ceilings (<see cref="AmbientAccessRule"/>), and checks the count of each rule in each of its projects with
/// <see cref="AssertAtCeiling"/>.
/// </summary>
/// <remarks>
/// A source is read as a Debug build compiles it: code under <c>#if DEBUG</c> counts, code that only a Release build compiles does not. This file is linked into the test
/// projects whose architecture tests keep the ambient access of their application from growing.
/// </remarks>
internal static class AmbientAccessScan
{
    private static readonly CSharpParseOptions s_debugBuild = CSharpParseOptions.Default.WithPreprocessorSymbols("DEBUG");

    /// <summary>
    /// Finds the reads and writes of a static member, however its type is qualified: <c>Editor.Instance</c>, <c>TombEditor.Editor.Instance</c> and
    /// <c>global::TombEditor.Editor.Instance</c>. The type's own use of its member without a qualifier is not a finding.
    /// </summary>
    /// <param name="source">The C# source text.</param>
    /// <param name="type">The simple name of the type.</param>
    /// <param name="member">The name of the member.</param>
    /// <returns>A description with the line of each use.</returns>
    public static IReadOnlyList<string> FindMemberUses(string source, string type, string member)
    {
        return [.. Parse(source).DescendantNodes()
            .OfType<MemberAccessExpressionSyntax>()
            .Where(access => access.Name.Identifier.ValueText == member && LastNameOf(access.Expression) == type)
            .Select(static access => StaticStateScan.Describe(access, access.ToString()))];
    }

    /// <summary>
    /// Finds the mentions of a name: a field or a parameter of the type, a construction, a type argument, a member access through it. The declaration of the type and its
    /// constructors are not mentions.
    /// </summary>
    /// <param name="source">The C# source text.</param>
    /// <param name="name">The name.</param>
    /// <returns>A description with the line of each mention, naming the member access or the qualified name that it starts.</returns>
    public static IReadOnlyList<string> FindNames(string source, string name)
    {
        return [.. Parse(source).DescendantNodes()
            .OfType<IdentifierNameSyntax>()
            .Where(identifier => identifier.Identifier.ValueText == name)
            .Select(static identifier => StaticStateScan.Describe(identifier, Outermost(identifier).ToString()))];
    }

    /// <summary>
    /// Finds the subscriptions to an event by its name, on any object: <c>tool.EditorEventRaised += handler</c>, or <c>EditorEventRaised += handler</c> inside the type. An
    /// unsubscription is not a finding.
    /// </summary>
    /// <param name="source">The C# source text.</param>
    /// <param name="eventName">The name of the event.</param>
    /// <returns>A description with the line of each subscription.</returns>
    public static IReadOnlyList<string> FindSubscriptions(string source, string eventName)
    {
        return [.. Parse(source).DescendantNodes()
            .OfType<AssignmentExpressionSyntax>()
            .Where(assignment => assignment.IsKind(SyntaxKind.AddAssignmentExpression) && LastNameOf(assignment.Left) == eventName)
            .Select(static assignment => StaticStateScan.Describe(assignment, assignment.Left.ToString() + " +="))];
    }

    /// <summary>Finds the calls of a method by its name, on any object and with any type arguments: <c>provider.GetRequiredService&lt;T&gt;()</c>.</summary>
    /// <param name="source">The C# source text.</param>
    /// <param name="methods">The names of the methods.</param>
    /// <returns>A description with the line of each call.</returns>
    public static IReadOnlyList<string> FindCalls(string source, params string[] methods)
    {
        return [.. Parse(source).DescendantNodes()
            .OfType<InvocationExpressionSyntax>()
            .Select(static call => (Call: call, Name: call.Expression as SimpleNameSyntax ?? (call.Expression as MemberAccessExpressionSyntax)?.Name ?? (call.Expression as MemberBindingExpressionSyntax)?.Name))
            .Where(call => call.Name is { } name && methods.Contains(name.Identifier.ValueText))
            .Select(static call => StaticStateScan.Describe(call.Name!, call.Name!.ToString()))];
    }

    /// <summary>Finds the mutable static state of a source (<see cref="StaticStateScan"/>), read as a Debug build compiles it.</summary>
    /// <param name="source">The C# source text.</param>
    /// <returns>A description with the line of each finding.</returns>
    public static IReadOnlyList<string> FindMutableStaticState(string source)
        => StaticStateScan.FindMutableStaticState(source, s_debugBuild);

    /// <summary>Gets the key of the ceiling of a rule in a project.</summary>
    /// <param name="project">The name of the project.</param>
    /// <param name="rule">The name of the rule.</param>
    /// <returns>The key, <c>project: rule</c>.</returns>
    public static string KeyOf(string project, string rule)
        => project + ": " + rule;

    /// <summary>
    /// Fails when a project is missing or has almost no sources: a count over a missing or empty folder is 0, which no ceiling can catch, so the rules start by proving that
    /// they read the project.
    /// </summary>
    /// <param name="project">The name of the project, which is the name of its folder under the repository root and of its project file.</param>
    /// <param name="leastSources">The fewest sources that the project has; a young project gives the count it has.</param>
    public static void AssertProjectIsRead(string project, int leastSources = 11)
    {
        string projectFile = ProjectSources.ProjectFileOf(project);

        Assert.IsTrue(File.Exists(projectFile), projectFile);
        Assert.IsTrue(ProjectSources.SourcesOf(project).Count() >= leastSources, project + " has the sources of a project");
    }

    /// <summary>
    /// Fails when the count of a rule in the sources of a project differs from its ceiling: a count that grew fails with the files that hold the uses, and a count that
    /// dropped fails until its ceiling is lowered to it, so a later change cannot take the room back.
    /// </summary>
    /// <param name="project">The name of the project.</param>
    /// <param name="rule">The rule.</param>
    /// <param name="ceilings">The ceilings, keyed by <see cref="KeyOf"/>.</param>
    /// <param name="ratchet">The name of the test class that holds the rules and their ceilings, for the messages.</param>
    public static void AssertAtCeiling(string project, AmbientAccessRule rule, IReadOnlyDictionary<string, int> ceilings, string ratchet)
    {
        string key = KeyOf(project, rule.Name);

        Assert.IsTrue(ceilings.TryGetValue(key, out int ceiling), $"\"{key}\" has no ceiling in {ratchet}.cs.");

        var perFile = new List<(string Path, IReadOnlyList<string> Findings)>();

        foreach ((string path, string source) in ProjectSources.SourcesOf(project))
        {
            IReadOnlyList<string> findings = rule.Find(source);

            if (findings.Count > 0)
                perFile.Add((path, findings));
        }

        int count = perFile.Sum(static file => file.Findings.Count);

        if (count > ceiling)
        {
            string where = string.Join(Environment.NewLine, perFile.Select(static file => $"  {file.Path}: {file.Findings.Count} ({string.Join(" | ", file.Findings)})"));

            Assert.Fail($"{project} has {count} {rule.What}, more than its ceiling of {ceiling}. {rule.Fix}{Environment.NewLine}Where they are:{Environment.NewLine}{where}");
        }

        if (count < ceiling)
            Assert.Fail($"{project} has {count} {rule.What}, fewer than its ceiling of {ceiling}: lower the ceiling \"{key}\" in {ratchet}.cs to {count}, so that the count cannot grow back.");
    }

    /// <summary>
    /// Fails when the count of a rule in a top folder of a project differs from the ceiling of that folder, as <see cref="AssertAtCeiling"/> does for a whole project. A folder
    /// without a ceiling holds nothing that the rule counts, so a ceiling of 0 is not written down.
    /// </summary>
    /// <param name="project">The name of the project.</param>
    /// <param name="rule">The rule.</param>
    /// <param name="ceilings">The ceilings, keyed by <see cref="KeyOf"/> with the folder in place of the project (<see cref="FolderOf"/>).</param>
    /// <param name="ratchet">The name of the test class that holds the rules and their ceilings, for the messages.</param>
    public static void AssertAtFolderCeilings(string project, AmbientAccessRule rule, IReadOnlyDictionary<string, int> ceilings, string ratchet)
    {
        var perFolder = ProjectSources.SourcesOf(project)
            .Where(file => rule.ExceptFolder is null || FolderOf(file.Path) != project + "/" + rule.ExceptFolder)
            .Select(file => (file.Path, Findings: rule.Find(file.Source)))
            .Where(static file => file.Findings.Count > 0)
            .ToLookup(static file => FolderOf(file.Path));

        string suffix = KeyOf("", rule.Name);

        IEnumerable<string> folders = ceilings.Keys
            .Where(key => key.EndsWith(suffix, StringComparison.Ordinal))
            .Select(key => key[..^suffix.Length])
            .Where(folder => folder == project || folder.StartsWith(project + "/", StringComparison.Ordinal))
            .Union(perFolder.Select(static folder => folder.Key));

        var problems = new List<string>();

        foreach (string folder in folders.Order(StringComparer.Ordinal))
        {
            string key = KeyOf(folder, rule.Name);
            int count = perFolder[folder].Sum(static file => file.Findings.Count);
            int ceiling = ceilings.GetValueOrDefault(key);

            if (count > ceiling)
            {
                string where = string.Join(Environment.NewLine, perFolder[folder].Select(static file => $"  {file.Path}: {file.Findings.Count} ({string.Join(" | ", file.Findings)})"));

                problems.Add($"{folder} has {count} {rule.What}, more than its ceiling of {ceiling}. {rule.Fix}{Environment.NewLine}Where they are:{Environment.NewLine}{where}");
            }
            else if (count == 0)
            {
                problems.Add($"{folder} has no {rule.What} any more: remove the ceiling \"{key}\" from {ratchet}.cs, so that the count cannot grow back.");
            }
            else if (count < ceiling)
            {
                problems.Add($"{folder} has {count} {rule.What}, fewer than its ceiling of {ceiling}: lower the ceiling \"{key}\" in {ratchet}.cs to {count}, so that the count cannot grow back.");
            }
        }

        Assert.AreEqual(0, problems.Count, string.Join(Environment.NewLine, problems));
    }

    /// <summary>Gets the top folder of a source: the folder under its project, or the project for a source beside the project file.</summary>
    /// <param name="path">The path of the source relative to the repository root, with forward slashes.</param>
    /// <returns>The folder, relative to the repository root.</returns>
    public static string FolderOf(string path)
    {
        string[] parts = path.Split('/');

        return parts.Length > 2 ? parts[0] + "/" + parts[1] : parts[0];
    }

    /// <summary>Fails when a project has no ceiling for a rule, or a ceiling names a project or a rule that is gone (it is stale).</summary>
    /// <param name="projects">The projects.</param>
    /// <param name="rules">The rules.</param>
    /// <param name="ceilings">The ceilings, keyed by <see cref="KeyOf"/>.</param>
    public static void AssertEveryCeilingNamesAProjectAndARule(IEnumerable<string> projects, IReadOnlyList<AmbientAccessRule> rules, IReadOnlyDictionary<string, int> ceilings)
    {
        string[] known = [.. projects.SelectMany(project => rules.Select(rule => KeyOf(project, rule.Name)))];

        CollectionAssert.AreEquivalent(known, ceilings.Keys.ToArray(), "A ceiling of a project or a rule that is gone is stale, and every project has a ceiling for every rule.");
    }

    private static SyntaxNode Parse(string source)
        => CSharpSyntaxTree.ParseText(source, s_debugBuild).GetRoot();

    // The right-most name of an expression: Editor in Editor, TombEditor.Editor and global::TombEditor.Editor.
    private static string? LastNameOf(ExpressionSyntax expression) => expression switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
        QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
        AliasQualifiedNameSyntax alias => alias.Name.Identifier.ValueText,
        _ => null,
    };

    // The member access or qualified name that a name starts, for the description: ServiceLocator.ResolveService<T> rather than ServiceLocator alone.
    private static SyntaxNode Outermost(IdentifierNameSyntax identifier)
    {
        SyntaxNode node = identifier;

        while (node.Parent is MemberAccessExpressionSyntax or QualifiedNameSyntax && node.Parent.ChildNodes().First() == node)
            node = node.Parent;

        return node;
    }
}

/// <summary>
/// One rule of the ambient access of an application, which <see cref="AmbientAccessScan.AssertAtCeiling"/> counts in the sources of each project.
/// </summary>
/// <param name="Name">The name of the rule, which keys its ceilings.</param>
/// <param name="What">What the rule counts, for the messages.</param>
/// <param name="Fix">What to do instead, for the message of a count that grew.</param>
/// <param name="Find">Finds the uses in one source, with the line of each.</param>
/// <param name="ExceptFolder">The top folder of a project where the rule does not hold, or <see langword="null"/>; only <see cref="AmbientAccessScan.AssertAtFolderCeilings"/> reads it.</param>
internal sealed record AmbientAccessRule(string Name, string What, string Fix, Func<string, IReadOnlyList<string>> Find, string? ExceptFolder = null)
{
    /// <inheritdoc />
    public override string ToString()
        => Name;
}
