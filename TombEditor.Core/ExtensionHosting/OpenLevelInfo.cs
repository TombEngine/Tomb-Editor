using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Sessions;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Tells extensions about the level of the current session.
/// </summary>
/// <param name="sessions">Gives the current session.</param>
public sealed class OpenLevelInfo(ILevelSessionHost sessions) : IOpenLevel
{
    /// <inheritdoc />
    public string? FileName => sessions.Current?.Level.Settings.LevelFilePath is { Length: > 0 } file ? file : null;
}
