namespace TombEditor.Rendering;

/// <summary>Which fog the 3D view shows.</summary>
/// <param name="ShowsBulbs">Whether it shows the fog of the fog bulbs.</param>
/// <param name="ShowsDistance">Whether it shows the fog in the distance.</param>
public readonly record struct FogSwitches(bool ShowsBulbs, bool ShowsDistance);
