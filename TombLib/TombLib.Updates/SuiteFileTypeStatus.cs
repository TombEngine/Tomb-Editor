namespace TombLib.Updates;

/// <summary>
/// One file type of the suite and the program that opens it for the current user now.
/// </summary>
/// <param name="Extension">The extension with its leading dot, such as <c>.prj2</c>.</param>
/// <param name="Description">The name of the file type that a file manager shows.</param>
/// <param name="App">The tool of the suite that opens the file type.</param>
/// <param name="OpenedBy">The program that opens files of the type now, or <see langword="null"/> when none does.</param>
/// <param name="IsThisCopy">Whether <paramref name="OpenedBy"/> is the program of <paramref name="App"/> in the folder that was asked about.</param>
/// <param name="IsAvailable">Whether the folder that was asked about holds the program of <paramref name="App"/>, so the type can be given to it.</param>
public sealed record SuiteFileTypeStatus(string Extension, string Description, SuiteApp App, string? OpenedBy, bool IsThisCopy, bool IsAvailable);
