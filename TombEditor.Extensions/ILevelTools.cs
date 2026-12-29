using System.Diagnostics.CodeAnalysis;
using TombLib.Extensions;

namespace TombEditor.Extensions;

/// <summary>
/// Adds tools for the left mouse button in the 3D view, beside those of the editor.
/// Only Tomb Editor implements it, and a later version can add members.
/// </summary>
/// <example>
/// A tool that puts the place under the mouse into the clipboard, as a line for a script:
/// <code>
/// public sealed class PlaceCopier(ILevelTools tools, IExtensionMessages messages) : IExtension
/// {
///     public void Register(IExtensionRegistration registration)
///         =&gt; registration.Add(tools.CreateCommand(new LevelTool("CopyPlace", "Copy a place", CopyAsync) { AllRooms = true }));
///
///     private Task CopyAsync(ToolStroke stroke)
///     {
///         Vector3 place = stroke.Press.Position;
///
///         Clipboard.Write($"Vec3({place.X:F0}, {-place.Y:F0}, {place.Z:F0})");
///         messages.Show("Copied.");
///
///         return Task.CompletedTask;
///     }
/// }
/// </code>
/// </example>
[Experimental(ExperimentalTypes.Tools)]
public interface ILevelTools
{
    /// <summary>
    /// Makes the command that chooses a tool. Register it (<see cref="IExtensionRegistration.Add(ExtensionCommand)"/>): then the tool has a button in the tool palette, its command is in the menu
    /// Extensions, and the user can give it a key and a button in the toolbar.
    /// </summary>
    /// <param name="tool">The tool.</param>
    /// <returns>The command, whose menu and other properties can still be changed with <c>with</c>.</returns>
    /// <remarks>
    /// The tool stays chosen until the user chooses another one or another mode, as every tool of the editor. It is offered in all modes but the 2D map. The user finds the actions that come before a
    /// tool there too: the gizmo of a selected object, an object that waits for its place, and the camera on the other mouse buttons.
    /// </remarks>
    /// <exception cref="System.ArgumentException">The tool works on nothing, or it cannot have its shape.</exception>
    ExtensionCommand CreateCommand(LevelTool tool);

    /// <summary>
    /// Changes the shape of a tool, for example from a command that makes its brush larger. The view shows it at the next move of the mouse, and a stroke that runs keeps the shape that it has. This can
    /// be called from any thread.
    /// </summary>
    /// <param name="name">The name of the tool (<see cref="LevelTool.Name"/>), which has its command already.</param>
    /// <param name="shape">The shape, or <see langword="null"/> for a tool that works at one place and draws nothing.</param>
    /// <exception cref="System.ArgumentException">There is no such tool, or it cannot have the shape.</exception>
    void SetShape(string name, ToolShape? shape);
}
