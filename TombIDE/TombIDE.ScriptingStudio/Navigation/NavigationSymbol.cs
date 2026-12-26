namespace TombIDE.ScriptingStudio.Navigation;

/// <summary>
/// The identity of a symbol that a navigation target names, for the places that know the symbol and not yet its position (an outline entry,
/// a workspace symbol).
/// </summary>
/// <param name="Name">The name of the symbol.</param>
/// <param name="Kind">The kind of the symbol (a section, a level, a function), or <see langword="null"/> when it is not known.</param>
/// <param name="ContainerName">The name of what holds the symbol, or <see langword="null"/> for a top-level symbol.</param>
public sealed record NavigationSymbol(string Name, string? Kind = null, string? ContainerName = null);
