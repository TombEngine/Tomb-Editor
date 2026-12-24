#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Commands.Objects;

/// <summary>
/// Changes the properties of one object for <c>objects.edit</c>: the values of the property windows of a moveable, a static mesh (with the flags of TRNG by name), a sound source, a room sprite
/// and a memo, the faces, the mirror and the reflections of a portal, and the corners of a ghost block. Each value is checked against the kind of the object and the game version before anything
/// changes, and the change is one undo step of the object.
/// </summary>
/// <param name="editor">The editor whose level holds the object.</param>
internal sealed class ObjectPropertyEdit(Editor editor)
{
    // The values that each kind of object takes, by the names of the arguments.
    private static readonly string[] s_moveableValues = ["ocb", "codeBits", "invisible", "clearBody", "color"];
    private static readonly string[] s_staticValues = ["ocb", "ngFlags", "color", "scale"];
    private static readonly string[] s_soundSourceValues = ["soundId", "soundName", "playMode"];
    private static readonly string[] s_spriteValues = ["spriteSequence", "spriteFrame"];
    private static readonly string[] s_memoValues = ["text", "alwaysDisplay"];
    private static readonly string[] s_portalValues = ["opacity", "mirror", "reflectLara", "reflectMoveables", "reflectStatics", "reflectSprites", "reflectLights"];
    private static readonly string[] s_ghostBlockValues = ["floorCorners", "ceilingCorners"];

    private TRVersion.Game Version
        => editor.Level.Settings.GameVersion;

    private ObjectRules Rules
        => editor.Level.Settings.Engine.Objects;

    /// <summary>Changes the values of an object that the arguments give.</summary>
    /// <param name="target">The object.</param>
    /// <param name="arguments">The arguments; a value that is left out stays as it is.</param>
    /// <returns>The names of the values that changed; empty when the object already had them, and then no undo step was made.</returns>
    /// <exception cref="CommandInvalidArgumentsException">No value is given, the kind of the object has no such value, or a value is out of range.</exception>
    /// <exception cref="CommandRefusedException">The game version of the level does not use the value, or the object cannot take it.</exception>
    public IReadOnlyList<string> Apply(ObjectInstance target, EditObjectArguments arguments)
    {
        string[] given = Given(arguments);

        if (given.Length == 0)
            throw new CommandInvalidArgumentsException("Give at least one value to change.");

        (string kind, string[] values, string? elsewhere) = target switch
        {
            MoveableInstance => ("a moveable", s_moveableValues, (string?)null),
            StaticInstance => ("a static mesh", s_staticValues, null),
            SoundSourceInstance => ("a sound source", s_soundSourceValues, null),
            SpriteInstance => ("a room sprite", s_spriteValues, null),
            MemoInstance => ("a memo", s_memoValues, null),
            PortalInstance => ("a portal", s_portalValues, null),
            GhostBlockInstance => ("a ghost block", s_ghostBlockValues, null),
            LightInstance => ("a light", Array.Empty<string>(), "lights.edit"),
            FlybyCameraInstance => ("a flyby camera", Array.Empty<string>(), "flybys.edit"),
            CameraInstance => ("a camera", Array.Empty<string>(), "cameras.edit"),
            SinkInstance => ("a sink", Array.Empty<string>(), "sinks.edit"),
            TriggerInstance => ("a trigger", Array.Empty<string>(), "triggers.edit"),
            VolumeInstance => ("a volume", Array.Empty<string>(), "volumes.edit"),
            ImportedGeometryInstance => ("an imported geometry", Array.Empty<string>(), "importedGeometry.edit"),
            _ => ("this object", Array.Empty<string>(), null)
        };

        if (elsewhere is not null)
            throw new CommandInvalidArgumentsException($"The object is {kind}; {elsewhere} changes its values.");

        string[] foreign = [.. given.Except(values, StringComparer.Ordinal)];

        if (foreign.Length > 0)
        {
            string offered = values.Length == 0 ? "none" : string.Join(", ", values);

            throw new CommandInvalidArgumentsException($"The object is {kind}, which has no {string.Join(", ", foreign)}. The values of {kind}: {offered}.");
        }

        return target switch
        {
            MoveableInstance moveable => EditMoveable(moveable, arguments),
            StaticInstance staticMesh => EditStatic(staticMesh, arguments),
            SoundSourceInstance soundSource => EditSoundSource(soundSource, arguments),
            SpriteInstance sprite => EditSprite(sprite, arguments),
            MemoInstance memo => EditMemo(memo, arguments),
            PortalInstance portal => EditPortal(portal, arguments),
            GhostBlockInstance ghostBlock => EditGhostBlock(ghostBlock, arguments),
            _ => throw new InvalidOperationException("Every kind with values is edited above.")
        };
    }

