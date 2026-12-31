using TombLib.Extensions;

namespace WadTool.Extensions;

/// <summary>
/// A picture that the meshes and the animated textures of a wad show (<see cref="IOpenWads.ReadPicturesAsync"/>).
/// </summary>
/// <param name="Picture">The picture, as the faces of a <see cref="WadModel"/> have it.</param>
public sealed record WadPicture(ExtensionPicture Picture)
{
    /// <summary>
    /// Gets the full path of the file that the picture comes from, or <see langword="null"/> when it is only in the wad. The wad loads such a file each time that it is opened. When it is missing, the wad shows
    /// the copy that it keeps and goes on to look for the file. <see cref="SetPictureFile"/> changes it.
    /// </summary>
    public string? File { get; init; }
}
