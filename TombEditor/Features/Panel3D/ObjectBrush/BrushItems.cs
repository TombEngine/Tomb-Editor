#nullable enable

using System;
using System.Collections.Generic;
using TombLib;
using TombLib.LevelData;
using TombLib.Wad;

namespace TombEditor.Features.Panel3D.ObjectBrush;

/// <summary>The items that the object brush works with, statics, moveables and imported geometry, and the objects in the rooms that are made of them.</summary>
internal static class BrushItems
{
    /// <summary>Makes an object of an item.</summary>
    /// <param name="item">The item.</param>
    /// <returns>The object, in no room yet.</returns>
    /// <exception cref="ArgumentException">The brush cannot place the item.</exception>
    public static PositionBasedObjectInstance Make(IWadObject item) => item switch
    {
        WadStatic wadStatic => new StaticInstance { WadObjectId = wadStatic.Id },
        WadMoveable moveable => new MoveableInstance { WadObjectId = moveable.Id },
        ImportedGeometry geometry => new ImportedGeometryInstance { Model = geometry },
        _ => throw new ArgumentException("The brush can only place statics, moveables and imported geometry.", nameof(item))
    };

    /// <summary>Gets whether the brush can take an object away or select it.</summary>
    /// <param name="instance">The object.</param>
    /// <returns>Whether it is a static, a moveable or imported geometry.</returns>
    public static bool IsItem(ObjectInstance instance)
        => instance is ItemInstance or ImportedGeometryInstance;

    /// <summary>Gets whether an object is made of one of some items.</summary>
    /// <param name="instance">The object.</param>
    /// <param name="items">The items.</param>
    /// <returns>Whether one of the items is the one of the object.</returns>
    public static bool IsOneOf(ObjectInstance instance, IReadOnlyList<IWadObject> items)
    {
        foreach (IWadObject item in items)
        {
            bool isMade = (instance, item) switch
            {
                (ItemInstance { ItemType: { IsStatic: false } type }, WadMoveable moveable) => type.MoveableId == moveable.Id,
                (ItemInstance { ItemType: { IsStatic: true } type }, WadStatic wadStatic) => type.StaticId == wadStatic.Id,
                (ImportedGeometryInstance geometry, ImportedGeometry model) => geometry.Model == model,
                _ => false
            };

            if (isMade)
                return true;
        }

        return false;
    }

    /// <summary>Gets the box around an object as its item has it, without the rotation and the scale of the object.</summary>
    /// <param name="instance">The object.</param>
    /// <returns>The box, or <see langword="null"/> when the item is missing or has none.</returns>
    public static BoundingBox? GetBox(ObjectInstance instance) => instance switch
    {
        ItemInstance { ItemType: { IsStatic: true } type } => GetBox(instance.Room.Level.Settings.WadTryGetStatic(type.StaticId)),
        ItemInstance item => GetBox(instance.Room.Level.Settings.WadTryGetMoveable(item.ItemType.MoveableId)),
        ImportedGeometryInstance geometry => GetBox(geometry.Model),
        _ => null
    };

    /// <summary>Gets the box around an item: the collision box of a static with a mesh, the first frame of a moveable, or the whole of an imported geometry.</summary>
    /// <param name="item">The item, or <see langword="null"/>.</param>
    /// <returns>The box, or <see langword="null"/> when the item has none.</returns>
    public static BoundingBox? GetBox(IWadObject? item)
    {
        switch (item)
        {
            case WadStatic { Mesh: { } mesh } wadStatic when mesh.BoundingBox.Size.Length() > 0.0f:
                return wadStatic.CollisionBox;

            case WadMoveable { Animations: [{ KeyFrames: [var frame, ..] }, ..] }:
                return frame.BoundingBox;

            case ImportedGeometry { LoadedModel: { } model }:
                // The Y of the items points down, and the one of imported geometry up.
                BoundingBox box = model.BoundingBox;
                return new BoundingBox(box.Minimum with { Y = box.Maximum.Y }, box.Maximum with { Y = box.Minimum.Y });

            default:
                return null;
        }
    }
}