    private static string[] Given(EditObjectArguments arguments)
    {
        (string Name, bool Given)[] values =
        [
            ("ocb", arguments.Ocb is not null),
            ("codeBits", arguments.CodeBits is not null),
            ("invisible", arguments.Invisible is not null),
            ("clearBody", arguments.ClearBody is not null),
            ("color", arguments.Color is not null),
            ("scale", arguments.Scale is not null),
            ("soundId", arguments.SoundId is not null),
            ("soundName", arguments.SoundName is not null),
            ("playMode", arguments.PlayMode is not null),
            ("spriteSequence", arguments.SpriteSequence is not null),
            ("spriteFrame", arguments.SpriteFrame is not null),
            ("text", arguments.Text is not null),
            ("alwaysDisplay", arguments.AlwaysDisplay is not null),
            ("opacity", arguments.Opacity is not null),
            ("mirror", arguments.Mirror is not null),
            ("reflectLara", arguments.ReflectLara is not null),
            ("reflectMoveables", arguments.ReflectMoveables is not null),
            ("reflectStatics", arguments.ReflectStatics is not null),
            ("reflectSprites", arguments.ReflectSprites is not null),
            ("reflectLights", arguments.ReflectLights is not null),
            ("ngFlags", arguments.NgFlags is not null),
            ("floorCorners", arguments.FloorCorners is not null),
            ("ceilingCorners", arguments.CeilingCorners is not null)
        ];

        return [.. values.Where(static value => value.Given).Select(static value => value.Name)];
    }

    private List<string> EditMoveable(MoveableInstance moveable, EditObjectArguments arguments)
    {
        short? ocb = arguments.Ocb is { } value ? CheckOcb(value, Rules.HasMoveableOcb, "The OCB of a moveable is from TR4 on") : null;

        if (arguments.CodeBits is { } codeBits && (codeBits < 0 || codeBits > ObjectRules.MaxCodeBits))
            throw new CommandInvalidArgumentsException($"The code bits {codeBits} are out of range; give from 0 to {ObjectRules.MaxCodeBits}.");

        Vector3? color = arguments.Color is { } tint ? CheckColor(moveable, tint) : null;
        var changed = new List<string>();

        changed.AddIf("ocb", ocb is { } newOcb && newOcb != moveable.Ocb);
        changed.AddIf("codeBits", arguments.CodeBits is { } newBits && newBits != moveable.CodeBits);
        changed.AddIf("invisible", arguments.Invisible is { } invisible && invisible != moveable.Invisible);
        changed.AddIf("clearBody", arguments.ClearBody is { } clearBody && clearBody != moveable.ClearBody);
        changed.AddIf("color", color is { } newColor && newColor != moveable.Color);

        Change(moveable, changed, ObjectStateCaptures.Moveable(moveable), () =>
        {
            moveable.Ocb = ocb ?? moveable.Ocb;
            moveable.CodeBits = arguments.CodeBits is { } bits ? (byte)bits : moveable.CodeBits;
            moveable.Invisible = arguments.Invisible ?? moveable.Invisible;
            moveable.ClearBody = arguments.ClearBody ?? moveable.ClearBody;
            moveable.Color = color ?? moveable.Color;
        });

        return changed;
    }

