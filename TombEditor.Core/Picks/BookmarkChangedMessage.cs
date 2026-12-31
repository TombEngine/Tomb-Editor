using TombLib.LevelData;

namespace TombEditor.Picks;

/// <summary>
/// Sent on the messenger of the program after the bookmarked object changed (<see cref="IPickService.SetBookmark"/>, or <see cref="IPickService.Forget"/> of the bookmarked object).
/// </summary>
/// <param name="Previous">The object bookmarked before, or <see langword="null"/> for none.</param>
/// <param name="Current">The object bookmarked now, or <see langword="null"/> for none.</param>
public sealed record BookmarkChangedMessage(ObjectInstance? Previous, ObjectInstance? Current);
