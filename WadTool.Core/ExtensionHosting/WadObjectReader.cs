using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.WadValidation;
using TombLib.Types;
using TombLib.Wad;
using WadTool.Extensions;

namespace WadTool.ExtensionHosting;

/// <summary>
/// Copies what the editors of the objects show into the records of the extensions.
/// </summary>
internal static class WadObjectReader
{
    /// <summary>Reads what a static has beside its mesh.</summary>
    /// <param name="wadStatic">The static.</param>
    /// <returns>The copy.</returns>
    public static StaticValues Read(WadStatic wadStatic) => new()
    {
        CollisionBox = Order(wadStatic.CollisionBox),
        VisibilityBox = Order(wadStatic.VisibilityBox),
        Shatters = wadStatic.Shatter,
        ShatterSound = wadStatic.ShatterSoundID,
        Flags = wadStatic.Flags,
        AmbientLight = wadStatic.AmbientLight,
        Lights = [.. wadStatic.Lights.Select(static light => new StaticLight(light.Position, light.Radius, light.Intensity))]
    };

    /// <summary>Reads the sprites of a sprite sequence.</summary>
    /// <param name="sprites">The sprites, whose pictures never change.</param>
    /// <returns>The copies.</returns>
    public static IReadOnlyList<SpriteImage> Read(IEnumerable<WadSprite> sprites)
        => [.. sprites.Select(static sprite => new SpriteImage(WadModelReader.ReadPicture(sprite.Texture.Image)) { Edges = ReadEdges(sprite.Alignment) })];

    /// <summary>Reads the bones of a moveable.</summary>
    /// <param name="bones">The bones, in their order.</param>
    /// <returns>The copies.</returns>
    public static IReadOnlyList<SkeletonBone> Read(IEnumerable<WadBone> bones)
        => [.. bones.Select(static (bone, index) => new SkeletonBone(bone.Name ?? string.Empty, bone.Translation) { Link = (BoneLink)bone.OpCode, Origin = index })];

    /// <summary>Reads an animation.</summary>
    /// <param name="animation">The animation, which nobody changes meanwhile.</param>
    /// <returns>The copy.</returns>
    public static MoveableAnimation Read(WadAnimation animation) => new(animation.Name ?? string.Empty, [.. animation.KeyFrames.Select(Read)])
    {
        FrameRate = animation.FrameRate,
        State = animation.StateId,
        EndFrame = animation.EndFrame,
        NextAnimation = animation.NextAnimation,
        NextFrame = animation.NextFrame,
        StartSpeed = animation.StartVelocity,
        EndSpeed = animation.EndVelocity,
        StartSideSpeed = animation.StartLateralVelocity,
        EndSideSpeed = animation.EndLateralVelocity,
        StateChanges = Read(animation.StateChanges),
        Commands = [.. animation.AnimCommands.Select(Read)],
        BlendFrames = animation.BlendFrameCount,
        Blending = Read(animation.BlendCurve),
        RootMotion = (RootMotion)animation.RootMotion.Flags
    };

    /// <summary>Reads a problem of an object.</summary>
    /// <param name="problem">The problem.</param>
    /// <returns>The copy.</returns>
    public static ObjectProblem Read(WadProblem problem) => new(WadSlots.GetSlot(problem.Object), problem.Kind.ToString(), problem.Message)
    {
        IsError = problem.Severity is WadProblemSeverity.Error,
        Animation = problem.Animation,
        StateChange = problem.StateChange,
        Command = problem.Command,
        Bone = problem.Bone,
        Sprite = problem.Sprite,
        KeyFrames = problem.KeyFrames,
        Faces = problem.Faces
    };

    /// <summary>Reads the state changes of an animation, one for each place where one can happen.</summary>
    /// <param name="changes">The state changes, each with its dispatches.</param>
    /// <returns>The copies.</returns>
    public static IReadOnlyList<AnimationStateChange> Read(IEnumerable<WadStateChange> changes)
        =>
        [
            .. changes.SelectMany(static change => change.Dispatches.Select(dispatch =>
                new AnimationStateChange(change.StateId, dispatch.InFrame, dispatch.OutFrame, dispatch.NextAnimation, dispatch.NextLowFrame)
                {
                    NextLastFrame = dispatch.NextHighFrame,
                    BlendFrames = dispatch.BlendFrames,
                    Blending = Read(dispatch.BlendCurve)
                }))
        ];

