#nullable enable

using TombLib.Wad;

namespace WadTool.Features.Dialogs.StaticEditor;

/// <summary>One entry in the lights list ("Light #N" + the <see cref="WadLight"/>).</summary>
public sealed record StaticLightItem(WadLight Light, string Name);
