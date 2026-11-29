namespace TombIDE.Presentation.Shell;

/// <summary>
/// Where the log file of the application is, which Show Log of a failed update shows in the file explorer.
/// </summary>
/// <param name="Path">The full path of the log file, or <see langword="null"/> when the application writes none.</param>
public sealed record ShellLogFile(string? Path);