    private List<string> EditStatic(StaticInstance staticMesh, EditObjectArguments arguments)
    {
        const string OcbRefusal = "The OCB of a static mesh holds its flags in TRNG only, and the other engines do not read it";

        if (arguments.Ocb is not null && arguments.NgFlags is not null)
            throw new CommandInvalidArgumentsException("Give ocb or ngFlags, not both: both write the OCB.");

        short? ocb = arguments.Ocb is { } value ? CheckOcb(value, Rules.HasStaticOcb, OcbRefusal) : null;

        if (arguments.NgFlags is { } flags)
            ocb = NgStaticFlagValues.Apply(CheckOcb(staticMesh.Ocb, Rules.HasStaticOcb, OcbRefusal), flags);

        Vector3? color = arguments.Color is { } tint ? CheckColor(staticMesh, tint) : null;

        if (arguments.Scale is { } scale)
        {
            if (!Rules.HasStaticScale)
                throw new CommandRefusedException($"A static mesh has a scale of its own in {EngineNames.Where(static engine => engine.Objects.HasStaticScale)} only; the level is {Version} (TRNG keeps a scale in the OCB flags).", PopupType.Info);

            if (!float.IsFinite(scale) || scale <= 0.0f)
                throw new CommandInvalidArgumentsException($"The scale {scale} must be a finite number greater than 0.");
        }

        var changed = new List<string>();

        changed.AddIf(arguments.NgFlags is null ? "ocb" : "ngFlags", ocb is { } newOcb && newOcb != staticMesh.Ocb);
        changed.AddIf("color", color is { } newColor && newColor != staticMesh.Color);
        changed.AddIf("scale", arguments.Scale is { } newScale && newScale != staticMesh.Scale);

        Change(staticMesh, changed, ObjectStateCaptures.Static(staticMesh), () =>
        {
            staticMesh.Ocb = ocb ?? staticMesh.Ocb;
            staticMesh.Color = color ?? staticMesh.Color;

            if (arguments.Scale is { } setScale)
                staticMesh.Scale = setScale;
        });

        return changed;
    }

    private List<string> EditSoundSource(SoundSourceInstance soundSource, EditObjectArguments arguments)
    {
        LevelSettings settings = editor.Level.Settings;
        int? soundId = null;

        if (arguments.SoundId is not null && arguments.SoundName is not null)
            throw new CommandInvalidArgumentsException("Give soundId or soundName, not both.");

        if (arguments.SoundId is { } id)
        {
            if (settings.WadTryGetSoundInfo(id) is null)
                throw new CommandRefusedException($"The sound catalogs of the level have no sound {id}; levelSettings.get lists the catalogs, and soundCatalogs.add adds one.", PopupType.Warning);

            soundId = id;
        }

        if (arguments.SoundName is { } name)
        {
            WadSoundInfo[] matches = [.. settings.GlobalSoundMap.Where(info => string.Equals(info.Name, name, StringComparison.OrdinalIgnoreCase))];

            soundId = matches.Length switch
            {
                0 => throw new CommandRefusedException($"The sound catalogs of the level have no sound named '{name}'.", PopupType.Warning),
                1 => matches[0].Id,
                _ => throw new CommandRefusedException($"{matches.Length} sounds are named '{name}' (ids {string.Join(", ", matches.Select(static info => info.Id))}); give soundId.", PopupType.Warning)
            };
        }

        if (arguments.PlayMode is { } mode && !Enum.IsDefined(mode))
            throw new CommandInvalidArgumentsException($"The play mode {mode} is not known.");

        var changed = new List<string>();

        changed.AddIf("soundId", soundId is { } newId && newId != soundSource.SoundId);
        changed.AddIf("playMode", arguments.PlayMode is { } newMode && newMode != soundSource.PlayMode);

        Change(soundSource, changed, ObjectStateCaptures.SoundSource(soundSource), () =>
        {
            soundSource.SoundId = soundId ?? soundSource.SoundId;
            soundSource.PlayMode = arguments.PlayMode ?? soundSource.PlayMode;
        });

        return changed;
    }

