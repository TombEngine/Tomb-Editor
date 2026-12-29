namespace SoundTool.Extensions;

/// <summary>
/// Says which level project <see cref="ISampleFiles"/> searches from now on.
/// </summary>
/// <param name="ReferenceProject">The full path of the level project, or <see langword="null"/> when there is none any more.</param>
public sealed record ReferenceNotice(string? ReferenceProject);
