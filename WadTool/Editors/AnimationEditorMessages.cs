#nullable enable

using System.Collections.Generic;
using TombLib;
using TombLib.Graphics;
using TombLib.Types;

namespace WadTool.Editors;

// The messages among the parts of one animation editor, sent on the messenger of its editor session: the window, its tool windows (the anim commands and state changes
// editors), the dialogs it opens and its undo steps. The owner of a change makes it, then sends the message.

/// <summary>Sent after the data of an animation changed: its commands, its state changes, its keyframes, or an undo step put it back.</summary>
/// <param name="Animation">The animation.</param>
/// <param name="Focus">Whether the windows should show the animation as if it was selected again (an undo step that restored it).</param>
public sealed record AnimationChangedMessage(AnimationNode Animation, bool Focus);

/// <summary>Sent after an undo step put the list of animations back, where any animation can have another number than before.</summary>
/// <param name="Current">The animation that the windows should show, or <see langword="null"/> when there is none.</param>
/// <param name="Selected">The animations that were selected in the list.</param>
public sealed record AnimationListChangedMessage(AnimationNode? Current, IReadOnlyList<AnimationNode> Selected);

/// <summary>Sent after another animation became the current one of the editor.</summary>
/// <param name="Previous">The animation that was current, or <see langword="null"/> for none.</param>
/// <param name="Current">The animation that is current now.</param>
public sealed record CurrentAnimationChangedMessage(AnimationNode? Previous, AnimationNode Current);

/// <summary>Sent after the anim commands editor wrote the commands of its rows into the current animation, as a live preview.</summary>
public sealed record AnimCommandsPreviewedMessage;

/// <summary>Sent after the playback of the editor started or stopped, or the chained playback was switched.</summary>
/// <param name="Playing">Whether the animation plays.</param>
/// <param name="Chained">Whether the playback follows the next animations and the state changes.</param>
public sealed record PlaybackToggledMessage(bool Playing, bool Chained);

/// <summary>Sent after the user chose to play a state change: a chained playback that runs moves into it.</summary>
/// <param name="NextAnimation">The animation that the state change leads to.</param>
/// <param name="NextFrame">The frame of that animation that the playback starts on.</param>
/// <param name="FrameRange">The frames of the current animation in which the state change applies.</param>
/// <param name="BlendFrames">The number of frames that blend the two animations.</param>
/// <param name="BlendCurve">The curve of the blend.</param>
public sealed record StateChangePlayedMessage(int NextAnimation, int NextFrame, VectorInt2 FrameRange, int BlendFrames, BezierCurve2 BlendCurve);
