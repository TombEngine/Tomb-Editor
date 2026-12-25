#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Engines;
using TombLib.LuaProperties;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using TombLib.Wad.ModelEditing;
using TombLib.WPF.Services.Abstract;
using WadTool.Documents;
using WadTool.Operations;
using WadTool.Sessions;

namespace WadTool.Commands;

/// <summary>
/// The parts that the commands with ids share: the names of the two wads, the check of the arguments, and the answers that describe objects, meshes, textures and animations.
/// </summary>
internal static class WadAnswers
{
    /// <summary>The name of the destination wad in the arguments and the answers.</summary>
    public const string Destination = "destination";

    /// <summary>The name of the source wad in the arguments and the answers.</summary>
    public const string Source = "source";

    /// <summary>Reads the name of a wad.</summary>
    /// <param name="area">The name, or <see langword="null"/> for the destination.</param>
    /// <returns>The wad.</returns>
    /// <exception cref="ArgumentException">The name is neither of the two.</exception>
    public static WadArea ParseArea(string? area)
    {
        if (string.IsNullOrWhiteSpace(area) || area.Equals(Destination, StringComparison.OrdinalIgnoreCase))
            return WadArea.Destination;

        if (area.Equals(Source, StringComparison.OrdinalIgnoreCase))
            return WadArea.Source;

        throw new ArgumentException("The area is destination or source, not \"" + area + "\".");
    }

    /// <summary>Gets the name of a wad.</summary>
    /// <param name="area">The wad.</param>
    /// <returns>The name.</returns>
    public static string NameOf(WadArea area)
        => area == WadArea.Source ? Source : Destination;

    /// <summary>Describes an open wad, as <c>wad.info</c> answers.</summary>
    /// <param name="workspace">The open wads.</param>
    /// <param name="area">The wad.</param>
    /// <returns>The answer; a wad that is not open has zero objects, and only the destination can have unsaved changes.</returns>
    public static WadSummary Summarize(IWadWorkspace workspace, WadArea area)
    {
        string name = NameOf(area);

        if (workspace.Get(area) is not { } session)
            return new WadSummary(name, false, null, null, false, 0, 0, 0);

        var wad = session.Wad;
        bool unsaved = area == WadArea.Destination && WadDocumentState.Of(session).HasUnsavedChanges;

        return new WadSummary(name, true, wad.FileName, wad.GameVersion.ToString(), unsaved, wad.Moveables.Count, wad.Statics.Count, wad.SpriteSequences.Count);
    }

    /// <summary>Runs a command and turns an argument that cannot be used into the failure of the caller, which the host reports as invalid arguments.</summary>
    /// <typeparam name="T">The answer.</typeparam>
    /// <param name="run">The command.</param>
    /// <returns>The answer.</returns>
    /// <remarks>A state that does not allow the command (<see cref="InvalidOperationException"/>) stays a failed run.</remarks>
    public static T Guarded<T>(Func<T> run)
    {
        try
        {
            return run();
        }
        catch (ArgumentException exception)
        {
            throw new CommandInvalidArgumentsException(exception.Message, exception);
        }
    }

    /// <summary>Makes a command that works on the open wads by id.</summary>
    /// <typeparam name="TArguments">The arguments.</typeparam>
    /// <typeparam name="TResult">The answer.</typeparam>
    /// <param name="text">The texts of the program.</param>
    /// <param name="workspace">The open wads, which tell whether a change still has to be saved.</param>
    /// <param name="id">The id of the command.</param>
    /// <param name="kind">Whether it only reads.</param>
    /// <param name="titleKey">The key of its title; its description has the same key with Description after it.</param>
    /// <param name="categoryKey">The key of its category.</param>
    /// <param name="run">Runs the command; an <see cref="ArgumentException"/> means that the arguments cannot be used (<see cref="Guarded"/>).</param>
    /// <returns>The command.</returns>
    public static CommandDescriptor CreateCommand<TArguments, TResult>(
        ILocalizationService text,
        IWadWorkspace workspace,
        string id,
        CommandKind kind,
        string titleKey,
        string categoryKey,
        Func<TArguments, TResult> run)
    {
        return CommandDescriptor.Create<TArguments, TResult>(
                id,
                kind,
                (arguments, _, _) => Task.FromResult(Guarded(() => kind == CommandKind.Action ? WadEditAnswer.Complete(run(arguments), workspace) : run(arguments))))
            .WithTitle(Text(titleKey))
            .WithCategory(Text(categoryKey))
            .WithDescription(Text(titleKey + "Description"));

        string Text(string key)
            => text["~WadToolCommands." + key];
    }

