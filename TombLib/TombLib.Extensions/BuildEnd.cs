namespace TombLib.Extensions;

/// <summary>
/// The ends of a build, such as one of a level. Later versions can add values.
/// </summary>
public enum BuildEnd
{
    /// <summary>What was asked for was built. Something about it can still have been noted.</summary>
    Done,

    /// <summary>The build began, and an error or an extension stopped it, or a part could not be built.</summary>
    Failed,

    /// <summary>The user or the extension ended the build.</summary>
    Cancelled,

    /// <summary>The build did not begin, for example because there is nothing to build or because something else is running. Nothing has changed.</summary>
    Refused
}
