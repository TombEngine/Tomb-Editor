namespace TombEditor.Tests.Infrastructure;

/// <summary>
/// The projects of Tomb Editor, for the architecture tests that read their sources from the working tree (<c>ProjectSources</c>).
/// </summary>
internal static class EditorProjects
{
    /// <summary>The WPF application.</summary>
    public const string App = "TombEditor";

    /// <summary>The part of the editor that needs no user interface.</summary>
    public const string Core = "TombEditor.Core";

    /// <summary>The projects of the editor.</summary>
    public static readonly string[] All = [App, Core];
}
