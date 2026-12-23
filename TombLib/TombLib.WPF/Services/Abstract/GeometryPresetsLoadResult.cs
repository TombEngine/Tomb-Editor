#nullable enable

using System.Collections.Generic;
using TombLib.GeometryIO;

namespace TombLib.Services.Abstract;

/// <summary>What <see cref="ICustomGeometrySettingsPresetIOService.LoadPresets"/> found.</summary>
/// <param name="Presets">The presets of the file; empty when there is none, or when it could not be read.</param>
/// <param name="SetAsideAs">Where the file is now when it was damaged and moved aside, or <see langword="null"/>.</param>
/// <param name="IsUnavailable">
/// Whether the file is there and could not be read now, for example because another program holds it open. It may hold presets, so it must not be replaced.
/// </param>
public sealed record GeometryPresetsLoadResult(IReadOnlyList<IOGeometrySettingsPreset> Presets, string? SetAsideAs = null, bool IsUnavailable = false);
