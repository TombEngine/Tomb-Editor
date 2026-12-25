#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Documents;
using TombEditor.Notifications;
using TombEditor.Selection;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombEditor.Commands.Objects;

/// <summary>
/// Sets, turns and removes the diagonals that ghost blocks have of their own (<see cref="GhostBlockInstance.HasDiagonal"/>), for the diagonal buttons, their keys and the context menu of a ghost
/// block. Each change is one undo step for all the ghost blocks.
/// </summary>
/// <param name="selection">The selection of the user.</param>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="notifications">Shows messages to the user.</param>
internal sealed class GhostBlockDiagonalCommands(
    ISelectionService selection,
    ILevelDocument document,
    EditorUndoManager history,
    INotificationService notifications)
{
    private const string DrawnWallMessage = "The sector of the ghost block is a drawn wall, and no diagonal of a ghost block has an effect there.";

    /// <summary>Gets whether the diagonal commands act on the selected ghost blocks: when the last thing that was selected is a ghost block and not sectors, as for the keys that raise and lower.</summary>
    /// <param name="editor">The editor.</param>
    public static bool IsTarget(Editor editor)
        => For(editor).IsTarget();

    /// <summary>Gets whether the diagonal commands act on the selected ghost blocks: when the last thing that was selected is a ghost block and not sectors, as for the keys that raise and lower.</summary>
    public bool IsTarget()
        => selection.LastKind == LastSelectionType.SpatialObject && selection.Object is GhostBlockInstance;

    /// <summary>Gives the selected ghost blocks a diagonal step or a wall half, or turns the one that they have by a quarter.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="target">The step of the floor, the step of the ceiling, or the wall.</param>
    public static void Set(Editor editor, DiagonalTarget target)
        => For(editor).Set(target);

    /// <summary>Gives the selected ghost blocks a diagonal step or a wall half, or turns the one that they have by a quarter.</summary>
    /// <param name="target">The step of the floor, the step of the ceiling, or the wall.</param>
    public void Set(DiagonalTarget target)
        => Set(GetSelected(), target);

    /// <summary>Gives ghost blocks a diagonal step or a wall half, or turns the one that they have by a quarter.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="ghostBlocks">The ghost blocks. Those in a sector with a drawn wall stay as they are.</param>
    /// <param name="target">The step of the floor, the step of the ceiling, or the wall.</param>
    public static void Set(Editor editor, IReadOnlyList<GhostBlockInstance> ghostBlocks, DiagonalTarget target)
        => For(editor).Set(ghostBlocks, target);

    /// <summary>Gives ghost blocks a diagonal step or a wall half, or turns the one that they have by a quarter.</summary>
    /// <param name="ghostBlocks">The ghost blocks. Those in a sector with a drawn wall stay as they are.</param>
    /// <param name="target">The step of the floor, the step of the ceiling, or the wall.</param>
    public void Set(IReadOnlyList<GhostBlockInstance> ghostBlocks, DiagonalTarget target)
    {
        GhostBlockInstance[] beside = [.. ghostBlocks.Where(static ghostBlock => !ghostBlock.Sector.IsAnyWall)];

        if (beside.Length == 0)
        {
            notifications.NotifyOrClear(DrawnWallMessage, PopupType.Info);
            return;
        }

        Edit(beside, ghostBlock =>
        {
            if (target == DiagonalTarget.Wall)
                ghostBlock.SetDiagonalWall();
            else
                ghostBlock.SetDiagonalStep(floor: target == DiagonalTarget.FloorStep);
        });
    }

    /// <summary>Turns the diagonals of ghost blocks by a quarter.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="ghostBlocks">The ghost blocks. Those without a diagonal stay as they are.</param>
    public static void Turn(Editor editor, IReadOnlyList<GhostBlockInstance> ghostBlocks)
        => For(editor).Turn(ghostBlocks);

    /// <summary>Turns the diagonals of ghost blocks by a quarter.</summary>
    /// <param name="ghostBlocks">The ghost blocks. Those without a diagonal stay as they are.</param>
    public void Turn(IReadOnlyList<GhostBlockInstance> ghostBlocks)
        => Edit([.. ghostBlocks.Where(static ghostBlock => ghostBlock.HasDiagonal)], static ghostBlock => ghostBlock.TurnDiagonal());

    /// <summary>Takes the diagonals and the wall halves off ghost blocks.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="ghostBlocks">The ghost blocks. Those without a diagonal stay as they are.</param>
    public static void Remove(Editor editor, IReadOnlyList<GhostBlockInstance> ghostBlocks)
        => For(editor).Remove(ghostBlocks);

    /// <summary>Takes the diagonals and the wall halves off ghost blocks.</summary>
    /// <param name="ghostBlocks">The ghost blocks. Those without a diagonal stay as they are.</param>
    public void Remove(IReadOnlyList<GhostBlockInstance> ghostBlocks)
        => Edit([.. ghostBlocks.Where(static ghostBlock => ghostBlock.HasDiagonal)], static ghostBlock => ghostBlock.RemoveDiagonal());

    /// <summary>
    /// Makes the floor or the ceiling of the selected ghost blocks plain, as the same button does it with a drawn sector: it takes off the diagonal step there, or the wall half. Tells the user when
    /// there is neither.
    /// </summary>
    /// <param name="floor">Whether the floors become plain instead of the ceilings.</param>
    public void MakePlain(bool floor)
    {
        GhostBlockInstance[] split = [.. GetSelected().Where(ghostBlock => (floor ? ghostBlock.Floor : ghostBlock.Ceiling).DiagonalSplit != DiagonalSplit.None)];

        if (split.Length == 0)
        {
            notifications.NotifyOrClear($"The {(floor ? "floor" : "ceiling")} of the selected ghost block has no diagonal to remove. To change the sectors, select them first.", PopupType.Info);
            return;
        }

        Edit(split, ghostBlock => ghostBlock.RemoveDiagonal(floor));
    }

    /// <summary>Gets the ghost blocks that a context menu acts on: every selected one when the one under the mouse is selected, and otherwise that one alone.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="ghostBlock">The ghost block under the mouse.</param>
    public static IReadOnlyList<GhostBlockInstance> GetTargets(Editor editor, GhostBlockInstance ghostBlock)
        => For(editor).GetTargets(ghostBlock);

    /// <summary>Gets the ghost blocks that a context menu acts on: every selected one when the one under the mouse is selected, and otherwise that one alone.</summary>
    /// <param name="ghostBlock">The ghost block under the mouse.</param>
    public IReadOnlyList<GhostBlockInstance> GetTargets(GhostBlockInstance ghostBlock)
    {
        IReadOnlyList<GhostBlockInstance> selected = GetSelected();
        return selected.Contains(ghostBlock) ? selected : [ghostBlock];
    }

    private IReadOnlyList<GhostBlockInstance> GetSelected()
        => [.. selection.Objects.OfType<GhostBlockInstance>()];

    private void Edit(GhostBlockInstance[] ghostBlocks, Action<GhostBlockInstance> edit)
    {
        if (ghostBlocks.Length == 0)
            return;

        history.Push([.. ghostBlocks.Select(ghostBlock => new TransformGhostBlockUndoInstance(history, ghostBlock))]);

        foreach (GhostBlockInstance ghostBlock in ghostBlocks)
        {
            edit(ghostBlock);
            document.AnnounceObjectChange(ghostBlock, ObjectChangeType.Change);
        }

        foreach (Room room in ghostBlocks.Select(static ghostBlock => ghostBlock.Room).Distinct())
            document.AnnounceRoomSectorPropertiesChange(room);
    }

    // For the callers that still have the editor and not the services of the session.
    private static GhostBlockDiagonalCommands For(Editor editor)
        => editor.Service<GhostBlockDiagonalCommands>();
}
