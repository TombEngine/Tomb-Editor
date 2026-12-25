#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Documents;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.LevelData.ObjectProperties;
using TombLib.LuaProperties;
using TombLib.Utils;

namespace TombEditor.Commands.Objects;

/// <summary>
/// Reads and sets the Lua properties of a moveable or a static mesh for <c>objects.get-lua-properties</c> and <c>objects.set-lua-properties</c>, with the rules of the item properties panel:
/// the properties that the catalog of the slot defines, their types, ranges and defaults, and the properties that a nonzero OCB overrides. A change is one undo step of the object.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
internal sealed class ObjectLuaProperties(LevelSession session, ILevelDocument document, EditorUndoManager history)
{
    private LevelSettings Settings
        => session.Level.Settings;

    /// <summary>Reads every property that the catalog defines for an object, with its value.</summary>
    /// <param name="target">The object.</param>
    /// <returns>The properties, in the order of the catalog.</returns>
    /// <exception cref="CommandRefusedException">The object is not a moveable or a static mesh, or the game version has no Lua properties.</exception>
    public IReadOnlyList<LuaPropertyEntry> Read(ObjectInstance target)
    {
        ItemInstance item = Check(target);
        LuaPropertyContainer? wadDefaults = ItemLuaProperties.WadDefaults(item, Settings);
        LuaPropertyContainer? values = ItemLuaProperties.ValuesOf(item);

        return [.. Definitions(item).Select(definition => Entry(item, definition, values?.GetValue(definition.InternalName), ItemLuaProperties.DefaultOf(definition, wadDefaults)))];
    }

    /// <summary>Sets properties of an object; every value is checked before any changes.</summary>
    /// <param name="target">The object.</param>
    /// <param name="changes">The properties to set.</param>
    /// <returns>The names of the properties whose value changed; empty when nothing changed, and then no undo step was made.</returns>
    /// <exception cref="CommandInvalidArgumentsException">No property is given, a name is unknown or given twice, or a value does not fit its property.</exception>
    /// <exception cref="CommandRefusedException">The object or the game version has no Lua properties, or a nonzero OCB overrides a property.</exception>
    public IReadOnlyList<string> Set(ObjectInstance target, IReadOnlyList<LuaPropertyChange>? changes)
    {
        ItemInstance item = Check(target);

        if (changes is not { Count: > 0 })
            throw new CommandInvalidArgumentsException("Give at least one property in values.");

        List<LuaPropertyDefinition> definitions = Definitions(item);

        if (definitions.Count == 0)
            throw new CommandRefusedException($"The property catalog of {Settings.GameVersion} defines no Lua properties for {item.ItemType}.", PopupType.Info);

        LuaPropertyContainer wadDefaults = ItemLuaProperties.WadDefaults(item, Settings) ?? new LuaPropertyContainer();
        LuaPropertyContainer values = ItemLuaProperties.ValuesOf(item) ?? throw new InvalidOperationException("A moveable and a static mesh hold Lua properties.");
        var resolved = new List<(LuaPropertyDefinition Definition, string? Value)>(changes.Count);

        foreach (LuaPropertyChange change in changes)
        {
            LuaPropertyDefinition definition = Find(definitions, change.Name);

            if (resolved.Any(entry => ReferenceEquals(entry.Definition, definition)))
                throw new CommandInvalidArgumentsException($"The property {definition.InternalName} is given twice.");

            if (definition.ReplacesOCB && item.Ocb != 0)
            {
                throw new CommandRefusedException(
                    $"The OCB {item.Ocb} of the object overrides {definition.InternalName}, as the item properties panel shows it greyed out; set ocb to 0 with objects.edit first.",
                    PopupType.Warning);
            }

            resolved.Add((definition, change.Value is null ? null : Box(definition, change.Value)));
        }

        string[] changed =
        [
            .. resolved
                .Where(entry => values.GetValue(entry.Definition.InternalName) != ItemLuaProperties.StoredValue(entry.Definition, entry.Value, wadDefaults))
                .Select(static entry => entry.Definition.InternalName)
        ];

        if (changed.Length == 0)
            return changed;

        history.Push(new ObjectStateUndoInstance(history, item, ObjectStateCaptures.LuaProperties(item)));

        foreach ((LuaPropertyDefinition definition, string? value) in resolved)
            ItemLuaProperties.Set(values, definition, value, wadDefaults);

        document.AnnounceObjectChange(item, ObjectChangeType.Change);

        return changed;
    }

    private ItemInstance Check(ObjectInstance target)
    {
        if (target is not (MoveableInstance or StaticInstance))
            throw new CommandRefusedException("Only a moveable or a static mesh has Lua properties.", PopupType.Info);

        if (!Settings.Engine.Objects.HasLuaProperties)
            throw new CommandRefusedException($"Lua properties are used by Tomb Engine and the TRX versions only; the level is {Settings.GameVersion}.", PopupType.Info);

        return (ItemInstance)target;
    }

    private List<LuaPropertyDefinition> Definitions(ItemInstance item)
        => [.. ItemLuaProperties.Definitions(item, Settings).Where(static definition => definition.IsValid)];

    private static LuaPropertyDefinition Find(List<LuaPropertyDefinition> definitions, string? name)
    {
        return definitions.Find(definition => string.Equals(definition.InternalName, name, StringComparison.OrdinalIgnoreCase))
            ?? throw new CommandInvalidArgumentsException($"The object has no Lua property '{name}'. Its properties: {string.Join(", ", definitions.Select(static definition => definition.InternalName))}.");
    }

    private static string Box(LuaPropertyDefinition definition, string text)
    {
        if (!LuaPropertyText.TryBox(definition, text, out string? boxed, out string? problem))
            throw new CommandInvalidArgumentsException($"The value '{text}' does not fit {definition.InternalName} ({definition.Type}): {problem}.");

        return boxed;
    }

    private static LuaPropertyEntry Entry(ItemInstance item, LuaPropertyDefinition definition, string? value, string defaultValue)
    {
        bool numeric = definition.Type is LuaPropertyType.Int or LuaPropertyType.Float or LuaPropertyType.Vec2 or LuaPropertyType.Vec3;

        return new LuaPropertyEntry(
            definition.InternalName,
            definition.DisplayName,
            definition.Type,
            LuaPropertyText.FormatOf(definition.Type),
            value ?? defaultValue,
            defaultValue,
            value is not null,
            numeric && definition.MinValue > int.MinValue ? definition.MinValue : null,
            numeric && definition.MaxValue < int.MaxValue ? definition.MaxValue : null,
            definition.Type == LuaPropertyType.Enum ? definition.EnumValues : null,
            definition.Type == LuaPropertyType.Color ? definition.HasAlpha : null,
            string.IsNullOrEmpty(definition.Category) ? null : definition.Category,
            definition.Description,
            definition.ReplacesOCB && item.Ocb != 0);
    }
}
