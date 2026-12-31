#nullable enable

using System;
using System.Linq;
using System.Numerics;
using TombEditor.Extensions;
using TombEditor.Objects;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Wad;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Checks whether an object can have the values of a change: whether its kind has them in the engine of the level, and whether they are in the limits that the editor keeps by hand.
/// </summary>
/// <param name="refusals">Says why a change is refused.</param>
/// <param name="own">Checks what only one kind of object has.</param>
/// <param name="properties">Checks Lua properties.</param>
internal sealed class ObjectValueCheck(LevelEditRefusals refusals, ObjectSettingsCheck own, ItemPropertyCheck properties)
{
    private const float MaxTilt = 90.0f;
    private const float MinBoxEdge = 32.0f;
    private const float MaxSphereScale = 128.0f;

    /// <summary>Checks the values.</summary>
    /// <param name="change">The values that differ from the ones of the object.</param>
    /// <param name="instance">The object, which need not be in a room.</param>
    /// <param name="settings">The settings of the level.</param>
    /// <returns>The values to write.</returns>
    /// <exception cref="LevelEditRefusedException">The object cannot have one of the values.</exception>
    public ObjectChange Check(ObjectChange change, PositionBasedObjectInstance instance, LevelSettings settings)
    {
        ObjectRules rules = settings.Engine.Objects;

        if (change.Type is { } type)
            CheckType(type, instance);

        CheckAngles(change, instance, rules);

        if (change.Scale is { } scale)
            CheckScale(scale, instance, rules);

        if (change.Size is { } size)
            CheckSize(size, instance);

        if (change.Slot is { } slot)
            CheckSlot(slot, instance, settings);

        if (change.Color is { } color)
            CheckColor(color, GetShown(change, instance), settings);

        if (change.Ocb is { } ocb)
            CheckOcb(ocb, instance, rules);

        if (change.LuaName is not null && (instance as PositionAndScriptBasedObjectInstance)?.SupportsLuaName(rules) != true)
            throw refusals.Create("NoLuaName");

        if (change.Text is not null && instance is not MemoInstance)
            throw refusals.Create("NoText");

        if (change.Sound is not null && instance is not SoundSourceInstance)
            throw refusals.Create("NoSound");

        if (change.Sound < 0)
            throw refusals.Create("SoundRange");

        if (change.GeometryFile is { } file)
            CheckGeometry(file, instance, settings);

        if (change.Settings is { } special)
            own.Check(special, instance, change, settings);

        if (instance is SpriteInstance sprite)
            own.CheckFrame(change, sprite, settings);

        return change.LuaProperties is { } given ? change with { LuaProperties = properties.Check(given, GetShown(change, instance) as ItemInstance, settings) } : change;
    }

    // What the slot decides follows the new one.
    private static PositionBasedObjectInstance GetShown(ObjectChange change, PositionBasedObjectInstance instance)
        => change.Slot is { } slot && instance is ItemInstance ? CreateItem(slot) : instance;

    private void CheckType(string type, PositionBasedObjectInstance instance)
    {
        if (instance is not LightInstance)
            throw refusals.Create("TypeFixed");

        // The names alone count, because a parse takes the numbers too.
        if (!Enum.GetNames<LightType>().Contains(type))
            throw refusals.Create("TypeUnknown", type);
    }

    private void CheckGeometry(string file, PositionBasedObjectInstance instance, LevelSettings settings)
    {
        if (instance is not ImportedGeometryInstance)
            throw refusals.Create("NoGeometry");

        if (file.Length > 0 && ObjectValues.FindGeometry(file, settings) is null)
            throw refusals.Create("GeometryMissing", file);
    }

