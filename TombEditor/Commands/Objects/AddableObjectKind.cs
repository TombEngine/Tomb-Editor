#nullable enable

namespace TombEditor.Commands.Objects;

/// <summary>The kinds of object that the Add commands place.</summary>
public enum AddableObjectKind
{
    /// <summary>A camera.</summary>
    Camera,

    /// <summary>A flyby camera.</summary>
    FlybyCamera,

    /// <summary>A room sprite (only in the early games).</summary>
    Sprite,

    /// <summary>A sink.</summary>
    Sink,

    /// <summary>A memo.</summary>
    Memo,

    /// <summary>A ghost block.</summary>
    GhostBlock,

    /// <summary>A sound source.</summary>
    SoundSource,

    /// <summary>A box volume (Tomb Engine only).</summary>
    BoxVolume,

    /// <summary>A sphere volume (Tomb Engine only).</summary>
    SphereVolume
}