    /// <summary>Reads a command of an animation.</summary>
    /// <param name="command">The command.</param>
    /// <returns>The copy.</returns>
    public static AnimationCommand Read(WadAnimCommand command) => command.Type switch
    {
        WadAnimCommandType.SetPosition => new MoveCommand(command.Parameter1, command.Parameter2, command.Parameter3),
        WadAnimCommandType.SetJumpDistance => new JumpCommand(command.Parameter1, command.Parameter2),
        WadAnimCommandType.EmptyHands => new FreeHandsCommand(),
        WadAnimCommandType.KillEntity => new KillCommand(),
        WadAnimCommandType.PlaySound => new SoundCommand(command.Parameter1, command.Parameter2) { Surroundings = (SoundSurroundings)command.Parameter3 },
        WadAnimCommandType.FlipEffect => new EffectCommand(command.Parameter1, command.Parameter2) { Foot = (EffectFoot)command.Parameter3 },
        WadAnimCommandType.DisableInterpolation => new JumpToFrameCommand(command.Parameter1),
        _ => new UnknownCommand((int)command.Type, command.Parameter1, command.Parameter2, command.Parameter3)
    };

    /// <summary>Reads the animated textures of a wad. Frames of the same picture get the same instance.</summary>
    /// <param name="sets">The animated texture sets, which nobody changes meanwhile.</param>
    /// <returns>The copies.</returns>
    public static IReadOnlyList<WadAnimatedTexture> Read(IEnumerable<AnimatedTextureSet> sets)
    {
        var pictures = new Dictionary<WadTexture, ExtensionPicture>();

        return
        [
            .. sets.Select(set => new WadAnimatedTexture([.. set.Frames.Where(static frame => frame.Texture is WadTexture).Select(Read)])
            {
                Name = set.Name ?? string.Empty,
                Kind = AnimatedTextureKinds.GetKind(set.AnimationType),
                FramesPerSecond = set.Fps,
                Rotation = set.UvRotate,
                Direction = set.TenUvRotateDirection,
                CyclesPerSecond = set.TenUvRotateSpeed
            })
        ];

        WadAnimatedFrame Read(AnimatedTextureFrame frame)
        {
            var texture = (WadTexture)frame.Texture!;

            if (!pictures.TryGetValue(texture, out ExtensionPicture? picture))
                pictures.Add(texture, picture = WadModelReader.ReadPicture(texture.Image));

            return new WadAnimatedFrame(picture, frame.TexCoord0, frame.TexCoord1, frame.TexCoord2, frame.TexCoord3) { Repeat = frame.Repeat };
        }
    }

    /// <summary>
    /// Copies the textures of a wad.
    /// </summary>
    /// <param name="textures">The textures.</param>
    /// <returns>The pictures with their files.</returns>
    public static IReadOnlyList<WadPicture> Read(IEnumerable<WadTexture> textures)
        => [.. textures.Select(static texture => new WadPicture(WadModelReader.ReadPicture(texture.Image)) { File = texture.FilePath })];

    /// <summary>
    /// Tells what a wad lost or missed when it was loaded.
    /// </summary>
    /// <param name="wad">The wad.</param>
    /// <returns>First what is about the whole file.</returns>
    public static IReadOnlyList<WadLoadProblem> ReadLoadProblems(Wad2 wad)
    {
        List<WadLoadProblem> problems = [];

        if (wad.HasUnknownData)
            problems.Add(new WadLoadProblem("NewerVersion", "The file was saved by a newer version. What this version does not know was left out."));

        if (wad.HasDamagedData)
            problems.Add(new WadLoadProblem("Damaged", "Parts of the file are damaged and could not be read."));

        problems.AddRange(wad.LoadNotes.Select(static note => new WadLoadProblem(note.Kind.ToString(), note.Message)
        {
            Slot = note.Id is { } id ? WadSlots.GetSlot(id) : null,
            Animation = note.Animation,
            File = note.File
        }));

        return problems;
    }

    private static MoveableFrame Read(WadKeyFrame keyFrame)
        => new(keyFrame.Offset, [.. keyFrame.Angles.Select(static angle => angle.Rotations)]) { CollisionBox = new WadBox(keyFrame.BoundingBox.Minimum, keyFrame.BoundingBox.Maximum) };

    private static BlendCurve Read(BezierCurve2 curve)
        => new(curve.StartHandle, curve.EndHandle) { Start = curve.Start, End = curve.End };

    private static SpriteEdges ReadEdges(RectangleInt2 alignment)
        => new(alignment.Start.X, alignment.Start.Y, alignment.End.X, alignment.End.Y);

    // The game has the heights the other way round.
    private static WadBox Order(BoundingBox box)
        => new(Vector3.Min(box.Minimum, box.Maximum), Vector3.Max(box.Minimum, box.Maximum));
}
