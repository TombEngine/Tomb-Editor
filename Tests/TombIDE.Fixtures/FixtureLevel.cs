namespace TombIDE.Fixtures;

/// <summary>
/// A level of a fixture project.
/// </summary>
/// <param name="Name">The level name, as listed in the project file.</param>
/// <param name="Folder">The level folder, relative to the project folder (<c>..</c> for an external level), with forward slashes.</param>
/// <param name="StartupFile">The <c>.prj2</c> file name that the level opens, or <see langword="null"/> for the latest file.</param>
public sealed record FixtureLevel(string Name, string Folder, string? StartupFile);
