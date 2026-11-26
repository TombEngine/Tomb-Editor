namespace TombIDE.Fixtures;

/// <summary>
/// What an engine update leaves in a project that was seeded with <see cref="FixtureContent.SeedForUpdate"/> and updated from
/// <see cref="FixtureContent.CreateUpdatePackages"/>.
/// </summary>
/// <param name="Files">
/// Each file of interest, relative to the project folder, and its text afterwards: <see cref="FixtureContent.NewText"/> (replaced or added),
/// <see cref="FixtureContent.OldText"/> (kept as it was), <see cref="FixtureContent.UserText"/> (a file of the user, kept) or <see langword="null"/> (deleted).
/// </param>
public sealed record UpdateExpectation(Dictionary<string, string?> Files);
