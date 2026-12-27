namespace TombEditor.Extensions;

/// <summary>
/// Tells about the level that is open in the editor.
/// </summary>
public interface IOpenLevel
{
    /// <summary>Gets the full path of the level file, or <see langword="null"/> when the level was never saved. Ask each time, because another level can be opened.</summary>
    string? FileName { get; }
}
