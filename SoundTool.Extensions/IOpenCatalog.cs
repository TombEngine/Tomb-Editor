namespace SoundTool.Extensions;

/// <summary>
/// Tells about the sound catalog that is open in SoundTool. It can be used on any thread.
/// </summary>
/// <remarks>
/// The file has the sounds as they were saved last. An extension changes the sounds in SoundTool only through the commands of the program (<see cref="TombLib.Extensions.IProgramCommands"/>), each of
/// which is an undo step of its own; a change of the file itself shows when the user opens it again.
/// </remarks>
public interface IOpenCatalog
{
    /// <summary>Gets the full path of the XML file that the catalog is saved to, or <see langword="null"/> while it has none, such as a new catalog or one that was read from another kind of file.</summary>
    string? FileName { get; }
}
