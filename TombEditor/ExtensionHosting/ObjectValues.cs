#nullable enable

using System;
using System.Numerics;
using TombEditor.Extensions;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.LevelData;
using TombLib.Wad;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Compares the values of a change with those of an object, and gives them to it.
/// </summary>
internal static class ObjectValues
{
    /// <summary>Leaves out the values that an object shows already, as <see cref="LevelReader"/> reads them.</summary>
    /// <param name="change">The change.</param>
    /// <param name="instance">The object.</param>
    /// <returns>The change with the other values only.</returns>
    public static ObjectChange GetNew(ObjectChange change, PositionBasedObjectInstance instance) => change with
    {
        RotationY = GetNew(change.RotationY, (instance as IRotateableY)?.RotationY),
        RotationX = GetNew(change.RotationX, (instance as IRotateableYX)?.RotationX),
        Roll = GetNew(change.Roll, (instance as IRotateableYXRoll)?.Roll),
        Scale = GetNew(change.Scale, (instance as IScaleable)?.Scale),
        Size = GetNew(change.Size, (instance as ISizeable)?.Size),
        Color = GetNew(change.Color, (instance as IColorable)?.Color),
        Slot = GetNew(change.Slot, LevelReader.GetSlot(instance)),
        Ocb = GetNew(change.Ocb, (instance as ItemInstance)?.Ocb),
        LuaName = GetNew(change.LuaName, (instance as IHasLuaName)?.LuaName ?? string.Empty),
        Text = GetNew(change.Text, (instance as MemoInstance)?.Text),
        Sound = GetNew(change.Sound, (instance as SoundSourceInstance)?.SoundId)
    };

    /// <summary>Gives an object the values of a change that was checked, but for the Lua name, which depends on the names of the other objects.</summary>
    /// <param name="change">The change.</param>
    /// <param name="instance">The object.</param>
    public static void Write(ObjectChange change, PositionBasedObjectInstance instance)
    {
        if (change.RotationY is { } rotationY && instance is IRotateableY turned)
            turned.RotationY = rotationY;

        if (change.RotationX is { } rotationX && instance is IRotateableYX tilted)
            tilted.RotationX = rotationX;

        if (change.Roll is { } roll && instance is IRotateableYXRoll rolled)
            rolled.Roll = roll;

        if (change.Scale is { } scale && instance is IScaleable scaled)
            scaled.Scale = scale;

        if (change.Size is { } size && instance is ISizeable sized)
            sized.Size = size;

        if (change.Color is { } color && instance is IColorable colored)
            colored.Color = color;

        if (change.Slot is { } slot)
            WriteSlot(slot, instance);

        if (change.Ocb is { } ocb && instance is ItemInstance item)
            item.Ocb = (short)ocb;

        if (change.Text is { } text && instance is MemoInstance memo)
            memo.Text = text;

        if (change.Sound is { } sound && instance is SoundSourceInstance source)
            source.SoundId = sound;
    }

    /// <summary>Tells whether two objects of the same kind show the same values, but for the Lua name.</summary>
    /// <param name="first">The first object.</param>
    /// <param name="second">The second object.</param>
    /// <returns><see langword="true"/> when all are the same.</returns>
    public static bool AreSame(PositionBasedObjectInstance first, PositionBasedObjectInstance second)
        => (first as IRotateableY)?.RotationY == (second as IRotateableY)?.RotationY
            && (first as IRotateableYX)?.RotationX == (second as IRotateableYX)?.RotationX
            && (first as IRotateableYXRoll)?.Roll == (second as IRotateableYXRoll)?.Roll
            && (first as IScaleable)?.Scale == (second as IScaleable)?.Scale
            && (first as ISizeable)?.Size == (second as ISizeable)?.Size
            && (first as IColorable)?.Color == (second as IColorable)?.Color
            && LevelReader.GetSlot(first) == LevelReader.GetSlot(second)
            && (first as ItemInstance)?.Ocb == (second as ItemInstance)?.Ocb
            && (first as MemoInstance)?.Text == (second as MemoInstance)?.Text
            && (first as SoundSourceInstance)?.SoundId == (second as SoundSourceInstance)?.SoundId;

    private static void WriteSlot(WadSlot slot, PositionBasedObjectInstance instance)
    {
        IWadObjectId id = WadSlots.GetId(slot);

        if (instance is MoveableInstance moveable && id is WadMoveableId moveableId)
            moveable.WadObjectId = moveableId;
        else if (instance is StaticInstance wadStatic && id is WadStaticId staticId)
            wadStatic.WadObjectId = staticId;
    }

    private static T? GetNew<T>(T? wanted, T? present) where T : struct, IEquatable<T>
        => Nullable.Equals(wanted, present) ? null : wanted;

    private static string? GetNew(string? wanted, string? present)
        => wanted == present ? null : wanted;
}
