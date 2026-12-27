namespace TombLib.Extensions.Hosting;

/// <summary>
/// What the description file of an extension says to one program, which the program reads without running code of the extension.
/// </summary>
/// <param name="Id">The id, which no other extension has: the name of the author and of the extension, as in <c>Someone.LevelFolder</c>. Case does not count, and it stays the same for good.</param>
/// <param name="Name">The name that the user sees.</param>
/// <param name="Version">The version of the extension, as its author writes it.</param>
/// <param name="Author">The author.</param>
/// <param name="Description">What the extension does.</param>
/// <param name="AssemblyFile">The file name of its DLL for the program.</param>
public sealed record ExtensionManifest(
    string Id,
    string Name,
    string Version,
    string Author,
    string Description,
    string AssemblyFile);
