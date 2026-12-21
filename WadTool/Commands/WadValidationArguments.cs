#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using System.Text;
using TombLib.LevelData.Analysis.WadValidation;
using WadTool.Operations;

namespace WadTool.Commands;

/// <summary>The arguments of <c>wad.validate</c>.</summary>
/// <param name="Area">The wad: <c>destination</c> (the default) or <c>source</c>.</param>
/// <param name="Ids">The objects to check, or <see langword="null"/> for every object.</param>
/// <param name="Offset">The number of problems to skip.</param>
/// <param name="Limit">The most problems to answer.</param>
public sealed record ValidateWadArguments(
    [property: Description("The wad to check: destination (the default), the wad that the commands change, or source.")] string? Area = null,
    [property: Description("The objects to check, by kind and slot as objects.list names them. Left out, every object of the wad is checked. An object that the wad does not have is refused.")] IReadOnlyList<WadObjectIdArgument>? Ids = null,
    [property: Description("The number of problems to skip, for the next page: the offset of this answer plus the problems it listed. 0 by default.")] int Offset = 0,
    [property: Description("The most problems to answer, from 1 to 500. 100 by default.")] int Limit = WadValidationAnswers.DefaultLimit);

/// <summary>One problem in the answer of <c>wad.validate</c>.</summary>
/// <param name="Severity">How much the problem matters.</param>
/// <param name="Kind">What is wrong.</param>
/// <param name="Id">The object.</param>
/// <param name="Name">The name of the slot of the object.</param>
/// <param name="Message">What is wrong, in words.</param>
/// <param name="Animation">The index of the animation, or <see langword="null"/>.</param>
/// <param name="StateChange">The index of the state change in the animation, or <see langword="null"/>.</param>
/// <param name="Command">The index of the animation command, or <see langword="null"/>.</param>
/// <param name="Bone">The bone whose mesh has the problem, or <see langword="null"/>.</param>
/// <param name="Sprite">The index of the sprite, or <see langword="null"/>.</param>
/// <param name="KeyFrames">The key frames that have the problem.</param>
/// <param name="Faces">The faces of the mesh that have the problem.</param>
public sealed record WadProblemInfo(
    [property: Description("How much it matters: error, the game gets something else than the wad holds (a level compiler drops, resets or cuts it, or fails on it); warning, a level compiler fixes it up as it is most likely meant, or it does no harm but is probably not what was meant.")] WadProblemSeverity Severity,
    [property: Description("What is wrong, one name per check: unknownSlot, noKeyFrames, endFramePastFrames, nextAnimationMissing, nextFramePastEnd, stateChangeNextAnimationMissing, stateChangeNextFramePastEnd, stateChangeFramesPastAnimation, stateChangeLowFrameAfterHighFrame, keyFrameBoneCount, frameTooLarge, commandNotInGame, meshWithoutNormals, meshWithoutVertexColors, shineOnVertexColors, faceTextureTooLarge or spriteTooLarge.")] WadProblemKind Kind,
    [property: Description("The object that has the problem, by kind and slot.")] WadObjectIdArgument Id,
    [property: Description("The name of the slot in the game version of the wad.")] string Name,
    [property: Description("What is wrong in words, with the values involved and what the level compilers do about it.")] string Message,
    [property: Description("The index of the animation of the moveable (as animations.list counts them), or null when the problem is not one of an animation.")] int? Animation,
    [property: Description("The index of the state change in the animation, as animation.get lists them (one per dispatch, every state in its order), or null.")] int? StateChange,
    [property: Description("The index of the animation command in the animation, as animation.get lists them, or null.")] int? Command,
    [property: Description("The index of the bone whose mesh has the problem, as object.get lists the bones; null for the mesh of a static and for a problem of no mesh.")] int? Bone,
    [property: Description("The index of the sprite of the sprite sequence, as sprites.list counts them, or null.")] int? Sprite,
    [property: Description("The indices of the key frames of the animation that have the problem, from 0; empty when the problem is not one of key frames.")] IReadOnlyList<int> KeyFrames,
    [property: Description("The indices of the faces (polygons) of the mesh that have the problem, from 0; empty when the problem is not one of faces.")] IReadOnlyList<int> Faces);

/// <summary>What <c>wad.validate</c> answers.</summary>
/// <param name="Area">The wad that was checked.</param>
/// <param name="GameVersion">The game version that the wad was checked against.</param>
/// <param name="Objects">The number of objects that were checked.</param>
/// <param name="Errors">The number of errors of the whole check.</param>
/// <param name="Warnings">The number of warnings of the whole check.</param>
/// <param name="Total">The number of problems of the whole check.</param>
/// <param name="Offset">The offset of the first problem of the page.</param>
/// <param name="Remaining">The number of problems after the page.</param>
/// <param name="Fingerprint">The fingerprint of the whole problem list.</param>
/// <param name="Problems">The problems of the page.</param>
public sealed record WadValidationResult(
    [property: Description("The wad that was checked: destination or source.")] string Area,
    [property: Description("The game version of the wad, which the slots, the animation commands and the limits were checked against.")] string GameVersion,
    [property: Description("The number of objects that were checked.")] int Objects,
    [property: Description("The number of errors that the whole check found, not only this page.")] int Errors,
    [property: Description("The number of warnings that the whole check found, not only this page.")] int Warnings,
    [property: Description("The number of problems that the whole check found; 0 when nothing is wrong.")] int Total,
    [property: Description("The offset of the first problem of this page.")] int Offset,
    [property: Description("The number of problems after this page; ask again with offset set to offset plus the number of problems listed to read them.")] int Remaining,
    [property: Description("A fingerprint of the whole problem list, not only this page (16 hexadecimal digits). When the next page answers another one, the wad changed between the two (by the user or by a fix) and the offsets name other problems: check again from offset 0.")] string Fingerprint,
    [property: Description("The problems of this page, in the order of the objects (moveables, then statics, then sprite sequences, each by slot) and within an object in the order of its animations, meshes and sprites.")] IReadOnlyList<WadProblemInfo> Problems);

/// <summary>The paging of <c>wad.validate</c>.</summary>
internal static class WadValidationAnswers
{
    /// <summary>The problems that one answer holds when the caller names no limit.</summary>
    public const int DefaultLimit = 100;

    /// <summary>The most problems that one answer holds.</summary>
    public const int MaxLimit = 500;

    /// <summary>Computes the fingerprint of a whole problem list: every problem with its object, its places and its message, in order.</summary>
    /// <param name="problems">The problems, as <see cref="WadValidator.Validate"/> found them.</param>
    /// <returns>Sixteen hexadecimal digits.</returns>
    public static string Fingerprint(IReadOnlyList<WadProblem> problems)
    {
        var text = new StringBuilder();

        foreach (var problem in problems)
        {
            var id = WadObjectIdArgument.From(problem.Object);

            _ = text.Append(problem.Severity).Append('|').Append(problem.Kind).Append('|').Append(id.Kind).Append(':').Append(id.TypeId)
                .Append('|').Append(problem.Animation).Append('|').Append(problem.StateChange).Append('|').Append(problem.Command).Append('|').Append(problem.Bone)
                .Append('|').Append(problem.Sprite).Append('|').AppendJoin(',', problem.KeyFrames).Append('|').AppendJoin(',', problem.Faces)
                .Append('|').Append(problem.Message).Append('\n');
        }

        return WadObjectEdits.Fingerprint(text.ToString());
    }
}
