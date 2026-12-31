using System.Collections.Generic;

namespace TombLib.Extensions;

/// <summary>
/// An option that is the path of a file or a folder, which the user types or picks in a dialog. The text is what the user left there: it can be empty, and nothing checks that the path exists.
/// </summary>
/// <param name="Name">The name of the option inside the extension.</param>
/// <param name="Title">The title that the user sees.</param>
/// <param name="Kind">What the dialog lets the user pick.</param>
/// <param name="Default">The value until the user changes it.</param>
public sealed record FileOption(string Name, string Title, FileOptionKind Kind = FileOptionKind.FileToOpen, string Default = "") : ExtensionOption<string>(Name, Title, Default)
{
    /// <summary>Gets the types of files that the dialog offers, or none for all files. A folder has none.</summary>
    public IReadOnlyList<FileType> Types { get; init; } = [];
}

/// <summary>
/// What the user picks for a <see cref="FileOption"/>. A later version can add some.
/// </summary>
public enum FileOptionKind
{
    /// <summary>A file that exists.</summary>
    FileToOpen,

    /// <summary>A file to write, which can be new. The dialog asks before it takes one that exists.</summary>
    FileToSave,

    /// <summary>A folder.</summary>
    Folder
}

/// <summary>
/// A type of files in a dialog.
/// </summary>
/// <param name="Title">The title, such as <c>Pictures</c>.</param>
/// <param name="Extensions">The ends of the file names without the dot, such as <c>png</c>.</param>
public sealed record FileType(string Title, IReadOnlyList<string> Extensions);
