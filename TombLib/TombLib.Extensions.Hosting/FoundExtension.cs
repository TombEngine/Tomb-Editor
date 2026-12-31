using System.IO;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// One folder of an extension, as it was found on the disk.
/// </summary>
/// <param name="Folder">The full path of the folder.</param>
/// <param name="Manifest">What the description file says, or <see langword="null"/> when it cannot be used.</param>
/// <param name="Problem">Why the extension cannot be started, for the user, or <see langword="null"/> when it can.</param>
public sealed record FoundExtension(string Folder, ExtensionManifest? Manifest, string? Problem)
{
    /// <summary>Gets a value indicating whether it comes from the command line (<see cref="ExtensionArguments.Folders"/>): it runs in this run of the program alone, and neither its switch nor its options are stored.</summary>
    public bool IsForThisRun { get; init; }

    /// <summary>Gets a value indicating whether it comes with the program (<see cref="ExtensionEnvironment.SuppliedFolder"/>), so the user can turn it on and off, but not remove it.</summary>
    public bool IsSupplied { get; init; }

    /// <summary>Gets a value indicating whether it does not start because the program ended while it started the last time (<see cref="ExtensionStartMarks"/>). <see cref="Problem"/> says so then.</summary>
    public bool IsBlocked { get; init; }

    /// <summary>Gets a value indicating whether the next start of a program removes it. It does not start any more until then.</summary>
    public bool IsRemoved { get; init; }

    /// <summary>Gets the version that takes its place with the next start of a program, or <see langword="null"/>.</summary>
    public string? NextVersion { get; init; }

    /// <summary>Gets the name that the user sees: the one of the description file, or that of the folder.</summary>
    public string Name => Manifest?.Name ?? Path.GetFileName(Folder);
}
