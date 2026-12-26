#nullable enable

using TombLib.Rendering.Graphics.Rhi;

namespace TombEditor.Commands.Navigation;

/// <summary>Gives the graphics device that a look draws on: the device of the views of the editor, so the look shares their graphics queue.</summary>
public interface IGraphicsDeviceSource
{
    /// <summary>Gets the device of the calling thread.</summary>
    /// <returns>The device, which the caller does not dispose.</returns>
    IRhiDevice Get();
}
