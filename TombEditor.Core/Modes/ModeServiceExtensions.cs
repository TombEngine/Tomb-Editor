namespace TombEditor.Modes;

/// <summary>
/// Helpers over <see cref="IModeService"/>.
/// </summary>
public static class ModeServiceExtensions
{
    /// <summary>Gets a value that tells whether a rebuilt room is lit at once: in the lighting mode.</summary>
    /// <param name="modes">The mode service.</param>
    /// <returns><see langword="true"/> in the lighting mode.</returns>
    public static bool ShouldRelight(this IModeService modes)
        => modes.Mode is EditorMode.Lighting;
}
