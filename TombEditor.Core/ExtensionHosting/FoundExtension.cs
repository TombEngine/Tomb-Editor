using System.IO;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// One folder of an extension, as it was found on the disk.
/// </summary>
/// <param name="Folder">The full path of the folder.</param>
/// <param name="Manifest">What the description file says, or <see langword="null"/> when it cannot be used.</param>
/// <param name="Problem">Why the extension cannot be started, for the user, or <see langword="null"/> when it can.</param>
public sealed record FoundExtension(string Folder, ExtensionManifest? Manifest, string? Problem)
{
    /// <summary>Gets the name that the user sees: the one of the description file, or that of the folder.</summary>
    public string Name => Manifest?.Name ?? Path.GetFileName(Folder);
}