    private List<string> EditSprite(SpriteInstance sprite, EditObjectArguments arguments)
    {
        if (!Rules.HasRoomSprites)
            throw new CommandRefusedException($"A room has sprites in {EngineNames.Where(static engine => engine.Objects.HasRoomSprites)} only; the level is {Version}.", PopupType.Info);

        int sequence = arguments.SpriteSequence ?? sprite.Sequence;
        int frame = arguments.SpriteFrame ?? (sequence == sprite.Sequence ? sprite.Frame : 0);

        // The ids of the wads are the numbers that objects.get answers for a sprite.
        WadSpriteSequence? found = editor.Level.Settings.WadGetAllSpriteSequences()
            .Where(pair => pair.Key.TypeId == sequence)
            .Select(static pair => pair.Value)
            .FirstOrDefault();

        if (found is null)
            throw new CommandRefusedException($"The wads of the level have no sprite sequence {sequence}; placeables.list lists the sprites they offer.", PopupType.Warning);

        if (frame < 0 || frame >= found.Sprites.Count)
            throw new CommandInvalidArgumentsException($"Sprite sequence {sequence} has no frame {frame}; it has {found.Sprites.Count}, numbered from 0.");

        var changed = new List<string>();

        changed.AddIf("spriteSequence", sequence != sprite.Sequence);
        changed.AddIf("spriteFrame", frame != sprite.Frame);

        Change(sprite, changed, ObjectStateCaptures.Sprite(sprite), () => (sprite.Sequence, sprite.Frame) = (sequence, frame));

        return changed;
    }

    private List<string> EditMemo(MemoInstance memo, EditObjectArguments arguments)
    {
        var changed = new List<string>();

        changed.AddIf("text", arguments.Text is { } text && !string.Equals(text, memo.Text, StringComparison.Ordinal));
        changed.AddIf("alwaysDisplay", arguments.AlwaysDisplay is { } always && always != memo.AlwaysDisplay);

        Change(memo, changed, ObjectStateCaptures.Memo(memo), () =>
        {
            memo.Text = arguments.Text ?? memo.Text;
            memo.AlwaysDisplay = arguments.AlwaysDisplay ?? memo.AlwaysDisplay;
        });

        return changed;
    }

    private List<string> EditPortal(PortalInstance portal, EditObjectArguments arguments)
    {
        if (arguments.Opacity is { } opacity && !Enum.IsDefined(opacity))
            throw new CommandInvalidArgumentsException($"The opacity {opacity} is not known.");

        if (arguments.Mirror is not null && !Rules.HasPortalMirror)
            throw new CommandRefusedException($"A portal can be a classic mirror in {EngineNames.Where(static engine => engine.Objects.HasPortalMirror)} only; the level is {Version}.", PopupType.Info);

        (string Name, bool? Value, bool Current, Action<bool> Set)[] reflections =
        [
            ("reflectLara", arguments.ReflectLara, portal.Properties.ReflectLara, value => portal.Properties.ReflectLara = value),
            ("reflectMoveables", arguments.ReflectMoveables, portal.Properties.ReflectMoveables, value => portal.Properties.ReflectMoveables = value),
            ("reflectStatics", arguments.ReflectStatics, portal.Properties.ReflectStatics, value => portal.Properties.ReflectStatics = value),
            ("reflectSprites", arguments.ReflectSprites, portal.Properties.ReflectSprites, value => portal.Properties.ReflectSprites = value),
            ("reflectLights", arguments.ReflectLights, portal.Properties.ReflectLights, value => portal.Properties.ReflectLights = value)
        ];

        if (reflections.Any(static reflection => reflection.Value is not null) && !Rules.HasPortalMirror)
            throw new CommandRefusedException($"What the mirror of a portal reflects is set in {EngineNames.Where(static engine => engine.Objects.HasPortalMirror)} only; the level is {Version}.", PopupType.Info);

        PortalEffectType effect = arguments.Mirror is { } mirror ? (mirror ? PortalEffectType.ClassicMirror : PortalEffectType.None) : portal.Effect;
        var changed = new List<string>();

        changed.AddIf("opacity", arguments.Opacity is { } newOpacity && newOpacity != portal.Opacity);
        changed.AddIf("mirror", effect != portal.Effect);

        foreach ((string name, bool? value, bool current, _) in reflections)
            changed.AddIf(name, value is { } reflect && reflect != current);

        if (changed.Count == 0)
            return changed;

        // The step of the Toggle opacity commands and the portal window: the opacity, the effect and the reflections, and a rebuild of the room when the faces change.
        editor.UndoManager.PushPortalPropertiesChanged(portal);

        portal.Opacity = arguments.Opacity ?? portal.Opacity;
        portal.Effect = effect;

        foreach ((_, bool? value, _, Action<bool> set) in reflections)
        {
            if (value is { } reflect)
                set(reflect);
        }

        if (changed.Contains("opacity") && portal.Room is { } room)
        {
            room.Rebuild(editor.ShouldRelight, editor.Settings.Get(Settings.ViewportSettings.HighQualityLightPreview));
            editor.RoomGeometryChange(room);
        }

        editor.ObjectChange(portal, ObjectChangeType.Change);

        return changed;
    }

