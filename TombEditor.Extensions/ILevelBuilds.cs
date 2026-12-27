using System;

namespace TombEditor.Extensions;

/// <summary>
/// Tells when a level was built.
/// </summary>
public interface ILevelBuilds
{
    /// <summary>
    /// Raised on the UI thread after the editor built the open level, before the game starts with it. The editor waits for the handlers. A build that failed or was cancelled raises nothing.
    /// </summary>
    event Action<BuiltLevel> Finished;
}

/// <summary>
/// A level that was built.
/// </summary>
/// <param name="FileName">The full path of the level file for the game.</param>
/// <param name="IsPreview">Whether it was the fast build for a preview, which leaves out the steps that take long.</param>
public sealed record BuiltLevel(string FileName, bool IsPreview);
