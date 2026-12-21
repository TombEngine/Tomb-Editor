#nullable enable

using TombLib.LevelData;

namespace TombEditor.Commands.LevelBuild;

/// <summary>Starts the game with the compiled level, as Build and play does after its compile. A test registers one that starts nothing.</summary>
public interface IGameLauncher
{
    /// <summary>Starts the game executable of the level settings with the game level file of the level settings.</summary>
    /// <param name="settings">The level settings.</param>
    /// <returns><see langword="null"/> when the game started, or why it did not.</returns>
    string? Launch(LevelSettings settings);
}

/// <summary>Starts the game as the menu does (<see cref="TombLauncher"/>).</summary>
public sealed class GameLauncher : IGameLauncher
{
    /// <inheritdoc />
    public string? Launch(LevelSettings settings)
        => TombLauncher.TryLaunch(settings);
}
