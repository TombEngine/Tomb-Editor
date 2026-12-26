namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// A level of the project, as the scripts see it.
/// </summary>
/// <param name="Name">The name of the level.</param>
/// <param name="DirectoryPath">The full path of the level folder.</param>
public sealed record ScriptingLevelInfo(string Name, string DirectoryPath);