    private List<string> EditGhostBlock(GhostBlockInstance ghostBlock, EditObjectArguments arguments)
    {
        RequireWholeClicks(arguments.FloorCorners, "The floor corner offset", arguments.VisualOffset);
        RequireWholeClicks(arguments.CeilingCorners, "The ceiling corner offset", arguments.VisualOffset);

        SectorSurface floor = WithCorners(ghostBlock.Floor, arguments.FloorCorners);
        SectorSurface ceiling = WithCorners(ghostBlock.Ceiling, arguments.CeilingCorners);
        var changed = new List<string>();

        changed.AddIf("floorCorners", !SameCorners(floor, ghostBlock.Floor));
        changed.AddIf("ceilingCorners", !SameCorners(ceiling, ghostBlock.Ceiling));

        if (changed.Count == 0)
            return changed;

        // The step of the corner handles of the 3D view.
        editor.UndoManager.PushGhostBlockTransformed(ghostBlock);

        ghostBlock.Floor = floor;
        ghostBlock.Ceiling = ceiling;

        editor.ObjectChange(ghostBlock, ObjectChangeType.Change);

        if (ghostBlock.Room is { } room)
            editor.RoomSectorPropertiesChange(room);

        return changed;
    }

    private void RequireWholeClicks(GhostCornersEdit? corners, string what, bool visualOffset)
    {
        foreach (int offset in new[] { corners?.XnZn, corners?.XpZn, corners?.XpZp, corners?.XnZp }.OfType<int>())
            WholeClicks.Require(editor.Level, offset, what, visualOffset);
    }

    private static SectorSurface WithCorners(SectorSurface surface, GhostCornersEdit? corners)
    {
        if (corners is null)
            return surface;

        surface.XnZn = corners.XnZn ?? surface.XnZn;
        surface.XpZn = corners.XpZn ?? surface.XpZn;
        surface.XpZp = corners.XpZp ?? surface.XpZp;
        surface.XnZp = corners.XnZp ?? surface.XnZp;

        return surface;
    }

    private static bool SameCorners(SectorSurface first, SectorSurface second)
        => first.XnZn == second.XnZn && first.XpZn == second.XpZn && first.XpZp == second.XpZp && first.XnZp == second.XnZp;

    // Pushes one step of the object and changes it, when anything changes.
    private void Change(PositionBasedObjectInstance instance, List<string> changed, Func<ObjectState> capture, Action apply)
    {
        if (changed.Count == 0)
            return;

        editor.UndoManager.Push(new ObjectStateUndoInstance(editor.UndoManager, instance, capture));
        apply();
        editor.ObjectChange(instance, ObjectChangeType.Change);
    }

    private short CheckOcb(int ocb, bool supported, string refusal)
    {
        if (!supported)
            throw new CommandRefusedException($"{refusal}; the level is {Version}.", PopupType.Info);

        if (ocb < short.MinValue || ocb > short.MaxValue)
            throw new CommandInvalidArgumentsException($"The OCB {ocb} is out of range; give from {short.MinValue} to {short.MaxValue}.");

        return (short)ocb;
    }

    private static Vector3 CheckColor(ObjectInstance instance, ColorValue color)
    {
        foreach (float component in new[] { color.R, color.G, color.B })
        {
            if (!float.IsFinite(component) || component < 0.0f || component > ObjectRules.MaxTint)
                throw new CommandInvalidArgumentsException($"The tint component {component} is out of range; give from 0 to {ObjectRules.MaxTint}.");
        }

        if (!instance.CanBeColored())
            throw new CommandRefusedException("The game cannot tint this object: its model is lit by its normals (only models with vertex lighting take a tint before Tomb Engine), or the wads of the level lack it.", PopupType.Info);

        return new Vector3(color.R, color.G, color.B);
    }
}
