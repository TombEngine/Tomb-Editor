#nullable enable

using System.Numerics;
using TombLib.LevelData;
using TombLib.Utils;
using Clipboard = System.Windows.Clipboard;

namespace TombEditor.Commands.Objects;

/// <summary>
/// The bodies of the legacy commands of the Objects group that read the current selection and call a core of <see cref="IObjectServices"/>. A refusal of the core becomes the toast that the old command showed
/// (<see cref="CommandRefusedException.ReportOn"/>). Both drivers of the characterization (the legacy table and the host) run these bodies, so they share one code path.
/// </summary>
/// <remarks>
/// A command that does nothing for a selection that it cannot take (no object selected, an object that does not turn around that axis, a sector object that has no position) stays silent, as it always was.
/// </remarks>
internal static class ObjectLegacyCommands
{
    /// <summary>Rotates the selected object.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="axis">The axis.</param>
    /// <param name="degrees">The angle to add.</param>
    public static void RotateSelected(Editor editor, ObjectRotationAxis axis, float degrees)
    {
        if (editor.SelectedObject is not { } selected)
            return;

        ObjectServices objects = ObjectServices.For(editor);

        // The old command pushed an undo step even when the object did not turn around that axis; it now does nothing.
        if (!objects.CanRotate(selected, axis))
            return;

        CommandRefusedException.ReportOn(editor, () => objects.Rotate(selected, axis, degrees));
    }

    /// <summary>Moves the selected object, which stays silent for an object that has no position.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="delta">The distance in world units.</param>
    public static void MoveSelected(Editor editor, Vector3 delta)
    {
        if (editor.SelectedObject is not PositionBasedObjectInstance selected)
            return;

        ObjectServices objects = ObjectServices.For(editor);

        CommandRefusedException.ReportOn(editor, () => objects.Move(selected, delta));
    }

    /// <summary>Starts the placement mode for a kind of object.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="kind">The kind.</param>
    public static void BeginPlacement(Editor editor, AddableObjectKind kind)
    {
        ObjectServices objects = ObjectServices.For(editor);

        CommandRefusedException.ReportOn(editor, () => objects.BeginPlacement(kind));
    }

    /// <summary>Starts the placement mode for the item that is chosen in the item browser.</summary>
    /// <param name="editor">The editor.</param>
    public static void BeginItemPlacement(Editor editor)
    {
        ObjectServices objects = ObjectServices.For(editor);

        CommandRefusedException.ReportOn(editor, objects.BeginItemPlacement);
    }

    /// <summary>Gives the selected object a script id and copies it to the clipboard.</summary>
    /// <param name="editor">The editor.</param>
    public static void AssignScriptIdAndCopy(Editor editor)
    {
        ObjectServices objects = ObjectServices.For(editor);

        CommandRefusedException.ReportOn(editor, () =>
        {
            uint scriptId = objects.AssignScriptId(editor.SelectedObject);

            Clipboard.SetText(scriptId.ToString());
            editor.SendMessage("Script ID for selected object is " + scriptId + ".\nCopied to clipboard.", PopupType.Info);
        });
    }

    /// <summary>Gives every unnamed object that supports a Lua name a generated one and tells the user how many.</summary>
    /// <param name="editor">The editor.</param>
    public static void GenerateLuaNames(Editor editor)
    {
        ObjectServices objects = ObjectServices.For(editor);

        CommandRefusedException.ReportOn(editor, () =>
        {
            int count = objects.GenerateLuaNames();

            if (count > 0)
                editor.SendMessage("Generated Lua names for " + count + " unnamed objects in level.", PopupType.Info);
            else
                editor.SendMessage("No unnamed objects were found in level. No names were generated.", PopupType.Info);
        });
    }
}
