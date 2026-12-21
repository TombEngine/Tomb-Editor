namespace TombEditor.Sessions;

/// <summary>
/// Holds the session of one service scope, so that the services of the scope can take their <see cref="LevelSession"/> by constructor. The host fills it right after it made the
/// scope, before any service of the scope is resolved.
/// </summary>
internal sealed class LevelSessionSlot
{
    public LevelSession? Session { get; set; }
}
