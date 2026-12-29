#nullable enable

namespace SoundTool.Commands;

/// <summary>The arguments of <c>file.open</c>.</summary>
/// <param name="Path">
/// The catalog to open, or <see langword="null"/> to ask the user with the file dialog. A recent file of the menu sends its path; the key and the
/// Open item send none.
/// </param>
public sealed record OpenCatalogArguments(string? Path = null);

/// <summary>The arguments of <c>reference.load</c>.</summary>
/// <param name="Path">The project to load, or <see langword="null"/> to ask the user with the file dialog.</param>
public sealed record LoadReferenceArguments(string? Path = null);
