namespace TombEditor.Sessions;

/// <summary>
/// Something that starts with every level session. The level session host runs each one when a session became the current one, in the order of their registration, before the
/// previous session ends.
/// </summary>
/// <remarks>
/// A service of a session is made when somebody first asks for it. One that has to follow the level from the start, whether somebody asks for it or not, is registered with
/// <see cref="LevelSessionServiceCollectionExtensions.AddStartedWithLevelSession{TService}"/>, which makes it here.
/// </remarks>
public interface ILevelSessionStart
{
    /// <summary>Starts with a session.</summary>
    /// <param name="session">The session, which is the current one.</param>
    void Start(LevelSession session);
}
