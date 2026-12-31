namespace TombIDE.Fixtures;

/// <summary>
/// One input of the TRX version parsing and what it gives.
/// </summary>
/// <param name="Input">The version string, as the executable stores it.</param>
/// <param name="LegacyPrefix">The prefix that older releases of the engine used, or <see langword="null"/> when they had none.</param>
/// <param name="Expected">The parsed version, or <see langword="null"/> when parsing fails.</param>
/// <param name="Error">The name of the exception type when parsing fails.</param>
public sealed record VersionCase(string Input, string? LegacyPrefix, string? Expected, string? Error = null);
