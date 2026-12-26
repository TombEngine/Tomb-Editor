namespace TombIDE.Core.Projects;

/// <summary>
/// A level of a project, with its folder resolved.
/// </summary>
/// <param name="Name">The name of the level.</param>
/// <param name="Directory">The absolute path of the level folder.</param>
/// <param name="StartupFile">The name of the <c>.prj2</c> file that the level opens, or <see langword="null"/> for the file that was changed last.</param>
/// <param name="IsListed">Whether the project file lists the level. A level that is not listed was found in the levels folder by its <c>.trlvl</c> file.</param>
/// <param name="IsExternal">Whether the level folder is outside of the levels folder of the project.</param>
public sealed record ProjectLevel(string Name, string Directory, string? StartupFile, bool IsListed, bool IsExternal);
