using System;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombLib.Extensions.Hosting;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Tells the extensions when a level was built.
/// </summary>
/// <param name="notices">Calls the extensions.</param>
public sealed class LevelBuilds(ExtensionNotices notices) : ILevelBuilds
{
    /// <inheritdoc />
    public event Action<BuiltLevel>? Finished;

    /// <summary>
    /// Tells the extensions that a level was built, and waits for them.
    /// </summary>
    /// <param name="level">The level that was built.</param>
    public void AnnounceFinished(BuiltLevel level)
        => notices.Raise(Finished, handler => handler(level));
}
