#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Extensions;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.LevelData;
using TombLib.LevelData.ObjectProperties;
using TombLib.LuaProperties;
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
    /// <param name="settings">The settings of the level.</param>
    /// <returns>The change with the other values only. <see cref="ObjectChange.Settings"/> stays whole.</returns>
    public static ObjectChange GetNew(ObjectChange change, PositionBasedObjectInstance instance, LevelSettings settings) => change with
    {
        Type = GetNew(change.Type, LevelReader.GetType(instance)),
        RotationY = GetNew(change.RotationY, (instance as IRotateableY)?.RotationY),
        RotationX = GetNew(change.RotationX, (instance as IRotateableYX)?.RotationX),
        Roll = GetNew(change.Roll, (instance as IRotateableYXRoll)?.Roll),
        Scale = GetNew(change.Scale, (instance as IScaleable)?.Scale),
        Size = GetNew(change.Size, (instance as ISizeable)?.Size),
        Color = GetNew(change.Color, (instance as IColorable)?.Color),
        Slot = GetNew(change.Slot, LevelReader.GetSlot(instance)),
        Ocb = GetNew(change.Ocb, (instance as ItemInstance)?.Ocb),
        LuaName = GetNew(change.LuaName, (instance as IHasLuaName)?.LuaName ?? string.Empty),
        LuaProperties = GetNew(change.LuaProperties, instance),
        GeometryFile = change.GeometryFile is { } file && HasGeometry(instance, file, settings) ? null : change.GeometryFile,
        Text = GetNew(change.Text, (instance as MemoInstance)?.Text),
        Sound = GetNew(change.Sound, (instance as SoundSourceInstance)?.SoundId)
    };

    /// <summary>Gives an object the values of a change that was checked, but for the Lua name, which depends on the names of the other objects.</summary>
    /// <param name="change">The change.</param>
    /// <param name="instance">The object.</param>
    /// <param name="settings">The settings of the level, which has the event sets and the geometries.</param>
    public static void Write(ObjectChange change, PositionBasedObjectInstance instance, LevelSettings settings)
    {
        if (change.Type is { } type && instance is LightInstance light)
            light.Type = Enum.Parse<LightType>(type);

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

        if (change.LuaProperties is { } properties && instance is ItemInstance owner && ItemLuaProperties.ValuesOf(owner) is { } own)
            WriteProperties(properties, own);

        if (change.GeometryFile is { } file && instance is ImportedGeometryInstance geometry)
            geometry.Model = FindGeometry(file, settings);

        if (change.Ocb is { } ocb && instance is ItemInstance item)
            item.Ocb = (short)ocb;

        if (change.Text is { } text && instance is MemoInstance memo)
            memo.Text = text;

        if (change.Sound is { } sound && instance is SoundSourceInstance source)
            source.SoundId = sound;

        if (change.Settings is { } special)
            ObjectSettingValues.Write(special, instance, settings);
    }

    /// <summary>Finds an imported geometry of the level.</summary>
    /// <param name="file">The full path of its file.</param>
    /// <param name="settings">The settings of the level.</param>
    /// <returns>The first one with the file, or <see langword="null"/> when the level has none.</returns>
    public static ImportedGeometry? FindGeometry(string file, LevelSettings settings)
        => settings.ImportedGeometries.FirstOrDefault(geometry => LevelTextures.IsFile(settings, geometry.Info.Path, file));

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
            && (first as ImportedGeometryInstance)?.Model == (second as ImportedGeometryInstance)?.Model
            && ObjectSettingValues.ReadAll(first) == ObjectSettingValues.ReadAll(second)
            && HaveSameProperties(first as ItemInstance, second as ItemInstance)
            && (first as MemoInstance)?.Text == (second as MemoInstance)?.Text
            && (first as SoundSourceInstance)?.SoundId == (second as SoundSourceInstance)?.SoundId;

    private static void WriteSlot(WadSlot slot, PositionBasedObjectInstance instance)
    {
        IWadObjectId id = WadSlots.GetId(slot);

        if (instance is MoveableInstance moveable && id is WadMoveableId moveableId)
            moveable.WadObjectId = moveableId;
        else if (instance is StaticInstance wadStatic && id is WadStaticId staticId)
            wadStatic.WadObjectId = staticId;
        else if (instance is SpriteInstance sprite && id is WadSpriteSequenceId sequenceId)
            sprite.Sequence = (int)sequenceId.TypeId;
    }

    private static void WriteProperties(IReadOnlyDictionary<string, string?> properties, LuaPropertyContainer own)
    {
        foreach ((string name, string? value) in properties)
        {
            if (value is null)
                own.Remove(name);
            else
                own.SetValue(name, value);
        }
    }

    private static bool HaveSameProperties(ItemInstance? first, ItemInstance? second)
        => first is null || second is null || ItemLuaProperties.ValuesOf(first)?.GetAll().ToHashSet().SetEquals(ItemLuaProperties.ValuesOf(second)?.GetAll() ?? []) != false;

    private static bool HasGeometry(PositionBasedObjectInstance instance, string file, LevelSettings settings) => instance switch
    {
        ImportedGeometryInstance { Model: { } model } => LevelTextures.IsFile(settings, model.Info.Path, file),
        ImportedGeometryInstance => file.Length == 0,
        _ => false
    };

    private static Dictionary<string, string?>? GetNew(IReadOnlyDictionary<string, string?>? wanted, PositionBasedObjectInstance instance)
    {
        if (wanted is null || instance is not ItemInstance item)
            return wanted?.ToDictionary();

        LuaPropertyContainer? own = ItemLuaProperties.ValuesOf(item);
        Dictionary<string, string?> changed = wanted.Where(entry => entry.Value != (own?.Contains(entry.Key) == true ? own.GetValue(entry.Key) : null)).ToDictionary();

        return changed.Count == 0 ? null : changed;
    }

    private static T? GetNew<T>(T? wanted, T? present) where T : struct, IEquatable<T>
        => Nullable.Equals(wanted, present) ? null : wanted;

    private static string? GetNew(string? wanted, string? present)
        => wanted == present ? null : wanted;
}
