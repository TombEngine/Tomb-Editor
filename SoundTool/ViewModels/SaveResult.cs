namespace SoundTool.ViewModels;

/// <summary>
/// How a save of the catalog ended.
/// </summary>
public enum SaveResult
{
    /// <summary>The file was written.</summary>
    Saved,

    /// <summary>The user cancelled the choice of the file.</summary>
    Cancelled,

    /// <summary>The file could not be written, and the user was told why.</summary>
    Failed
}
