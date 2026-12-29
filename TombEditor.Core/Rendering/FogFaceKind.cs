namespace TombEditor.Rendering;

/// <summary>What the fog does to a face. The numbers are the ones of <c>Fog.hlsli</c>.</summary>
internal enum FogFaceKind
{
    /// <summary>A face that hides what is behind it, and gets the color of the fog.</summary>
    Normal,

    /// <summary>A face that adds its texture to what is behind it.</summary>
    Additive,

    /// <summary>A second face that adds the light above 1.0 to a face, and gets darker with it.</summary>
    Light,

    /// <summary>As <see cref="Light"/>, for a face that adds its texture.</summary>
    AdditiveLight
}
