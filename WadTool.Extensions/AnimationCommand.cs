namespace WadTool.Extensions;

/// <summary>
/// Something that the game does while an animation runs or when it ends. A later version can add some.
/// </summary>
public abstract record AnimationCommand
{
    private protected AnimationCommand()
    { }
}

/// <summary>
/// Moves the object when the animation ends.
/// </summary>
/// <param name="X">The way along the X axis of the object.</param>
/// <param name="Y">The way along the Y axis.</param>
/// <param name="Z">The way along the Z axis.</param>
public sealed record MoveCommand(int X, int Y, int Z) : AnimationCommand;

/// <summary>
/// Sets the speeds with which the object jumps or falls when the animation ends.
/// </summary>
/// <param name="Horizontal">The first value, which the animation editor calls horizontal.</param>
/// <param name="Vertical">The second value, which it calls vertical.</param>
public sealed record JumpCommand(int Horizontal, int Vertical) : AnimationCommand;

/// <summary>
/// Frees the hands of Lara when the animation ends.
/// </summary>
public sealed record FreeHandsCommand : AnimationCommand;

/// <summary>
/// Ends the life of the object when the animation ends.
/// </summary>
public sealed record KillCommand : AnimationCommand;

/// <summary>
/// Plays a sound.
/// </summary>
/// <param name="Frame">The game frame in which that happens.</param>
/// <param name="Sound">The number of the sound.</param>
public sealed record SoundCommand(int Frame, int Sound) : AnimationCommand
{
    /// <summary>Gets where the object has to be for that.</summary>
    public SoundSurroundings Surroundings { get; init; }
}

/// <summary>
/// Runs an effect of the game, a so-called flipeffect.
/// </summary>
/// <param name="Frame">The game frame in which that happens.</param>
/// <param name="Effect">The number of the effect.</param>
public sealed record EffectCommand(int Frame, int Effect) : AnimationCommand
{
    /// <summary>Gets the foot of Lara that an effect such as a footprint is for. TombEngine does not have this.</summary>
    public EffectFoot Foot { get; init; }
}

/// <summary>
/// Has TombEngine jump to a key frame without going there step by step.
/// </summary>
/// <param name="Frame">The game frame in which that happens.</param>
public sealed record JumpToFrameCommand(int Frame) : AnimationCommand;

/// <summary>
/// A command that this version does not know. It can only be kept.
/// </summary>
/// <param name="Type">The number of the command in the file of the wad.</param>
/// <param name="First">Its first value.</param>
/// <param name="Second">Its second value.</param>
/// <param name="Third">Its third value.</param>
public sealed record UnknownCommand(int Type, int First, int Second, int Third) : AnimationCommand;

/// <summary>
/// Where an object has to be so that a sound of its animation plays.
/// </summary>
public enum SoundSurroundings
{
    /// <summary>
    /// Anywhere.
    /// </summary>
    Any,

    /// <summary>
    /// On land.
    /// </summary>
    Land,

    /// <summary>
    /// In shallow water.
    /// </summary>
    Water,

    /// <summary>
    /// In quicksand. Only TombEngine has this.
    /// </summary>
    Quicksand,

    /// <summary>
    /// Under water. Only TombEngine has this.
    /// </summary>
    Underwater
}

/// <summary>
/// The foot that an effect of an animation is for.
/// </summary>
public enum EffectFoot
{
    /// <summary>
    /// No foot in particular.
    /// </summary>
    Any,

    /// <summary>
    /// The left foot.
    /// </summary>
    Left,

    /// <summary>
    /// The right foot.
    /// </summary>
    Right
}
