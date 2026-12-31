#nullable enable

namespace TombEditor.Commands;

/// <summary>What the key gate asks about the camera of the 3D view, and how it ends a preview (<see cref="TombEditorKeyGate"/>).</summary>
public interface IKeyGateCamera
{
    /// <summary>Gets a value that tells whether the camera flies.</summary>
    bool FlyMode { get; }

    /// <summary>Gets a value that tells whether the 3D view previews a camera.</summary>
    bool IsPreviewing { get; }

    /// <summary>Ends the preview.</summary>
    void EndPreview();
}