    /// <summary>Checks a place.</summary>
    /// <param name="position">The place.</param>
    /// <exception cref="LevelEditRefusedException">It is no place.</exception>
    public void CheckPosition(Vector3 position)
    {
        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(position.Z))
            throw refusals.Create("NotFinite");
    }

    /// <summary>Makes the object of a slot of moveables or static meshes that was checked.</summary>
    /// <param name="slot">The slot.</param>
    /// <returns>The object, which is in no room.</returns>
    public static ItemInstance CreateItem(WadSlot slot)
        => slot.Kind == WadObjectKind.Static
            ? new StaticInstance { WadObjectId = new WadStaticId(slot.Number) }
            : new MoveableInstance { WadObjectId = new WadMoveableId(slot.Number) };

    private void CheckAngles(ObjectChange change, PositionBasedObjectInstance instance, ObjectRules rules)
    {
        bool tilts = instance is not MoveableInstance || rules.HasMoveableTilt;

        CheckAngle(change.RotationY, instance is IRotateableY);
        CheckAngle(change.RotationX, tilts && instance is IRotateableYX);
        CheckAngle(change.Roll, tilts && instance is IRotateableYXRoll);

        if (instance is LightInstance or FlybyCameraInstance or ImportedGeometryInstance && change.RotationX is < -MaxTilt or > MaxTilt)
            throw refusals.Create("TiltRange");
    }

    private void CheckAngle(float? degrees, bool isTurnable)
    {
        if (degrees is not { } angle)
            return;

        if (!isTurnable)
            throw refusals.Create("NoRotation");

        if (!float.IsFinite(angle))
            throw refusals.Create("NotFinite");
    }

    private void CheckScale(float scale, PositionBasedObjectInstance instance, ObjectRules rules)
    {
        if (instance is not IScaleable || (instance is StaticInstance && !rules.HasStaticScale))
            throw refusals.Create("NoScale");

        (float min, float max) = instance is SphereVolumeInstance ? (1.0f, MaxSphereScale) : (ObjectSizes.LimitScale(0.0f, 0.0), ObjectSizes.LimitScale(float.MaxValue, 0.0));

        // A number that is none is in no range.
        if (!(scale >= min && scale <= max))
            throw refusals.Create("ScaleRange", min, max);
    }

    private void CheckSize(Vector3 size, PositionBasedObjectInstance instance)
    {
        if (instance is not ISizeable)
            throw refusals.Create("NoSize");

        if (!IsInRange(size, MinBoxEdge, ushort.MaxValue))
            throw refusals.Create("SizeRange", MinBoxEdge, ushort.MaxValue);
    }

    private void CheckSlot(WadSlot slot, PositionBasedObjectInstance instance, LevelSettings settings)
    {
        if (instance is SpriteInstance)
        {
            CheckSequence(slot, settings);
            return;
        }

        if (instance is not ItemInstance)
            throw refusals.Create("NoSlot");

        if (slot.Kind != (instance is StaticInstance ? WadObjectKind.Static : WadObjectKind.Moveable))
            throw refusals.Create("SlotKind");

        if (CreateItem(slot).ItemType.ToIWadObject(settings) is null)
            throw refusals.Create("SlotMissing", slot.Number);
    }

    private void CheckSequence(WadSlot slot, LevelSettings settings)
    {
        if (slot.Kind != WadObjectKind.SpriteSequence)
            throw refusals.Create("SlotKind");

        if (!settings.WadGetAllSpriteSequences().ContainsKey(new WadSpriteSequenceId(slot.Number)))
            throw refusals.Create("SlotMissing", slot.Number);
    }

    private void CheckColor(Vector3 color, PositionBasedObjectInstance instance, LevelSettings settings)
    {
        if (!instance.CanBeColored(settings))
            throw refusals.Create("NoColor");

        if (!IsInRange(color, 0.0f, ObjectRules.MaxTint))
            throw refusals.Create("ColorRange", ObjectRules.MaxTint);
    }

    private void CheckOcb(int ocb, PositionBasedObjectInstance instance, ObjectRules rules)
    {
        bool hasOcb = instance switch
        {
            MoveableInstance => rules.HasMoveableOcb,
            StaticInstance => rules.HasStaticOcb,
            _ => false
        };

        if (!hasOcb)
            throw refusals.Create("NoOcb");

        if (ocb is < short.MinValue or > short.MaxValue)
            throw refusals.Create("OcbRange", short.MinValue, short.MaxValue);
    }

    private static bool IsInRange(Vector3 value, float min, float max)
        => value.X >= min && value.X <= max && value.Y >= min && value.Y <= max && value.Z >= min && value.Z <= max;
}