    /// <summary>Checks that an argument that the schema requires was given: a run may leave it out, or give <see langword="null"/>.</summary>
    /// <typeparam name="T">The argument.</typeparam>
    /// <param name="value">The value.</param>
    /// <param name="name">The name of the argument, for the message.</param>
    /// <returns>The value.</returns>
    /// <exception cref="ArgumentException">The value is <see langword="null"/>.</exception>
    public static T Required<T>(T? value, string name)
        where T : class
        => value ?? throw new ArgumentException("The argument " + name + " is required.");

    /// <summary>Reads the id of an object of a kind.</summary>
    /// <param name="id">The argument.</param>
    /// <param name="name">The name of the argument, for the message.</param>
    /// <returns>The id.</returns>
    /// <exception cref="ArgumentException">The argument is missing or names no kind.</exception>
    public static IWadObjectId ToId(WadObjectIdArgument? id, string name = "id")
        => Required(id, name).ToId();

    /// <summary>Describes an object in full.</summary>
    /// <param name="wad">The wad of the object.</param>
    /// <param name="area">The wad, by name.</param>
    /// <param name="wadObject">The object.</param>
    /// <returns>The answer.</returns>
    public static ObjectDetails Describe(Wad2 wad, WadArea area, IWadObject wadObject)
    {
        var lua = WadObjectEdits.GetLuaProperties(wadObject);
        var definitions = WadObjectEdits.GetLuaDefinitions(wad, wadObject.Id);

        return new ObjectDetails(
            NameOf(area),
            WadObjectIdArgument.From(wadObject.Id),
            wadObject.Id.ToString(wad.GameVersion),
            wadObject is WadMoveable moveable ? DescribeMoveable(moveable) : null,
            wadObject is WadStatic wadStatic ? DescribeStatic(wadStatic) : null,
            wadObject is WadSpriteSequence sequence ? DescribeSprites(sequence) : null,
            lua is null ? [] : [.. lua.GetAll().OrderBy(static pair => pair.Key, StringComparer.OrdinalIgnoreCase).Select(static pair => new LuaPropertyValue(pair.Key, pair.Value))],
            [.. definitions.Select(DescribeDefinition)],
            MeasuredSize.OfMeshes(wadObject),
            ReachProblem(EngineSpec.OfOrUnknown(wad.GameVersion), wadObject),
            ScaleValue.From(ScaleFingerprint.GetNote(wadObject)));
    }

    private static string? ReachProblem(EngineSpec engine, IWadObject wadObject)
        => wadObject switch
        {
            WadStatic wadStatic => ObjectReach.ProblemOf(wadStatic, engine),
            WadMoveable moveable => ObjectReach.ProblemOf(moveable, engine),
            _ => null
        };

    /// <summary>Lists the sprites of a sprite sequence.</summary>
    /// <param name="sequence">The sequence.</param>
    /// <returns>The sprites, in the order of their indices.</returns>
    public static IReadOnlyList<SpriteSummary> DescribeSprites(WadSpriteSequence sequence)
        => [.. sequence.Sprites.Select(static (sprite, index) => new SpriteSummary(
            index, sprite.Texture.Image.Width, sprite.Texture.Image.Height, sprite.Alignment.X0, sprite.Alignment.Y0, sprite.Alignment.X1, sprite.Alignment.Y1))];

    /// <summary>Lists the textures of an object.</summary>
    /// <param name="area">The wad of the object, by name.</param>
    /// <param name="wadObject">The object.</param>
    /// <returns>The answer.</returns>
    public static TextureList DescribeTextures(WadArea area, IWadObject wadObject)
    {
        var textures = WadObjectEdits.GetTextures(wadObject);

        return new TextureList(
            NameOf(area),
            WadObjectIdArgument.From(wadObject.Id),
            WadObjectEdits.TextureFingerprint(textures),
            [.. textures.Select(static (entry, index) => new TextureSummary(
                index,
                entry.Texture.ToString(),
                entry.Texture.Image.Width,
                entry.Texture.Image.Height,
                entry.Polygons,
                string.IsNullOrEmpty(entry.Texture.AbsolutePath) ? null : entry.Texture.AbsolutePath))]);
    }

    /// <summary>Lists the animations of a moveable.</summary>
    /// <param name="wad">The wad of the moveable.</param>
    /// <param name="area">The wad, by name.</param>
    /// <param name="moveable">The moveable.</param>
    /// <returns>The answer.</returns>
    public static AnimationList DescribeAnimations(Wad2 wad, WadArea area, WadMoveable moveable)
        => new(
            NameOf(area),
            WadObjectIdArgument.From(moveable.Id),
            WadAnimationEdits.Fingerprint(moveable),
            [.. moveable.Animations.Select((animation, index) => DescribeAnimation(wad, moveable, index))]);

