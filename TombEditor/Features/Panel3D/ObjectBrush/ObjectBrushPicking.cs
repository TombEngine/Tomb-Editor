#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Commands.Objects;
using TombEditor.Picks;
using TombEditor.Selection;
using TombLib.Input;
using TombLib.LevelData;
using TombLib.WPF.Input;

namespace TombEditor.Features.Panel3D.ObjectBrush;

/// <summary>Finds the objects under the object brush, for the eraser and for the brushes that select. While Shift is held only objects of the items count that the user picked.</summary>
/// <param name="selection">The selection of the user.</param>
/// <param name="picks">The items.</param>
/// <param name="objects">Adds objects to the selection.</param>
/// <param name="random">Which objects the eraser takes.</param>
internal sealed class ObjectBrushPicking(ISelectionService selection, IPickService picks, ObjectSelectionCommands objects, Random random)
{
    // The eraser takes a part of the density that the brush places, so a stroke thins the objects out.
    private const float ErasedPart = 0.3f;

    /// <summary>Finds the objects that the eraser takes away at one point: random ones, no more than the density of the brush gives. The objects stay, so that the caller can record the undo step.</summary>
    /// <param name="step">Where and how the brush works.</param>
    /// <returns>The objects.</returns>
    public List<PositionBasedObjectInstance> FindErased(BrushStep step)
    {
        int count = BrushArea.GetObjectCount(step.Brush.Radius, step.Brush.Density * ErasedPart, step.Brush.Shape);
        var erased = new List<PositionBasedObjectInstance>();

        foreach (Room room in step.GetRooms())
        {
            if (erased.Count >= count)
                break;

            PositionBasedObjectInstance[] found = [.. FindUnderBrush(step, room)];

            random.Shuffle(found);
            erased.AddRange(found.Take(count - erased.Count));
        }

        return erased;
    }

    /// <summary>Adds the objects under the brush to the selection.</summary>
    /// <param name="step">Where and how the brush works.</param>
    /// <param name="passed">The objects that the stroke was over already. They stay as they are, and the new ones join them.</param>
    public void Select(BrushStep step, HashSet<ObjectInstance> passed)
    {
        foreach (PositionBasedObjectInstance instance in TakeNew(step, passed))
        {
            bool isSelected = selection.Object == instance || selection.Object is ObjectGroup group && group.Contains(instance);

            if (!isSelected)
                objects.ToggleSelection(instance);
        }
    }

    /// <summary>Takes the objects under the brush out of the selection.</summary>
    /// <param name="step">Where and how the brush works.</param>
    /// <param name="passed">The objects that the stroke was over already. They stay as they are, and the new ones join them.</param>
    public void Deselect(BrushStep step, HashSet<ObjectInstance> passed)
    {
        List<PositionBasedObjectInstance> found = TakeNew(step, passed);

        if (found.Count == 0)
            return;

        if (selection.Object is ObjectGroup group)
        {
            List<PositionBasedObjectInstance> left = [.. group.Where(instance => !found.Contains(instance))];

            selection.SelectObject(left.Count switch
            {
                0 => null,
                1 => left[0],
                _ => new ObjectGroup(left)
            });
        }
        else if (found.Exists(instance => instance == selection.Object))
        {
            selection.SelectObject(null);
        }
    }

    private List<PositionBasedObjectInstance> TakeNew(BrushStep step, HashSet<ObjectInstance> passed)
        => [.. step.GetRooms().SelectMany(room => FindUnderBrush(step, room)).Where(passed.Add)];

    private IEnumerable<PositionBasedObjectInstance> FindUnderBrush(BrushStep step, Room room)
    {
        BrushArea area = step.GetArea(room);
        SectorRegion? sectors = step.GetSectors(room);
        bool onlyPicked = KeyboardState.ModifierKeys.HasFlag(EditorKey.Shift);

        foreach (PositionBasedObjectInstance instance in room.Objects)
        {
            if (!BrushItems.IsItem(instance) || onlyPicked && !BrushItems.IsOneOf(instance, picks.ChosenItems))
                continue;

            var place = new Vector2(instance.Position.X, instance.Position.Z);

            if (sectors is { } region && !region.Contains(BrushFloor.SectorOf(place)))
                continue;

            float rotation = (instance as IRotateableY)?.RotationY ?? 0.0f;
            float scale = (instance as IScaleable)?.Scale ?? 1.0f;

            if (area.Touches(place, rotation, scale, BrushItems.GetBox(instance)))
                yield return instance;
        }
    }
}
