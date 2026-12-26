#nullable enable

using System;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.Sessions;

namespace TombEditor.LevelFiles;

/// <summary>Tells a part of the program which level file is open, now and after each change.</summary>
/// <param name="sessions">Gives the open level.</param>
/// <param name="messages">Hands the messages of a new level and of a new file name.</param>
internal sealed class OpenLevelFile(ILevelSessionHost sessions, ViewMessages messages)
{
    /// <summary>Gets a value that tells whether there is an open level to follow.</summary>
    public bool IsLevelOpen
        => sessions.Current is not null;

    /// <summary>Shows the file of the open level now, and again after another level was opened or the level was saved under another name.</summary>
    /// <param name="show">Takes the full path of the file, which is <see langword="null"/> or empty for a level that was never saved.</param>
    public void Follow(Action<string?> show)
    {
        var follower = new Follower(sessions, show);

        follower.Update();
        messages.For(follower)
            .On<LevelOpenedMessage>(static (follower, _) => follower.Update())
            .On<LevelFileNameChangedMessage>(static (follower, _) => follower.Update());
    }

    private sealed class Follower(ILevelSessionHost sessions, Action<string?> show)
    {
        public void Update()
            => show(sessions.Current?.Level.Settings.LevelFilePath);
    }
}