    /// <summary>Describes one animation of a moveable.</summary>
    /// <param name="wad">The wad of the moveable, whose game version names the states.</param>
    /// <param name="moveable">The moveable.</param>
    /// <param name="index">The index of the animation.</param>
    /// <returns>The answer.</returns>
    public static AnimationSummary DescribeAnimation(Wad2 wad, WadMoveable moveable, int index)
    {
        var animation = moveable.Animations[index];

        return new AnimationSummary(
            index,
            animation.Name,
            animation.FrameRate,
            animation.KeyFrames.Count,
            animation.GetRealNumberOfFrames(),
            animation.EndFrame,
            animation.StateId,
            TrCatalog.GetStateName(wad.GameVersion, moveable.Id.TypeId, animation.StateId),
            animation.NextAnimation,
            animation.NextFrame,
            animation.StartVelocity,
            animation.EndVelocity,
            animation.StartLateralVelocity,
            animation.EndLateralVelocity,
            animation.BlendFrameCount,
            animation.StateChanges.Count,
            animation.AnimCommands.Count);
    }

    /// <summary>Turns a box of the arguments into a box of a static, whose minimum holds the top.</summary>
    /// <param name="box">The box, or <see langword="null"/>.</param>
    /// <returns>The box, or <see langword="null"/>.</returns>
    public static BoundingBox? ToBox(BoxValue? box)
        => box is null ? null : StaticBox.SwapHeights(new BoundingBox(new(box.MinX, box.MinY, box.MinZ), new(box.MaxX, box.MaxY, box.MaxZ)));

    /// <summary>Turns a rectangle of the arguments into one of a texture.</summary>
    /// <param name="rectangle">The rectangle.</param>
    /// <returns>The rectangle; one without a size, or of a size that no texture has, is empty, so it lies in no texture.</returns>
    public static RectangleInt2 ToPixels(PixelRectangle rectangle)
    {
        int width = Math.Clamp(rectangle.Width, 0, short.MaxValue);
        int height = Math.Clamp(rectangle.Height, 0, short.MaxValue);
        int x = Math.Clamp(rectangle.X, -1, short.MaxValue);
        int y = Math.Clamp(rectangle.Y, -1, short.MaxValue);

        return new RectangleInt2(x, y, x + width, y + height);
    }

    /// <summary>Describes a mesh.</summary>
    /// <param name="mesh">The mesh.</param>
    /// <returns>The answer.</returns>
    public static MeshSummary DescribeMesh(WadMesh mesh)
        => new(
            mesh.Name ?? string.Empty,
            mesh.VertexPositions.Count,
            mesh.Polys.Count,
            CommandNames.CamelName(mesh.LightingType),
            mesh.Hidden,
            mesh.VertexPositions.Count == 0 ? FromBox(new BoundingBox()) : FromBox(mesh.CalculateBoundingBox()),
            new SphereValue(mesh.BoundingSphere.Center.X, mesh.BoundingSphere.Center.Y, mesh.BoundingSphere.Center.Z, mesh.BoundingSphere.Radius));

    private static MoveableDetails DescribeMoveable(WadMoveable moveable)
    {
        var parents = WadSkeletonEdits.GetParents(moveable);

        return new MoveableDetails(
            [.. moveable.Bones.Select((bone, index) => new BoneSummary(
                index,
                bone.Name ?? string.Empty,
                CommandNames.CamelName(bone.OpCode),
                parents[index],
                bone.Translation.X,
                bone.Translation.Y,
                bone.Translation.Z,
                DescribeMesh(bone.Mesh)))],
            WadSkeletonEdits.Fingerprint(moveable),
            moveable.Skin is null ? null : DescribeMesh(moveable.Skin),
            moveable.Animations.Count);
    }

    private static StaticDetails DescribeStatic(WadStatic wadStatic)
        => new(
            DescribeMesh(wadStatic.Mesh),
            FromBox(wadStatic.VisibilityBox),
            FromBox(wadStatic.CollisionBox),
            wadStatic.AmbientLight,
            wadStatic.Shatter,
            wadStatic.ShatterSoundID,
            [.. wadStatic.Lights.Select(static light => new StaticLight(light.Position.X, light.Position.Y, light.Position.Z, light.Radius, light.Intensity))]);

    // The box of a static holds the top in its minimum and the bounds of a mesh hold it in the maximum, so the two heights are put in order.
    private static BoxValue FromBox(BoundingBox box)
    {
        BoundingBox ordered = StaticBox.IsUpsideDown(box) ? box : StaticBox.SwapHeights(box);

        return new(ordered.Minimum.X, ordered.Minimum.Y, ordered.Minimum.Z, ordered.Maximum.X, ordered.Maximum.Y, ordered.Maximum.Z);
    }

    private static LuaPropertyInfo DescribeDefinition(LuaPropertyDefinition definition)
        => new(
            definition.InternalName,
            definition.DisplayName,
            CommandNames.CamelName(definition.Type),
            definition.Description,
            definition.DefaultValue);
}
