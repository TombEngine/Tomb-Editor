#nullable enable

namespace SoundTool.Commands;

/// <summary>The arguments of <c>file.open</c>.</summary>
/// <param name="Path">
/// The catalog to open, or <see langword="null"/> to ask the user with the file dialog. A recent file of the menu sends its path; the key and the
/// Open item send none.
/// </param>
public sealed record OpenCatalogArguments(string? Path = null);

/// <summary>The arguments of <c>sound.create</c>.</summary>
/// <param name="Id">The id of the new sound; it must not be negative or assigned already.</param>
/// <param name="Name">The name of the sound, or <see langword="null"/> for the default name of a new sound.</param>
public sealed record SoundCreateArguments(int Id, string? Name = null);

/// <summary>The arguments of <c>sound.select</c>.</summary>
/// <param name="Id">The id of the sound to select.</param>
public sealed record SoundSelectArguments(int Id);
